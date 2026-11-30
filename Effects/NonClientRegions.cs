using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.Graphics;

namespace Bassoon;

/// <summary>
/// Declares the non-client regions of the frameless window, so it still behaves like a
/// window: the top band drags, double-click maximises, Aero Snap works, and the caption
/// glyphs are real minimise, maximise and close buttons, including the Snap Layouts flyout.
/// Interactive chrome inside the band punches through it.
/// </summary>
/// <remarks>
/// Reactor only declares a caption region when a TitleBar element is mounted, and has no way
/// to mark an element as a caption button. This helper fills that gap; see
/// docs/missing-features.md. Regions are physical client pixels, recomputed whenever the
/// window, the scale or a registered element changes size.
/// </remarks>
internal sealed class NonClientRegions : IDisposable
{
    private const int SmSwapButton = 23;
    private const int VkLButton = 0x01;
    private const int VkRButton = 0x02;

    public static readonly Context<NonClientRegions?> Context = new(null, "BassoonNonClientRegions");

    private static readonly NonClientRegionKind[] s_elementKinds =
    [
        NonClientRegionKind.Passthrough,
        NonClientRegionKind.Minimize,
        NonClientRegionKind.Maximize,
        NonClientRegionKind.Close,
    ];

    private readonly InputNonClientPointerSource _source;
    private readonly double _bandHeight;
    private readonly Dictionary<FrameworkElement, NonClientRegionKind> _elements = [];
    private readonly Dictionary<NonClientRegionKind, RectInt32[]> _applied = [];
    private FrameworkElement? _root;
    private XamlRoot? _xamlRoot;
    private DispatcherQueue? _dispatcher;
    private DispatcherQueueTimer? _heldPoll;
    private bool _queued;
    private bool _disposed;

    public NonClientRegions(AppWindow appWindow, double bandHeight)
    {
        _source = InputNonClientPointerSource.GetForWindowId(appWindow.Id);
        _bandHeight = bandHeight;
        _source.PointerEntered += OnPointerEntered;
        _source.PointerMoved += OnPointerMoved;
        _source.PointerExited += OnPointerExited;
        _source.PointerPressed += OnPointerPressed;
        _source.PointerReleased += OnPointerReleased;
    }

    /// <summary>
    /// Raised when the pointer enters, leaves, presses or releases a minimise, maximise or
    /// close region. Those regions take the input, so XAML never sees the hover.
    /// </summary>
    public event Action<NonClientRegionKind?, bool>? CaptionButtonStateChanged;

    /// <summary>Raised when the pointer moves over a minimise, maximise or close region. The point is in window DIPs.</summary>
    public event Action<Point>? CaptionPointerMoved;

    /// <summary>
    /// Raised for every pointer event over a non-client region: the caption buttons and the
    /// drag band take the input there, so the XAML tree never sees it. The point is in window
    /// DIPs; the flag is true for a press or a release.
    /// </summary>
    public event Action<Point, bool>? PointerActivity;

    public NonClientRegionKind? Hovered { get; private set; }

    /// <summary>Whether the held caption button is under the pointer, so it shows pressed.</summary>
    public bool IsPressed { get; private set; }

    /// <summary>
    /// The minimise, maximise or close button the mouse went down on, kept until the mouse
    /// button comes up wherever the pointer goes. No other caption button hovers meanwhile.
    /// </summary>
    /// <remarks>
    /// Released away from the caption buttons, no region reports the release, so a poll of the
    /// mouse button ends the hold.
    /// </remarks>
    public NonClientRegionKind? HeldKind { get; private set; }

    /// <summary>The last pointer position reported over a non-client region, in window DIPs.</summary>
    public Point PointerPosition { get; private set; }

    public void Register(FrameworkElement element, NonClientRegionKind kind)
    {
        if (_disposed)
        {
            return;
        }

        if (!_elements.ContainsKey(element))
        {
            element.SizeChanged += OnElementSizeChanged;
            element.Loaded += OnElementLoaded;
        }

        _elements[element] = kind;
        TryAttachRoot(element);
        QueueUpdate();
    }

    public void Unregister(FrameworkElement element)
    {
        if (_elements.Remove(element))
        {
            element.SizeChanged -= OnElementSizeChanged;
            element.Loaded -= OnElementLoaded;
            QueueUpdate();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _source.PointerEntered -= OnPointerEntered;
        _source.PointerMoved -= OnPointerMoved;
        _source.PointerExited -= OnPointerExited;
        _source.PointerPressed -= OnPointerPressed;
        _source.PointerReleased -= OnPointerReleased;
        if (_heldPoll is not null)
        {
            _heldPoll.Stop();
            _heldPoll.Tick -= OnHeldPoll;
            _heldPoll = null;
        }

        foreach (var element in _elements.Keys)
        {
            element.SizeChanged -= OnElementSizeChanged;
            element.Loaded -= OnElementLoaded;
        }

        _elements.Clear();
        if (_root is not null)
        {
            _root.SizeChanged -= OnRootSizeChanged;
        }

        if (_xamlRoot is not null)
        {
            _xamlRoot.Changed -= OnXamlRootChanged;
        }

        _source.ClearAllRegionRects();
    }

    private void TryAttachRoot(FrameworkElement element)
    {
        if (_root is not null || element.XamlRoot is not { Content: FrameworkElement root } xamlRoot)
        {
            return;
        }

        _root = root;
        _xamlRoot = xamlRoot;
        _dispatcher = root.DispatcherQueue;
        root.SizeChanged += OnRootSizeChanged;
        xamlRoot.Changed += OnXamlRootChanged;
    }

    private void OnElementLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            TryAttachRoot(fe);
        }

        QueueUpdate();
    }

    private void OnElementSizeChanged(object sender, SizeChangedEventArgs e) => QueueUpdate();

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e) => QueueUpdate();

    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => QueueUpdate();

    private void QueueUpdate()
    {
        if (_disposed || _queued)
        {
            return;
        }

        var dispatcher = _dispatcher ?? DispatcherQueue.GetForCurrentThread();
        if (dispatcher is null)
        {
            return;
        }

        _queued = true;
        dispatcher.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _queued = false;
            Update();
        });
    }

    private void Update()
    {
        if (_disposed || _root is null || _xamlRoot is null)
        {
            return;
        }

        var scale = _xamlRoot.RasterizationScale;
        var byKind = new Dictionary<NonClientRegionKind, List<RectInt32>>();
        var holes = new List<RectInt32>();
        foreach (var (element, kind) in _elements)
        {
            if (!IsShown(element))
            {
                continue;
            }

            Rect bounds;
            try
            {
                bounds = element.TransformToVisual(_root).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            }
            catch (ArgumentException)
            {
                continue;
            }

            var rect = ToPixels(bounds, scale);
            if (!byKind.TryGetValue(kind, out var list))
            {
                byKind[kind] = list = [];
            }

            list.Add(rect);
            holes.Add(rect);
        }

        var caption = new List<RectInt32> { ToPixels(new Rect(0, 0, _root.ActualWidth, _bandHeight), scale) };
        foreach (var hole in holes)
        {
            caption = Subtract(caption, hole);
        }

        Apply(NonClientRegionKind.Caption, caption);
        foreach (var kind in s_elementKinds)
        {
            Apply(kind, byKind.TryGetValue(kind, out var list) ? list : []);
        }
    }

    internal static bool IsShown(FrameworkElement element)
    {
        if (element.XamlRoot is null || element.ActualWidth <= 0 || element.ActualHeight <= 0)
        {
            return false;
        }

        for (DependencyObject? node = element; node is not null; node = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(node))
        {
            if (node is UIElement { Visibility: Visibility.Collapsed } or UIElement { IsHitTestVisible: false })
            {
                return false;
            }
        }

        return true;
    }

    private void Apply(NonClientRegionKind kind, List<RectInt32> rects)
    {
        var next = rects.ToArray();
        if (_applied.TryGetValue(kind, out var previous) && SameRects(previous, next))
        {
            return;
        }

        _applied[kind] = next;
        if (next.Length == 0)
        {
            _source.ClearRegionRects(kind);
        }
        else
        {
            _source.SetRegionRects(kind, next);
        }
    }

    private static bool SameRects(RectInt32[] a, RectInt32[] b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        for (var i = 0; i < a.Length; i++)
        {
            if (a[i].X != b[i].X || a[i].Y != b[i].Y || a[i].Width != b[i].Width || a[i].Height != b[i].Height)
            {
                return false;
            }
        }

        return true;
    }

    private static RectInt32 ToPixels(Rect r, double scale)
    {
        var left = (int)Math.Floor(r.X * scale);
        var top = (int)Math.Floor(r.Y * scale);
        var right = (int)Math.Ceiling((r.X + r.Width) * scale);
        var bottom = (int)Math.Ceiling((r.Y + r.Height) * scale);
        return new RectInt32(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    /// <summary>Removes <paramref name="hole"/> from every rectangle, splitting into at most four pieces.</summary>
    private static List<RectInt32> Subtract(List<RectInt32> source, RectInt32 hole)
    {
        var result = new List<RectInt32>(source.Count + 4);
        foreach (var r in source)
        {
            var left = Math.Max(r.X, hole.X);
            var top = Math.Max(r.Y, hole.Y);
            var right = Math.Min(r.X + r.Width, hole.X + hole.Width);
            var bottom = Math.Min(r.Y + r.Height, hole.Y + hole.Height);
            if (left >= right || top >= bottom)
            {
                result.Add(r);
                continue;
            }

            if (top > r.Y)
            {
                result.Add(new RectInt32(r.X, r.Y, r.Width, top - r.Y));
            }

            if (bottom < r.Y + r.Height)
            {
                result.Add(new RectInt32(r.X, bottom, r.Width, r.Y + r.Height - bottom));
            }

            if (left > r.X)
            {
                result.Add(new RectInt32(r.X, top, left - r.X, bottom - top));
            }

            if (right < r.X + r.Width)
            {
                result.Add(new RectInt32(right, top, r.X + r.Width - right, bottom - top));
            }
        }

        return result;
    }

    private static bool IsCaptionButton(NonClientRegionKind kind)
        => kind is NonClientRegionKind.Minimize or NonClientRegionKind.Maximize or NonClientRegionKind.Close;

    private void OnPointerEntered(InputNonClientPointerSource sender, NonClientPointerEventArgs e)
    {
        Track(e);
        SetHovered(e.RegionKind);
    }

    private void OnPointerMoved(InputNonClientPointerSource sender, NonClientPointerEventArgs e)
    {
        Track(e);
        SetHovered(e.RegionKind);
        if (Hovered is not null)
        {
            CaptionPointerMoved?.Invoke(PointerPosition);
        }
    }

    private void OnPointerExited(InputNonClientPointerSource sender, NonClientPointerEventArgs e)
    {
        Track(e);
        if (Hovered == e.RegionKind || !IsCaptionButton(e.RegionKind))
        {
            SetHovered(null);
        }
    }

    private void OnPointerPressed(InputNonClientPointerSource sender, NonClientPointerEventArgs e)
    {
        Track(e, press: true);
        if (IsCaptionButton(e.RegionKind))
        {
            IsPressed = true;
            if (e.PointerDeviceType == PointerDeviceType.Mouse)
            {
                HeldKind = e.RegionKind;
                StartHeldPoll();
            }

            SetHovered(e.RegionKind, force: true);
        }
    }

    private void OnPointerReleased(InputNonClientPointerSource sender, NonClientPointerEventArgs e)
    {
        Track(e, press: true);
        if (IsPressed || HeldKind is not null)
        {
            EndHold();
            SetHovered(IsCaptionButton(e.RegionKind) ? e.RegionKind : null, force: true);
        }
    }

    private void StartHeldPoll()
    {
        if (_heldPoll is null)
        {
            var dispatcher = _dispatcher ?? DispatcherQueue.GetForCurrentThread();
            if (dispatcher is null)
            {
                return;
            }

            _heldPoll = dispatcher.CreateTimer();
            _heldPoll.IsRepeating = true;
            _heldPoll.Interval = TimeSpan.FromMilliseconds(16);
            _heldPoll.Tick += OnHeldPoll;
        }

        _heldPoll.Start();
    }

    private void OnHeldPoll(DispatcherQueueTimer sender, object args)
    {
        if (HeldKind is null || IsPrimaryButtonDown())
        {
            return;
        }

        EndHold();
        SetHovered(Hovered, force: true);
    }

    private void EndHold()
    {
        HeldKind = null;
        IsPressed = false;
        _heldPoll?.Stop();
    }

    // GetAsyncKeyState reads the physical buttons, so with the buttons swapped the primary one is
    // the right.
    private static bool IsPrimaryButtonDown()
    {
        var button = GetSystemMetrics(SmSwapButton) != 0 ? VkRButton : VkLButton;
        return (GetAsyncKeyState(button) & 0x8000) != 0;
    }

    // The event reports physical client pixels; the tooltip layer works in DIPs.
    private void Track(NonClientPointerEventArgs e, bool press = false)
    {
        var scale = _xamlRoot?.RasterizationScale is > 0 and var s ? s : 1.0;
        PointerPosition = new Point(e.Point.X / scale, e.Point.Y / scale);
        PointerActivity?.Invoke(PointerPosition, press);
    }

    private void SetHovered(NonClientRegionKind? kind, bool force = false)
    {
        var next = kind is { } k && IsCaptionButton(k) ? kind : null;
        if (next == Hovered && !force)
        {
            return;
        }

        Hovered = next;
        if (HeldKind is { } held)
        {
            IsPressed = next == held;
        }
        else if (next is null)
        {
            IsPressed = false;
        }

        CaptionButtonStateChanged?.Invoke(Hovered, IsPressed);
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
