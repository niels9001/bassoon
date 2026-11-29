using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Zune;

/// <summary>What the chrome shows, and where its commands go.</summary>
internal sealed record ZuneChromeProps
{
    public bool CanGoBack { get; init; }

    public Action? OnBack { get; init; }

    public bool ShowAccentBar { get; init; } = true;

    /// <summary>The window edge lines.</summary>
    public bool ShowEdges { get; init; } = true;

    /// <summary>
    /// Whether the window is drawn active. Both moods draw their edge lines only while it is.
    /// </summary>
    public bool Active { get; init; } = true;

    /// <summary>
    /// Draw the maximised window's chrome whatever the window's state: restore in place of
    /// maximise, and no edge lines or grip. For a capture at a fixed size.
    /// </summary>
    public bool ForceMaximized { get; init; }

    /// <summary>
    /// Now Playing's chrome: its own Back, HELP and the caption glyphs, drawn over the art. The
    /// accent bar, SETTINGS, the separator and the search box are gone.
    /// </summary>
    public bool NowPlaying { get; init; }

    /// <summary>
    /// Now Playing hides its controls when the pointer rests. Back, HELP and the caption
    /// glyphs fade together; the window edges and the grip stay.
    /// </summary>
    public double ControlsOpacity { get; init; } = 1;

    public bool ShowSearch { get; init; } = true;

    public Action? OnSearch { get; init; }

    public Action? OnSettings { get; init; }

    public Action? OnHelp { get; init; }

    public Action? OnMini { get; init; }

    /// <summary>Buttons drawn hovered whatever the pointer does, for a capture. No tooltip opens.</summary>
    public ChromeKey HoverChrome { get; init; }

    /// <summary>Buttons drawn held with the pointer on them, for a capture. No tooltip opens.</summary>
    public ChromeKey PressChrome { get; init; }

    /// <summary>Buttons left out of a capture, so it shows the page under them.</summary>
    public ChromeKey HideChrome { get; init; }

    /// <summary>
    /// A pointer resting at this window point, in DIPs, for a capture: the button under it
    /// hovers and its tooltip opens at once.
    /// </summary>
    public Point? Pointer { get; init; }
}

/// <summary>
/// The chrome drawn over every page: the accent bar, the back button, SETTINGS and HELP, the
/// search box, the four caption glyphs, the window edge lines and the resize grip.
/// Items on the left keep their distance from the left edge; the links, the search box, the
/// caption glyphs and the grip keep theirs from the right.
/// </summary>
internal sealed class ZuneChrome : Component<ZuneChromeProps>
{
    // Minimise, maximise and close live in non-client regions, so XAML never sees the pointer
    // over them; these stand in as their tooltip owners.
    private static readonly object s_minimizeTip = new();
    private static readonly object s_maximizeTip = new();
    private static readonly object s_closeTip = new();

    public override Element Render()
    {
        var p = Props;
        var palette = UseContext(ZuneContexts.Palette);
        var regions = UseContext(NonClientRegions.Context);
        var tips = UseContext(ZuneTooltipService.Context);
        var window = UseWindow();
        var maximized = UseWindowState() == WindowState.Maximized || p.ForceMaximized;
        var px = UseContext(ZuneContexts.Pixels);
        var client = UseContext(ZuneContexts.Client);
        var (windowWidth, _) = UseExternalStore(client.Subscribe, () => client.Size);
        var (caption, setCaption) = UseState(default(CaptionState), threadSafe: true);
        var maximizeText = UseRef("Maximize");
        maximizeText.Current = maximized ? "Restore" : "Maximize";

        // On the dark pages and Now Playing a press fades the tip out from mouse-down; the white
        // pages close it at the usual pace.
        var fadesOnPress = palette.IsDark || p.NowPlaying;
        var fadeTip = UseRef(fadesOnPress);
        fadeTip.Current = fadesOnPress;

        UseEffect(() =>
        {
            if (regions is null)
            {
                return () => { };
            }

            object? shown = null;

            // The caption last pressed. Its tip stays closed until the pointer leaves it.
            NonClientRegionKind? pressedKind = null;

            void OnState(NonClientRegionKind? hovered, bool pressed)
            {
                // A held caption keeps its hover look wherever the pointer goes, and no other
                // caption hovers meanwhile.
                var held = regions.HeldKind;
                setCaption(new CaptionState(held ?? hovered, pressed));

                if (held is not null || pressed)
                {
                    pressedKind = held ?? hovered;
                    if (shown is not null)
                    {
                        if (fadeTip.Current)
                        {
                            tips?.Press(shown);
                        }
                        else
                        {
                            tips?.Leave(shown);
                        }

                        shown = null;
                    }

                    return;
                }

                if (pressedKind is not null && hovered == pressedKind)
                {
                    return;
                }

                pressedKind = null;
                var owner = TipOwner(hovered);
                if (ReferenceEquals(owner, shown))
                {
                    return;
                }

                if (shown is not null)
                {
                    tips?.Leave(shown);
                }

                shown = owner;
                if (owner is not null && TipText(hovered, maximizeText.Current) is { } text)
                {
                    tips?.Enter(owner, text, regions.PointerPosition);
                }
            }

            void OnMoved(Point at)
            {
                if (shown is not null)
                {
                    tips?.Move(shown, at);
                }
            }

            regions.CaptionButtonStateChanged += OnState;
            regions.CaptionPointerMoved += OnMoved;
            return () =>
            {
                regions.CaptionButtonStateChanged -= OnState;
                regions.CaptionPointerMoved -= OnMoved;
                if (shown is not null)
                {
                    tips?.Leave(shown);
                }
            };
        }, regions, tips);

        // A capture takes no pointer input. It can hold buttons hovered or pressed, or rest the
        // pointer on one, which then hovers and shows its tooltip.
        var forced = p.HoverChrome | p.PressChrome;
        var pointerKey = forced == ChromeKey.None && p.Pointer is { } pointer
            ? HitTest(pointer, windowWidth, p.NowPlaying)
            : ChromeKey.None;
        var hoverKeys = forced | pointerKey;
        var pressKeys = p.PressChrome;
        var pointerTip = pointerKey switch
        {
            ChromeKey.Back when p.CanGoBack => "Back",
            ChromeKey.Mini => "Mini Player",
            ChromeKey.Minimize => "Minimize",
            ChromeKey.Maximize => maximized ? "Restore" : "Maximize",
            ChromeKey.Close => "Close",
            _ => null,
        };
        UseEffect(() =>
        {
            if (tips is null || pointerTip is null || p.Pointer is not { } at)
            {
                return () => { };
            }

            tips.Show(pointerTip, at);
            return () => { };
        }, pointerTip ?? string.Empty, p.Pointer ?? default, tips);

        var children = new List<Element>(16);
        var np = p.NowPlaying;
        // The edge lines show only while the window is active, and never when it's maximised.
        var edges = p.ShowEdges && p.Active && !maximized ? palette.Edges.For(px.Scale) : null;

        // The left line runs over the accent bar. It is drawn below the bar, which carries its
        // own blended strip of the line, so everywhere else the line can be one solid colour.
        var line = edges?.TopLeft;
        if (line is { } leftLine)
        {
            var width = px.StrokeWidth(1);
            children.Add(EdgeRule(ZuneBrushes.Solid(EdgeLineInk(leftLine, palette, px)))
                .Width(width)
                .HAlign(HorizontalAlignment.Left)
                .VAlign(VerticalAlignment.Stretch)
                .Margin(new Thickness(0, width, 0, 0))
                .WithKey("edge-left"));
        }

        if (p.ShowAccentBar && !np)
        {
            children.Add(AccentBar(palette, line, px).WithKey("accent"));
        }

        // Back, the right-hand links and the caption buttons fade as one group. The group fills
        // the same cell, so each control keeps its own alignment and margins.
        var force = new ForcedState(hoverKeys, pressKeys, p.HideChrome);
        var controls = new List<Element>(6);
        if (!force.Hides(ChromeKey.Back))
        {
            controls.Add(np ? NowPlayingBack(p, px, force) : Back(p, palette, px, force));
        }

        // Over the picture, HELP and the caption glyphs are white at part strength. High
        // contrast draws no picture, so the system colours stay.
        var cp = np && !palette.IsHighContrast
            ? palette with
            {
                Link = ZuneNowPlaying.Link,
                LinkHover = ZuneNowPlaying.LinkHover,
                CaptionGlyph = ZuneNowPlaying.CaptionGlyph,
                CaptionHover = ZuneNowPlaying.CaptionHover,
                CaptionGlyphDim = ZuneNowPlaying.CaptionGlyphDim,
                CaptionHoverDim = ZuneNowPlaying.CaptionHoverDim,
            }
            : palette;
        controls.Add(RightCluster(p, cp, px).WithKey("right"));
        controls.AddRange(CaptionButtons(p, cp, caption, force, maximized, window, px));
        children.Add(Grid([GridSize.Star()], [GridSize.Star()], [.. controls])
            .Opacity(p.ControlsOpacity)
            .WithKey("controls"));

        if (edges is not null)
        {
            AddEdges(children, edges, palette, px);
        }

        if (!maximized)
        {
            children.Add(Grip(palette, px).WithKey("grip"));
        }

        return Grid([GridSize.Star()], [GridSize.Star()], [.. children]);
    }

    /// <summary>The resize grip, the same on every mood.</summary>
    private static Element Grip(ZunePalette palette, PixelSnap px)
    {
        // The grip box sits against the window's corner, which is always on a whole device
        // pixel, so its plus signs snap the same way at every scale.
        var (gx, gox) = px.SplitFromEnd(ZuneMetrics.GripBox);
        var (gy, goy) = px.SplitFromEnd(ZuneMetrics.GripBox);
        return Canvas([
                ZuneGlyphs.Draw(ZuneGlyph.ResizeGrip, px, palette.Grip, palette.Page, gox, goy, palette.IsHighContrast)
                    .Canvas(-gx, -gy),
            ])
            .Width(0)
            .Height(0)
            .HAlign(HorizontalAlignment.Right)
            .VAlign(VerticalAlignment.Bottom)
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>
    /// The accent bar. Where the window has a left edge line, the bar carries the stretch of it
    /// that runs over the bar, blended over the gradient.
    /// </summary>
    private static Element AccentBar(ZunePalette palette, Color? line, PixelSnap px)
    {
        Element bar = Rectangle()
            .Paint(palette.IsHighContrast ? ZuneBrushes.Solid(palette.Accent) : ZuneBrushes.AccentBar);
        if (line is { } color)
        {
            bar = Grid([GridSize.Star()], [GridSize.Star()], [
                bar,
                EdgeRule(ZuneBrushes.AccentUnderLine(color, px.StrokeStrength(1)))
                    .Width(px.StrokeWidth(1))
                    .HAlign(HorizontalAlignment.Left),
            ]);
        }

        return bar
            .Width(ZuneMetrics.AccentBarWidth)
            .Height(ZuneMetrics.AccentBarHeight)
            .HAlign(HorizontalAlignment.Left)
            .VAlign(VerticalAlignment.Top)
            .Margin(new Thickness(0, ZuneMetrics.AccentBarTop, 0, 0))
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>
    /// The colour the one-DIP top and left line inks over the page. It covers whole pixels at a
    /// strength that keeps its ink, two pixels at three quarters at 150 %. Drawn as that solid
    /// colour, it can't drift with the compositor's rounding of a translucent one.
    /// </summary>
    private static Color EdgeLineInk(Color line, ZunePalette palette, PixelSnap px)
        => ZuneColors.Ink(line, palette.Page, px.StrokeStrength(1));

    /// <summary>
    /// The window edges, apart from the left line, which <see cref="Render"/> draws below the
    /// accent bar. The right and bottom lines and the corner pixel are one device pixel thick at
    /// every scale; the top line, where the mood has one, is one DIP.
    /// </summary>
    private static void AddEdges(List<Element> children, EdgeStyle style, ZunePalette palette, PixelSnap px)
    {
        var hair = px.Hairline;
        var dip = 0.0;
        if (style.TopLeft is { } topLeft)
        {
            dip = px.StrokeWidth(1);
            children.Add(EdgeRule(ZuneBrushes.Solid(EdgeLineInk(topLeft, palette, px)))
                .Height(dip)
                .HAlign(HorizontalAlignment.Stretch)
                .VAlign(VerticalAlignment.Top)
                .WithKey("edge-top"));
        }

        children.Add(EdgeRule(ZuneBrushes.Solid(style.Right))
            .Width(hair)
            .HAlign(HorizontalAlignment.Right)
            .VAlign(VerticalAlignment.Stretch)
            .Margin(new Thickness(0, dip, 0, hair))
            .WithKey("edge-right"));
        children.Add(EdgeRule(ZuneBrushes.Solid(style.Bottom))
            .Height(hair)
            .HAlign(HorizontalAlignment.Stretch)
            .VAlign(VerticalAlignment.Bottom)
            .Margin(new Thickness(dip, 0, hair, 0))
            .WithKey("edge-bottom"));
        children.Add(EdgeRule(ZuneBrushes.Solid(style.Corner))
            .Width(hair)
            .Height(hair)
            .HAlign(HorizontalAlignment.Right)
            .VAlign(VerticalAlignment.Bottom)
            .WithKey("edge-corner"));
    }

    private static RectangleElement EdgeRule(Microsoft.UI.Xaml.Media.Brush brush)
        => Rectangle().Paint(brush).IsHitTestVisible(false).AccessibilityHidden();

    private static Element Back(ZuneChromeProps p, ZunePalette palette, PixelSnap px, ForcedState force)
    {
        // The hit box starts on a whole device pixel; the glyph draws the rest of the way to
        // the measured ring position itself.
        var inset = (ZuneMetrics.BackHitSize - ZuneMetrics.BackSize) / 2;
        var hitLeft = px.Split(ZuneMetrics.BackLeft - inset).Aligned;
        var hitTop = px.Split(ZuneMetrics.BackTop - inset).Aligned;
        var (contentLeft, ox) = px.Split(ZuneMetrics.BackLeft - hitLeft);
        var (contentTop, oy) = px.Split(ZuneMetrics.BackTop - hitTop);

        // With no history the button is drawn dim and ignores the pointer.
        var enabled = p.CanGoBack;
        var arrow = enabled ? palette.BackArrow : palette.BackDisabledArrow;
        var ring = enabled ? palette.BackRing : palette.BackDisabledRing;
        var hover = enabled ? palette.BackHover : arrow;

        // On dark pages the enabled button glows. At rest the ring is drawn at 70 % and casts
        // at that strength; hovered, both parts are opaque and the glow is laid down twice.
        // Held, the same shape casts a white glow instead, and its tooltip fades from the press.
        var glows = enabled && palette.IsDark;
        return Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
            {
                Name = "Back",
                Tooltip = enabled ? "Back" : null,
                TipFadesOnPress = palette.IsDark,
                HelpText = "Alt+Left",
                Glyph = ZuneGlyph.BackArrow,
                UnderGlyph = ZuneGlyph.BackRing,
                Rest = arrow,
                Hover = hover,
                Pressed = hover,
                UnderRest = ring,
                UnderHover = enabled ? palette.BackHover : ring,
                Glow = glows
                    ? GlyphGlow.Of(
                        ZuneGlows.Back,
                        px,
                        new(ZuneGlyph.BackArrow, ox, oy, 1),
                        new(ZuneGlyph.BackRing, ox, oy, ZuneGlows.BackRingStrength))
                    : null,
                GlowHover = glows
                    ? GlyphGlow.Of(
                        ZuneGlows.BackHover,
                        px,
                        new(ZuneGlyph.BackArrow, ox, oy, 1),
                        new(ZuneGlyph.BackRing, ox, oy, 1))
                    : null,
                GlowPressed = glows
                    ? GlyphGlow.Of(
                        ZuneGlows.BackPressed,
                        px,
                        new(ZuneGlyph.BackArrow, ox, oy, 1),
                        new(ZuneGlyph.BackRing, ox, oy, 1))
                    : null,
                OnClick = enabled ? p.OnBack : null,
                Inert = !enabled,
                HoldsChrome = true,
                ExternalHover = force.Hovers(ChromeKey.Back),
                ExternalPressed = force.Presses(ChromeKey.Back),
                Width = ZuneMetrics.BackHitSize,
                Height = ZuneMetrics.BackHitSize,
                Margin = new Thickness(hitLeft, hitTop, 0, 0),
                ContentMargin = new Thickness(contentLeft, contentTop, 0, 0),
                GlyphOffsetX = ox,
                GlyphOffsetY = oy,
                ContentAlignment = HorizontalAlignment.Left,
                ContentVerticalAlignment = VerticalAlignment.Top,
                Region = NonClientRegionKind.Passthrough,
            })
            .WithKey("back");
    }

    /// <summary>
    /// Now Playing's Back: a large ring around the arrow, drawn straight over the picture. Only
    /// the window's top edge cuts the ring and its glow; both run past the hit box elsewhere.
    /// </summary>
    private static Element NowPlayingBack(ZuneChromeProps p, PixelSnap px, ForcedState force)
    {
        var hitLeft = px.Split(ZuneNowPlaying.BackLeft).Aligned;
        var hitTop = px.Split(ZuneNowPlaying.BackTop).Aligned;
        var (contentLeft, ox) = px.Split(ZuneNowPlaying.BackLeft - hitLeft);
        var (contentTop, oy) = px.Split(ZuneNowPlaying.BackTop - hitTop);
        var enabled = p.CanGoBack;
        return Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
            {
                Name = "Back",
                Tooltip = enabled ? "Back" : null,
                TipFadesOnPress = true,
                HelpText = "Alt+Left",
                Glyph = ZuneGlyph.NowPlayingBackArrow,
                UnderGlyph = ZuneGlyph.NowPlayingBackRing,
                Page = ZuneColors.Transparent,
                Rest = ZuneNowPlaying.BackArrow,
                Hover = ZuneNowPlaying.BackHover,
                Pressed = ZuneNowPlaying.BackHover,
                UnderRest = ZuneNowPlaying.BackRing,
                UnderHover = enabled ? ZuneNowPlaying.BackHover : ZuneNowPlaying.BackRing,
                Glow = enabled
                    ? GlyphGlow.Of(
                        ZuneGlows.NowPlayingBack,
                        px,
                        new(ZuneGlyph.NowPlayingBackArrow, ox, oy, 1),
                        new(ZuneGlyph.NowPlayingBackRing, ox, oy, ZuneGlows.BackRingStrength))
                    : null,
                GlowHover = enabled
                    ? GlyphGlow.Of(
                        ZuneGlows.NowPlayingBackHover,
                        px,
                        new(ZuneGlyph.NowPlayingBackArrow, ox, oy, 1),
                        new(ZuneGlyph.NowPlayingBackRing, ox, oy, 1))
                    : null,
                GlowPressed = enabled
                    ? GlyphGlow.Of(
                        ZuneGlows.BackPressed,
                        px,
                        new(ZuneGlyph.NowPlayingBackArrow, ox, oy, 1),
                        new(ZuneGlyph.NowPlayingBackRing, ox, oy, 1))
                    : null,
                OnClick = enabled ? p.OnBack : null,
                Inert = !enabled,
                HoldsChrome = true,
                ExternalHover = force.Hovers(ChromeKey.Back),
                ExternalPressed = force.Presses(ChromeKey.Back),
                Width = ZuneNowPlaying.BackWidth,
                Height = ZuneNowPlaying.BackHeight,
                DrawsPastBox = true,
                Margin = new Thickness(hitLeft, hitTop, 0, 0),
                ContentMargin = new Thickness(contentLeft, contentTop, 0, 0),
                GlyphOffsetX = ox,
                GlyphOffsetY = oy,
                ContentAlignment = HorizontalAlignment.Left,
                ContentVerticalAlignment = VerticalAlignment.Top,
                Region = NonClientRegionKind.Passthrough,
            })
            .WithKey("back");
    }

    /// <summary>
    /// SETTINGS, HELP and the search box, placed by their distance from the right edge on a
    /// zero-size canvas pinned to the top-right corner.
    /// </summary>
    private static Element RightCluster(ZuneChromeProps p, ZunePalette palette, PixelSnap px)
    {
        const double linkPad = ZuneMetrics.ChromePad;
        var hc = palette.IsHighContrast;
        if (p.NowPlaying)
        {
            var helpTop = ZuneType.SmallLink.TopForBaseline(ZuneNowPlaying.LinksBaseline) - linkPad;
            return Canvas(Link("Help", ZuneMetrics.HelpFromRight, helpTop, linkPad, p.OnHelp, palette))
                .Width(0)
                .Height(0)
                .HAlign(HorizontalAlignment.Right)
                .VAlign(VerticalAlignment.Top);
        }

        var linkTop = ZuneType.SmallLink.TopForBaseline(ZuneMetrics.LinksBaseline) - linkPad;
        var items = new List<Element>(6)
        {
            Link("Settings", ZuneMetrics.SettingsFromRight, linkTop, linkPad, p.OnSettings, palette),

            // Placed by its centre and inked for the scale, like every other hairline.
            Rectangle()
                .Paint(ZuneBrushes.Solid(ZuneColors.Ink(palette.LinkSeparator, palette.Page, hc ? 1 : px.StrokeInk(1))))
                .Width(px.StrokeWidth(1))
                .Height(ZuneMetrics.LinkSeparatorHeight)
                .Canvas(px.StrokeStart(-ZuneMetrics.LinkSeparatorCentreFromRight, 1), ZuneMetrics.LinkSeparatorTop)
                .IsHitTestVisible(false)
                .AccessibilityHidden()
                .WithKey("separator"),
            Link("Help", ZuneMetrics.HelpFromRight, linkTop, linkPad, p.OnHelp, palette),
        };

        if (p.ShowSearch)
        {
            // The frame and the lens start on a whole device pixel and draw the measured
            // fraction themselves; the placeholder pen comes straight from its design value.
            var (frameLeft, frameX) = px.SplitFromEnd(ZuneMetrics.SearchFromRight);
            var (frameTop, frameY) = px.Split(ZuneMetrics.SearchTop);
            items.Add(ZuneGlyphs.Draw(ZuneGlyph.SearchFrame, px, palette.SearchBorder, palette.SearchFill, frameX, frameY, hc)
                .Canvas(-frameLeft, frameTop)
                .WithKey("search-box"));
            items.Add(ZuneType.Text("Search", ZuneType.Search, palette.SearchPlaceholder)
                .Canvas(-ZuneMetrics.SearchTextFromRight, px.TopForBaseline(ZuneType.Search, ZuneMetrics.SearchBaseline))
                .AccessibilityHidden()
                .WithKey("search-text"));
            var (lensLeft, lensX) = px.SplitFromEnd(ZuneMetrics.SearchGlyphFromRight);
            var (lensTop, lensY) = px.Split(ZuneMetrics.SearchGlyphTop);
            items.Add(ZuneGlyphs.Draw(ZuneGlyph.Search, px, palette.SearchGlyph, palette.SearchFill, lensX, lensY, hc)
                .Canvas(-lensLeft, lensTop)
                .WithKey("search-glyph"));
        }

        return Canvas([.. items])
            .Width(0)
            .Height(0)
            .HAlign(HorizontalAlignment.Right)
            .VAlign(VerticalAlignment.Top);
    }

    private static Element Link(string text, double fromRight, double top, double pad, Action? onClick, ZunePalette palette)
        => Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
            {
                Name = text,
                Label = text,
                Role = ZuneType.SmallLink,
                Rest = palette.Link,
                Hover = palette.LinkHover,
                Pressed = palette.LinkHover,
                OnClick = onClick,
                Inert = onClick is null,
                HoldsChrome = true,
                ContentMargin = new Thickness(pad),
                Region = NonClientRegionKind.Passthrough,
            })
            .Canvas(-fromRight - pad, top)
            .WithKey(text);

    private static IEnumerable<Element> CaptionButtons(
        ZuneChromeProps p,
        ZunePalette palette,
        CaptionState caption,
        ForcedState force,
        bool maximized,
        ReactorWindow? window,
        PixelSnap px)
    {
        Color? page = p.NowPlaying ? ZuneColors.Transparent : null;

        // Dark pages and Now Playing glow. Their mini player's front window is a row taller at
        // rest and takes the white pages' shape on hover.
        var glow = palette.IsDark || p.NowPlaying;
        if (!force.Hides(ChromeKey.Mini))
        {
            yield return CaptionButton(
                "mini", "Mini Player", palette.IsDark ? ZuneGlyph.CaptionMiniTall : ZuneGlyph.CaptionMini,
                ZuneMetrics.MiniPlayerSlot, NonClientRegionKind.Passthrough, ChromeKey.Mini,
                palette, caption, force, px, p.OnMini, tooltip: "Mini Player",
                under: (ZuneGlyph.CaptionMiniBack, palette.CaptionGlyphDim, palette.CaptionHoverDim), page: page,
                glow: glow, hoverGlyph: palette.IsDark ? ZuneGlyph.CaptionMini : null);
        }

        if (!force.Hides(ChromeKey.Minimize))
        {
            yield return CaptionButton(
                "minimize", "Minimize", ZuneGlyph.CaptionMinimize, ZuneMetrics.MinimizeSlot, NonClientRegionKind.Minimize, ChromeKey.Minimize,
                palette, caption, force, px, () => Presenter(window)?.Minimize(), page: page, glow: glow);
        }

        if (!force.Hides(ChromeKey.Maximize))
        {
            yield return CaptionButton(
                "maximize", maximized ? "Restore" : "Maximize",
                maximized ? ZuneGlyph.CaptionRestore : ZuneGlyph.CaptionMaximize,
                maximized ? ZuneMetrics.RestoreSlot : ZuneMetrics.MaximizeSlot, NonClientRegionKind.Maximize, ChromeKey.Maximize,
                palette, caption, force, px, () => ToggleMaximize(window), page: page, glow: glow);
        }

        if (!force.Hides(ChromeKey.Close))
        {
            yield return CaptionButton(
                "close", "Close", ZuneGlyph.CaptionClose, ZuneMetrics.CloseSlot, NonClientRegionKind.Close, ChromeKey.Close,
                palette, caption, force, px, () => window?.Close(), page: page, glow: glow);
        }
    }

    private static Element CaptionButton(
        string key,
        string name,
        ZuneGlyph glyph,
        CaptionSlot slot,
        NonClientRegionKind region,
        ChromeKey self,
        ZunePalette palette,
        CaptionState caption,
        ForcedState force,
        PixelSnap px,
        Action? onClick,
        string? tooltip = null,
        (ZuneGlyph Glyph, Color Idle, Color Hover)? under = null,
        Color? page = null,
        bool glow = false,
        ZuneGlyph? hoverGlyph = null)
    {
        // Minimise, maximise and close sit in non-client regions, which report the pointer to
        // the chrome rather than to the button.
        var external = region != NonClientRegionKind.Passthrough && caption.Hovered == region;

        // The slot's edges round to device pixels. The glyph's element starts on the pixel at or
        // left of its measured position and draws the remaining fraction itself, so the glyph
        // lands where it was measured at every scale.
        var slotRight = px.SnapFromEnd(slot.RightMargin);
        var slotLeft = px.SnapFromEnd(slot.RightMargin + slot.Width);
        var (glyphLeft, glyphX) = px.SplitFromEnd(slot.RightMargin + slot.Width - slot.GlyphX);
        var (glyphTop, glyphY) = px.Split(slot.GlyphY);

        // The whole glyph casts the glow at the button's strength, the dimmer back window of
        // the mini player included.
        GlyphGlowDef CaptionGlow(GlowSpec spec, ZuneGlyph shape, double strength) => under is { } u
            ? GlyphGlow.Of(spec, px, new(shape, glyphX, glyphY, strength), new(u.Glyph, glyphX, glyphY, strength))
            : GlyphGlow.Of(spec, px, new GlowSource(shape, glyphX, glyphY, strength));

        return Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
            {
                Name = name,
                Glyph = glyph,
                GlyphHover = hoverGlyph,
                Page = page,
                UnderGlyph = under?.Glyph,
                UnderRest = under?.Idle,
                UnderHover = under?.Hover,
                Glow = glow ? CaptionGlow(ZuneGlows.Caption, glyph, ZuneGlows.CaptionStrength) : null,
                GlowHover = glow ? CaptionGlow(ZuneGlows.CaptionHover, hoverGlyph ?? glyph, ZuneGlows.CaptionHoverStrength) : null,
                GlowPressed = glow ? CaptionGlow(ZuneGlows.CaptionPressed, hoverGlyph ?? glyph, ZuneGlows.CaptionHoverStrength) : null,
                Tooltip = tooltip,
                TipFadesOnPress = glow,
                Rest = palette.CaptionGlyph,
                Hover = palette.CaptionHover,
                Pressed = palette.CaptionHover,
                OnClick = onClick,
                Inert = onClick is null,
                HoldsChrome = true,
                Width = slotLeft - slotRight,
                Height = ZuneMetrics.CaptionHitHeight,
                Margin = new Thickness(0, 0, slotRight, 0),
                HAlign = HorizontalAlignment.Right,
                ContentMargin = new Thickness(slotLeft - glyphLeft, glyphTop, 0, 0),
                GlyphOffsetX = glyphX,
                GlyphOffsetY = glyphY,
                ContentAlignment = HorizontalAlignment.Left,
                ContentVerticalAlignment = VerticalAlignment.Top,
                IsTabStop = false,
                ExternalHover = external || force.Hovers(self),
                ExternalPressed = (external && caption.Pressed) || force.Presses(self),
                Region = region,
            })
            .WithKey(key);
    }

    /// <summary>
    /// The chrome button under a pointer at <paramref name="at"/>, for a capture that rests the
    /// pointer on the chrome. Matches the buttons' hit boxes.
    /// </summary>
    private static ChromeKey HitTest(Windows.Foundation.Point at, double width, bool nowPlaying)
    {
        var (x, y) = (at.X, at.Y);
        if (nowPlaying)
        {
            if (x >= ZuneNowPlaying.BackLeft && x < ZuneNowPlaying.BackLeft + ZuneNowPlaying.BackWidth
                && y >= ZuneNowPlaying.BackTop && y < ZuneNowPlaying.BackTop + ZuneNowPlaying.BackHeight)
            {
                return ChromeKey.Back;
            }
        }
        else
        {
            var inset = (ZuneMetrics.BackHitSize - ZuneMetrics.BackSize) / 2;
            var left = ZuneMetrics.BackLeft - inset;
            var top = ZuneMetrics.BackTop - inset;
            if (x >= left && x < left + ZuneMetrics.BackHitSize && y >= top && y < top + ZuneMetrics.BackHitSize)
            {
                return ChromeKey.Back;
            }
        }

        if (y < 0 || y >= ZuneMetrics.CaptionHitHeight)
        {
            return ChromeKey.None;
        }

        static bool In(double x, double width, CaptionSlot slot)
            => x >= width - slot.RightMargin - slot.Width && x < width - slot.RightMargin;

        return x switch
        {
            _ when In(x, width, ZuneMetrics.MiniPlayerSlot) => ChromeKey.Mini,
            _ when In(x, width, ZuneMetrics.MinimizeSlot) => ChromeKey.Minimize,
            _ when In(x, width, ZuneMetrics.MaximizeSlot) => ChromeKey.Maximize,
            _ when In(x, width, ZuneMetrics.CloseSlot) => ChromeKey.Close,
            _ => ChromeKey.None,
        };
    }

    private static object? TipOwner(NonClientRegionKind? kind) => kind switch
    {
        NonClientRegionKind.Minimize => s_minimizeTip,
        NonClientRegionKind.Maximize => s_maximizeTip,
        NonClientRegionKind.Close => s_closeTip,
        _ => null,
    };

    private static string? TipText(NonClientRegionKind? kind, string maximize) => kind switch
    {
        NonClientRegionKind.Minimize => "Minimize",
        NonClientRegionKind.Maximize => maximize,
        NonClientRegionKind.Close => "Close",
        _ => null,
    };

    private static OverlappedPresenter? Presenter(ReactorWindow? window)
        => window?.AppWindow?.Presenter as OverlappedPresenter;

    private static void ToggleMaximize(ReactorWindow? window)
    {
        if (Presenter(window) is not { } presenter)
        {
            return;
        }

        if (presenter.State == OverlappedPresenterState.Maximized)
        {
            presenter.Restore();
        }
        else
        {
            presenter.Maximize();
        }
    }

    private readonly record struct CaptionState(NonClientRegionKind? Hovered, bool Pressed);

    /// <summary>The chrome buttons a capture holds hovered or pressed, or leaves out.</summary>
    private readonly record struct ForcedState(ChromeKey Hover, ChromeKey Press, ChromeKey Hide)
    {
        public bool Hovers(ChromeKey key) => (Hover & key) != 0;

        public bool Presses(ChromeKey key) => (Press & key) != 0;

        public bool Hides(ChromeKey key) => (Hide & key) != 0;
    }
}
