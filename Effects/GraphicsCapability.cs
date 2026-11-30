using System.Runtime.InteropServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Dispatching;

namespace Bassoon;

/// <summary>How much graphics work the app may do, as asked for with <c>--graphics</c>.</summary>
internal enum GraphicsMode
{
    /// <summary>Basic in a remote session or on a GPU that is slow at effects, full otherwise.</summary>
    Auto,

    /// <summary>Every effect, wherever the app runs.</summary>
    Full,

    /// <summary>Still backgrounds wherever the app runs.</summary>
    Basic,
}

/// <summary>
/// Whether the app should draw in basic graphics: still backgrounds, no bottom glow and no
/// mosaic swaps. Auto picks it in a remote session, where every frame crosses the network,
/// and where the GPU is slow at composition effects. The shell publishes it; a component
/// reads it with <c>UseExternalStore(capability.Subscribe, () =&gt; capability.Basic)</c>.
/// UI thread only.
/// </summary>
/// <remarks>
/// The compositor says when its answer changes. A session that turns remote says nothing,
/// so the shell calls <see cref="Refresh"/> whenever the window's activation changes.
/// Reactor has no way to read either; see docs/missing-features.md.
/// </remarks>
internal sealed class GraphicsCapability : IDisposable
{
    private const int SM_REMOTESESSION = 0x1000;

    private readonly GraphicsMode _mode;
    private readonly DispatcherQueue? _dispatcher;
    private readonly CompositionCapabilities? _capabilities;
    private Action? _changed;

    public GraphicsCapability(GraphicsMode mode)
    {
        _mode = mode;
        _dispatcher = DispatcherQueue.GetForCurrentThread();
        if (mode == GraphicsMode.Auto)
        {
            try
            {
                _capabilities = new CompositionCapabilities();
                _capabilities.Changed += OnCapabilitiesChanged;
            }
            catch (Exception ex) when (ex is COMException or InvalidOperationException)
            {
                // Without the compositor's answer the effects count as fast.
                _capabilities = null;
            }
        }

        Basic = Detect();
    }

    /// <summary>True when the backgrounds should stay still.</summary>
    public bool Basic { get; private set; }

    public Action Subscribe(Action onChanged)
    {
        _changed += onChanged;
        return () => _changed -= onChanged;
    }

    /// <summary>Asks again, and tells the subscribers if the answer changed.</summary>
    public void Refresh()
    {
        var basic = Detect();
        if (basic == Basic)
        {
            return;
        }

        Basic = basic;
        _changed?.Invoke();
    }

    public void Dispose()
    {
        if (_capabilities is not null)
        {
            _capabilities.Changed -= OnCapabilitiesChanged;
        }
    }

    private void OnCapabilitiesChanged(CompositionCapabilities sender, object args) => _dispatcher?.TryEnqueue(Refresh);

    private bool Detect() => _mode switch
    {
        GraphicsMode.Full => false,
        GraphicsMode.Basic => true,
        _ => GetSystemMetrics(SM_REMOTESESSION) != 0 || !EffectsFast(),
    };

    private bool EffectsFast()
    {
        try
        {
            return _capabilities?.AreEffectsFast() ?? true;
        }
        catch (COMException)
        {
            return true;
        }
    }

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
