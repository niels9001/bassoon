using System.Globalization;
using System.Text;

namespace Zune;

/// <summary>
/// Builds path markup for the sample's glyphs. Every glyph is filled under the Nonzero rule:
/// solid shapes wind clockwise and holes wind counter-clockwise, so overlapping solids merge
/// and holes cut through whatever is under them. Box and bar edges snap to device pixels.
/// Strokes are placed by their centre line instead and cover whole pixels; the caller colours
/// each stroke weight with <see cref="ZuneColors.Ink"/> at <see cref="PixelSnap.StrokeInk"/>,
/// so a line keeps its ink at every scale rather than growing heavier. Curves keep their exact
/// width and are left to anti-aliasing.
/// </summary>
/// <param name="px">The device grid.</param>
/// <param name="ox">
/// How far right of its element's origin the glyph's own origin sits. Layout puts the element
/// on a whole device pixel, so this carries the fraction it could not.
/// </param>
/// <param name="oy">The same, downward.</param>
internal sealed class GlyphBuilder(PixelSnap px, double ox = 0, double oy = 0)
{
    /// <summary>How far, in device pixels, a flattened curve's chords may stray from the curve.</summary>
    private const double CurveTolerance = 0.01;

    private readonly StringBuilder _sb = new(256);

    // The current point, and where the open figure started, in the glyph's own coordinates.
    private double _x;
    private double _y;
    private double _figureX;
    private double _figureY;

    public PixelSnap Px { get; } = px;

    /// <summary>
    /// Emits arcs and cubic curves as short straight segments a hundredth of a device pixel from
    /// the curve. The renderer flattens curves itself to about a quarter of a pixel, which trims
    /// small shapes visibly: a single chord replaces a 0.45 DIP corner and doubles the area it
    /// cuts off, and a 10 DIP heart's lobes lose up to a sixth of their edge pixels.
    /// </summary>
    public bool FlattenCurves { get; init; }

    /// <summary>
    /// Set while <see cref="ClosedStroke"/> records a figure: points go here, one list per
    /// figure, instead of into the markup.
    /// </summary>
    private List<List<(double X, double Y)>>? Figures { get; init; }

    /// <summary>A rectangle whose four edges snap to device pixels.</summary>
    public GlyphBuilder Rect(double x, double y, double w, double h, bool hole = false)
    {
        var x0 = SnapX(x);
        var y0 = SnapY(y);
        var x1 = Math.Max(x0 + Px.Hairline, SnapX(x + w));
        var y1 = Math.Max(y0 + Px.Hairline, SnapY(y + h));
        return Quad(x0, y0, x1, y1, hole);
    }

    /// <summary>
    /// A rectangle at its exact position, left to anti-aliasing. Use it where the reference
    /// sits at a fractional position and straddles two device pixels.
    /// </summary>
    public GlyphBuilder ExactRect(double x, double y, double w, double h, bool hole = false)
        => Quad(x, y, x + w, y + h, hole);

    /// <summary>A filled rounded rectangle at its exact position, as for <see cref="ExactRect"/>.</summary>
    public GlyphBuilder ExactRoundRect(double x, double y, double w, double h, double radius)
        => RoundRect(x, y, x + w, y + h, radius, hole: false);

    /// <summary>
    /// A rectangle given by its edges, each snapped to device pixels. Edges computed from other
    /// snapped edges and whole-pixel strokes stay put, so adjoining pieces line up at any scale.
    /// </summary>
    public GlyphBuilder Box(double left, double top, double right, double bottom)
    {
        var x0 = SnapX(left);
        var y0 = SnapY(top);
        var x1 = Math.Max(x0 + Px.Hairline, SnapX(right));
        var y1 = Math.Max(y0 + Px.Hairline, SnapY(bottom));
        return Quad(x0, y0, x1, y1, hole: false);
    }

    /// <summary>A horizontal bar of exactly <paramref name="thickness"/> (in whole device pixels).</summary>
    public GlyphBuilder HBar(double x, double y, double w, double thickness)
    {
        var x0 = SnapX(x);
        var y0 = SnapY(y);
        return Quad(x0, y0, Math.Max(x0 + Px.Hairline, SnapX(x + w)), y0 + Px.Stroke(thickness), hole: false);
    }

    /// <summary>A vertical bar of exactly <paramref name="thickness"/> (in whole device pixels).</summary>
    public GlyphBuilder VBar(double x, double y, double h, double thickness)
    {
        var x0 = SnapX(x);
        var y0 = SnapY(y);
        return Quad(x0, y0, x0 + Px.Stroke(thickness), Math.Max(y0 + Px.Hairline, SnapY(y + h)), hole: false);
    }

    /// <summary>
    /// A horizontal stroke <paramref name="thickness"/> DIPs thick, centred on
    /// <paramref name="centreY"/> and covering whole device pixels. Its ends snap.
    /// </summary>
    public GlyphBuilder HStroke(double left, double right, double centreY, double thickness)
    {
        var x0 = SnapX(left);
        var y0 = StartY(centreY, thickness);
        return Quad(x0, y0, Math.Max(x0 + Px.Hairline, SnapX(right)), y0 + Px.StrokeWidth(thickness), hole: false);
    }

    /// <summary>
    /// A vertical stroke <paramref name="thickness"/> DIPs thick, centred on
    /// <paramref name="centreX"/> and covering whole device pixels. Its ends snap.
    /// </summary>
    public GlyphBuilder VStroke(double centreX, double top, double bottom, double thickness)
    {
        var x0 = StartX(centreX, thickness);
        var y0 = SnapY(top);
        return Quad(x0, y0, x0 + Px.StrokeWidth(thickness), Math.Max(y0 + Px.Hairline, SnapY(bottom)), hole: false);
    }

    /// <summary>The left edge of a vertical stroke centred on <paramref name="centreX"/>.</summary>
    public double StartX(double centreX, double thickness) => Px.StrokeStart(centreX + ox, thickness) - ox;

    /// <summary>The right edge of a vertical stroke centred on <paramref name="centreX"/>.</summary>
    public double EndX(double centreX, double thickness) => StartX(centreX, thickness) + Px.StrokeWidth(thickness);

    /// <summary>The top edge of a horizontal stroke centred on <paramref name="centreY"/>.</summary>
    public double StartY(double centreY, double thickness) => Px.StrokeStart(centreY + oy, thickness) - oy;

    /// <summary>The bottom edge of a horizontal stroke centred on <paramref name="centreY"/>.</summary>
    public double EndY(double centreY, double thickness) => StartY(centreY, thickness) + Px.StrokeWidth(thickness);

    /// <summary>A rectangular outline whose stroke covers whole device pixels.</summary>
    public GlyphBuilder Frame(double x, double y, double w, double h, double thickness)
    {
        var x0 = SnapX(x);
        var y0 = SnapY(y);
        var x1 = SnapX(x + w);
        var y1 = SnapY(y + h);
        var s = Px.Stroke(thickness);
        Quad(x0, y0, x1, y1, hole: false);
        return Quad(x0 + s, y0 + s, x1 - s, y1 - s, hole: true);
    }

    /// <summary>A rounded-rectangle outline; the straight runs snap, the corners are arcs.</summary>
    public GlyphBuilder RoundFrame(double x, double y, double w, double h, double radius, double thickness)
    {
        var x0 = SnapX(x);
        var y0 = SnapY(y);
        var x1 = SnapX(x + w);
        var y1 = SnapY(y + h);
        var s = Px.Stroke(thickness);
        RoundRect(x0, y0, x1, y1, radius, hole: false);
        return RoundRect(x0 + s, y0 + s, x1 - s, y1 - s, Math.Max(0, radius - s), hole: true);
    }

    /// <summary>
    /// A rounded-rectangle outline at its exact position, left to anti-aliasing like
    /// <see cref="ExactRect"/>. The stroke sits inside the outer edge.
    /// </summary>
    public GlyphBuilder ExactRoundFrame(double x, double y, double w, double h, double radius, double thickness)
    {
        RoundRect(x, y, x + w, y + h, radius, hole: false);
        return RoundRect(x + thickness, y + thickness, x + w - thickness, y + h - thickness, Math.Max(0, radius - thickness), hole: true);
    }

    public GlyphBuilder Circle(double cx, double cy, double r, bool hole = false)
    {
        var sweep = hole ? 0 : 1;
        Move(cx - r, cy);
        Arc(r, cx + r, cy, largeArc: true, sweep);
        Arc(r, cx - r, cy, largeArc: true, sweep);
        return Close();
    }

    public GlyphBuilder Ellipse(double cx, double cy, double rx, double ry, bool hole = false)
    {
        var sweep = hole ? 0 : 1;
        Move(cx - rx, cy);
        Arc(rx, ry, cx + rx, cy, largeArc: true, sweep);
        Arc(rx, ry, cx - rx, cy, largeArc: true, sweep);
        return Close();
    }

    /// <summary>
    /// An elliptical outline. Curves are anti-aliased anyway, so the stroke keeps its exact
    /// width rather than being rounded to whole pixels, which would thicken it.
    /// </summary>
    public GlyphBuilder EllipseRing(double cx, double cy, double rx, double ry, double thickness)
    {
        Ellipse(cx, cy, rx, ry);
        return Ellipse(cx, cy, rx - thickness, ry - thickness, hole: true);
    }

    /// <summary>A circular outline whose stroke keeps its exact width, as for <see cref="EllipseRing"/>.</summary>
    public GlyphBuilder Ring(double cx, double cy, double r, double thickness)
    {
        Circle(cx, cy, r);
        return Circle(cx, cy, r - thickness, hole: true);
    }

    /// <summary>A half disc standing on <paramref name="baseY"/>.</summary>
    public GlyphBuilder Dome(double cx, double baseY, double r)
    {
        Move(cx - r, baseY);
        Arc(r, cx + r, baseY, largeArc: false, sweep: 1);
        return Close();
    }

    /// <summary>
    /// A ring segment between <paramref name="r0"/> and <paramref name="r1"/>, from
    /// <paramref name="startDegrees"/> to <paramref name="endDegrees"/> (0° points right,
    /// angles grow clockwise on screen).
    /// </summary>
    public GlyphBuilder ArcBand(double cx, double cy, double r0, double r1, double startDegrees, double endDegrees)
    {
        var a0 = startDegrees * Math.PI / 180;
        var a1 = endDegrees * Math.PI / 180;
        var large = Math.Abs(endDegrees - startDegrees) > 180;
        Move(cx + r1 * Math.Cos(a0), cy + r1 * Math.Sin(a0));
        Arc(r1, cx + r1 * Math.Cos(a1), cy + r1 * Math.Sin(a1), large, sweep: 1);
        Line(cx + r0 * Math.Cos(a1), cy + r0 * Math.Sin(a1));
        Arc(r0, cx + r0 * Math.Cos(a0), cy + r0 * Math.Sin(a0), large, sweep: 0);
        return Close();
    }

    /// <summary>A filled polygon; the point order is normalised to the requested winding.</summary>
    public GlyphBuilder Polygon(bool hole, params ReadOnlySpan<(double X, double Y)> points)
    {
        if (points.Length < 3)
        {
            return this;
        }

        double area = 0;
        for (var i = 0; i < points.Length; i++)
        {
            var (x0, y0) = points[i];
            var (x1, y1) = points[(i + 1) % points.Length];
            area += x0 * y1 - x1 * y0;
        }

        // A positive shoelace sum runs clockwise on a y-down screen.
        var reverse = (area > 0) == hole;
        for (var n = 0; n < points.Length; n++)
        {
            var (x, y) = points[reverse ? points.Length - 1 - n : n];
            if (n == 0)
            {
                Move(x, y);
            }
            else
            {
                Line(x, y);
            }
        }

        return Close();
    }

    public GlyphBuilder Polygon(params ReadOnlySpan<(double X, double Y)> points) => Polygon(false, points);

    /// <summary>A straight bar of the given thickness along a segment, with square ends.</summary>
    public GlyphBuilder Bar(double x1, double y1, double x2, double y2, double thickness)
    {
        var dx = x2 - x1;
        var dy = y2 - y1;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length == 0)
        {
            return this;
        }

        var h = thickness / 2;
        var ux = dx / length * h;
        var uy = dy / length * h;
        return Polygon(
            (x1 - ux - uy, y1 - uy + ux),
            (x2 + ux - uy, y2 + uy + ux),
            (x2 + ux + uy, y2 + uy - ux),
            (x1 - ux + uy, y1 - uy - ux));
    }

    /// <summary>
    /// A stroked polyline through <paramref name="points"/> with round caps and joins, left to
    /// anti-aliasing: a flat-ended band per segment and a disc at every point, which the
    /// Nonzero rule merges into one outline.
    /// </summary>
    public GlyphBuilder RoundPolyline(double thickness, params ReadOnlySpan<(double X, double Y)> points)
    {
        var h = thickness / 2;
        for (var i = 0; i + 1 < points.Length; i++)
        {
            var (x1, y1) = points[i];
            var (x2, y2) = points[i + 1];
            var dx = x2 - x1;
            var dy = y2 - y1;
            var length = Math.Sqrt(dx * dx + dy * dy);
            if (length == 0)
            {
                continue;
            }

            var ux = dx / length * h;
            var uy = dy / length * h;
            Polygon((x1 - uy, y1 + ux), (x2 - uy, y2 + ux), (x2 + uy, y2 - ux), (x1 + uy, y1 - ux));
        }

        foreach (var (x, y) in points)
        {
            Circle(x, y, h);
        }

        return this;
    }

    /// <summary>
    /// The closed figures <paramref name="figure"/> draws, stroked <paramref name="thickness"/>
    /// wide along their centre lines with round joins and left to anti-aliasing. The stroke is
    /// built from fills, a band per segment and a round wedge outside every bend, which the
    /// Nonzero rule merges. The renderer's own stroke of the same path moved some edge pixels by
    /// up to a quarter of their ink with unrelated changes elsewhere in the window; fills don't.
    /// </summary>
    public GlyphBuilder ClosedStroke(double thickness, Action<GlyphBuilder> figure)
    {
        var recorder = new GlyphBuilder(Px) { FlattenCurves = true, Figures = [] };
        figure(recorder);
        foreach (var loop in recorder.Figures!)
        {
            StrokeLoop(loop, thickness / 2);
        }

        return this;
    }

    /// <summary>
    /// The figures a build draws, as closed polygons in element coordinates (the glyph's own
    /// coordinates plus the offset), with curves flattened and every snap applied. Each figure
    /// keeps its winding: solids run clockwise on screen and holes the other way, so the set
    /// fills correctly under the nonzero rule.
    /// </summary>
    public static List<List<(double X, double Y)>> Record(PixelSnap px, double ox, double oy, Action<GlyphBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var recorder = new GlyphBuilder(px, ox, oy) { FlattenCurves = true, Figures = [] };
        build(recorder);
        var figures = recorder.Figures!;
        foreach (var figure in figures)
        {
            for (var i = 0; i < figure.Count; i++)
            {
                figure[i] = (figure[i].X + ox, figure[i].Y + oy);
            }
        }

        return figures;
    }

    /// <summary>
    /// An open arrowhead with arms at 45°: <paramref name="arm"/> is the horizontal and vertical
    /// reach of each arm, <paramref name="thickness"/> its stroke width.
    /// </summary>
    public GlyphBuilder Chevron(double tipX, double tipY, double arm, double thickness, bool pointsLeft)
    {
        var d = pointsLeft ? 1 : -1;
        var t = thickness / Math.Sqrt(2);
        return Polygon(
            (tipX, tipY),
            (tipX + d * arm, tipY - arm),
            (tipX + d * (arm + t), tipY - arm + t),
            (tipX + d * thickness * Math.Sqrt(2), tipY),
            (tipX + d * (arm + t), tipY + arm - t),
            (tipX + d * arm, tipY + arm));
    }

    public GlyphBuilder Move(double x, double y)
    {
        _figureX = x;
        _figureY = y;
        Figures?.Add([]);
        _sb.Append('M');
        return Point(x, y);
    }

    public GlyphBuilder Line(double x, double y)
    {
        _sb.Append('L');
        return Point(x, y);
    }

    /// <summary>A cubic Bézier segment from the current point.</summary>
    public GlyphBuilder Cubic(double x1, double y1, double x2, double y2, double x, double y)
    {
        if (FlattenCurves)
        {
            return CubicSegments(x1, y1, x2, y2, x, y);
        }

        _sb.Append('C');
        Point(x1, y1);
        Point(x2, y2);
        return Point(x, y);
    }

    public GlyphBuilder Arc(double r, double x, double y, bool largeArc, int sweep) => Arc(r, r, x, y, largeArc, sweep);

    public GlyphBuilder Arc(double rx, double ry, double x, double y, bool largeArc, int sweep)
    {
        if (FlattenCurves)
        {
            return ArcSegments(rx, ry, x, y, largeArc, sweep);
        }

        _sb.Append('A').Append(F(rx)).Append(',').Append(F(ry)).Append(" 0 ")
            .Append(largeArc ? '1' : '0').Append(' ').Append(sweep).Append(' ');
        return Point(x, y);
    }

    public GlyphBuilder Close()
    {
        _x = _figureX;
        _y = _figureY;
        _sb.Append('Z');
        return this;
    }

    public override string ToString() => _sb.ToString();

    private GlyphBuilder Quad(double x0, double y0, double x1, double y1, bool hole)
    {
        if (x1 <= x0 || y1 <= y0)
        {
            return this;
        }

        Move(x0, y0);
        if (hole)
        {
            Line(x0, y1);
            Line(x1, y1);
            Line(x1, y0);
        }
        else
        {
            Line(x1, y0);
            Line(x1, y1);
            Line(x0, y1);
        }

        return Close();
    }

    private GlyphBuilder RoundRect(double x0, double y0, double x1, double y1, double r, bool hole)
    {
        r = Math.Min(r, Math.Min(x1 - x0, y1 - y0) / 2);
        if (r <= 0)
        {
            return Quad(x0, y0, x1, y1, hole);
        }

        if (!hole)
        {
            Move(x0 + r, y0);
            Line(x1 - r, y0);
            Arc(r, x1, y0 + r, largeArc: false, sweep: 1);
            Line(x1, y1 - r);
            Arc(r, x1 - r, y1, largeArc: false, sweep: 1);
            Line(x0 + r, y1);
            Arc(r, x0, y1 - r, largeArc: false, sweep: 1);
            Line(x0, y0 + r);
            Arc(r, x0 + r, y0, largeArc: false, sweep: 1);
        }
        else
        {
            Move(x0 + r, y0);
            Arc(r, x0, y0 + r, largeArc: false, sweep: 0);
            Line(x0, y1 - r);
            Arc(r, x0 + r, y1, largeArc: false, sweep: 0);
            Line(x1 - r, y1);
            Arc(r, x1, y1 - r, largeArc: false, sweep: 0);
            Line(x1, y0 + r);
            Arc(r, x1 - r, y0, largeArc: false, sweep: 0);
        }

        return Close();
    }

    // Snapping happens where the device grid is, at the element's origin, and the result is
    // handed back in the glyph's own coordinates; Point then adds the offset again.
    private double SnapX(double x) => Px.Snap(x + ox) - ox;

    private double SnapY(double y) => Px.Snap(y + oy) - oy;

    /// <summary>
    /// An unrotated elliptical arc from the current point, as straight segments. The centre
    /// comes from the endpoints, radii and flags as in SVG's arc notation; radii too small to
    /// span the endpoints grow until they do.
    /// </summary>
    private GlyphBuilder ArcSegments(double rx, double ry, double x, double y, bool largeArc, int sweep)
    {
        var (x0, y0) = (_x, _y);
        var hx = (x0 - x) / 2;
        var hy = (y0 - y) / 2;
        if ((hx == 0 && hy == 0) || rx <= 0 || ry <= 0)
        {
            return Line(x, y);
        }

        var lambda = (hx * hx / (rx * rx)) + (hy * hy / (ry * ry));
        if (lambda > 1)
        {
            rx *= Math.Sqrt(lambda);
            ry *= Math.Sqrt(lambda);
        }

        var num = (rx * rx * ry * ry) - (rx * rx * hy * hy) - (ry * ry * hx * hx);
        var den = (rx * rx * hy * hy) + (ry * ry * hx * hx);
        var coef = Math.Sqrt(Math.Max(0, num / den)) * (largeArc == (sweep == 1) ? -1 : 1);
        var cxp = coef * rx * hy / ry;
        var cyp = -coef * ry * hx / rx;
        var cx = cxp + ((x0 + x) / 2);
        var cy = cyp + ((y0 + y) / 2);
        var a0 = Math.Atan2((hy - cyp) / ry, (hx - cxp) / rx);
        var delta = Math.Atan2((-hy - cyp) / ry, (-hx - cxp) / rx) - a0;
        if (sweep == 1 && delta < 0)
        {
            delta += 2 * Math.PI;
        }
        else if (sweep == 0 && delta > 0)
        {
            delta -= 2 * Math.PI;
        }

        var radius = Math.Max(rx, ry) * Px.Scale;
        var step = 2 * Math.Acos(Math.Max(-1, 1 - (CurveTolerance / radius)));
        var count = Math.Max(1, (int)Math.Ceiling(Math.Abs(delta) / step));
        for (var i = 1; i < count; i++)
        {
            var a = a0 + (delta * i / count);
            Line(cx + (rx * Math.Cos(a)), cy + (ry * Math.Sin(a)));
        }

        return Line(x, y);
    }

    /// <summary>
    /// A cubic Bézier from the current point, as straight segments at equal steps of the curve's
    /// parameter. A chord strays from the curve by at most an eighth of the step squared times
    /// the largest second derivative, which is six times the larger second difference of the
    /// control points.
    /// </summary>
    private GlyphBuilder CubicSegments(double x1, double y1, double x2, double y2, double x, double y)
    {
        var (x0, y0) = (_x, _y);
        var bend = 6 * Math.Max(
            Math.Sqrt(Square(x0 - (2 * x1) + x2) + Square(y0 - (2 * y1) + y2)),
            Math.Sqrt(Square(x1 - (2 * x2) + x) + Square(y1 - (2 * y2) + y))) * Px.Scale;
        var count = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(bend / (8 * CurveTolerance))));
        for (var i = 1; i < count; i++)
        {
            var t = (double)i / count;
            var u = 1 - t;
            var a = u * u * u;
            var b = 3 * u * u * t;
            var c = 3 * u * t * t;
            var d = t * t * t;
            Line((a * x0) + (b * x1) + (c * x2) + (d * x), (a * y0) + (b * y1) + (c * y2) + (d * y));
        }

        return Line(x, y);

        static double Square(double v) => v * v;
    }

    /// <summary>
    /// One recorded figure as a closed round-joined stroke, each band and wedge drawn
    /// <paramref name="h"/> either side of the centre line.
    /// </summary>
    private void StrokeLoop(List<(double X, double Y)> recorded, double h)
    {
        // A repeated point leaves a segment without a direction, and a closed figure usually
        // ends on the point it started from.
        var loop = new List<(double X, double Y)>(recorded.Count);
        foreach (var point in recorded)
        {
            if (loop.Count == 0 || point != loop[^1])
            {
                loop.Add(point);
            }
        }

        if (loop.Count > 1 && loop[0] == loop[^1])
        {
            loop.RemoveAt(loop.Count - 1);
        }

        var n = loop.Count;
        var step = 2 * Math.Acos(Math.Max(-1, 1 - (CurveTolerance / (h * Px.Scale))));
        for (var i = 0; n >= 3 && i < n; i++)
        {
            var (x0, y0) = loop[(i + n - 1) % n];
            var (x, y) = loop[i];
            var (x1, y1) = loop[(i + 1) % n];
            var (ax, ay) = Normal(x0, y0, x, y, h);
            var (bx, by) = Normal(x, y, x1, y1, h);
            Polygon((x + bx, y + by), (x1 + bx, y1 + by), (x1 - bx, y1 - by), (x - bx, y - by));

            // The bands leave a gap outside the bend, between the two segments' normals.
            var side = (ax * by) - (ay * bx) > 0 ? -1 : 1;
            var start = Math.Atan2(side * ay, side * ax);
            var turn = Math.IEEERemainder(Math.Atan2(side * by, side * bx) - start, 2 * Math.PI);
            if (Math.Abs(turn) < 1e-9)
            {
                continue;
            }

            var count = Math.Max(1, (int)Math.Ceiling(Math.Abs(turn) / step));
            var fan = new (double X, double Y)[count + 2];
            fan[0] = (x, y);
            for (var k = 0; k <= count; k++)
            {
                var a = start + (turn * k / count);
                fan[k + 1] = (x + (h * Math.Cos(a)), y + (h * Math.Sin(a)));
            }

            Polygon(fan);
        }
    }

    /// <summary>
    /// The normal to a segment, <paramref name="h"/> long: its direction turned a quarter turn
    /// clockwise on screen.
    /// </summary>
    private static (double X, double Y) Normal(double x0, double y0, double x1, double y1, double h)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        return (-dy / length * h, dx / length * h);
    }

    private GlyphBuilder Point(double x, double y)
    {
        _x = x;
        _y = y;
        if (Figures is { } figures)
        {
            figures[^1].Add((x, y));
            return this;
        }

        _sb.Append(F(x + ox)).Append(',').Append(F(y + oy)).Append(' ');
        return this;
    }

    private static string F(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
