namespace Bassoon;

/// <summary>
/// The size of the window's content in DIPs, published by the shell. A component reads it
/// with <c>UseExternalStore(client.Subscribe, () =&gt; client.Size)</c>, so a resize re-renders
/// only the components that read it. UI thread only.
/// </summary>
internal sealed class ClientArea
{
    /// <summary>What a component sees with no shell above it: the reference size, never updated.</summary>
    public static readonly ClientArea Detached = new(BassoonMetrics.ReferenceWidth, BassoonMetrics.ReferenceHeight);

    private Action? _changed;

    public ClientArea(double width, double height) => Size = (width, height);

    public (double Width, double Height) Size { get; private set; }

    public Action Subscribe(Action onChanged)
    {
        _changed += onChanged;
        return () => _changed -= onChanged;
    }

    public void Update(double width, double height)
    {
        if (Size == (width, height))
        {
            return;
        }

        Size = (width, height);
        _changed?.Invoke();
    }
}
