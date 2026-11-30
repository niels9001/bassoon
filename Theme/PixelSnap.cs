namespace Bassoon;

/// <summary>
/// Maps logical (DIP) coordinates onto the device-pixel grid for one DPI, so 1-px outlines,
/// rules and thin bars cover whole pixels at 100, 125, 150 and 200 % scale instead of
/// smearing across two.
/// </summary>
/// <remarks>
/// Layout rounding already puts every element's origin on a device pixel, so coordinates
/// that are snapped relative to that origin stay crisp. Curves are left alone: they are
/// anti-aliased anyway.
/// </remarks>
internal readonly record struct PixelSnap(double Scale)
{
    public static readonly PixelSnap Unscaled = new(1.0);

    public static PixelSnap FromDpi(uint dpi) => new(dpi == 0 ? 1.0 : dpi / 96.0);

    /// <summary>One device pixel, in DIPs.</summary>
    public double Hairline => 1.0 / Scale;

    /// <summary>Rounds a coordinate to the nearest device-pixel edge.</summary>
    public double Snap(double dip) => Math.Round(Device(dip), MidpointRounding.AwayFromZero) / Scale;

    /// <summary>
    /// Rounds a distance measured from the right or bottom edge, which always sits on a whole
    /// device pixel, so that the absolute position rounds the way <see cref="Snap"/> would.
    /// </summary>
    public double SnapFromEnd(double dip) => Math.Ceiling(Device(dip) - 0.5) / Scale;

    /// <summary>Rounds a thickness to whole device pixels, never thinner than one.</summary>
    public double Stroke(double dip) => Math.Max(1.0, Math.Round(Device(dip), MidpointRounding.AwayFromZero)) / Scale;

    /// <summary>
    /// The top of a one-line text element in <paramref name="role"/> that draws its baseline on
    /// the device row <paramref name="baseline"/> rounds to, half up.
    /// </summary>
    /// <remarks>
    /// WinUI rounds a line's height up to whole device pixels and keeps the descent at the
    /// bottom, and the glyphs then draw on the whole row nearest the baseline that leaves. A
    /// top taken straight from the DIP baseline (<see cref="TypeRole.TopForBaseline"/>) can
    /// therefore draw a row off at some scales. This top puts the baseline exactly on the
    /// target row, so the rounding never has to pick a side.
    /// </remarks>
    public double TopForBaseline(TypeRole role, double baseline)
    {
        var row = Math.Floor(Device(baseline) + 0.5);
        var line = Math.Ceiling(Device(role.LineHeight));
        var descent = BassoonType.Descent * role.Size * Scale;
        return (row - line + descent) / Scale;
    }

    /// <summary>The centre line of a stroke whose near edge sits on <paramref name="edge"/>.</summary>
    public double StrokeCentre(double edge, double width) => Snap(edge) + Stroke(width) / 2;

    /// <summary>
    /// How many device pixels a straight stroke <paramref name="dip"/> DIPs thick covers:
    /// its scaled width rounded, and never less than one.
    /// </summary>
    public int StrokePixels(double dip) => Math.Max(1, (int)Math.Round(Device(dip), MidpointRounding.AwayFromZero));

    /// <summary>The width, in DIPs, of the whole device pixels a stroke covers.</summary>
    public double StrokeWidth(double dip) => StrokePixels(dip) / Scale;

    /// <summary>
    /// The opacity that spreads a stroke's ink over its whole pixels without adding any:
    /// a 1 DIP line at 150 % covers 2 pixels at 75 %. Never more than 1.
    /// </summary>
    public double StrokeStrength(double dip) => Math.Min(1.0, dip * Scale / StrokePixels(dip));

    /// <summary>
    /// How strongly a straight stroke inks the whole pixels it covers: its scaled width over the
    /// covered width. A 1 DIP line covers 2 pixels at 0.75 at 150 %, and 1 pixel at 1.25 at
    /// 125 %, which is darker than the design colour. Pass it to <see cref="BassoonColors.Ink"/>.
    /// </summary>
    public double StrokeInk(double dip) => dip * Scale / StrokePixels(dip);

    /// <summary>The near edge of a stroke centred on <paramref name="centre"/>, on the device grid.</summary>
    public double StrokeStart(double centre, double dip) => Math.Floor(Device(centre) - (StrokePixels(dip) / 2.0) + 0.5) / Scale;

    /// <summary>
    /// Splits a distance from the near edge into the part layout can place on a whole device
    /// pixel and the fraction left over, which a glyph then draws itself.
    /// </summary>
    public (double Aligned, double Remainder) Split(double dip)
    {
        var aligned = Math.Floor(Device(dip)) / Scale;
        return (aligned, dip - aligned);
    }

    /// <summary>
    /// Splits a distance from the far edge the same way. The aligned part is never shorter
    /// than <paramref name="fromEnd"/>, so the remainder is how far the glyph starts inside it.
    /// </summary>
    public (double Aligned, double Remainder) SplitFromEnd(double fromEnd)
    {
        var aligned = Math.Ceiling(Device(fromEnd)) / Scale;
        return (aligned, aligned - fromEnd);
    }

    /// <summary>
    /// A DIP coordinate in device pixels, with the binary rounding noise removed. A remainder
    /// from <see cref="Split"/> carries that noise: 17 DIPs at 150 % leaves 0.33333333333333215,
    /// so its stroke centre lands at 1.9999999999999982 px and a plain floor drops a whole row.
    /// </summary>
    private double Device(double dip) => Math.Round(dip * Scale, 9);
}
