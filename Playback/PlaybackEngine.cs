using Microsoft.UI.Dispatching;
using Windows.Media;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Bassoon;

/// <summary>
/// The app's one music player: a queue, a <see cref="MediaPlayer"/> and the system media
/// controls, published as <see cref="PlaybackSnapshot"/>s.
/// </summary>
/// <remarks>
/// <para>
/// Components read it with <c>UseExternalStore(engine.Subscribe, () => engine.Snapshot)</c>
/// and call its commands. The snapshot only changes on the UI thread: media events arrive on
/// worker threads and are posted back to the dispatcher first.
/// </para>
/// <para>
/// The system media controls are driven by hand (the player's command manager is off), so the
/// keyboard media keys and the Windows media flyout follow this queue, not the player's.
/// </para>
/// </remarks>
internal sealed class PlaybackEngine : IDisposable
{
    /// <summary>An engine with no dispatcher. It never plays; it stands in outside the shell.</summary>
    public static readonly PlaybackEngine Detached = new(null, new FidelityOptions());

    private readonly DispatcherQueue? _dispatcher;
    private readonly (string TrackId, double Seconds, double? Length)? _pin;
    private readonly bool _muted;
    private readonly IReadOnlyList<string> _seedHistory;
    private readonly IReadOnlyList<QuickplayPin> _seedPins;
    private MusicLibrary? _library;
    private string? _autoplay;
    private Action? _changed;
    private MediaPlayer? _player;
    private DispatcherQueueTimer? _hintTimer;
    private int[] _order = [];
    private int _generation;
    private bool _opened;
    private bool _pinApplied;
    private bool _historySeeded;
    private bool _pinsSeeded;
    private bool _disposed;

    // Remembering between runs (SavedState). Only a plain run remembers.
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1);
    private readonly bool _remember;
    private SavedState? _pendingRestore;
    private DispatcherQueueTimer? _saveTimer;

    // A song remembered from the last run isn't opened until it plays: _resumeAt is where it
    // opens. _resumeTicks hands that position to the player's open event, on a worker thread
    // (-1 when there is none), and _openingFrom keeps it while the song opens.
    private TimeSpan? _resumeAt;
    private long _resumeTicks = -1;
    private TimeSpan _openingFrom;

    private PlaybackEngine(DispatcherQueue? dispatcher, FidelityOptions options)
    {
        _dispatcher = dispatcher;
        _pin = options.Playing;
        _muted = options.Mute;
        _autoplay = options.Autoplay;
        _seedHistory = options.History ?? [];
        _seedPins = options.Pins ?? [];

        // The settings, history and pins come back at once; the queue once a library holds its song.
        _remember = dispatcher is not null && SavedState.Enabled;
        if (_remember)
        {
            var saved = SavedState.Startup;
            Snapshot = Snapshot with
            {
                Volume = Math.Clamp(saved.Volume, 0, 100),
                Shuffle = saved.Shuffle,
                Repeat = saved.Repeat,
                History = [.. saved.History.Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.Ordinal).Take(SavedState.HistoryLimit)],
                QuickplayPins = Sanitise(saved.Pins ?? []),
            };
            _pendingRestore = saved.Queue.Count > 0 ? saved : null;
        }
    }

    /// <summary>
    /// Creates the shell's engine. <c>--playing</c> pins it to one song and position,
    /// <c>--mute</c> silences it, <c>--autoplay</c> starts a song once the library loads,
    /// <c>--history</c> starts it with albums already played and <c>--pins</c> with items
    /// already pinned to Quickplay.
    /// </summary>
    public static PlaybackEngine Create(DispatcherQueue dispatcher, FidelityOptions options) => new(dispatcher, options);

    public PlaybackSnapshot Snapshot { get; private set; } = PlaybackSnapshot.None;

    // A pinned engine is a capture fixture: it ignores everything that would move it.
    private bool Locked => _pin is not null || _dispatcher is null || _disposed;

    public Action Subscribe(Action onChanged)
    {
        _changed += onChanged;
        return () => _changed -= onChanged;
    }

    /// <summary>
    /// Seeds the <c>--history</c> albums and <c>--pins</c> items, then applies the
    /// <c>--playing</c> pin, or starts the <c>--autoplay</c> song, once the library holding its
    /// song has loaded. A pinned song is not heard; it only shows as playing, and it isn't added
    /// to the history.
    /// </summary>
    public void SetLibrary(MusicLibrary library)
    {
        _library = library;
        if (_pendingRestore is { } saved && Snapshot.Track is null)
        {
            Restore(saved, library);
        }

        if (!_historySeeded && _dispatcher is not null && _seedHistory.Count > 0)
        {
            var seeded = _seedHistory.Where(id => library.FindAlbum(id) is not null).Distinct(StringComparer.Ordinal).ToArray();
            if (seeded.Length > 0)
            {
                _historySeeded = true;
                Publish(Snapshot with { History = seeded });
            }
        }

        if (!_pinsSeeded && _dispatcher is not null && _seedPins.Count > 0)
        {
            var seeded = Sanitise(_seedPins.Where(pin => Resolves(library, pin)));
            if (seeded.Count > 0)
            {
                _pinsSeeded = true;
                Publish(Snapshot with { QuickplayPins = seeded });
            }
        }

        if (_autoplay is { } id && _pin is null && library.FindTrack(id) is { } next)
        {
            _autoplay = null;
            PlayNow(next.Album.Tracks, IndexOf(next.Album.Tracks, next));
            return;
        }

        if (_pinApplied || _pin is not { } pin || library.FindTrack(pin.TrackId) is not { } track)
        {
            return;
        }

        _pinApplied = true;
        var queue = track.Album.Tracks;
        var index = IndexOf(queue, track);
        var duration = pin.Length is { } seconds ? TimeSpan.FromSeconds(seconds) : track.Duration;
        var position = TimeSpan.FromSeconds(pin.Seconds);
        _order = Identity(queue.Count);
        Publish(Snapshot with
        {
            Track = track,
            Queue = queue,
            Index = index,
            State = PlaybackState.Playing,
            Pinned = true,
            Position = position < duration ? position : duration,
            Duration = duration,
        });
    }

    /// <summary>Replaces the queue with <paramref name="queue"/> and plays the song at <paramref name="index"/>.</summary>
    public void PlayNow(IReadOnlyList<Track> queue, int index)
    {
        if (Locked || queue.Count == 0)
        {
            return;
        }

        var start = Math.Clamp(index, 0, queue.Count - 1);
        if (Start(queue, start))
        {
            Reorder(start);
        }
    }

    /// <summary>
    /// Adds <paramref name="tracks"/> to the end of the queue. With shuffle on, each lands at a
    /// random place among the songs still to come. When nothing is playing or paused, they
    /// become the queue and start playing instead.
    /// </summary>
    public void Enqueue(IReadOnlyList<Track> tracks)
    {
        if (Locked || tracks.Count == 0)
        {
            return;
        }

        var snapshot = Snapshot;
        if (snapshot.Track is null || snapshot.State is PlaybackState.Idle or PlaybackState.Stopped or PlaybackState.Ended)
        {
            PlayNow(tracks, 0);
            return;
        }

        var count = snapshot.Queue.Count;
        var order = _order.Length == count ? new List<int>(_order) : [.. Identity(count)];
        var at = order.IndexOf(snapshot.Index);
        for (var i = 0; i < tracks.Count; i++)
        {
            if (snapshot.Shuffle && at >= 0)
            {
                order.Insert(Random.Shared.Next(at + 1, order.Count + 1), count + i);
            }
            else
            {
                order.Add(count + i);
            }
        }

        _order = [.. order];
        Publish(snapshot with { Queue = [.. snapshot.Queue, .. tracks] });
    }

    /// <summary>How many items Quickplay's pins column holds.</summary>
    public const int MaxPins = 6;

    /// <summary>Whether <paramref name="pin"/> is pinned to Quickplay.</summary>
    public bool IsPinned(QuickplayPin pin) => Snapshot.QuickplayPins.Contains(pin);

    /// <summary>
    /// Whether one more item fits in the pins column. A pin whose item left the library
    /// doesn't count; it is dropped the next time something is pinned.
    /// </summary>
    public bool CanPin => Snapshot.QuickplayPins.Count(Resolves) < MaxPins;

    /// <summary>Pins <paramref name="pin"/> to Quickplay, first in the pins column.</summary>
    public void Pin(QuickplayPin pin)
    {
        if (_dispatcher is null || _disposed || IsPinned(pin) || !CanPin)
        {
            return;
        }

        Publish(Snapshot with { QuickplayPins = [pin, .. Snapshot.QuickplayPins.Where(Resolves)] });
    }

    /// <summary>Takes <paramref name="pin"/> off Quickplay.</summary>
    public void Unpin(QuickplayPin pin)
    {
        if (_dispatcher is null || _disposed || !IsPinned(pin))
        {
            return;
        }

        Publish(Snapshot with { QuickplayPins = [.. Snapshot.QuickplayPins.Where(p => p != pin)] });
    }

    // Whether the pinned item is in the library. Without a library yet, every pin counts.
    private bool Resolves(QuickplayPin pin) => _library is not { } library || Resolves(library, pin);

    private static bool Resolves(MusicLibrary library, QuickplayPin pin) => pin.Kind switch
    {
        QuickplayPinKind.Album => library.FindAlbum(pin.Id) is not null,
        QuickplayPinKind.Artist => library.FindArtist(pin.Id) is not null,
        _ => library.FindTrack(pin.Id) is not null,
    };

    // Pins read from a file or the command line: no empty ids or unknown kinds, no repeats, at
    // most the column's worth.
    private static List<QuickplayPin> Sanitise(IEnumerable<QuickplayPin?> pins) =>
        [.. pins.OfType<QuickplayPin>()
            .Where(pin => !string.IsNullOrEmpty(pin.Id) && Enum.IsDefined(pin.Kind))
            .Distinct()
            .Take(MaxPins)];

    /// <summary>
    /// Shows the song at <paramref name="index"/> as playing from its start on the motion clock,
    /// without opening it, so nothing is heard and the run doesn't depend on fetched audio. A
    /// sequence capture uses it to open Now Playing the same way every time.
    /// </summary>
    public void Simulate(IReadOnlyList<Track> queue, int index)
    {
        if (Locked || queue.Count == 0)
        {
            return;
        }

        var start = Math.Clamp(index, 0, queue.Count - 1);
        var now = MotionClock.Now;
        _generation++;
        _pendingRestore = null;
        _resumeAt = null;
        _order = Identity(queue.Count);
        Publish(Snapshot with
        {
            Track = queue[start],
            Queue = queue,
            Index = start,
            State = PlaybackState.Playing,
            Pinned = false,
            Position = TimeSpan.Zero,
            PositionStamp = now,
            Duration = queue[start].Duration,
            TrackStarted = now,
            OpeningStarted = now,
            FadeFrom = null,
            Hint = PlaybackHint.None,
        });
    }

    /// <summary>Pauses a song that plays or opens; otherwise plays.</summary>
    public void Toggle()
    {
        if (Snapshot.IsActive)
        {
            Pause();
        }
        else
        {
            Play();
        }
    }

    /// <summary>
    /// Resumes a paused song. A stopped song starts again from the top, and an ended queue
    /// starts again from its first song. A song remembered from the last run opens where it was.
    /// </summary>
    public void Play()
    {
        if (Locked || Snapshot.Track is null)
        {
            return;
        }

        switch (Snapshot.State)
        {
            case PlaybackState.Paused when _resumeAt is { } at:
                Start(Snapshot.Queue, Snapshot.Index, at);
                break;
            case PlaybackState.Stopped:
                Start(Snapshot.Queue, Snapshot.Index);
                break;
            case PlaybackState.Ended:
                Restart();
                break;
            default:
                _player?.Play();
                break;
        }
    }

    public void Pause()
    {
        if (!Locked && Snapshot.IsActive)
        {
            _player?.Pause();
        }
    }

    public void Next()
    {
        if (!Locked && Snapshot.Track is not null && Snapshot.CanNext)
        {
            Advance(+1);
        }
    }

    /// <summary>Goes back a song, or restarts this one once it has played for a few seconds.</summary>
    public void Previous()
    {
        if (Locked || Snapshot.Track is null || !Snapshot.CanPrevious)
        {
            return;
        }

        if (Snapshot.PositionAt(MotionClock.Now) > BassoonMotion.PreviousRestartsAfter)
        {
            Seek(TimeSpan.Zero);
        }
        else
        {
            Advance(-1);
        }
    }

    /// <summary>
    /// Stops the song, as the media keys' Stop does: it stays in the bar at 0:00, and Play
    /// starts it again.
    /// </summary>
    public void Stop()
    {
        if (Locked || Snapshot.Track is null || Snapshot.State is PlaybackState.Idle or PlaybackState.Stopped)
        {
            return;
        }

        ++_generation;
        _opened = false;
        _resumeAt = null;
        if (_player is { } player)
        {
            player.Pause();
            player.Source = null;
            player.SystemMediaTransportControls.PlaybackStatus = MediaPlaybackStatus.Stopped;
        }

        Publish(Snapshot with
        {
            State = PlaybackState.Stopped,
            Position = TimeSpan.Zero,
            PositionStamp = MotionClock.Now,
        });
    }

    public void Seek(TimeSpan position)
    {
        if (Locked || Snapshot.Track is null || !Snapshot.CanNext)
        {
            return;
        }

        var duration = Snapshot.Duration;
        var clamped = position < TimeSpan.Zero ? TimeSpan.Zero : duration > TimeSpan.Zero && position > duration ? duration : position;
        if (_resumeAt is not null)
        {
            // Not opened yet this run: the song opens there when it plays.
            _resumeAt = clamped;
        }
        else if (_player is { } player)
        {
            // A remembered song still opening opens here instead.
            if (Interlocked.Read(ref _resumeTicks) >= 0)
            {
                Interlocked.Exchange(ref _resumeTicks, clamped.Ticks);
            }

            player.PlaybackSession.Position = clamped;
        }
        else
        {
            return;
        }

        Publish(Snapshot with { Position = clamped, PositionStamp = MotionClock.Now });
    }

    public void SetVolume(int volume)
    {
        var clamped = Math.Clamp(volume, 0, 100);
        if (_player is { } player)
        {
            player.Volume = clamped / 100.0;
        }

        Publish(Snapshot with { Volume = clamped });
    }

    public void ToggleShuffle()
    {
        Publish(Snapshot with { Shuffle = !Snapshot.Shuffle });
        Reorder(Snapshot.Index);
    }

    public void ToggleRepeat() => Publish(Snapshot with { Repeat = !Snapshot.Repeat });

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // The last word on what to remember, written before the app exits.
        if (_remember)
        {
            _saveTimer?.Stop();
            SavedState.Write(Remember(), SavedState.NextSequence());
        }

        _disposed = true;
        _hintTimer?.Stop();
        _player?.Dispose();
        _player = null;
        _changed = null;
    }

    private bool Start(IReadOnlyList<Track> queue, int index, TimeSpan? resume = null)
    {
        var track = queue[index];
        if (track.AudioPath is not { } path || !File.Exists(path))
        {
            // Leave whatever is playing alone; the bar says why nothing started.
            ShowHint(MissingHint(track));
            return false;
        }

        var generation = ++_generation;
        var old = Snapshot;
        var now = MotionClock.Now;
        _opened = false;
        _pendingRestore = null;
        _resumeAt = null;
        _openingFrom = resume ?? TimeSpan.Zero;
        Interlocked.Exchange(ref _resumeTicks, resume?.Ticks ?? -1);

        // After the queue ran out the bar keeps the old times, full, until the new song opens.
        // A remembered song keeps its title cycle going, as any paused song does.
        var fromEnd = old.State == PlaybackState.Ended;
        Publish(old with
        {
            Track = track,
            Queue = queue,
            Index = index,
            State = PlaybackState.Loading,
            Pinned = false,
            Position = resume ?? (fromEnd ? old.Position : TimeSpan.Zero),
            PositionStamp = now,
            Duration = fromEnd ? old.Duration : track.Duration,
            TrackStarted = resume is null ? now : old.TrackStarted,
            OpeningStarted = now,
            FadeFrom = resume is not null ? old.FadeFrom : old.Track is null ? null : old.TitleAt(now),
            Hint = PlaybackHint.None,
        });
        _ = LoadAsync(generation, track, path, resume is not null);
        return true;
    }

    /// <summary>
    /// A demo song without its file means the audio hasn't been fetched yet; a Music folder song
    /// without its file was moved or deleted since the last scan.
    /// </summary>
    private static PlaybackHint MissingHint(Track track) =>
        track.AudioPath is not { } path
        || path.StartsWith(DemoLibrary.AudioFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? PlaybackHint.MissingAudio
            : PlaybackHint.CantPlay;

    private async Task LoadAsync(int generation, Track track, string path, bool resuming)
    {
        var file = await TryGetFileAsync(path);
        Post(() =>
        {
            if (generation != _generation)
            {
                return;
            }

            if (file is null)
            {
                Clear();
                ShowHint(MissingHint(track));
                return;
            }

            var player = Player();
            _opened = false;

            // A remembered song plays once it has moved to its position (MediaOpened).
            player.AutoPlay = !resuming;
            player.Source = MediaSource.CreateFromStorageFile(file);
            player.SystemMediaTransportControls.PlaybackStatus = MediaPlaybackStatus.Changing;
            UpdateDisplay(player, track, generation);
        });
    }

    private MediaPlayer Player()
    {
        if (_player is { } existing)
        {
            return existing;
        }

        var player = new MediaPlayer
        {
            AutoPlay = true,
            Volume = Snapshot.Volume / 100.0,
            IsMuted = _muted,
            AudioCategory = MediaPlayerAudioCategory.Media,
        };
        player.CommandManager.IsEnabled = false;
        player.MediaOpened += (sender, _) =>
        {
            // MediaPlayer is agile, so the remembered position goes in here, before any sound.
            var resume = Interlocked.Exchange(ref _resumeTicks, -1);
            if (resume >= 0)
            {
                sender.PlaybackSession.Position = TimeSpan.FromTicks(resume);
                sender.Play();
            }

            Post(OnOpened);
        };
        player.MediaEnded += (_, _) => Post(() => Advance(+1));
        player.MediaFailed += (_, _) => Post(() =>
        {
            Clear();
            ShowHint(PlaybackHint.CantPlay);
        });
        player.PlaybackSession.PlaybackStateChanged += (_, _) => Post(OnSessionChanged);

        var controls = player.SystemMediaTransportControls;
        controls.IsEnabled = true;
        controls.IsPlayEnabled = true;
        controls.IsPauseEnabled = true;
        controls.IsStopEnabled = true;
        controls.IsNextEnabled = Snapshot.CanNext;
        controls.IsPreviousEnabled = Snapshot.CanPrevious;
        controls.ButtonPressed += (_, e) =>
        {
            var button = e.Button;
            Post(() => OnButton(button));
        };

        _player = player;
        return player;
    }

    private void UpdateDisplay(MediaPlayer player, Track track, int generation)
    {
        var updater = player.SystemMediaTransportControls.DisplayUpdater;
        updater.ClearAll();
        updater.Type = MediaPlaybackType.Music;
        updater.MusicProperties.Title = track.Title;
        updater.MusicProperties.Artist = track.Artist.Name;
        updater.MusicProperties.AlbumTitle = track.Album.Title;
        updater.Update();
        if (track.Album.CoverPath is { } cover)
        {
            _ = UpdateThumbnailAsync(updater, cover, generation);
        }
    }

    private async Task UpdateThumbnailAsync(SystemMediaTransportControlsDisplayUpdater updater, string cover, int generation)
    {
        var file = await TryGetFileAsync(cover);
        Post(() =>
        {
            if (file is null || generation != _generation)
            {
                return;
            }

            updater.Thumbnail = RandomAccessStreamReference.CreateFromFile(file);
            updater.Update();
        });
    }

    private void OnOpened()
    {
        // A song stopped while it opened stays stopped.
        if (_player is not { } player || Snapshot.Track is null ||
            Snapshot.State is PlaybackState.Stopped or PlaybackState.Ended)
        {
            return;
        }

        _opened = true;
        var natural = player.PlaybackSession.NaturalDuration;
        var album = Snapshot.Track.Album.Id;
        var history = Snapshot.History;
        if (history.Count == 0 || history[0] != album)
        {
            // The album moves to the front, once.
            history = [album, .. history.Where(id => id != album).Take(SavedState.HistoryLimit - 1)];
        }

        // The clock runs from the player's position (0:00) once the song is open, whatever the
        // bar showed while it opened.
        Publish(Snapshot with
        {
            Duration = natural > TimeSpan.Zero ? natural : Snapshot.Track.Duration,
            History = history,
        });
        Follow(player);
    }

    private void OnSessionChanged()
    {
        // A stopped or ended player keeps quiet until the next song starts, and a song shows as
        // opening until it has opened, whatever the session reports on the way.
        if (_player is { } player && _opened && Snapshot.Track is not null && !Snapshot.Pinned &&
            Snapshot.State is not (PlaybackState.Stopped or PlaybackState.Ended))
        {
            Follow(player);
        }
    }

    // Shows the open song's state and position. Buffering part-way through keeps showing what
    // was shown.
    private void Follow(MediaPlayer player)
    {
        var session = player.PlaybackSession;
        var old = Snapshot;
        var state = session.PlaybackState switch
        {
            MediaPlaybackState.Playing => PlaybackState.Playing,
            MediaPlaybackState.Paused => PlaybackState.Paused,
            _ => old.State,
        };
        Publish(old with
        {
            State = state,
            Position = session.Position,
            PositionStamp = MotionClock.Now,
        });
        player.SystemMediaTransportControls.PlaybackStatus = state switch
        {
            PlaybackState.Playing => MediaPlaybackStatus.Playing,
            PlaybackState.Paused => MediaPlaybackStatus.Paused,
            _ => MediaPlaybackStatus.Changing,
        };
    }

    private void OnButton(SystemMediaTransportControlsButton button)
    {
        switch (button)
        {
            case SystemMediaTransportControlsButton.Play:
                Play();
                break;
            case SystemMediaTransportControlsButton.Pause:
                Pause();
                break;
            case SystemMediaTransportControlsButton.Next:
                Next();
                break;
            case SystemMediaTransportControlsButton.Previous:
                Previous();
                break;
            case SystemMediaTransportControlsButton.Stop:
                Stop();
                break;
        }
    }

    // Moves along the play order, skipping songs that won't start. Past either end it wraps when
    // repeat is on; otherwise the end of the queue ends playback and the start restarts the song.
    private void Advance(int step)
    {
        var snapshot = Snapshot;
        var queue = snapshot.Queue;
        if (snapshot.Track is null || queue.Count == 0)
        {
            return;
        }

        if (_order.Length != queue.Count)
        {
            Reorder(snapshot.Index);
        }

        var at = Array.IndexOf(_order, snapshot.Index);
        for (var tried = 0; tried < _order.Length; tried++)
        {
            at += step;
            if (at < 0 || at >= _order.Length)
            {
                if (!snapshot.Repeat)
                {
                    break;
                }

                at = (at + _order.Length) % _order.Length;
            }

            if (Start(queue, _order[at]))
            {
                return;
            }
        }

        if (step > 0)
        {
            End();
        }
        else
        {
            Seek(TimeSpan.Zero);
        }
    }

    // The play order: the queue as listed, or with shuffle on, the current song first and the
    // rest in a random order, so each song plays once before the queue ends.
    private void Reorder(int current)
    {
        var count = Snapshot.Queue.Count;
        _order = Identity(count);
        if (Snapshot.Shuffle && count >= 2 && current >= 0 && current < count)
        {
            (_order[0], _order[current]) = (_order[current], _order[0]);
            for (var i = count - 1; i > 1; i--)
            {
                var j = 1 + Random.Shared.Next(i);
                (_order[i], _order[j]) = (_order[j], _order[i]);
            }
        }

        // Whether a song comes before this one depends on the order.
        Publish(Snapshot);
    }

    // Starts the queue again from the first song in the play order that will start.
    private void Restart()
    {
        var queue = Snapshot.Queue;
        if (_order.Length != queue.Count)
        {
            Reorder(Snapshot.Index);
        }

        foreach (var index in _order.ToArray())
        {
            if (Start(queue, index))
            {
                return;
            }
        }
    }

    // The queue ran out: the last song stays in the bar at its end, with the play glyph.
    private void End()
    {
        ++_generation;
        _opened = false;
        if (_player is { } player)
        {
            player.Pause();
            player.SystemMediaTransportControls.PlaybackStatus = MediaPlaybackStatus.Stopped;
        }

        Publish(Snapshot with
        {
            State = PlaybackState.Ended,
            Position = Snapshot.Duration,
            PositionStamp = MotionClock.Now,
        });
    }

    // Back to the idle bar, after a song failed to open. The settings and history stay.
    private void Clear()
    {
        ++_generation;
        _opened = false;
        if (_player is { } player)
        {
            player.Pause();
            player.Source = null;
            player.SystemMediaTransportControls.PlaybackStatus = MediaPlaybackStatus.Stopped;
            player.SystemMediaTransportControls.DisplayUpdater.ClearAll();
            player.SystemMediaTransportControls.DisplayUpdater.Update();
        }

        var old = Snapshot;
        _order = [];
        Publish(PlaybackSnapshot.None with
        {
            Volume = old.Volume,
            Shuffle = old.Shuffle,
            Repeat = old.Repeat,
            Hint = old.Hint,
            History = old.History,
            QuickplayPins = old.QuickplayPins,
            PlayClock = old.PlayClockAt(MotionClock.Now),
        });
    }

    private void ShowHint(PlaybackHint hint)
    {
        Publish(Snapshot with { Hint = hint });
        if (_dispatcher is null)
        {
            return;
        }

        if (_hintTimer is null)
        {
            _hintTimer = _dispatcher.CreateTimer();
            _hintTimer.IsRepeating = false;
            _hintTimer.Tick += (_, _) => Publish(Snapshot with { Hint = PlaybackHint.None });
        }

        _hintTimer.Stop();
        _hintTimer.Interval = BassoonMotion.PlaybackHintDuration;
        _hintTimer.Start();
    }

    private void Publish(PlaybackSnapshot next)
    {
        if (_disposed)
        {
            return;
        }

        var old = Snapshot;

        // Bank the play clock whenever it starts or stops running, so it picks up where it left off.
        if (next.ClockRuns != old.ClockRuns)
        {
            var now = MotionClock.Now;
            next = next with { PlayClock = old.PlayClockAt(now), PlayClockStamp = now };
        }

        var position = Array.IndexOf(_order, next.Index);
        next = next with
        {
            HasPrevious = next.Track is not null && next.Queue.Count > 1 && (next.Repeat || position > 0),
        };
        if (next.Equals(old))
        {
            return;
        }

        Snapshot = next;
        if (_player is { } player && (next.CanNext != old.CanNext || next.CanPrevious != old.CanPrevious))
        {
            var controls = player.SystemMediaTransportControls;
            controls.IsNextEnabled = next.CanNext;
            controls.IsPreviousEnabled = next.CanPrevious;
        }

        if (_remember && Remembered(old, next))
        {
            ScheduleSave();
        }

        _changed?.Invoke();
    }

    private static bool Remembered(PlaybackSnapshot old, PlaybackSnapshot next) =>
        next.Volume != old.Volume || next.Shuffle != old.Shuffle || next.Repeat != old.Repeat ||
        next.State != old.State || next.Index != old.Index || next.Position != old.Position ||
        !ReferenceEquals(next.Track, old.Track) || !ReferenceEquals(next.Queue, old.Queue) ||
        !ReferenceEquals(next.History, old.History) || !ReferenceEquals(next.QuickplayPins, old.QuickplayPins);

    // Saves a second after the last change, so a volume drag writes once.
    private void ScheduleSave()
    {
        if (_dispatcher is null)
        {
            return;
        }

        if (_saveTimer is null)
        {
            _saveTimer = _dispatcher.CreateTimer();
            _saveTimer.IsRepeating = false;
            _saveTimer.Interval = SaveDelay;
            _saveTimer.Tick += (_, _) =>
            {
                var state = Remember();
                var sequence = SavedState.NextSequence();
                _ = Task.Run(() => SavedState.Write(state, sequence));
            };
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    // What the next run picks up. A song that plays or opens comes back paused where it was. A
    // queue still waiting for its library is kept as it was saved.
    private SavedState Remember()
    {
        var snapshot = Snapshot;
        var (queue, index, position, state) = _pendingRestore is { } pending
            ? (pending.Queue, pending.Index, pending.Position, pending.State)
            : snapshot.Track is null || snapshot.State == PlaybackState.Idle
                ? ([], -1, 0, PlaybackState.Paused)
                : (snapshot.Queue.Select(track => track.Id).ToList(),
                    snapshot.Index,
                    (snapshot.State == PlaybackState.Loading ? _openingFrom : snapshot.PositionAt(MotionClock.Now)).TotalSeconds,
                    snapshot.State is PlaybackState.Stopped or PlaybackState.Ended ? snapshot.State : PlaybackState.Paused);
        return new SavedState
        {
            Volume = snapshot.Volume,
            Shuffle = snapshot.Shuffle,
            Repeat = snapshot.Repeat,
            Queue = queue,
            Index = index,
            Position = position,
            State = state,
            History = [.. snapshot.History],
            Pins = [.. snapshot.QuickplayPins],
            Welcome = SavedState.Startup.Welcome,
        };
    }

    // Puts back the last run's queue, paused where it was, once a library holds its song. Until
    // then it keeps waiting: the first library published is often still empty. The player is
    // made at once, so the media keys and the Windows media flyout show the song straight away.
    private void Restore(SavedState saved, MusicLibrary library)
    {
        if (saved.Index < 0 || saved.Index >= saved.Queue.Count ||
            saved.Queue[saved.Index] is not { Length: > 0 } currentId ||
            library.FindTrack(currentId) is not { } track)
        {
            return;
        }

        _pendingRestore = null;
        var queue = new List<Track>(saved.Queue.Count);
        var index = 0;
        for (var i = 0; i < saved.Queue.Count; i++)
        {
            if (i == saved.Index)
            {
                index = queue.Count;
                queue.Add(track);
            }
            else if (saved.Queue[i] is { Length: > 0 } id && library.FindTrack(id) is { } other)
            {
                queue.Add(other);
            }
        }

        var state = saved.State is PlaybackState.Stopped or PlaybackState.Ended ? saved.State : PlaybackState.Paused;
        var duration = track.Duration;
        var seconds = double.IsFinite(saved.Position) ? Math.Max(saved.Position, 0) : 0;
        var position = state switch
        {
            PlaybackState.Stopped => TimeSpan.Zero,
            PlaybackState.Ended => duration,

            // A song saved at its very end comes back from the top.
            _ => TimeSpan.FromSeconds(seconds) is var at && (duration <= TimeSpan.Zero || at < duration) ? at : TimeSpan.Zero,
        };
        _resumeAt = state == PlaybackState.Paused ? position : null;
        var now = MotionClock.Now;
        Publish(Snapshot with
        {
            Track = track,
            Queue = queue,
            Index = index,
            State = state,
            Position = position,
            PositionStamp = now,
            Duration = duration,
            TrackStarted = now,
            OpeningStarted = now,
        });
        Reorder(index);

        var player = Player();
        UpdateDisplay(player, track, _generation);
        player.SystemMediaTransportControls.PlaybackStatus =
            state == PlaybackState.Paused ? MediaPlaybackStatus.Paused : MediaPlaybackStatus.Stopped;
    }

    private void Post(Action action)
    {
        if (_dispatcher is null || _disposed)
        {
            return;
        }

        if (_dispatcher.HasThreadAccess)
        {
            action();
        }
        else
        {
            _dispatcher.TryEnqueue(() =>
            {
                if (!_disposed)
                {
                    action();
                }
            });
        }
    }

    private static async Task<StorageFile?> TryGetFileAsync(string path)
    {
        try
        {
            return await StorageFile.GetFileFromPathAsync(path);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static int IndexOf(IReadOnlyList<Track> queue, Track track)
    {
        for (var i = 0; i < queue.Count; i++)
        {
            if (ReferenceEquals(queue[i], track))
            {
                return i;
            }
        }

        return 0;
    }

    private static int[] Identity(int count)
    {
        var order = new int[count];
        for (var i = 0; i < count; i++)
        {
            order[i] = i;
        }

        return order;
    }
}
