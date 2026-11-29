using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.UI;
using static Microsoft.UI.Reactor.Factories;

namespace Zune;

/// <summary>What the transport bar needs from the shell.</summary>
internal sealed record ZuneBarProps
{
    public required ZunePage Page { get; init; }
    public required ZuneMood Mood { get; init; }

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
internal sealed partial class ZuneBar : Component<ZuneBarProps>
{
    public override Element Render()
    {
        var p = Props;
        var px = UseContext(ZuneContexts.Pixels);
        var pagePalette = UseContext(ZuneContexts.Palette);
        var client = UseContext(ZuneContexts.Client);
        var engine = UseContext(ZuneContexts.Playback);
        var library = UseContext(ZuneContexts.Library);
        var tips = UseContext(ZuneTooltipService.Context);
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
        var playLift = p.Mood == ZuneMood.Dark || np ? ZuneMetrics.DarkPlayLift : 0;
        var palette = np ? OverPicture(pagePalette) : pagePalette;
        Color? glyphPage = np ? ZuneColors.Transparent : null;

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
        var centreY = h - ZuneMetrics.TransportCentreFromBottom;
        var (toast1, toast2) = Toast(snap, p.Page, library.Tracks.Count);
        var toastPen = cx + ZuneMetrics.ToastPenFromCentre;
        var deviceTop = h - ZuneMetrics.DeviceTopFromBottom;
        var discLeft = ZuneMetrics.DiscCentreX - (ZuneMetrics.DiscBox / 2);
        var discTop = h - ZuneMetrics.DiscCentreFromBottom - (ZuneMetrics.DiscBox / 2);
        var playlistTop = h - ZuneMetrics.PlaylistTopFromBottom;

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
                ZuneGlyphs.At(ZuneGlyph.Device, px, ZuneMetrics.DeviceLeft, deviceTop,
                    deviceHover ? palette.DropTargetHover : palette.DropTarget).WithKey("device"),
                Rectangle().Paint(ZuneBrushes.Solid(Microsoft.UI.Colors.Transparent))
                    .Width(ZuneMetrics.DeviceWidth).Height(ZuneMetrics.DeviceHeight)
                    .Canvas(ZuneMetrics.DeviceLeft, deviceTop)
                    .OnPointerEntered((_, _) => setDeviceHover(true))
                    .OnPointerExited((_, _) => setDeviceHover(false))
                    .AutomationName("Device").WithKey("device-hit"),
                deviceHover
                    ? Label("No device connected", ZuneType.DeviceHint, palette.DeviceHint, ZuneMetrics.DeviceHintPen,
                        h - ZuneMetrics.DeviceHintBaselineFromBottom, px).WithKey("device-hint")
                    : null,
                ZuneGlyphs.At(ZuneGlyph.DiscOuter, px, discLeft, discTop, palette.DiscOuter).WithKey("disc-outer"),
                ZuneGlyphs.At(ZuneGlyph.DiscMiddle, px, discLeft, discTop, palette.DiscMiddle).WithKey("disc-middle"),
                ZuneGlyphs.At(ZuneGlyph.DiscInner, px, discLeft, discTop, palette.DiscInner).WithKey("disc-inner"),
                ZuneGlyphs.At(ZuneGlyph.PlaylistOutline, px, ZuneMetrics.PlaylistLeft, playlistTop, palette.PlaylistStroke)
                    .WithKey("playlist-outline"),
                ZuneGlyphs.At(ZuneGlyph.PlaylistFold, px, ZuneMetrics.PlaylistLeft, playlistTop, palette.PlaylistStroke)
                    .WithKey("playlist-fold"),
                ZuneGlyphs.At(ZuneGlyph.PlaylistLines, px, ZuneMetrics.PlaylistLeft, playlistTop, palette.PlaylistLines)
                    .WithKey("playlist-lines"),
                toast1 is null
                    ? null
                    : Label(toast1, ZuneType.Toast, palette.ToastPrimary, toastPen,
                        h - ZuneMetrics.ToastLine1BaselineFromBottom, px).WithKey("toast-1"),
                toast2 is null
                    ? null
                    : Label(toast2, ZuneType.Toast, palette.ToastSecondary, toastPen,
                        h - ZuneMetrics.ToastLine2BaselineFromBottom, px).WithKey("toast-2"),
            ];

        Element?[] song = !showTrack
            ? []
            : [
                np
                    ? null
                    : Component<BarThumbnail, BarThumbnailProps>(new BarThumbnailProps
                        {
                            CoverPath = track!.Album.CoverPath,
                            Left = cx + ZuneMetrics.ThumbFrameLeft,
                            Top = h - ZuneMetrics.ThumbFrameTopFromBottom,
                            OnClick = p.OnNowPlaying,
                        }).WithKey("thumb"),
                np
                    ? null
                    : ZuneGlyphs.At(ZuneGlyph.BarHeart, px, cx + ZuneMetrics.BarHeartLeft,
                        h - ZuneMetrics.BarHeartTopFromBottom, palette.BarHeart).WithKey("heart"),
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
                Label($"VOLUME {snap.Volume}", ZuneType.VolumeLabel, palette.VolumeLabel,
                    w - ZuneMetrics.VolumeLabelPenFromRight, h - ZuneMetrics.VolumeLabelBaselineFromBottom, px)
                    .HoldsChrome(hold)
                    .WithKey("volume"),
            ];

        Element?[] controls =
        [
            Toggle("Repeat", ZuneGlyph.Repeat, w - ZuneMetrics.RepeatBoxFromRight, h - ZuneMetrics.RepeatBoxFromBottom,
                snap.Repeat, () => engine.ToggleRepeat(), forced == "repeat", palette, px, glyphPage),
            Toggle("Shuffle", ZuneGlyph.Shuffle, w - ZuneMetrics.ShuffleBoxFromRight, h - ZuneMetrics.ShuffleBoxFromBottom,
                snap.Shuffle, () => engine.ToggleShuffle(), forced == "shuffle", palette, px, glyphPage),
            Transport("previous", "Previous", ZuneGlyph.Previous, ZuneGlyph.SkipRing,
                w - ZuneMetrics.PreviousCentreFromRight, centreY, ZuneMetrics.SkipSize, ZuneMetrics.SkipHitSize,
                snap.CanPrevious, () => engine.Previous(), forced == "previous", palette, px, glyphPage),
            Transport("play", snap.IsActive ? "Pause" : "Play", snap.IsActive ? ZuneGlyph.Pause : ZuneGlyph.Play,
                ZuneGlyph.PlayRing, w - ZuneMetrics.PlayCentreFromRight, centreY - playLift, ZuneMetrics.PlaySize,
                ZuneMetrics.PlayHitSize, snap.CanPlay, () => engine.Toggle(), forced == "play", palette, px, glyphPage),
            Transport("next", "Next", ZuneGlyph.Next, ZuneGlyph.SkipRing,
                w - ZuneMetrics.NextCentreFromRight, centreY, ZuneMetrics.SkipSize, ZuneMetrics.SkipHitSize,
                snap.CanNext, () => engine.Next(), forced == "next", palette, px, glyphPage),
            .. volume,
        ];

        Element?[] pictureButtons = !np
            ? []
            : [
                PictureButton("queue", "Queue", p.QueueOpen ? "Hide list" : "Show list", ZuneGlyph.QueueToggle,
                    w - ZuneNowPlaying.QueueToggleFromRight, h - ZuneNowPlaying.QueueToggleTopFromBottom,
                    p.QueueOpen
                        ? PictureStates(palette, ZuneNowPlaying.QueueToggle, ZuneNowPlaying.QueueToggleHover,
                            ZuneNowPlaying.QueueTogglePressed, on: true)
                        : PictureStates(palette, ZuneNowPlaying.QueueToggleOff, ZuneNowPlaying.BarButtonHover,
                            ZuneNowPlaying.QueueToggleOffPressed),
                    p.OnToggleQueue, forced == "queue", px, p.QueueOpen ? "On" : "Off"),
                PictureButton("full-screen", "Full screen", "View full screen", ZuneGlyph.FullScreen,
                    w - ZuneNowPlaying.FullScreenFromRight, h - ZuneNowPlaying.FullScreenTopFromBottom,
                    PictureStates(palette, ZuneNowPlaying.FullScreen, ZuneNowPlaying.BarButtonHover,
                        ZuneNowPlaying.FullScreenPressed),
                    ToggleFullScreen, forced == "full-screen", px, glow: PictureGlow.HoverOnly),
                PictureButton("close", "Leave Now Playing", "Leave Now Playing", ZuneGlyph.NowPlayingClose,
                    w - ZuneNowPlaying.CloseCentreFromRight - (ZuneNowPlaying.CloseBox / 2),
                    h - ZuneNowPlaying.CloseCentreFromBottom - (ZuneNowPlaying.CloseBox / 2),
                    PictureStates(palette, ZuneNowPlaying.Close, ZuneNowPlaying.BarButtonHover,
                        ZuneNowPlaying.BarButtonHover),
                    p.OnClose, forced == "close", px, glow: PictureGlow.Close),
            ];

        // Drawn last, over the parts they watch, which take no pointer input themselves.
        Element?[] hoverZones = !np
            ? []
            : [
                progressZone
                    ? HoverZone("progress-hit", cx + ZuneNowPlaying.ProgressHitLeft, h - ZuneNowPlaying.ProgressHitTopFromBottom,
                        ZuneNowPlaying.ProgressHitWidth, ZuneNowPlaying.ProgressHitHeight, setProgressHover, hold)
                    : null,
                HoverZone("volume-hit", w - ZuneNowPlaying.VolumeHitLeftFromRight, h - ZuneNowPlaying.VolumeHitTopFromBottom,
                    ZuneNowPlaying.VolumeHitWidth, ZuneNowPlaying.VolumeHitHeight, setVolumeHover, hold),
            ];

        return Canvas([.. dropTargets, .. song, .. controls, .. pictureButtons, .. hoverZones]);
    }
}
