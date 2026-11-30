using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>Props for <see cref="BottomGlow"/>.</summary>
internal sealed record BottomGlowProps
{
    /// <summary>
    /// Holds the bars where they are. Now Playing sets it once its controls have faded out,
    /// because the glow fades with them and has nothing to show until they return.
    /// </summary>
    public bool Still { get; init; }
}

/// <summary>
/// The red glow that rises from the bottom of the window while a song plays: soft bars each
/// side of an axis just right of the centre, bass in the middle, mirrored. Each bar follows one
/// octave band of the song. The levels are measured ahead of time and looked up by position, so
/// a pinned position always draws the same glow.
/// </summary>
/// <remarks>
/// The bars are drawn straight into a bitmap every frame, outside the reconciler. The component
/// only renders when the song, the playback state or the window changes.
/// </remarks>
internal sealed partial class BottomGlow : Component<BottomGlowProps>
{
    // Stands in for null in effect dependencies.
    private static readonly object s_none = new();

    public override Element Render()
    {
        var still = Props.Still;
        var palette = UseContext(BassoonContexts.Palette);
        var reduced = UseContext(BassoonContexts.ReducedMotion);
        var px = UseContext(BassoonContexts.Pixels);
        var client = UseContext(BassoonContexts.Client);
        var engine = UseContext(BassoonContexts.Playback);
        var (w, h) = UseExternalStore(client.Subscribe, () => client.Size);
        var snap = UseExternalStore(engine.Subscribe, () => engine.Snapshot);
        var (track, setTrack) = UseState<GlowTrack?>(null);
        var motion = UseRef<GlowMotion?>(null);
        motion.Current ??= new GlowMotion();

        var enabled = palette.ShowGlow && !reduced;
        var path = enabled ? snap.Track?.AudioPath : null;
        var next = enabled ? NextPath(snap) : null;
        UseEffect(() => Load(path, next, setTrack), path ?? "", next ?? "");

        var levels = LevelsFor(path, track);
        var surface = UseMemo(
            () => enabled ? GlowSurface.Create(w, h, px.Scale, palette.BottomGlow) : null,
            enabled, w, h, px.Scale, palette.BottomGlow);
        var glide = motion.Current;
        UseEffect(() => Animate(glide, snap, levels, surface, still), snap, levels ?? s_none, surface ?? s_none, still);

        Element? image = surface is null
            ? null
            : Rectangle()
                .Paint(surface.Brush)
                .Width(surface.Width)
                .Height(surface.Height)
                .Canvas(surface.Left, surface.Top)
                .WithKey("glow");

        // Stored as floats, the bitmap's top plus its height can end a hair past the window's
        // bottom edge, and a capture rounds that up to an extra row of pixels. The clip has the
        // window's own size, so the glow's bounds stay inside it.
        return Canvas(image)
            .ClipTo(new Windows.Foundation.Rect(0, 0, w, h))
            .IsHitTestVisible(false)
            .AccessibilityHidden();
    }

    /// <summary>A finished measurement and the song it belongs to.</summary>
    private sealed record GlowTrack(string Path, GlowLevels? Levels);

    private static string? NextPath(PlaybackSnapshot snap)
    {
        var next = snap.Index + 1;
        return next > 0 && next < snap.Queue.Count ? snap.Queue[next].AudioPath : null;
    }

    private static GlowLevels? LevelsFor(string? path, GlowTrack? track)
    {
        if (path is null)
        {
            return null;
        }

        if (GlowAnalysis.TryGet(path, out var cached))
        {
            return cached;
        }

        return track is not null && string.Equals(track.Path, path, StringComparison.OrdinalIgnoreCase)
            ? track.Levels
            : null;
    }

    /// <summary>
    /// Measures the playing song, then the next one in the queue so the glow is ready the
    /// moment it starts. A capture waits for the playing song only.
    /// </summary>
    private static Action Load(string? path, string? next, Action<GlowTrack?> setTrack)
    {
        var needed = path is not null && !GlowAnalysis.TryGet(path, out _);
        if (!needed && (next is null || GlowAnalysis.TryGet(next, out _)))
        {
            return static () => { };
        }

        var gate = needed ? FidelityGate.Begin() : null;
        var cancel = new CancellationTokenSource();
        _ = LoadAsync(needed ? path : null, next, setTrack, gate, cancel.Token);
        return () =>
        {
            cancel.Cancel();
            cancel.Dispose();
        };
    }

    private static async Task LoadAsync(
        string? path, string? next, Action<GlowTrack?> setTrack, IDisposable? gate, CancellationToken cancel)
    {
        try
        {
            if (path is not null)
            {
                var levels = await GlowAnalysis.AnalyseAsync(path, cancel);
                if (cancel.IsCancellationRequested)
                {
                    return;
                }

                setTrack(new GlowTrack(path, levels));
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            gate?.Dispose();
        }

        if (next is not null && !cancel.IsCancellationRequested)
        {
            try
            {
                await GlowAnalysis.AnalyseAsync(next, cancel);
            }
            catch (OperationCanceledException)
            {
                // The song changed before the next one was measured.
            }
        }
    }

    /// <summary>
    /// Starts the bars from wherever they are toward the new state, draws them now, and keeps
    /// drawing every frame while they move. Held <paramref name="still"/>, they stay where they are.
    /// </summary>
    private static Action Animate(
        GlowMotion motion, PlaybackSnapshot snap, GlowLevels? levels, GlowSurface? surface, bool still)
    {
        var now = MotionClock.Now;
        motion.Retarget(snap, levels, now, still);
        if (surface is null)
        {
            return static () => { };
        }

        var heights = new double[BassoonMetrics.GlowBars];
        motion.Evaluate(now, heights);
        surface.Draw(heights);
        if (!motion.IsMoving(now))
        {
            return static () => { };
        }

        var running = true;
        Action stop = static () => { };
        stop = Ticker.Start(BassoonMotion.BarFrame, () =>
        {
            if (!running)
            {
                return;
            }

            var t = MotionClock.Now;
            motion.Evaluate(t, heights);
            surface.Draw(heights);
            if (!motion.IsMoving(t))
            {
                running = false;
                stop();
            }
        });

        return () =>
        {
            if (running)
            {
                running = false;
                stop();
            }
        };
    }
}
