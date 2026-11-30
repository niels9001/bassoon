namespace Bassoon;

internal sealed partial class QuickplayPage
{
    /// <summary>
    /// The strip's pan and the pointer that steers it. Both are made once, on the page's first
    /// render, which also places the strip for where the pointer is. A resize sends the strip
    /// straight to its new rest for the last pointer place; a change in the strip's width glides
    /// it there. Each visit to the page places it afresh for wherever the pointer is then.
    /// </summary>
    private (QuickplayPan Pan, QuickplayPointer Pointer) UsePan(double width, double height, double stripWidth)
    {
        var scale = UseContext(BassoonContexts.Pixels).Scale;
        var reduced = UseContext(BassoonContexts.ReducedMotion);
        var window = UseWindow();
        var panRef = UseRef<QuickplayPan?>(null);
        var pointerRef = UseRef<QuickplayPointer?>(null);
        var pan = panRef.Current ??= new QuickplayPan();
        var pointer = pointerRef.Current ??= new QuickplayPointer(pan);
        pointer.Width = width;
        pointer.Height = height;
        pointer.StripWidth = stripWidth;
        pointer.ReducedMotion = reduced;

        // Placing doesn't notify, so it is safe during render, and the first frame is already right.
        if (width > 0 && !pan.Placed)
        {
            pointer.Load(PageLoadX(window, scale));
            pan.Place(BassoonQuickplay.RestLeftFor(width, stripWidth, pan.Fraction));
        }

        UseEffect(
            () =>
            {
                if (pan.Placed)
                {
                    pointer.Jump();
                }
            },
            width);
        UseEffect(
            () =>
            {
                if (pan.Placed)
                {
                    pointer.Glide(!reduced);
                }
            },
            stripWidth);
        UseEffect(() => () => pan.Dispose());
        UseNavigationLifecycle(
            onNavigatedTo: _ =>
            {
                pan.Visible = true;
                pointer.Load(PageLoadX(window, scale));
                pointer.Jump();
            },
            onNavigatedFrom: _ => pan.Visible = false);
        return (pan, pointer);
    }

    /// <summary>
    /// The pointer's x across the window as the page loads, wherever the pointer is, even outside
    /// the window. A capture takes it from the command line or goes without.
    /// </summary>
    private static double? PageLoadX(ReactorWindow? window, double scale)
    {
        var options = FidelityOptions.Current;
        if (options.EffectivePointerX is { } x)
        {
            return x;
        }

        if (options.IgnorePointer || window?.AppWindow is not { } appWindow)
        {
            return null;
        }

        return CursorPosition.InClient(appWindow, scale)?.X;
    }
}
