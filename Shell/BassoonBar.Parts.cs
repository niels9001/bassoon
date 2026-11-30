using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

internal sealed partial class BassoonBar
{
    private static Element Label(string text, TypeRole role, Color color, double pen, double baseline, PixelSnap px)
        => BassoonType.Text(text, role, color)
            .Canvas(pen, px.TopForBaseline(role, baseline))
            .IsHitTestVisible(false);

    /// <summary>
    /// Now Playing's volume while the pointer is over it: a speaker, a line filled in white up to
    /// a white thumb with a black column just after it, and the value.
    /// </summary>
    private static Element?[] VolumeSlider(int volume, double w, double h, PixelSnap px)
    {
        var trackLeft = w - BassoonNowPlaying.VolumeTrackLeftFromRight;
        var trackTop = h - BassoonNowPlaying.VolumeTrackTopFromBottom;
        var level = Math.Clamp(volume / 100.0, 0, 1);
        var thumbLeft = Math.Floor(trackLeft + (BassoonNowPlaying.VolumeTrackWidth * level))
            - Math.Floor(BassoonNowPlaying.VolumeThumbWidth / 2);
        var thumbTop = h - BassoonNowPlaying.VolumeThumbTopFromBottom;
        var fillWidth = thumbLeft - trackLeft;
        return
        [
            BassoonGlyphs.At(BassoonGlyph.VolumeSpeaker, px, w - BassoonNowPlaying.VolumeSpeakerLeftFromRight,
                h - BassoonNowPlaying.VolumeSpeakerTopFromBottom, BassoonNowPlaying.VolumeHover).WithKey("volume-speaker"),
            BassoonGlyphs.ExactRect(px, trackLeft, trackTop, BassoonNowPlaying.VolumeTrackWidth, BassoonNowPlaying.VolumeTrackHeight,
                BassoonNowPlaying.VolumeTrack).WithKey("volume-track"),
            fillWidth < 1
                ? null
                : BassoonGlyphs.ExactRect(px, trackLeft, trackTop, fillWidth, BassoonNowPlaying.VolumeTrackHeight,
                    BassoonNowPlaying.ProgressFill).WithKey("volume-fill"),
            BassoonGlyphs.ExactRect(px, thumbLeft, thumbTop, BassoonNowPlaying.VolumeThumbWidth, BassoonNowPlaying.VolumeThumbHeight,
                BassoonNowPlaying.ProgressFill).WithKey("volume-thumb"),
            BassoonGlyphs.ExactRect(px, thumbLeft + BassoonNowPlaying.VolumeThumbWidth, thumbTop, BassoonMetrics.ProgressPlayheadWidth,
                BassoonNowPlaying.VolumeThumbHeight, BassoonNowPlaying.ProgressPlayhead).WithKey("volume-column"),
            Label($"{volume}", BassoonType.BarElapsed, BassoonNowPlaying.VolumeHover,
                w - BassoonNowPlaying.VolumeValuePenFromRight, h - BassoonNowPlaying.VolumeValueBaselineFromBottom, px)
                .WithKey("volume-value"),
        ];
    }

    /// <summary>A transparent box that tells the bar when the pointer is over a part that changes under it.</summary>
    private static Element HoverZone(string key, double left, double top, double width, double height,
        Action<bool> setHover, ChromeHold? hold)
        => Rectangle().Paint(BassoonBrushes.Solid(Microsoft.UI.Colors.Transparent))
            .Width(width).Height(height)
            .Canvas(left, top)
            .OnPointerEntered((_, _) => setHover(true))
            .OnPointerExited((_, _) => setHover(false))
            .HoldsChrome(hold)
            .AccessibilityHidden()
            .WithKey(key);

    /// <summary>The two lines shown where the playing song would be: a playback hint, or the library count.</summary>
    private static (string? Line1, string? Line2) Toast(PlaybackSnapshot snap, BassoonPage page, int count) => snap.Hint switch
    {
        PlaybackHint.MissingAudio => ("No demo audio yet", @"Run scripts\fetch-demo-audio.ps1"),
        PlaybackHint.CantPlay => ("Can't play this song", "The file is missing or can't be decoded"),
        _ when snap.Track is null && page == BassoonPage.Collection => ("Media updated", $"{count} items found"),
        _ => (null, null),
    };

    /// <summary>
    /// Places a button so its hit box starts on a whole device pixel and its glyph box lands on
    /// <paramref name="left"/>, <paramref name="top"/>; the glyph draws the sub-pixel rest itself.
    /// </summary>
    internal static (Thickness Margin, Thickness Content, double OffsetX, double OffsetY) Place(
        double left, double top, double width, double height, double hit, PixelSnap px)
    {
        var hitLeft = px.Split(left - ((hit - width) / 2)).Aligned;
        var hitTop = px.Split(top - ((hit - height) / 2)).Aligned;
        var (contentLeft, ox) = px.Split(left - hitLeft);
        var (contentTop, oy) = px.Split(top - hitTop);
        return (new Thickness(hitLeft, hitTop, 0, 0), new Thickness(contentLeft, contentTop, 0, 0), ox, oy);
    }

    private static Element Transport(string key, string name, BassoonGlyph glyph, BassoonGlyph ring, double centreX,
        double centreY, double size, double hit, bool enabled, Action onClick, bool forced, BassoonPalette palette,
        PixelSnap px, Color? page = null)
    {
        var (margin, content, ox, oy) = Place(centreX - (size / 2), centreY - (size / 2), size, size, hit, px);
        return Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
            {
                Name = name,
                Tooltip = enabled ? name : null,
                Glyph = glyph,
                UnderGlyph = ring,
                Page = page,
                Rest = palette.TransportGlyph,
                Hover = palette.TransportHoverGlyph,
                Pressed = palette.TransportPressed,
                Disabled = palette.TransportDisabled,
                UnderRest = palette.TransportRing,
                UnderHover = palette.TransportHoverRing,
                UnderPressed = palette.TransportPressed,
                UnderDisabled = palette.TransportDisabled,
                IsEnabled = enabled,
                OnClick = onClick,
                ExternalHover = forced,
                HoldsChrome = true,
                Width = hit,
                Height = hit,
                Margin = margin,
                ContentMargin = content,
                GlyphOffsetX = ox,
                GlyphOffsetY = oy,
                ContentAlignment = HorizontalAlignment.Left,
                ContentVerticalAlignment = VerticalAlignment.Top,
            })
            .WithKey(key);
    }

    private static Element Toggle(string name, BassoonGlyph glyph, double left, double top, bool on, Action onClick,
        bool forced, BassoonPalette palette, PixelSnap px, Color? page = null)
    {
        var (width, height) = BassoonGlyphs.Size(glyph);
        var hit = BassoonMetrics.ToggleHitSize;
        var (margin, content, ox, oy) = Place(left, top, width, height, hit, px);
        return Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
            {
                Name = name,
                Tooltip = ToggleTip(name, on),
                ItemStatus = on ? "On" : "Off",
                Glyph = glyph,
                Page = page,
                Rest = on ? palette.ToggleOn ?? palette.ToggleHover : palette.Toggle,
                Hover = on ? palette.ToggleOnHover ?? palette.ToggleHover : palette.ToggleHover,
                Pressed = on
                    ? palette.ToggleOnPressed ?? palette.ToggleOnHover ?? palette.ToggleHover
                    : palette.TogglePressed ?? palette.ToggleHover,
                OnClick = onClick,
                ExternalHover = forced,
                HoldsChrome = true,
                Width = hit,
                Height = hit,
                Margin = margin,
                ContentMargin = content,
                GlyphOffsetX = ox,
                GlyphOffsetY = oy,
                ContentAlignment = HorizontalAlignment.Left,
                ContentVerticalAlignment = VerticalAlignment.Top,
            })
            .WithKey(name);
    }

    private static string ToggleTip(string name, bool on)
        => $"Turn {name.ToLowerInvariant()} {(on ? "off" : "on")}";

    /// <summary>A picture button's rest, hover and pressed colours; high contrast uses the toggles' system colours.</summary>
    private static (Color Normal, Color Hover, Color Pressed) PictureStates(BassoonPalette palette, Color rest, Color hover,
        Color pressed, bool on = false)
        => palette.IsHighContrast
            ? (on ? palette.ToggleHover : palette.Toggle, palette.ToggleHover, palette.ToggleHover)
            : (rest, hover, pressed);

    /// <summary>The glows a picture button draws as the pointer moves over and holds it.</summary>
    private enum PictureGlow
    {
        /// <summary>No glow in any state.</summary>
        None,

        /// <summary>A black glow on hover, dropped while held.</summary>
        HoverOnly,

        /// <summary>A black glow on hover; held, a faint white glow along the X's diagonals.</summary>
        Close,
    }

    /// <summary>One of Now Playing's own bar buttons, drawn over the picture.</summary>
    private static Element PictureButton(string key, string name, string tooltip, BassoonGlyph glyph, double left,
        double top, (Color Normal, Color Hover, Color Pressed) colors, Action? onClick, bool forced, PixelSnap px,
        string? status = null, PictureGlow glow = PictureGlow.None)
    {
        var (width, height) = BassoonGlyphs.Size(glyph);
        var hit = BassoonNowPlaying.BarButtonHitSize;
        var (margin, content, ox, oy) = Place(left, top, width, height, hit, px);
        var glowHover = glow == PictureGlow.None
            ? null
            : GlyphGlow.Of(BassoonGlows.BarHover, px, new GlowSource(glyph, ox, oy, 1));
        var glowPressed = glow switch
        {
            PictureGlow.HoverOnly => GlyphGlowDef.None,
            PictureGlow.Close => GlyphGlow.ClosePress(BassoonGlows.ClosePressed, ox + (width / 2), oy + (height / 2)),
            _ => null,
        };
        return Component<ChromeButton, ChromeButtonProps>(new ChromeButtonProps
            {
                Name = name,
                Tooltip = tooltip,
                ItemStatus = status,
                Glyph = glyph,
                Page = BassoonColors.Transparent,
                Rest = colors.Normal,
                Hover = colors.Hover,
                Pressed = colors.Pressed,
                GlowHover = glowHover,
                GlowPressed = glowPressed,
                OnClick = onClick,
                ExternalHover = forced,
                HoldsChrome = true,
                Width = hit,
                Height = hit,
                Margin = margin,
                ContentMargin = content,
                GlyphOffsetX = ox,
                GlyphOffsetY = oy,
                ContentAlignment = HorizontalAlignment.Left,
                ContentVerticalAlignment = VerticalAlignment.Top,
            })
            .WithKey(key);
    }

    /// <summary>
    /// The bar's colours over Now Playing's picture. High contrast draws no picture, so the
    /// system colours stay.
    /// </summary>
    internal static BassoonPalette OverPicture(BassoonPalette palette) => palette.IsHighContrast ? palette : palette with
    {
        BarTitle = BassoonNowPlaying.BarTitle,
        BarElapsed = BassoonNowPlaying.BarElapsed,
        BarRemaining = BassoonNowPlaying.BarRemaining,
        VolumeLabel = BassoonNowPlaying.VolumeLabel,
        ProgressTrack = BassoonNowPlaying.ProgressTrack,
        ProgressFill = BassoonNowPlaying.ProgressFill,
        ProgressPlayhead = BassoonNowPlaying.ProgressPlayhead,
        TransportRing = BassoonNowPlaying.TransportRing,
        TransportGlyph = BassoonNowPlaying.TransportGlyph,
        TransportHoverRing = BassoonNowPlaying.TransportHover,
        TransportHoverGlyph = BassoonNowPlaying.TransportHover,
        TransportPressed = BassoonNowPlaying.TransportPressed,
        TransportDisabled = BassoonNowPlaying.TransportDisabled,
        Toggle = BassoonNowPlaying.Toggle,
        ToggleHover = BassoonNowPlaying.ToggleHover,
        TogglePressed = BassoonNowPlaying.TogglePressed,
        ToggleOn = BassoonNowPlaying.QueueToggle,
        ToggleOnHover = BassoonNowPlaying.QueueToggleHover,
        ToggleOnPressed = BassoonNowPlaying.QueueTogglePressed,
    };

    /// <summary>
    /// The tip a fixture holds open, and the pointer it opens for: the centre of the named
    /// control's glyph (for repeat, its ring), rounded up to a whole DIP as a real pointer would be.
    /// Queue, full screen and close are Now Playing's own buttons.
    /// </summary>
    private static (string Text, Point At)? Forced(string key, PlaybackSnapshot snap, double w, double h, double playLift,
        bool nowPlaying, bool queueOpen)
    {
        var centreY = h - BassoonMetrics.TransportCentreFromBottom;
        (string Text, double X, double Y)? tip = key switch
        {
            "previous" => ("Previous", w - BassoonMetrics.PreviousCentreFromRight, centreY),
            "play" => (snap.IsActive ? "Pause" : "Play", w - BassoonMetrics.PlayCentreFromRight, centreY - playLift),
            "next" => ("Next", w - BassoonMetrics.NextCentreFromRight, centreY),
            "repeat" => (ToggleTip("Repeat", snap.Repeat),
                w - BassoonMetrics.RepeatCentreFromRight, h - BassoonMetrics.RepeatCentreFromBottom),
            "shuffle" => (ToggleTip("Shuffle", snap.Shuffle),
                w - BassoonMetrics.ShuffleBoxFromRight + (BassoonGlyphs.Size(BassoonGlyph.Shuffle).Width / 2),
                h - BassoonMetrics.ShuffleBoxFromBottom + (BassoonGlyphs.Size(BassoonGlyph.Shuffle).Height / 2)),
            "queue" when nowPlaying => (queueOpen ? "Hide list" : "Show list",
                w - BassoonNowPlaying.QueueToggleFromRight + (BassoonNowPlaying.QueueToggleWidth / 2),
                h - BassoonNowPlaying.QueueToggleTopFromBottom + (BassoonNowPlaying.QueueToggleHeight / 2)),
            "full-screen" when nowPlaying => ("View full screen",
                w - BassoonNowPlaying.FullScreenFromRight + (BassoonNowPlaying.FullScreenWidth / 2),
                h - BassoonNowPlaying.FullScreenTopFromBottom + (BassoonNowPlaying.FullScreenHeight / 2)),
            "close" when nowPlaying => ("Leave Now Playing",
                w - BassoonNowPlaying.CloseCentreFromRight, h - BassoonNowPlaying.CloseCentreFromBottom),
            _ => null,
        };

        return tip is { } t ? (t.Text, new Point(Math.Ceiling(t.X), Math.Ceiling(t.Y))) : null;
    }
}
