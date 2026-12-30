using System.Buffers.Binary;

namespace Rhodium.Cryptography;

/// <summary>
/// X25519 (RFC 7748): two sides each make a key pair, swap the public halves, and work out the same secret, which nobody
/// who saw them pass can.
/// </summary>
/// <remarks>
/// <para>A number here is a field element, modulo 2^255 - 19, in sixteen limbs of 16 bits, each in a <see langword="long"/>
/// with room to spare. That's slower than wider limbs, and needs no 128-bit arithmetic, which would depend on what the
/// ahead-of-time compiler supplies.</para>
/// <para>The same steps run whatever the key is: nothing branches on a secret, or looks one up in a table.</para>
/// </remarks>
public static class X25519
{
    /// <summary>How long a private key, a public key, and a shared secret each are, in bytes.</summary>
    public const int KeySize = 32;

    private const int Limbs = 16;

    // (486662 - 2) / 4, from the curve's equation.
    private const long A24 = 121665;

    /// <summary>The public half of a private key, which is any 32 random bytes.</summary>
    /// <exception cref="ArgumentException">A key is the wrong size.</exception>
    public static void MakePublicKey(ReadOnlySpan<byte> privateKey, Span<byte> publicKey)
    {
        Span<byte> basePoint = stackalloc byte[KeySize];
        basePoint.Clear();
        basePoint[0] = 9;
        Multiply(privateKey, basePoint, publicKey);
    }

    /// <summary>Works out the secret shared with whoever has <paramref name="publicKey"/>'s private half.</summary>
    /// <returns>
    /// Whether it can be used. A few public keys give all zeroes whatever the private key is, so anyone would know the
    /// secret, and only someone up to something sends one.
    /// </returns>
    /// <exception cref="ArgumentException">A key is the wrong size.</exception>
    public static bool TryAgree(ReadOnlySpan<byte> privateKey, ReadOnlySpan<byte> publicKey, Span<byte> secret)
    {
        Multiply(privateKey, publicKey, secret);
        var any = 0;
        foreach (var value in secret)
            any |= value;
        return any != 0;
    }

    /// <summary>RFC 7748's X25519 function: the u-coordinate of <paramref name="scalar"/> times a point.</summary>
    /// <exception cref="ArgumentException">Something isn't 32 bytes.</exception>
    public static void Multiply(ReadOnlySpan<byte> scalar, ReadOnlySpan<byte> point, Span<byte> result)
    {
        if (scalar.Length != KeySize)
            throw new ArgumentException($"An X25519 private key is {KeySize} bytes.", nameof(scalar));
        if (point.Length != KeySize)
            throw new ArgumentException($"An X25519 public key is {KeySize} bytes.", nameof(point));
        if (result.Length != KeySize)
            throw new ArgumentException($"X25519 gives {KeySize} bytes.", nameof(result));

        Span<byte> k = stackalloc byte[KeySize];
        scalar.CopyTo(k);
        k[0] &= 248;
        k[31] = (byte)((k[31] & 127) | 64);

        // The names are the RFC's: a Montgomery ladder over (x2, z2) and (x3, z3).
        Span<long> x1 = stackalloc long[Limbs];
        Span<long> x2 = stackalloc long[Limbs];
        Span<long> z2 = stackalloc long[Limbs];
        Span<long> x3 = stackalloc long[Limbs];
        Span<long> z3 = stackalloc long[Limbs];
        Span<long> a = stackalloc long[Limbs];
        Span<long> aa = stackalloc long[Limbs];
        Span<long> b = stackalloc long[Limbs];
        Span<long> bb = stackalloc long[Limbs];
        Span<long> e = stackalloc long[Limbs];
        Span<long> da = stackalloc long[Limbs];
        Span<long> cb = stackalloc long[Limbs];
        Span<long> a24 = stackalloc long[Limbs];

        Read(point, x1);
        x2.Clear();
        x2[0] = 1;
        z2.Clear();
        x1.CopyTo(x3);
        z3.Clear();
        z3[0] = 1;
        a24.Clear();
        a24[0] = A24 & 0xffff;
        a24[1] = A24 >> 16;

        var swapped = 0;
        for (var bit = 254; bit >= 0; bit--)
        {
            var now = (k[bit >> 3] >> (bit & 7)) & 1;
            Swap(x2, x3, swapped ^ now);
            Swap(z2, z3, swapped ^ now);
            swapped = now;

            Add(x2, z2, a);
            Subtract(x2, z2, b);
            Add(x3, z3, cb);
            Subtract(x3, z3, da);
            Multiply(da, a, da);
            Multiply(cb, b, cb);
            Multiply(a, a, aa);
            Multiply(b, b, bb);
            Subtract(aa, bb, e);

            Add(da, cb, x3);
            Multiply(x3, x3, x3);
            Subtract(da, cb, z3);
            Multiply(z3, z3, z3);
            Multiply(z3, x1, z3);

            Multiply(aa, bb, x2);
            Multiply(e, a24, z2);
            Add(z2, aa, z2);
            Multiply(z2, e, z2);
        }

        Swap(x2, x3, swapped);
        Swap(z2, z3, swapped);
        Invert(z2, z3);
        Multiply(x2, z3, x2);
        Write(x2, result);

        k.Clear();
        x2.Clear();
        z2.Clear();
        x3.Clear();
        z3.Clear();
    }

    // The top bit isn't part of the number, and the RFC says to ignore it.
    private static void Read(ReadOnlySpan<byte> bytes, Span<long> number)
    {
        for (var index = 0; index < Limbs; index++)
            number[index] = BinaryPrimitives.ReadUInt16LittleEndian(bytes[(index * 2)..]);
        number[Limbs - 1] &= 0x7fff;
    }

    // The one way of writing a number that's less than 2^255 - 19, which is taken away twice, if there's room for it.
    private static void Write(ReadOnlySpan<long> number, Span<byte> bytes)
    {
        Span<long> whole = stackalloc long[Limbs];
        Span<long> less = stackalloc long[Limbs];
        number.CopyTo(whole);
        Carry(whole);
        Carry(whole);
        Carry(whole);

        for (var time = 0; time < 2; time++)
        {
            less[0] = whole[0] - 0xffed;
            for (var index = 1; index < Limbs; index++)
            {
                var most = index == Limbs - 1 ? 0x7fff : 0xffff;
                less[index] = whole[index] - most - ((less[index - 1] >> 16) & 1);
                less[index - 1] &= 0xffff;
            }

            var isNegative = (int)((less[Limbs - 1] >> 16) & 1);
            less[Limbs - 1] &= 0xffff;
            Swap(whole, less, 1 - isNegative);
        }

        for (var index = 0; index < Limbs; index++)
            BinaryPrimitives.WriteUInt16LittleEndian(bytes[(index * 2)..], (ushort)whole[index]);
        whole.Clear();
        less.Clear();
    }

    private static void Add(ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> sum)
    {
        for (var index = 0; index < Limbs; index++)
            sum[index] = left[index] + right[index];
    }

    private static void Subtract(ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> difference)
    {
        for (var index = 0; index < Limbs; index++)
            difference[index] = left[index] - right[index];
    }

    // The product is worked out apart, so it can go where either number was.
    private static void Multiply(ReadOnlySpan<long> left, ReadOnlySpan<long> right, Span<long> product)
    {
        Span<long> sums = stackalloc long[(Limbs * 2) - 1];
        sums.Clear();
        for (var row = 0; row < Limbs; row++)
        {
            var by = left[row];
            for (var column = 0; column < Limbs; column++)
                sums[row + column] += by * right[column];
        }

        // 2^256 is 38, modulo 2^255 - 19, so what's past the end comes back round to the start.
        for (var index = 0; index < Limbs - 1; index++)
            product[index] = sums[index] + (38 * sums[index + Limbs]);
        product[Limbs - 1] = sums[Limbs - 1];
        Carry(product);
        Carry(product);
    }

    private static void Carry(Span<long> number)
    {
        for (var index = 0; index < Limbs; index++)
        {
            var over = number[index] >> 16;
            number[index] -= over << 16;
            if (index < Limbs - 1)
                number[index + 1] += over;
            else
                number[0] += 38 * over;
        }
    }

    // Swaps two numbers when `isSwap` is 1, and does as much work when it's 0.
    private static void Swap(Span<long> left, Span<long> right, int isSwap)
    {
        var mask = -(long)isSwap;
        for (var index = 0; index < Limbs; index++)
        {
            var difference = mask & (left[index] ^ right[index]);
            left[index] ^= difference;
            right[index] ^= difference;
        }
    }

    // A number to the power of p - 2, which is its inverse. Every bit of p - 2 is set but the ones worth 4 and 16.
    private static void Invert(ReadOnlySpan<long> number, Span<long> inverse)
    {
        Span<long> power = stackalloc long[Limbs];
        number.CopyTo(power);
        for (var bit = 253; bit >= 0; bit--)
        {
            Multiply(power, power, power);
            if (bit is not (2 or 4))
                Multiply(power, number, power);
        }

        power.CopyTo(inverse);
    }
}
