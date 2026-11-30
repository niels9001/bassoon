using System.Text.Json;
using Microsoft.UI.Dispatching;

namespace Bassoon;

/// <summary>
/// Loads the music library off the UI thread and publishes each version of it on the UI thread.
/// The Music folder comes first; when it has no songs, the demo library shows instead. A watcher
/// on the Music folder rescans it a moment after its files stop changing, so songs added or
/// removed while the app runs show up on their own.
/// </summary>
/// <remarks>
/// A newer load always wins: whatever an older load publishes after a newer one started is
/// dropped. A folder that can't be read for a while (a network or removable drive) keeps the
/// library that is on screen. Members are called on the UI thread, except the watcher's event
/// handlers.
/// </remarks>
internal sealed class LibraryService : IDisposable
{
    /// <summary>How long the Music folder has to be quiet before a rescan, so a big copy is read once.</summary>
    private static readonly TimeSpan RescanDelay = TimeSpan.FromSeconds(2);

    /// <summary>The largest change buffer a watcher can have, so a big copy rarely overflows it.</summary>
    private const int WatcherBuffer = 64 * 1024;

    private readonly DispatcherQueue _dispatcher;
    private readonly string _root;
    private CancellationTokenSource? _load;
    private FileSystemWatcher? _watcher;
    private System.Threading.Timer? _rescan;
    private int _generation;
    private bool _loading;
    private bool _rescanPending;
    private bool _disposed;

    /// <param name="root">The folder to scan, normally <see cref="MusicFolderScanner.Root"/>.</param>
    public LibraryService(DispatcherQueue dispatcher, string root)
    {
        _dispatcher = dispatcher;
        _root = root;
    }

    /// <summary>The last library published on the UI thread.</summary>
    public MusicLibrary Current { get; private set; } = MusicLibrary.Empty;

    /// <summary>Raised on the UI thread when <see cref="Current"/> changes.</summary>
    public event Action<MusicLibrary>? Changed;

    /// <summary>
    /// Starts a load. <paramref name="demoOnly"/> skips the Music folder, so captures always
    /// see the same library.
    /// </summary>
    public void Load(bool demoOnly)
    {
        if (_disposed)
        {
            return;
        }

        _load?.Cancel();
        _load?.Dispose();
        var cancel = new CancellationTokenSource();
        _load = cancel;
        var generation = ++_generation;
        var gate = FidelityGate.Begin();
        _loading = true;
        _rescanPending = false;

        // Watching starts before the folder is listed, so a song added while a long first scan
        // runs is read by the rescan that follows it.
        if (!demoOnly)
        {
            Watch();
        }

        var showing = Current.Source;
        _ = Task.Run(() => LoadCoreAsync(generation, demoOnly, showing, gate, cancel.Token), CancellationToken.None);
    }

    public void Dispose()
    {
        _disposed = true;
        _load?.Cancel();
        _load?.Dispose();
        _load = null;
        _watcher?.Dispose();
        _watcher = null;
        _rescan?.Dispose();
        _rescan = null;
    }

    /// <param name="showing">Where the library on screen when the load started came from.</param>
    private async Task LoadCoreAsync(int generation, bool demoOnly, MusicLibrarySource showing, IDisposable gate, CancellationToken cancel)
    {
        // The first publish carries the capture gate to the UI thread, which lets go of it once
        // that library is on screen.
        IDisposable? pending = gate;
        void Post(MusicLibrary library)
        {
            var handed = Interlocked.Exchange(ref pending, null);
            if (!_dispatcher.TryEnqueue(() => Publish(generation, library, handed)))
            {
                handed?.Dispose();
            }
        }

        try
        {
            if (!demoOnly)
            {
                // A rescan of the Music folder library that is on screen doesn't show the saved
                // index again, and publishes nothing when no file changed.
                var result = await MusicFolderScanner.ScanAsync(_root, Post, showIndex: showing != MusicLibrarySource.MusicFolder, cancel)
                    .ConfigureAwait(false);

                // The folder's songs are on screen; or the folder can't be read right now and
                // whatever shows stays; or the folder is empty and the demo already shows.
                if (result == ScanResult.Found
                    || (result == ScanResult.Unavailable && showing != MusicLibrarySource.None)
                    || (result == ScanResult.Empty && showing == MusicLibrarySource.Demo))
                {
                    return;
                }
            }

            cancel.ThrowIfCancellationRequested();
            Post(LoadDemo());
        }
        catch (OperationCanceledException)
        {
            // A newer load took over.
        }
        finally
        {
            Interlocked.Exchange(ref pending, null)?.Dispose();
            _dispatcher.TryEnqueue(() => Finished(generation));
        }
    }

    /// <summary>A load ended. Changes the watcher saw while it ran are read now.</summary>
    private void Finished(int generation)
    {
        if (_disposed || generation != _generation)
        {
            return;
        }

        _loading = false;
        if (_rescanPending)
        {
            Load(demoOnly: false);
        }
    }

    private static MusicLibrary LoadDemo()
    {
        try
        {
            return DemoLibrary.Load();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException)
        {
            return MusicLibrary.Empty;
        }
    }

    private void Publish(int generation, MusicLibrary library, IDisposable? gate)
    {
        try
        {
            if (!_disposed && generation == _generation)
            {
                Current = library;
                Changed?.Invoke(library);
            }
        }
        finally
        {
            // Released a tick later, so work started by the render this triggers (image decodes,
            // the mosaic) holds its own gate before this one lets go.
            if (gate is not null && !_dispatcher.TryEnqueue(DispatcherQueuePriority.Low, gate.Dispose))
            {
                gate.Dispose();
            }
        }
    }

    /// <summary>Starts watching the Music folder, even when it has no songs yet.</summary>
    private void Watch()
    {
        if (_disposed || _watcher is not null || string.IsNullOrEmpty(_root) || !Directory.Exists(_root))
        {
            return;
        }

        FileSystemWatcher? watcher = null;
        try
        {
            _rescan ??= new System.Threading.Timer(_ => _dispatcher.TryEnqueue(Rescan), null, Timeout.Infinite, Timeout.Infinite);
            watcher = new FileSystemWatcher(_root)
            {
                IncludeSubdirectories = true,
                InternalBufferSize = WatcherBuffer,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            watcher.Created += OnFolderChanged;
            watcher.Deleted += OnFolderChanged;
            watcher.Changed += OnFolderChanged;
            watcher.Renamed += OnFolderChanged;
            watcher.Error += OnWatcherError;
            watcher.EnableRaisingEvents = true;
            _watcher = watcher;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or PlatformNotSupportedException)
        {
            // Without a watcher the library still loads on every start.
            watcher?.Dispose();
        }
    }

    private void OnFolderChanged(object sender, FileSystemEventArgs e) => ScheduleRescan();

    /// <summary>
    /// A full buffer lost some changes: the watcher carries on and a rescan catches up. Any
    /// other error (the folder went away, access to it was lost) ends watching for this run,
    /// rather than retry in a loop; the library on screen stays and the next start watches again.
    /// </summary>
    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        if (e.GetException() is InternalBufferOverflowException)
        {
            ScheduleRescan();
            return;
        }

        _dispatcher.TryEnqueue(() =>
        {
            if (ReferenceEquals(sender, _watcher))
            {
                _watcher.Dispose();
                _watcher = null;
            }
        });
    }

    /// <summary>Each change pushes the rescan back. Called on worker threads.</summary>
    private void ScheduleRescan()
    {
        try
        {
            _rescan?.Change(RescanDelay, Timeout.InfiniteTimeSpan);
        }
        catch (ObjectDisposedException)
        {
            // The service shut down while the change was on its way.
        }
    }

    private void Rescan()
    {
        if (_disposed)
        {
            return;
        }

        if (_loading)
        {
            // The scan that runs keeps its work (it ends by saving the index); the changes are
            // read once it is done.
            _rescanPending = true;
            return;
        }

        Load(demoOnly: false);
    }
}
