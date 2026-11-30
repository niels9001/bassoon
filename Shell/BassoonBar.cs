using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>What the transport bar needs from the shell.</summary>
internal sealed record BassoonBarProps
{
    public required BassoonPage Page { get; init; }
    public required BassoonMood Mood { get; init; }

    /// <summary>Opens Now Playing. The bar's thumbnail calls it.</summary>
    public Action? OnNowPlaying { get; init; }

    /// <summary>A fixture option: the control whose tooltip is held open, such as "next".</summary>
    public string? ForcedTooltip { get; init; }

    /// <summary>
    /// Now Playing's bar: no drop targets, thumbnail or heart, white over the picture, and the
    /// queue toggle, full screen and close on the right.
    /// </summary>
    public bool NowPlaying { get; init; }

    /// <summary>Whether Now Playing's queue is showing. The queue toggle reports it.</summary>
    public bool QueueOpen { get; init; }

    /// <summary>Shows or hides Now Playing's queue.</summary>
    public Action? OnToggleQueue { get; init; }

    /// <summary>Leaves Now Playing.</summary>
    public Action? OnClose { get; init; }
}

/// <summary>
/// The bottom bar: drop targets on the left, the playing song's thumbnail, title, times and
/// progress in the middle, and repeat, shuffle, the transport and the volume on the right.
/// </summary>
internal sealed partial class BassoonBar : Component<BassoonBarProps>
{
    public override Element Render()
    {
        var p = Props;
        var px = UseContext(BassoonContexts.Pixels);
        var pagePalette = UseContext(BassoonContexts.Palette);
        var client = UseContext(BassoonContexts.Client);
        var engine = UseContext(BassoonContexts.Playback);
        var library = UseContext(BassoonContexts.Library);
        var tips = UseContext(BassoonTooltipService.Context);
        var hold = UseContext(ChromeHold.Context);
        var window = UseWindow();
        var restorePresenter = UseRef<AppWindowPresenter?>(null);
        var (w, h) = UseExternalStore(client.Subscribe, () => client.Size);
        var snap = UseExternalStore(engine.Subscribe, () => engine.Snapshot);
        var (deviceHover, setDeviceHover) = UseState(false);
        var (volumeHover, setVolumeHover) = UseState(false);
        var (progressHover, setProgressHover) = UseState(false);
        var forced = p.ForcedTooltip?.ToLowerInvariant();
        var np = p.NowPlaying;
        var playLift = p.Mood == BassoonMood.Dark || np ? BassoonMetrics.DarkPlayLift : 0;
        var palette = np ? OverPicture(pagePalette) : pagePalette;
        Color? glyphPage = np ? BassoonColors.Transparent : null;

        UseEffect(() =>
        {
            if (tips is null || forced is null || Forced(forced, snap, w, h, playLift, np, p.QueueOpen) is not { } tip)
            {
                return () => { };
            }

            tips.Show(tip.Text, tip.At);
            return () => { };
        }, forced ?? string.Empty, w, h, playLift, snap.IsActive, snap.Repeat, snap.Shuffle, np, p.QueueOpen);

        void ToggleFullScreen()
        {
            if (window?.AppWindow is not { } appWindow)
            {
                return;
            }

            if (appWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen)
            {
                if (restorePresenter.Current is { } previous)
                {
                    appWindow.SetPresenter(previous);
                }
                else
                {
                    appWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
                }

                restorePresenter.Current = null;
                return;
            }

            // The overlapped presenter carries the borderless setup, so it is put back as is.
            restorePresenter.Current = appWindow.Presenter;
            appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);
        }

        var cx = w / 2;
        var track = snap.Track;
        var showTrack = track is not null && snap.Hint == PlaybackHint.None;
        var centreY = h - BassoonMetrics.TransportCentreFromBottom;
        var (toast1, toast2) = Toast(snap, p.Page, library.Tracks.Count);
        var toastPen = cx + BassoonMetrics.ToastPenFromCentre;
        var deviceTop = h - BassoonMetrics.DeviceTopFromBottom;
        var discLeft = BassoonMetrics.DiscCentreX - (BassoonMetrics.DiscBox / 2);
        var discTop = h - BassoonMetrics.DiscCentreFromBottom - (BassoonMetrics.DiscBox / 2);
        var playlistTop = h - BassoonMetrics.PlaylistTopFromBottom;

        // A zone that unmounts under the pointer hears no exit, so its hover is dropped here.
        var progressZone = np && showTrack;
        UseEffect(() =>
        {
            if (!np)
            {
                setVolumeHover(false);
            }

            if (!progressZone)
            {
                setProgressHover(false);
            }
        }, np, progressZone);

        Element?[] dropTargets = np
            ? []
            : [
                BassoonGlyphs.At(BassoonGlyph.Device, px, BassoonMetrics.DeviceLeft, deviceTop,
                    deviceHover ? palette.DropTargetHover : palette.DropTarget).WithKey("device"),
                Rectangle().Paint(BassoonBrushes.Solid(Microsoft.UI.Colors.Transparent))
                    .Width(BassoonMetrics.DeviceWidth).Height(BassoonMetrics.DeviceHeight)
                    .Canvas(BassoonMetrics.DeviceLeft, deviceTop)
                    .OnPointerEntered((_, _) => setDeviceHover(true))
                    .OnPointerExited((_, _) => setDeviceHover(false))
                    .AutomationName("Device").WithKey("device-hit"),
                deviceHover
                    ? Label("No device connected", BassoonType.DeviceHint, palette.DeviceHint, BassoonMetrics.DeviceHintPen,
                        h - BassoonMetrics.DeviceHintBaselineFromBottom, px).WithKey("device-hint")
                    : null,
                BassoonGlyphs.At(BassoonGlyph.DiscOuter, px, discLeft, discTop, palette.DiscOuter).WithKey("disc-outer"),
                BassoonGlyphs.At(BassoonGlyph.DiscMiddle, px, discLeft, discTop, palette.DiscMiddle).WithKey("disc-middle"),
                BassoonGlyphs.At(BassoonGlyph.DiscInner, px, discLeft, discTop, palette.DiscInner).WithKey("disc-inner"),
                BassoonGlyphs.At(BassoonGlyph.PlaylistOutline, px, BassoonMetrics.PlaylistLeft, playlistTop, palette.PlaylistStroke)
                    .WithKey("playlist-outline"),
                BassoonGlyphs.At(BassoonGlyph.PlaylistFold, px, BassoonMetrics.PlaylistLeft, playlistTop, palette.PlaylistStroke)
                    .WithKey("playlist-fold"),
                BassoonGlyphs.At(BassoonGlyph.PlaylistLines, px, BassoonMetrics.PlaylistLeft, playlistTop, palette.PlaylistLines)
                    .WithKey("playlist-lines"),
                toast1 is null
                    ? null
                    : Label(toast1, BassoonType.Toast, palette.ToastPrimary, toastPen,
                        h - BassoonMetrics.ToastLine1BaselineFromBottom, px).WithKey("toast-1"),
                toast2 is null
                    ? null
                    : Label(toast2, BassoonType.Toast, palette.ToastSecondary, toastPen,
                        h - BassoonMetrics.ToastLine2BaselineFromBottom, px).WithKey("toast-2"),
            ];

        Element?[] song = !showTrack
            ? []
            : [
                np
                    ? null
                    : Component<BarThumbnail, BarThumbnailProps>(new BarThumbnailProps
                        {
                            CoverPath = track!.Album.CoverPath,
                            Left = cx + BassoonMetrics.ThumbFrameLeft,
                            Top = h - BassoonMetrics.ThumbFrameTopFromBottom,
                            OnClick = p.OnNowPlaying,
                        }).WithKey("thumb"),
                np
                    ? null
                    : BassoonGlyphs.At(BassoonGlyph.BarHeart, px, cx + BassoonMetrics.BarHeartLeft,
                        h - BassoonMetrics.BarHeartTopFromBottom, palette.BarHeart).WithKey("heart"),
                Component<BarClock, BarClockProps>(new BarClockProps
                    {
                        CentreX = cx,
                        Width = w,
                        Height = h,
                        NowPlaying = np,
                        Hover = np && (progressHover || forced == "progress"),
                    }).WithKey("clock"),
            ];

        // On Now Playing the volume label gives way to a slider under the pointer.
        Element?[] volume = np && (volumeHover || forced == "volume")
            ? VolumeSlider(snap.Volume, w, h, px)
            : [
                Label($"VOLUME {snap.Volume}", BassoonType.VolumeLabel, palette.VolumeLabel,
                    w - BassoonMetrics.VolumeLabelPenFromRight, h - BassoonMetrics.VolumeLabelBaselineFromBottom, px)
                    .HoldsChrome(hold)
                    .WithKey("volume"),
            ];

        Element?[] controls =
        [
            Toggle("Repeat", BassoonGlyph.Repeat, w - BassoonMetrics.RepeatBoxFromRight, h - BassoonMetrics.RepeatBoxFromBottom,
                snap.Repeat, () => engine.ToggleRepeat(), forced == "repeat", palette, px, glyphPage),
            Toggle("Shuffle", BassoonGlyph.Shuffle, w - BassoonMetrics.ShuffleBoxFromRight, h - BassoonMetrics.ShuffleBoxFromBottom,
                snap.Shuffle, () => engine.ToggleShuffle(), forced == "shuffle", palette, px, glyphPage),
            Transport("previous", "Previous", BassoonGlyph.Previous, BassoonGlyph.SkipRing,
                w - BassoonMetrics.PreviousCentreFromRight, centreY, BassoonMetrics.SkipSize, BassoonMetrics.SkipHitSize,
                snap.CanPrevious, () => engine.Previous(), forced == "previous", palette, px, glyphPage),
            Transport("play", snap.IsActive ? "Pause" : "Play", snap.IsActive ? BassoonGlyph.Pause : BassoonGlyph.Play,
                BassoonGlyph.PlayRing, w - BassoonMetrics.PlayCentreFromRight, centreY - playLift, BassoonMetrics.PlaySize,
                BassoonMetrics.PlayHitSize, snap.CanPlay, () => engine.Toggle(), forced == "play", palette, px, glyphPage),
            Transport("next", "Next", BassoonGlyph.Next, BassoonGlyph.SkipRing,
                w - BassoonMetrics.NextCentreFromRight, centreY, BassoonMetrics.SkipSize, BassoonMetrics.SkipHitSize,
                snap.CanNext, () => engine.Next(), forced == "next", palette, px, glyphPage),
            .. volume,
        ];

        Element?[] pictureButtons = !np
            ? []
            : [
                PictureButton("queue", "Queue", p.QueueOpen ? "Hide list" : "Show list", BassoonGlyph.QueueToggle,
                    w - BassoonNowPlaying.QueueToggleFromRight, h - BassoonNowPlaying.QueueToggleTopFromBottom,
                    p.QueueOpen
                        ? PictureStates(palette, BassoonNowPlaying.QueueToggle, BassoonNowPlaying.QueueToggleHover,
                            BassoonNowPlaying.QueueTogglePressed, on: true)
                        : PictureStates(palette, BassoonNowPlaying.QueueToggleOff, BassoonNowPlaying.BarButtonHover,
                            BassoonNowPlaying.QueueToggleOffPressed),
                    p.OnToggleQueue, forced == "queue", px, p.QueueOpen ? "On" : "Off"),
                PictureButton("full-screen", "Full screen", "View full screen", BassoonGlyph.FullScreen,
                    w - BassoonNowPlaying.FullScreenFromRight, h - BassoonNowPlaying.FullScreenTopFromBottom,
                    PictureStates(palette, BassoonNowPlaying.FullScreen, BassoonNowPlaying.BarButtonHover,
                        BassoonNowPlaying.FullScreenPressed),
                    ToggleFullScreen, forced == "full-screen", px, glow: PictureGlow.HoverOnly),
                PictureButton("close", "Leave Now Playing", "Leave Now Playing", BassoonGlyph.NowPlayingClose,
                    w - BassoonNowPlaying.CloseCentreFromRight - (BassoonNowPlaying.CloseBox / 2),
                    h - BassoonNowPlaying.CloseCentreFromBottom - (BassoonNowPlaying.CloseBox / 2),
                    PictureStates(palette, BassoonNowPlaying.Close, BassoonNowPlaying.BarButtonHover,
                        BassoonNowPlaying.BarButtonHover),
                    p.OnClose, forced == "close", px, glow: PictureGlow.Close),
            ];

        // Drawn last, over the parts they watch, which take no pointer input themselves.
        Element?[] hoverZones = !np
            ? []
            : [
                progressZone
                    ? HoverZone("progress-hit", cx + BassoonNowPlaying.ProgressHitLeft, h - BassoonNowPlaying.ProgressHitTopFromBottom,
                        BassoonNowPlaying.ProgressHitWidth, BassoonNowPlaying.ProgressHitHeight, setProgressHover, hold)
                    : null,
                HoverZone("volume-hit", w - BassoonNowPlaying.VolumeHitLeftFromRight, h - BassoonNowPlaying.VolumeHitTopFromBottom,
                    BassoonNowPlaying.VolumeHitWidth, BassoonNowPlaying.VolumeHitHeight, setVolumeHover, hold),
            ];

        return Canvas([.. dropTargets, .. song, .. controls, .. pictureButtons, .. hoverZones]);
    }
}
