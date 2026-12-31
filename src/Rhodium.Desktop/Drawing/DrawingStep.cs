using Rhodium.Interface;

namespace Rhodium.Desktop.Drawing;

/// <summary>What one call to an <see cref="IPainter"/> draws.</summary>
internal enum DrawingKind
{
    Fill,
    Mask,
    Picture,
    Frost,
    Outline,
    KeepCorners,
    RoundCorners,
    Shadow,
}

/// <summary>One call to an <see cref="IPainter"/>, written down to be made later. Each is used again in the next frame.</summary>
internal sealed class DrawingStep
{
    public DrawingKind Kind { get; set; }

    /// <summary>Every pixel it can change is in here.</summary>
    public Rect Bounds { get; set; }

    public Rect Area { get; set; }

    public Corners Corners { get; set; }

    public Paint Paint { get; set; }

    public Color Color { get; set; }

    public TextMask? Mask { get; set; }

    public Picture? Picture { get; set; }

    public Shadow? Shadow { get; set; }

    /// <summary>What part of the frame glass blurs, and how far the blur reaches.</summary>
    public (Rect Whole, int Reach) Glass { get; set; }

    /// <summary>Everything drawn before that glass blurs, summed up.</summary>
    public Fingerprint Under { get; set; }

    /// <summary>The blur, once it's found or made.</summary>
    public KeptGlass.Pane? Pane { get; set; }

    /// <summary>Everything that decides what it looks like, summed up.</summary>
    public Fingerprint Sum { get; private set; }

    /// <summary>Sums it up, once the rest is filled in.</summary>
    public void SumUp()
    {
        var sum = new Fingerprint((ulong)Kind + 1).With(Bounds).With(Area);
        switch (Kind)
        {
            case DrawingKind.Fill:
                sum = Paint.AddTo(sum.With(Corners.Top, Corners.Bottom));
                break;
            case DrawingKind.Mask:
                sum = sum.With((ulong)Mask!.Id).With(Color.Packed, 0);
                break;
            case DrawingKind.Picture:
                sum = sum.With((ulong)Picture!.Id);
                break;
            case DrawingKind.Frost:
                sum = AddShadow(sum.With(Corners.Top, Corners.Bottom).With(Glass.Whole).With(Under.Value).With(Glass.Reach, 0));
                break;
            case DrawingKind.Shadow:
                sum = AddShadow(sum);
                break;
            case DrawingKind.Outline:
                sum = sum.With(Corners.Top, Corners.Bottom).With(Color.Packed, 0);
                break;
            default:
                sum = sum.With(Corners.Top, Corners.Bottom);
                break;
        }

        Sum = sum;
    }

    /// <summary>Lets go of what it draws, which may be the last thing keeping a picture in memory.</summary>
    public void Forget() => (Mask, Picture, Shadow, Pane) = (null, null, null, null);

    private Fingerprint AddShadow(Fingerprint sum) =>
        Shadow is null ? sum : sum.With(Shadow.Blur, Shadow.Drop).With(Shadow.Inset, Shadow.Strength);
}
