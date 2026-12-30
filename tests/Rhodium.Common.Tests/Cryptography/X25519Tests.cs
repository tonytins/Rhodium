using Rhodium.Cryptography;

namespace Rhodium.Tests.Cryptography;

/// <summary>X25519 against RFC 7748's vectors. The Swift tool's tests check it against swift-crypto's.</summary>
public sealed class X25519Tests
{
    [Theory]
    [InlineData(
        "a546e36bf0527c9d3b16154b82465edd62144c0ac1fc5a18506a2244ba449ac4",
        "e6db6867583030db3594c1a424b15f7c726624ec26b3353b10a903a6d0ab1c4c",
        "c3da55379de9c6908e94ea4df28d084f32eccf03491c71f754b4075577a28552")]
    [InlineData(
        "4b66e9d4d1b4673c5ad22691957d6af5c11b6421e0ea01d42ca4169e7918ba0d",
        "e5210f12786811d3f4b7959d0538ae2c31dbe7106fc03c3efc4cd549c715a493",
        "95cbde9476e8907d7aade45cb4b873f88b595a68799fa152e6f8f7647aac7957")]
    public void ItMatchesRfc7748(string scalar, string point, string result) =>
        Assert.Equal(result, Multiply(scalar, point));

    [Theory]
    [InlineData(1, "422c8e7a6227d7bca1350b3e2bb7279f7897b87bb6854b783c60e80311ae3079")]
    [InlineData(1000, "684cf59ba83309552800ef566f2f4d3c1c3887c49360e3875f2eb94d99532c51")]
    public void ItMatchesRfc7748OverAndOver(int times, string result)
    {
        var k = "0900000000000000000000000000000000000000000000000000000000000000";
        var u = k;
        for (var time = 0; time < times; time++)
            (k, u) = (Multiply(k, u), k);
        Assert.Equal(result, k);
    }

    [Fact]
    public void BothSidesWorkOutTheSameSecret()
    {
        var alice = Bytes("77076d0a7318a57d3c16c17251b26645a6b2b4c6a7e1a6c9e2a5d1d6d0e0a2c0");
        var bob = Bytes("5dab087e624a8a4b79e17f8b83800ee66f3bb1292618b6fd1c2f8b27ff88e0eb");
        byte[] alicePublic = new byte[32], bobPublic = new byte[32], one = new byte[32], other = new byte[32];
        X25519.MakePublicKey(alice, alicePublic);
        X25519.MakePublicKey(bob, bobPublic);

        Assert.Equal("de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f", Hex.Encode(bobPublic));
        Assert.True(X25519.TryAgree(alice, bobPublic, one));
        Assert.True(X25519.TryAgree(bob, alicePublic, other));
        Assert.Equal(one, other);
    }

    // Points of a small order, and numbers past the modulus that mean the same as one, all of which give away the secret.
    [Theory]
    [InlineData("0000000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("0100000000000000000000000000000000000000000000000000000000000000")]
    [InlineData("e0eb7a7c3b41b8ae1656e3faf19fc46ada098deb9c32b1fd866205165f49b800")]
    [InlineData("5f9c95bca3508c24b1d0b1559c83ef5b04445cc4581c8e86d8224eddd09f1157")]
    [InlineData("ecffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f")]
    [InlineData("edffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f")]
    [InlineData("eeffffffffffffffffffffffffffffffffffffffffffffffffffffffffffff7f")]
    public void AKeyThatGivesAwayTheSecretIsRefused(string point)
    {
        var secret = new byte[32];
        Assert.False(X25519.TryAgree(Bytes("a546e36bf0527c9d3b16154b82465edd62144c0ac1fc5a18506a2244ba449ac4"), Bytes(point), secret));
    }

    [Fact]
    public void TheTopBitOfAPublicKeyIsIgnored()
    {
        const string Scalar = "a546e36bf0527c9d3b16154b82465edd62144c0ac1fc5a18506a2244ba449ac4";
        Assert.Equal(
            Multiply(Scalar, "e6db6867583030db3594c1a424b15f7c726624ec26b3353b10a903a6d0ab1c4c"),
            Multiply(Scalar, "e6db6867583030db3594c1a424b15f7c726624ec26b3353b10a903a6d0ab1ccc"));
    }

    [Fact]
    public void AnythingButThirtyTwoBytesIsRefused()
    {
        Assert.Throws<ArgumentException>(() => X25519.Multiply(new byte[31], new byte[32], new byte[32]));
        Assert.Throws<ArgumentException>(() => X25519.Multiply(new byte[32], new byte[33], new byte[32]));
        Assert.Throws<ArgumentException>(() => X25519.Multiply(new byte[32], new byte[32], new byte[16]));
    }

    private static string Multiply(string scalar, string point)
    {
        var result = new byte[32];
        X25519.Multiply(Bytes(scalar), Bytes(point), result);
        return Hex.Encode(result);
    }

    private static byte[] Bytes(string text)
    {
        var bytes = new byte[text.Length / 2];
        Hex.Decode(text, bytes);
        return bytes;
    }
}
