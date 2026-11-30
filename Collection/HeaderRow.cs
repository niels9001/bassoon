using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;
using VirtualKey = Windows.System.VirtualKey;

namespace Bassoon;

internal sealed record HeaderRowProps
{
    /// <summary>The count and noun, for example "10 artists".</summary>
    public required string Count { get; init; }

    /// <summary>The sort link drawn after the count, for example "a-z".</summary>
    public required string SortLink { get; init; }

    /// <summary>The count's pen.</summary>
    public double Pen { get; init; }

    /// <summary>The first cell's left edge.</summary>
    public double CellsLeft { get; init; }

    /// <summary>
    /// Each cell's right edge, left to right. A 1-DIP separator follows each cell and the next
    /// cell starts right after it. A header without cells shows no hover band.
    /// </summary>
    public IReadOnlyList<double> CellRights { get; init; } = [];

    /// <summary>The left edge of the rating column's heart, for the songs header.</summary>
    public double? HeartLeft { get; init; }

    /// <summary>The left edge of the device column's glyph, for the songs header.</summary>
    public double? DeviceLeft { get; init; }

    /// <summary>The orders the sort link offers. Without them the link does nothing.</summary>
    public IReadOnlyList<BassoonMenuItem>? SortItems { get; init; }

    /// <summary>The sort menu's accessible name.</summary>
    public string SortName { get; init; } = "Sort";

    /// <summary>The name <c>--menu</c> opens this header's sort menu by.</summary>
    public string? MenuId { get; init; }
}

/// <summary>
/// A pane's column header: "10 ARTISTS A-Z". While the pointer is over it, a light band appears
/// behind the header, split into cells, with the cell under the pointer a step darker. The sort
/// link brightens only while the pointer is over the link itself, and a click on it, or Enter,
/// Space or Down while the link has the focus, opens the sort menu below it. The link's focus,
/// keys and automation belong to a real button laid over it with hit testing off, so Narrator
/// finds a button it can invoke, while the header's own surface keeps the pointer for the band.
/// </summary>
internal sealed class HeaderRow : Component<HeaderRowProps>
{
    private const int NoCell = -1;

    private sealed class Live
    {
        public int Cell = NoCell;
        public bool Link;
    }

    public override Element Render()
    {
        var p = Props;
        var palette = UseContext(BassoonContexts.Palette);
        var px = UseContext(BassoonContexts.Pixels);
        var menus = UseContext(BassoonMenuService.Context);
        var (cell, setCell) = UseState(NoCell);
        var (link, setLink) = UseState(false);
        var (ring, setRing) = UseState(false);
        var live = UseMemo(() => new Live());
        var linkButton = UseRef<UIElement?>(null);
        var openMenu = UseRef<Action<bool>?>(null);

        UseEffect(() =>
        {
            if (p.MenuId is { } id && FidelityOptions.Current.Menu == id)
            {
                // After this commit's effects, so the menu layer is already listening.
                Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()?.TryEnqueue(() => openMenu.Current?.Invoke(false));
            }
        }, []);

        var top = BassoonMetrics.HeaderBandTop;
        var bottom = top + BassoonMetrics.HeaderBandHeight;
        var linkPen = p.Pen + TextMeasure.Width(p.Count, BassoonType.ColumnHeader) + BassoonMetrics.SortLinkGap;
        var linkRight = linkPen + TextMeasure.Width(p.SortLink, BassoonType.SortLink);
        var rights = p.CellRights;
        var banded = cell != NoCell && rights.Count > 0;
        var children = new List<Element?>((rights.Count * 2) + 5);

        if (banded)
        {
            var left = p.CellsLeft;
            for (var i = 0; i < rights.Count; i++)
            {
                children.Add(Fill(px, left, top, rights[i], bottom, i == cell ? palette.HeaderCellHover : palette.HeaderCell)
                    .WithKey("c" + i));
                children.Add(Separator(px, palette, rights[i] + 0.5, top, bottom).WithKey("s" + i));
                left = rights[i] + 1;
            }
        }

        Color CellUnder(double x)
        {
            if (!banded)
            {
                return palette.Page;
            }

            var left = p.CellsLeft;
            for (var i = 0; i < rights.Count; i++)
            {
                if (x >= left && x < rights[i])
                {
                    return i == cell ? palette.HeaderCellHover : palette.HeaderCell;
                }

                left = rights[i] + 1;
            }

            return palette.Page;
        }

        if (p.HeartLeft is { } heartLeft)
        {
            children.Add(Glyph(px, palette, BassoonGlyph.HeaderHeart, heartLeft, BassoonMetrics.HeaderHeartTop, CellUnder(heartLeft))
                .WithKey("heart"));
        }

        if (p.DeviceLeft is { } deviceLeft)
        {
            children.Add(Glyph(px, palette, BassoonGlyph.HeaderDevice, deviceLeft, BassoonMetrics.HeaderDeviceTop, CellUnder(deviceLeft))
                .WithKey("device"));
        }

        children.Add(BassoonType.Text(p.Count, BassoonType.ColumnHeader, palette.ColumnHeader)
            .Canvas(p.Pen, px.TopForBaseline(BassoonType.ColumnHeader, BassoonMetrics.HeaderBaseline))
            .WithKey("count"));
        children.Add(BassoonType.Text(p.SortLink, BassoonType.SortLink, link ? palette.SortLinkHover : palette.SortLink)
            .Canvas(linkPen, px.TopForBaseline(BassoonType.SortLink, BassoonMetrics.HeaderBaseline))
            .WithKey("link"));

        int CellAt(double x)
        {
            var left = p.CellsLeft;
            for (var i = 0; i < rights.Count; i++)
            {
                // A separator belongs to the cell before it, so the hover never drops between cells.
                if (x >= left && x < rights[i] + 1)
                {
                    return i;
                }

                left = rights[i] + 1;
            }

            return NoCell;
        }

        void Track(double? x)
        {
            var nextCell = x is { } at ? CellAt(at) : NoCell;
            var nextLink = x is { } over && over >= linkPen && over < linkRight;
            if (live.Cell != nextCell)
            {
                live.Cell = nextCell;
                setCell(nextCell);
            }

            if (live.Link != nextLink)
            {
                live.Link = nextLink;
                setLink(nextLink);
            }
        }

        var sortItems = p.SortItems is { Count: > 0 } offered && menus is not null ? offered : null;

        void OpenMenu(bool fromKeyboard)
        {
            if (sortItems is null || menus is null)
            {
                return;
            }

            menus.Open(new BassoonMenuRequest(new Point(linkPen, bottom), sortItems)
            {
                Name = p.SortName,
                FromKeyboard = fromKeyboard,
                ReturnFocus = linkButton.Current,
            });
        }

        openMenu.Current = OpenMenu;

        var pad = BassoonMetrics.SortLinkFocusPad;
        var ringLeft = px.Snap(linkPen - pad);
        var ringRight = px.Snap(linkRight + pad);
        var bandTop = px.Snap(top);
        var bandBottom = px.Snap(bottom);
        if (ring && sortItems is not null)
        {
            children.Add(Border(null)
                .BorderThickness(px.Stroke(palette.IsHighContrast ? BassoonMetrics.FocusRingHighContrast : BassoonMetrics.FocusRing))
                .BorderBrush(BassoonBrushes.Solid(palette.FocusRing))
                .Width(ringRight - ringLeft)
                .Height(bandBottom - bandTop)
                .Canvas(ringLeft, bandTop)
                .IsHitTestVisible(false)
                .AccessibilityHidden()
                .WithKey("ring"));
        }

        var hitLeft = px.Snap(rights.Count > 0 ? p.CellsLeft : linkPen);
        var hitRight = px.Snap(rights.Count > 0 ? rights[^1] + 1 : linkRight);
        var hit = Border(null)
            .Bg(BassoonColors.Transparent)
            .Width(Math.Max(0, hitRight - hitLeft))
            .Height(bandBottom - bandTop)
            .Canvas(hitLeft, bandTop)
            .AccessibilityHidden()
            .OnPointerMoved((sender, e) => Track(hitLeft + e.GetCurrentPoint((UIElement)sender).Position.X))
            .OnPointerExited((_, _) => Track(null));
        if (sortItems is not null)
        {
            hit = hit.OnPointerPressed((sender, e) =>
            {
                var point = e.GetCurrentPoint((UIElement)sender);
                var x = hitLeft + point.Position.X;
                if (!point.Properties.IsLeftButtonPressed || x < linkPen || x >= linkRight)
                {
                    return;
                }

                e.Handled = true;
                linkButton.Current?.Focus(FocusState.Pointer);
                OpenMenu(fromKeyboard: false);
            });
        }

        children.Add(hit.WithKey("hit"));

        if (sortItems is not null)
        {
            // Enter and Space click it, and so does Narrator's invoke.
            children.Add(Button(Border(null), () => OpenMenu(fromKeyboard: true))
                .BorderThickness(0)
                .Padding(0)
                .CornerRadius(0)
                .Resources(ChromeButton.ClearChrome)
                .Set(b => b.UseSystemFocusVisuals = false)
                .Width(ringRight - ringLeft)
                .Height(bandBottom - bandTop)
                .Canvas(ringLeft, bandTop)
                .IsHitTestVisible(false)
                .AutomationName($"{p.Count}, {p.SortLink}")
                .HelpText(p.SortName)
                .OnMount(element => linkButton.Current = element)
                .OnKeyDown((_, e) =>
                {
                    if (e.Key == VirtualKey.Down)
                    {
                        e.Handled = true;
                        OpenMenu(fromKeyboard: true);
                    }
                })
                .OnGotFocus((sender, _) => setRing(KeyboardFocus.ShouldShow((UIElement)sender)))
                .OnLostFocus((_, _) => setRing(false))
                .WithKey("link-button"));
        }

        return Canvas([.. children]);
    }

    private static Element Fill(PixelSnap px, double left, double top, double right, double bottom, Color color)
    {
        var x0 = px.Snap(left);
        var x1 = px.Snap(right);
        var y0 = px.Snap(top);
        var y1 = px.Snap(bottom);
        return Rectangle().Paint(BassoonBrushes.Solid(color)).Width(Math.Max(0, x1 - x0)).Height(y1 - y0).Canvas(x0, y0)
            .IsHitTestVisible(false);
    }

    private static Element Separator(PixelSnap px, BassoonPalette palette, double centre, double top, double bottom)
    {
        var y0 = px.Snap(top);
        var y1 = px.Snap(bottom);
        var ink = palette.IsHighContrast ? 1 : px.StrokeInk(1);
        return Rectangle()
            .Paint(BassoonBrushes.Solid(BassoonColors.Ink(palette.HeaderCellSeparator, palette.HeaderCell, ink)))
            .Width(px.StrokeWidth(1))
            .Height(y1 - y0)
            .Canvas(px.StrokeStart(centre, 1), y0)
            .IsHitTestVisible(false);
    }

    private static Element Glyph(PixelSnap px, BassoonPalette palette, BassoonGlyph glyph, double left, double top, Color background)
    {
        var (x, ox) = px.Split(left);
        var (y, oy) = px.Split(top);
        return BassoonGlyphs.Draw(glyph, px, palette.HeaderGlyph, background, ox, oy, palette.IsHighContrast)
            .Canvas(x, y)
            .IsHitTestVisible(false);
    }
}
