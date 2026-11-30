using Microsoft.UI.Dispatching;
using Microsoft.UI.Input;
using Microsoft.UI.Reactor.Navigation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using CoreVirtualKeyStates = Windows.UI.Core.CoreVirtualKeyStates;
using VirtualKey = Windows.System.VirtualKey;
#if DEBUG
using VirtualKeyModifiers = Windows.System.VirtualKeyModifiers;
#endif
using static Microsoft.UI.Reactor.Factories;

namespace Bassoon;

/// <summary>
/// The window: both page backgrounds, the page host and the chrome, with the palette, the
/// motion preference and the non-client regions provided to everything below.
/// </summary>
internal sealed class BassoonShell : Component
{
    public override Element Render()
    {
        var options = FidelityOptions.Current;
        var window = UseWindow();
        var active = UseIsActive();
        var highContrast = UseHighContrast();
        var systemReducedMotion = UseReducedMotion();

        // Basic graphics, for a remote session or a GPU that is slow at effects, turns on reduced
        // motion, which keeps the backgrounds still. A session can turn remote without a word,
        // so the window's activation asks again. A capture ignores the system's animation
        // setting, as it ignores the GPU, unless --reduced-motion asks for it.
        var graphics = UseRef<GraphicsCapability?>(null);
        graphics.Current ??= new GraphicsCapability(options.EffectiveGraphics);
        var basicGraphics = UseExternalStore(graphics.Current.Subscribe, () => graphics.Current.Basic);
        UseEffect(() => graphics.Current!.Refresh(), active);
        UseEffect(() => () => graphics.Current?.Dispose());
        var reducedMotion = options.ReducedMotion || basicGraphics || (systemReducedMotion && !options.Capturing);
        var nav = UseNavigation(options.Page ?? BassoonPage.Quickplay);
        var page = nav.CurrentRoute;
        var nowPlaying = page == BassoonPage.NowPlaying;

        // Now Playing's entry runs from the click that opened it. A launch straight onto Now
        // Playing, or reduced motion, shows it settled.
        var lastPage = UseRef<BassoonPage?>(null);
        var clickAt = UseRef<long?>(null);
        var entryStart = UseRef<long?>(null);
        if (page != lastPage.Current)
        {
            entryStart.Current = nowPlaying && lastPage.Current is not null && !reducedMotion
                ? clickAt.Current ?? MotionClock.Now
                : null;
            clickAt.Current = null;
            lastPage.Current = page;
        }

        // Quickplay and Collection switch with a choreography rather than a cross-fade: a
        // picture of the old page fades out while the new page's parts slide and fade in, each
        // on its own clock from the switch's start. The pivots, Back and the GO TO link all go
        // through it. Every frame is a function of the motion clock, so a sequence capture can
        // step it.
        var (pageSwitch, setPageSwitch) = UseState<PageSwitch?>(null);
        var (switchFade, setSwitchFade) = UseState<PageFadeOutProps?>(null);

        // The switch back to Quickplay doesn't fade the Collection page: a picture of it stays
        // frozen under the dark wash until the wash covers it.
        var (frozenPage, setFrozenPage) = UseState<PageFadeOutProps?>(null);
        var routeHost = UseRef<FrameworkElement?>(null);
        var switching = UseRef(false);

        // Quickplay's content fades out over the outer few DIPs at each side of the window, on
        // the dark page. High contrast draws the page plain.
        var fadeEdges = !highContrast;
        var switchLatest = UseRef<Action<BassoonPage, bool>?>(null);
        switchLatest.Current = SwitchTo;
        var switcher = UseRef<Action<BassoonPage>?>(null);
        switcher.Current ??= target => switchLatest.Current!(target, false);

        async void SwitchTo(BassoonPage target, bool back)
        {
            var from = nav.CurrentRoute;
            if (from == target || switching.Current)
            {
                return;
            }

            if (reducedMotion || !IsSwitch(from, target))
            {
                setPageSwitch(null);
                setSwitchFade(null);
                setFrozenPage(null);
                Go(nav, target, back);
                return;
            }

            switching.Current = true;
            try
            {
                using var busy = FidelityGate.Begin();

                // Leaving Quickplay, the edge overlays go with the page, so the picture carries
                // the edge fade itself.
                var picture = await PageFadeOut.CaptureAsync(routeHost.Current, edgeFade: from == BassoonPage.Quickplay && fadeEdges);
                var start = MotionClock.Now;
                setPageSwitch(new PageSwitch(start, from, target));
                if (target == BassoonPage.Quickplay)
                {
                    // Held at full opacity, then dropped once the wash is opaque. The fade is
                    // one millisecond long, because a zero-length fade has no progress.
                    setSwitchFade(null);
                    setFrozenPage(picture is null ? null : new PageFadeOutProps
                    {
                        Picture = picture,
                        Start = start,
                        FadeFrom = BassoonMotion.ReverseWash.EndMs / 1000,
                        FadeTo = (BassoonMotion.ReverseWash.EndMs + 1) / 1000,
                        OnDone = () => setFrozenPage(null),
                    });
                }
                else
                {
                    setFrozenPage(null);
                    setSwitchFade(picture is null ? null : new PageFadeOutProps
                    {
                        Picture = picture,
                        Start = start,
                        FadeFrom = BassoonMotion.OldContent.StartMs / 1000,
                        FadeTo = BassoonMotion.OldContent.EndMs / 1000,
                        OnDone = () => setSwitchFade(null),
                    });
                }

                Go(nav, target, back);

                // Hold the capture gate until the switch has rendered.
                await Task.Yield();
            }
            finally
            {
                switching.Current = false;
            }
        }

        // Back runs the switch too when it lands on the other of the two pages.
        bool Back()
        {
            if (!nav.CanGoBack)
            {
                return false;
            }

            var target = nav.BackStack[^1];
            if (IsSwitch(nav.CurrentRoute, target))
            {
                switchLatest.Current!(target, true);
                return true;
            }

            return nav.GoBack();
        }

        // The app opens on Quickplay, so a page picked on the command line opens as if reached
        // from there: Back is live, as it would be. --back puts Collection behind Quickplay.
        UseEffect(() =>
        {
            if (options.Page is { } start && start != BassoonPage.Quickplay)
            {
                nav.SetState(new NavigationState<BassoonPage>([BassoonPage.Quickplay], start, []));
            }
            else if (options.Back)
            {
                nav.SetState(new NavigationState<BassoonPage>([BassoonPage.Collection], BassoonPage.Quickplay, []));
            }
        });

        // Collection is white; Quickplay and Now Playing are dark.
        var mood = options.Mood ?? (page == BassoonPage.Collection ? BassoonMood.White : BassoonMood.Dark);
        var (regions, setRegions) = UseState<NonClientRegions?>(null);

        // Effects run before this component's own elements are mounted, so the root arrives
        // through state and the effects that need it run on the render after.
        var (root, setRoot) = UseState<FrameworkElement?>(null);

        // The grid the content renders on and its size come from the content's own XAML root,
        // which --scale sets apart from the window's DPI. Until the root has one, the window's
        // DPI stands in.
        var dpi = UseDpi();
        var (rootScale, setRootScale) = UseState(0.0);
        var pixels = rootScale > 0 ? new PixelSnap(rootScale) : options.Scale is { } scale ? new PixelSnap(scale) : PixelSnap.FromDpi(dpi);
        var client = UseRef<ClientArea?>(null);
        client.Current ??= new ClientArea(options.ClientWidth, options.ClientHeight);

        UseEffect(() =>
        {
            if (root is null)
            {
                return () => { };
            }

            var area = client.Current!;
            XamlRoot? xamlRoot = null;
            Windows.Foundation.TypedEventHandler<XamlRoot, XamlRootChangedEventArgs>? rootChanged = null;

            void Read()
            {
                if (xamlRoot is null && root.XamlRoot is { } current)
                {
                    xamlRoot = current;
                    xamlRoot.Changed += rootChanged;
                }

                if (xamlRoot is not null)
                {
                    setRootScale(xamlRoot.RasterizationScale);
                }

                if (root.ActualWidth > 0 && root.ActualHeight > 0)
                {
                    area.Update(root.ActualWidth, root.ActualHeight);
                }
            }

            rootChanged = (_, _) => Read();
            SizeChangedEventHandler sizeChanged = (_, _) => Read();
            root.SizeChanged += sizeChanged;
            Read();
            return () =>
            {
                root.SizeChanged -= sizeChanged;
                if (xamlRoot is not null)
                {
                    xamlRoot.Changed -= rootChanged;
                }
            };
        }, root);

        // A start-up capture declares no regions, so the caption buttons can't report a hover.
        UseEffect(() =>
        {
            if (window?.AppWindow is not { } appWindow || options.IgnorePointer)
            {
                return () => { };
            }

            var created = new NonClientRegions(appWindow, BassoonMetrics.DragBandHeight);
            setRegions(created);
            return created.Dispose;
        }, window);

        // Every position in Theme/ was measured on a client area of the reference size.
        UseEffect(() =>
        {
            if (window is null || root is null)
            {
                return () => { };
            }

            return WindowFrame.FitClientSize(window, root, options.ClientWidth, options.ClientHeight);
        }, window, root);

#if DEBUG
        var debugCommands = UseMemo(() => new[]
        {
            new Command
            {
                Label = "Capture window",
                Accelerator = Accelerator(VirtualKey.F11, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift),
                Execute = () => _ = FidelityCapture.TryCaptureAsync(root, FidelityCapture.DefaultPath()),
            },
        }, root);

        UseEffect(() =>
        {
            if (options.CapturePath is { } path && root is not null)
            {
                _ = CaptureAtStartupAsync(root, path, options);
            }
        }, root);
#endif

        // Back from anywhere in the window: the Back key, Alt+Left and the mouse's back button.
        // Handled events count too, since every button marks its pointer presses handled. The
        // same handlers record whether the last input was a key or a pointer, so a focus
        // outline only shows once the keyboard is in use.
        UseEffect(() =>
        {
            if (root is null)
            {
                return () => { };
            }

            KeyEventHandler keyDown = (_, e) =>
            {
                KeyboardFocus.LastInputWasKeyboard = true;
                var altLeft = e.Key == VirtualKey.Left
                    && InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);
                if (e.Key == VirtualKey.GoBack || altLeft)
                {
                    e.Handled = Back();
                }
            };
            PointerEventHandler pointerPressed = (_, e) =>
            {
                KeyboardFocus.LastInputWasKeyboard = false;
                if (e.GetCurrentPoint(root).Properties.IsXButton1Pressed)
                {
                    e.Handled = Back();
                }
            };

            root.AddHandler(UIElement.KeyDownEvent, keyDown, true);
            root.AddHandler(UIElement.PointerPressedEvent, pointerPressed, true);
            return () =>
            {
                root.RemoveHandler(UIElement.KeyDownEvent, keyDown);
                root.RemoveHandler(UIElement.PointerPressedEvent, pointerPressed);
            };
        }, root, nav);

        // Now Playing hides its controls five seconds after they show, and every input that
        // counts restarts the wait: a move of more than a couple of DIPs from where the last
        // counted one ended, a press, a release, the wheel or a key. Moves over the caption
        // buttons and the drag band reach only the non-client regions, so they report too. When
        // the wait runs out with the pointer on a control that holds the chrome, nothing fades
        // and the wait starts again. The queue button shows and hides the queue on its own clock,
        // under the controls' hide. Both are functions of the motion clock, so a stepped clock
        // lands every frame exactly. A capture never hides on its own; --no-chrome shows the
        // controls already hidden.
        var hold = UseRef<ChromeHold?>(null);
        hold.Current ??= new ChromeHold();
        var hide = UseRef<AutoHide?>(null);
        hide.Current ??= new AutoHide();
        var queue = UseRef<QueueToggle?>(null);
        queue.Current ??= new QueueToggle();
        var shown = UseRef((Chrome: ChromeOpacity.Shown, Queue: (Box: 1.0, Contents: 1.0)));
        var (_, bumpChrome) = UseReducer(0);

        // Only effects and handlers call this, never the render itself.
        void RefreshChrome()
        {
            var now = MotionClock.Now;
            hide.Current!.Advance(now);
            queue.Current!.Advance(now);
            var next = (Chrome: hide.Current.Evaluate(now), Queue: queue.Current.Evaluate(now));
            if (next != shown.Current)
            {
                shown.Current = next;
                bumpChrome(static n => n + 1);
            }
        }

        // Read where the cursor is when the wait runs out, rather than where the last event left
        // it: the pointer can leave through a caption button without the page hearing it.
        bool PointerHoldsChrome()
        {
            if (options.IgnorePointer || root is null || window?.AppWindow is not { } appWindow
                || CursorPosition.InClient(appWindow, root.XamlRoot?.RasterizationScale ?? 1) is not { } at)
            {
                return false;
            }

            return hold.Current!.Contains(root, new Windows.Foundation.Point(at.X, at.Y));
        }

        void ToggleQueue()
        {
            queue.Current!.Toggle(MotionClock.Now);
            RefreshChrome();

            // A show starts from nothing, so the opacities may not change yet; the button's look does.
            bumpChrome(static n => n + 1);
        }

        UseEffect(() =>
        {
            hide.Current!.Reset(entryStart.Current ?? MotionClock.Now, timed: nowPlaying && !options.IgnorePointer);
            queue.Current!.Reset();
            if (nowPlaying && options.NoChrome)
            {
                hide.Current.SetHidden();
            }

            RefreshChrome();
            if (!nowPlaying)
            {
                return () => { };
            }

            void Tick()
            {
                var now = MotionClock.Now;
                if (hide.Current!.Due(now))
                {
                    if (PointerHoldsChrome())
                    {
                        hide.Current.Rearm();
                    }
                    else
                    {
                        hide.Current.HideAt(hide.Current.Deadline ?? now);
                    }
                }

                RefreshChrome();
            }

            return Ticker.Start(BassoonMotion.Ms(16), Tick);
        }, nowPlaying, root);

        UseEffect(() =>
        {
            if (!nowPlaying || options.IgnorePointer || root is null)
            {
                return () => { };
            }

            Windows.Foundation.Point? anchor = null;
            if (window?.AppWindow is { } appWindow
                && CursorPosition.InClient(appWindow, root.XamlRoot?.RasterizationScale ?? 1) is { } start)
            {
                anchor = new Windows.Foundation.Point(start.X, start.Y);
            }

            void Count()
            {
                hide.Current!.Input(MotionClock.Now);
                RefreshChrome();
            }

            void Moved(Windows.Foundation.Point at)
            {
                if (anchor is { } from
                    && Math.Abs(at.X - from.X) <= BassoonNowPlaying.HideMoveThreshold
                    && Math.Abs(at.Y - from.Y) <= BassoonNowPlaying.HideMoveThreshold)
                {
                    return;
                }

                anchor = at;
                Count();
            }

            PointerEventHandler moved = (_, e) => Moved(e.GetCurrentPoint(root).Position);
            PointerEventHandler counted = (_, _) => Count();
            KeyEventHandler key = (_, _) => Count();
            Action<Windows.Foundation.Point, bool> region = (at, press) =>
            {
                if (press)
                {
                    Count();
                }
                else
                {
                    Moved(at);
                }
            };

            root.AddHandler(UIElement.PointerMovedEvent, moved, true);
            root.AddHandler(UIElement.PointerPressedEvent, counted, true);
            root.AddHandler(UIElement.PointerReleasedEvent, counted, true);
            root.AddHandler(UIElement.PointerWheelChangedEvent, counted, true);
            root.AddHandler(UIElement.KeyDownEvent, key, true);
            if (regions is not null)
            {
                regions.PointerActivity += region;
            }

            return () =>
            {
                root.RemoveHandler(UIElement.PointerMovedEvent, moved);
                root.RemoveHandler(UIElement.PointerPressedEvent, counted);
                root.RemoveHandler(UIElement.PointerReleasedEvent, counted);
                root.RemoveHandler(UIElement.PointerWheelChangedEvent, counted);
                root.RemoveHandler(UIElement.KeyDownEvent, key);
                if (regions is not null)
                {
                    regions.PointerActivity -= region;
                }
            };
        }, nowPlaying, root, regions);

        // Back, HELP, the caption glyphs, the bar and the bottom glow go quickly; the queue's
        // songs go at once; the queue box and the scrim take a second.
        var chromeShown = nowPlaying ? shown.Current.Chrome : ChromeOpacity.Shown;
        var controlsOpacity = chromeShown.Fast;
        var queueBox = chromeShown.Box * shown.Current.Queue.Box;
        var queueContents = chromeShown.Contents * shown.Current.Queue.Contents;
        var queueOpen = queue.Current!.Open;

        var tips = UseRef<BassoonTooltipService?>(null);
        tips.Current ??= new BassoonTooltipService(DispatcherQueue.GetForCurrentThread());

        // An open menu closes when the window loses activation or the page changes under it. A
        // capture may run in a window that never had activation, so it keeps the menu open.
        var menus = UseRef<BassoonMenuService?>(null);
        menus.Current ??= new BassoonMenuService();
        UseEffect(() =>
        {
            if (!active && !options.Capturing)
            {
                menus.Current!.Close(restoreFocus: false);
            }
        }, active);
        UseEffect(() => menus.Current!.Close(restoreFocus: false), page);

        // The Music folder, or the demo library when it has no songs. Fixture and capture runs
        // use the demo, so every capture shows the same library, unless --music names a folder.
        var (library, setLibrary) = UseState(MusicLibrary.Empty);
        var libraryNow = UseRef(library);
        libraryNow.Current = library;
        UseEffect(() =>
        {
            var service = new LibraryService(DispatcherQueue.GetForCurrentThread(), options.MusicFolder ?? MusicFolderScanner.Root);
            service.Changed += setLibrary;
            service.Load(options.DemoLibraryOnly);
            return () =>
            {
                service.Changed -= setLibrary;
                service.Dispose();
            };
        });

        // One player for the app's lifetime. It hears about each library so --playing can pin
        // its song once that song exists.
        var engine = UseRef<PlaybackEngine?>(null);
        engine.Current ??= PlaybackEngine.Create(DispatcherQueue.GetForCurrentThread(), options);
        UseEffect(() => () => engine.Current?.Dispose());
        UseEffect(() => engine.Current!.SetLibrary(library), library);

        // When the queue runs out on Now Playing, the app goes back to the page it came from.
        var playbackState = UseExternalStore(engine.Current.Subscribe, () => engine.Current.Snapshot.State);
        UseEffect(() =>
        {
            if (playbackState == PlaybackState.Ended && nav.CurrentRoute == BassoonPage.NowPlaying && nav.CanGoBack)
            {
                nav.GoBack();
            }
        }, playbackState);

        // The page runs to the window edge; high contrast keeps the system border.
        UseEffect(() =>
        {
            if (window?.AppWindow is { } appWindow)
            {
                WindowFrame.SetSystemBorderVisible(appWindow, highContrast);
            }
        }, window, highContrast);

        var palette = BassoonPalette.For(mood, highContrast);
        var white = BassoonPalette.For(BassoonMood.White, highContrast);
        var dark = BassoonPalette.For(BassoonMood.Dark, highContrast);

        // Now Playing opens over pictures of the page it came from, which fade out while the
        // mosaic builds. They're taken before anything changes, so they show the page as it was
        // at the click.
        var pagesHost = UseRef<FrameworkElement?>(null);
        var glowHost = UseRef<FrameworkElement?>(null);
        var (fadeOut, setFadeOut) = UseState<PageFadeOutProps?>(null);
        var openLatest = UseRef<Action<Action?>?>(null);
        openLatest.Current = OpenNowPlaying;
        var opener = UseRef<Action<Action?>?>(null);
        opener.Current ??= then => openLatest.Current!(then);

#if DEBUG
        UseEffect(() =>
        {
            if (options.CaptureSeqDir is { } dir && options.CapturePath is null && root is not null)
            {
                _ = CaptureSequenceAsync(root, dir, options, FireTrigger);
            }
            else if (options.Trigger is not null && options.CapturePath is null && root is not null)
            {
                _ = FireLiveTriggerAsync(root, options, FireTrigger);
            }
        }, root);

        // The sequence capture's triggers act as the pointer would. They read only refs, so they
        // act on the state at the time they fire. Now Playing opens on the newest album, the
        // large tile on Quickplay, shown as playing without being heard.
        void FireTrigger(string trigger)
        {
            switch (trigger)
            {
                case "pivot:collection":
                    switcher.Current!(BassoonPage.Collection);
                    break;
                case "pivot:quickplay":
                    switcher.Current!(BassoonPage.Quickplay);
                    break;
                case "nowplaying" when libraryNow.Current.AlbumsByDateAdded is [var album, ..]:
                    opener.Current!(() => engine.Current!.Simulate(album.Tracks, 0));
                    break;

                // The wait runs out at t = 0 and a move that counts comes 0.23 s into the hide,
                // so the controls turn round partway.
                case "autohide":
                    {
                        var now = MotionClock.Now;
                        hide.Current!.HideAt(now);
                        hide.Current.ScriptInput(now + MotionClock.Ticks(0.23));
                        RefreshChrome();
                        break;
                    }

                // The queue button released at t = 0, over a showing queue or a hidden one.
                case "queue-hide":
                    ToggleQueue();
                    break;
                case "queue-show":
                    queue.Current!.SetClosed();
                    ToggleQueue();
                    break;

                // A song ends and the next one on the same album starts at t = 0. The prepare
                // step, run before the clock stops, puts the first of the two on.
                case "prepare:trackchange" when TwoSongAlbum() is { } album:
                    engine.Current!.Simulate(album.Tracks, 0);
                    break;
                case "trackchange" when TwoSongAlbum() is { } album:
                    engine.Current!.Simulate(album.Tracks, 1);
                    break;
            }
        }

        Album? TwoSongAlbum()
        {
            var library = libraryNow.Current;
            return library.FindAlbum(DemoLibrary.DefaultAlbumId) is { Tracks.Count: >= 2 } demo
                ? demo
                : library.AlbumsByDateAdded.FirstOrDefault(static album => album.Tracks.Count >= 2);
        }
#endif

        async void OpenNowPlaying(Action? then)
        {
            if (nav.CurrentRoute == BassoonPage.NowPlaying)
            {
                then?.Invoke();
                return;
            }

            using var busy = FidelityGate.Begin();
            var exit = reducedMotion ? null : await CaptureExitAsync();

            // The clock starts once the pictures are ready, so their first frame is the page as
            // it was.
            var start = MotionClock.Now;
            then?.Invoke();
            clickAt.Current = start;
            setFadeOut(exit is null ? null : exit with { Start = start, OnDone = () => setFadeOut(null) });
            Open(nav, BassoonPage.NowPlaying);

            // Hold the capture gate until the switch has rendered.
            await Task.Yield();
        }

        // Any page but Quickplay goes as one picture over its own colour.
        async Task<PageFadeOutProps?> CaptureExitAsync()
        {
            if (nav.CurrentRoute == BassoonPage.Quickplay && mood == BassoonMood.Dark && await CaptureQuickplayExitAsync() is { } layered)
            {
                return layered;
            }

            var pageColour = palette.Page;
            var picture = await PageFadeOut.CaptureAsync(pagesHost.Current);
            return picture is null ? null : new PageFadeOutProps
            {
                Picture = picture,
                Page = pageColour,
                Start = 0,
                FadeFrom = BassoonNowPlaying.ExitContentFrom,
                FadeTo = BassoonNowPlaying.ExitContentTo,
            };
        }

        // Quickplay goes in three pictures on their own curves, glow first, over the page colour
        // the mosaic draws until its plate is in: the glow, the content, and the grey headings
        // apart from the rest. The window's edge fade is baked into each one, because the edge
        // overlays go with the page.
        async Task<PageFadeOutProps?> CaptureQuickplayExitAsync()
        {
            var glowShot = await PageFadeOut.CapturePixelsAsync(glowHost.Current);
            if (await PageFadeOut.CapturePixelsAsync(routeHost.Current) is not { } all)
            {
                return null;
            }

            (byte[] Pixels, int Width, int Height, double Scale)? bare;
            using (QuickplayHeadings.Hide())
            {
                bare = await PageFadeOut.CapturePixelsAsync(routeHost.Current);
            }

            if (bare is not { } content || content.Width != all.Width || content.Height != all.Height)
            {
                return null;
            }

            // The headings sit on bare page, so they're what the first picture has over the second.
            var headings = new byte[all.Pixels.Length];
            for (var i = 0; i < headings.Length; i++)
            {
                headings[i] = (byte)Math.Max(0, all.Pixels[i] - content.Pixels[i]);
            }

            var fades = new List<FadeLayer>(3);
            if (glowShot is { } shot && shot.Width == all.Width && shot.Height == all.Height)
            {
                fades.Add(new FadeLayer(Picture(shot.Pixels), BassoonNowPlaying.ExitGlow, BassoonNowPlaying.ExitSeconds));
            }

            fades.Add(new FadeLayer(Picture(content.Pixels), BassoonNowPlaying.ExitContent, BassoonNowPlaying.ExitContentTo));
            fades.Add(new FadeLayer(Picture(headings), BassoonNowPlaying.ExitHeadings, BassoonNowPlaying.ExitHeadingsSeconds));
            return new PageFadeOutProps { Start = 0, Layers = fades };

            Microsoft.UI.Xaml.Media.ImageSource Picture(byte[] pixels)
            {
                if (fadeEdges)
                {
                    PageFadeOut.FadeEdges(pixels, all.Width, all.Height, all.Scale);
                }

                return Bitmaps.FromBgra(pixels, all.Width, all.Height);
            }
        }

        // The dark page fades over the white one, so a mood change is a cross-fade. A switch
        // between the two pages starts it on the switch's clock; any other mood change starts it
        // when it renders.
        var wash = UseRef<(BassoonMood Mood, long? Start)?>(null);
        var washedSwitch = UseRef<PageSwitch?>(null);
        if (wash.Current is not { } washing)
        {
            wash.Current = (mood, null);
        }
        else if (washing.Mood != mood)
        {
            long washStart;
            if (pageSwitch is { } current && current.To == page && !ReferenceEquals(current, washedSwitch.Current))
            {
                washStart = current.Start;
                washedSwitch.Current = current;
            }
            else
            {
                washStart = MotionClock.Now;
            }

            wash.Current = (mood, washStart);
        }

        // The switch back to Quickplay washes on its own, faster curve.
        var washFade = pageSwitch is { To: BassoonPage.Quickplay } reverse && reverse.Start == wash.Current.Value.Start
            ? BassoonMotion.ReverseWash
            : BassoonMotion.MoodWash;
        var darkTarget = mood == BassoonMood.Dark ? 1.0 : 0.0;
        double DarkWeight(double t) => SwitchMotion.Lerp(1 - darkTarget, darkTarget, reducedMotion
            ? Math.Clamp(t / BassoonMotion.ReducedMs, 0, 1)
            : SwitchMotion.Progress(washFade, t));
        var washEndMs = reducedMotion ? BassoonMotion.ReducedMs : washFade.EndMs;
        var backgrounds = Grid([GridSize.Star()], [GridSize.Star()],
            [
                Rectangle().Paint(BassoonBrushes.Solid(white.Page)).WithKey("white"),
                frozenPage is null ? null : Component<PageFadeOut, PageFadeOutProps>(frozenPage).WithKey("frozen"),
                Component<Clocked, ClockedProps>(new ClockedProps
                {
                    Start = wash.Current.Value.Start,
                    EndMs = washEndMs,
                    Content = t => Rectangle()
                        .Paint(BassoonBrushes.Solid(dark.Page))
                        .Opacity(DarkWeight(t)),
                }).WithKey("dark"),
            ])
            .IsHitTestVisible(false)
            .AccessibilityHidden();

        // Quickplay's glow belongs to the window, not the strip, so the shell draws it under the
        // pages. It stays mounted, because its bitmap takes a while to build. Leaving Quickplay,
        // it has no clock of its own and goes as the wash goes; coming back, it has its own,
        // slower curve.
        var (clientWidth, clientHeight) = UseExternalStore(client.Current.Subscribe, () => client.Current.Size);
        Element? glow = null;
        if (dark.ShowGlow && (options.Mood ?? BassoonMood.Dark) == BassoonMood.Dark)
        {
            var glowSwitch = pageSwitch is { } s && s.To == page && IsSwitch(s.From, s.To) ? s : null;
            glow = Component<Clocked, ClockedProps>(new ClockedProps
            {
                Start = glowSwitch?.Start,
                EndMs = Math.Max(BassoonMotion.MoodWash.EndMs, BassoonMotion.ReverseGlow.EndMs),
                Content = t => Border(Component<QuickplayGlow, QuickplayGlowProps>(new QuickplayGlowProps
                    {
                        Width = clientWidth,
                        Height = clientHeight,
                        Scale = pixels.Scale,
                        Page = dark.Page,
                    }))
                    .OnMount(element => glowHost.Current = element)
                    .OnUnmount(element =>
                    {
                        if (glowHost.Current == element)
                        {
                            glowHost.Current = null;
                        }
                    })
                    .Opacity(glowSwitch is null
                        ? page == BassoonPage.Quickplay ? 1 : 0
                        : glowSwitch.To == BassoonPage.Quickplay
                            ? SwitchMotion.Progress(BassoonMotion.ReverseGlow, t)
                            : 1 - SwitchMotion.Progress(BassoonMotion.MoodWash, t)),
            }).WithKey("glow");
        }

        // Quickplay's content fades out over the outer few DIPs at each side. The fade belongs to
        // the window, not the strip, so content sliding in darkens under it; it's drawn in the
        // colour of the page under it, which changes during a wash.
        Element? edges = null;
        if (page == BassoonPage.Quickplay && fadeEdges)
        {
            edges = Component<Clocked, ClockedProps>(new ClockedProps
            {
                Start = wash.Current.Value.Start,
                EndMs = washEndMs,
                Content = t =>
                {
                    var color = BassoonColors.Ink(dark.Page, white.Page, DarkWeight(t));
                    return Grid([GridSize.Star()], [GridSize.Star()],
                        [
                            QuickplayPage.EdgeFade(BassoonBrushes.EdgeFade(color, left: true), HorizontalAlignment.Left).WithKey("left"),
                            QuickplayPage.EdgeFade(BassoonBrushes.EdgeFade(color, left: false), HorizontalAlignment.Right).WithKey("right"),
                        ])
                        .IsHitTestVisible(false)
                        .AccessibilityHidden();
                },
            }).WithKey("edges");
        }

        // A page switch is no single transition: the new page's rows and items each slide and
        // fade in on their own clock, so the host only swaps them. Pages take no props, so a
        // cached page is never stale.
        var pages = Grid([GridSize.Star()], [GridSize.Star()],
            [
                glow,
                Border(NavigationHost(nav, route => Border(PageFor(route))) with
                    {
                        Transition = NavigationTransition.None,
                        CacheMode = NavigationCacheMode.Enabled,
                    })
                    .OnMount(element => routeHost.Current = element)
                    .WithKey("routes"),
                edges,
            ]);

        var chrome = Component<BassoonChrome, BassoonChromeProps>(new BassoonChromeProps
            {
                CanGoBack = nav.CanGoBack,
                OnBack = () => Back(),
                Active = options.DrawActive(active),
                ForceMaximized = options.Maximized,
                NowPlaying = nowPlaying,
                ControlsOpacity = controlsOpacity,
                ShowSearch = page != BassoonPage.Quickplay,
                HoverChrome = options.HoverChrome,
                PressChrome = options.PressChrome,
                HideChrome = options.HideChrome,
                Pointer = options.Pointer,
            });

        var chromeLayer = Layer(chrome, 1, "chrome");

        var tooltip = Component<BassoonTooltipLayer>();

        // Tree order is tab and reading order: chrome, pivots, page. ZIndex sets which layer
        // draws on top, so the chrome stays above both.
        var layers = new List<Element>(8)
        {
            Layer(backgrounds, -2, "backgrounds"),
            chromeLayer,
        };
        if (!nowPlaying)
        {
            // The old page's picture draws under the pivots, which change at t0.
            if (switchFade is not null)
            {
                layers.Add(Layer(Component<PageFadeOut, PageFadeOutProps>(switchFade), 0, "switch-fade"));
            }

            layers.Add(Layer(BassoonPivots.TopPivots(page, target => switcher.Current!(target), palette, pixels), 0, "pivots"));
        }

        layers.Add(Layer(pages, -1, "pages").OnMount(element => pagesHost.Current = element));

        // The glow and the bar draw over the page and over the chrome's window edges, so the glow
        // tints the bottom edge; the bar's own controls stay clear of the edges and the grip. In
        // Now Playing the glow also draws over the scrim and the queue, and fades with the bar.
        // The one keyed layer serves both, so the bars keep moving through the switch.
        var glowLayer = Layer(Component<BottomGlow, BottomGlowProps>(new BottomGlowProps
            {
                Still = nowPlaying && controlsOpacity <= 0,
            }), 1, "glow")
            .Opacity(controlsOpacity);
        if (!nowPlaying)
        {
            layers.Add(glowLayer);
            layers.Add(Layer(Component<BassoonBar, BassoonBarProps>(new BassoonBarProps
                {
                    Page = page,
                    Mood = mood,
                    OnNowPlaying = () => opener.Current!(null),
                    ForcedTooltip = options.Tooltip,
                }), 1, "bar"));
        }
        else
        {
            if (fadeOut is not null)
            {
                layers.Add(Layer(Component<PageFadeOut, PageFadeOutProps>(fadeOut), 0, "fade-out"));
            }

            // Over the picture and under the queue and the bar: a dark ramp up from the bottom
            // edge that keeps the bar's white text readable. At 125 % the ramp's rounded top plus
            // its height lands a hair past the bottom edge as floats, so the layer keeps to the
            // window.
            layers.Add(Layer(
                Rectangle()
                    .Paint(BassoonBrushes.Scrim)
                    .Height(BassoonNowPlaying.ScrimHeight)
                    .VAlign(VerticalAlignment.Bottom)
                    .IsHitTestVisible(false)
                    .AccessibilityHidden(),
                0,
                "scrim")
                .ClipTo(clientWidth > 0 && clientHeight > 0 ? new Windows.Foundation.Rect(0, 0, clientWidth, clientHeight) : null)
                .Opacity(chromeShown.Scrim));

            // The queue stays mounted while it's open, so showing the controls again doesn't
            // rebuild it.
            if (queueOpen || queueBox > 0 || queueContents > 0)
            {
                layers.Add(Layer(Component<QueueOverlay, QueueOverlayProps>(new QueueOverlayProps
                    {
                        BoxOpacity = queueBox,
                        ContentOpacity = queueContents,
                        EntryStart = entryStart.Current,
                    }), 0, "queue"));
            }

            layers.Add(glowLayer);
            layers.Add(Layer(Component<BassoonBar, BassoonBarProps>(new BassoonBarProps
                {
                    Page = page,
                    Mood = mood,
                    NowPlaying = true,
                    QueueOpen = queueOpen,
                    OnToggleQueue = ToggleQueue,
                    OnClose = () =>
                    {
                        if (nav.CanGoBack)
                        {
                            nav.GoBack();
                        }
                    },
                    ForcedTooltip = options.Tooltip,
                }), 1, "bar").Opacity(controlsOpacity));
        }

        layers.Add(Layer(Component<BassoonMenuLayer>(), 2, "menu"));
        layers.Add(Layer(tooltip, 2, "tooltip"));
#if DEBUG
        if (options.CheckSpacing)
        {
            layers.Add(Layer(Component<SpacingCheck>(), 3, "spacing-check"));
        }
#endif

        // The transparent fill lets the root hear the pointer over parts of the page that take
        // no input, such as the Now Playing picture, so a move there shows the controls.
        Element shell = Grid([GridSize.Star()], [GridSize.Star()], [.. layers])
            .Bg(BassoonColors.Transparent)
            .IsHitTestVisible(!options.IgnorePointer)
            .OnMount(element => setRoot(element))
            .Provide(BassoonContexts.Palette, palette)
            .Provide(BassoonContexts.ReducedMotion, reducedMotion)
            .Provide(NonClientRegions.Context, regions)
            .Provide(ChromeHold.Context, hold.Current)
            .Provide(BassoonTooltipService.Context, tips.Current)
            .Provide(BassoonMenuService.Context, menus.Current)
            .Provide(BassoonContexts.Library, library)
            .Provide(BassoonContexts.Pixels, pixels)
            .Provide(BassoonContexts.Client, client.Current)
            .Provide(BassoonContexts.Playback, engine.Current)
            .Provide(BassoonContexts.NowPlayingEntry, new NowPlayingEntry(entryStart.Current, nowPlaying))
            .Provide(BassoonContexts.OpenNowPlaying, opener.Current)
            .Provide(BassoonContexts.PageSwitch, pageSwitch)
            .Provide(BassoonContexts.SwitchPage, switcher.Current!);

#if DEBUG
        shell = CommandHost(debugCommands, shell);
#endif
        return shell;
    }

    private static Element PageFor(BassoonPage page) => page switch
    {
        BassoonPage.Collection => Component<CollectionPage>(),
        BassoonPage.NowPlaying => Component<NowPlayingPage>(),
        _ => Component<QuickplayPage>(),
    };

    private static void Open(NavigationHandle<BassoonPage> nav, BassoonPage page)
    {
        if (nav.CurrentRoute != page)
        {
            nav.Navigate(page);
        }
    }

    private static void Go(NavigationHandle<BassoonPage> nav, BassoonPage target, bool back)
    {
        if (back)
        {
            nav.GoBack();
        }
        else
        {
            Open(nav, target);
        }
    }

    /// <summary>True for the two pages that switch with the choreography rather than at once.</summary>
    private static bool IsSwitch(BassoonPage from, BassoonPage to)
        => from != to
        && from is BassoonPage.Quickplay or BassoonPage.Collection
        && to is BassoonPage.Quickplay or BassoonPage.Collection;

    private static BorderElement Layer(Element content, int z, string key)
        => Border(content)
            .Set(border => Microsoft.UI.Xaml.Controls.Canvas.SetZIndex(border, z))
            .WithKey(key);

#if DEBUG
    private static async Task CaptureAtStartupAsync(FrameworkElement content, string path, FidelityOptions options)
    {
        // Wait for the client fit to land, then give start-up motion time to finish.
        if (await WaitForClientSizeAsync(content, options))
        {
            await Task.Delay(options.CaptureDelayMs);
            await FidelityGate.WaitIdleAsync(TimeSpan.FromSeconds(10));
            if (!await FidelityCapture.TryCaptureAsync(content, path))
            {
                Environment.ExitCode = 1;
            }

            FidelityCapture.DumpBaselines(content);
        }

        if (options.ExitAfterCapture)
        {
            Application.Current.Exit();
        }
    }

    /// <summary>
    /// Writes <c>--capture-seq</c>: once the window has settled, stops the motion clock, fires the
    /// trigger at t = 0 and writes one frame per step, each with the clock set to exactly its time.
    /// </summary>
    private static async Task CaptureSequenceAsync(FrameworkElement content, string dir, FidelityOptions options, Action<string> fire)
    {
        var expected = options.Trigger switch
        {
            "pivot:quickplay" => BassoonPage.Collection,
            "autohide" or "queue-hide" or "queue-show" or "trackchange" => BassoonPage.NowPlaying,
            _ => BassoonPage.Quickplay,
        };
        if (options.Trigger is not { } trigger)
        {
            Console.Error.WriteLine("sequence skipped: --capture-seq needs --trigger pivot:collection, pivot:quickplay, nowplaying, autohide, queue-hide, queue-show or trackchange");
            Environment.ExitCode = 1;
        }
        else if ((options.Page ?? BassoonPage.Quickplay) != expected)
        {
            Console.Error.WriteLine(FormattableString.Invariant(
                $"sequence skipped: --trigger {trigger} starts on --page {expected.ToString().ToLowerInvariant()}"));
            Environment.ExitCode = 1;
        }
        else if (await WaitForClientSizeAsync(content, options))
        {
            await Task.Delay(options.CaptureDelayMs);
            await FidelityGate.WaitIdleAsync(TimeSpan.FromSeconds(10));
            await PrepareAsync(content, trigger, fire);
            Directory.CreateDirectory(dir);
            var target = ClipToWindow(content);

            // From here the motion clock moves only when a frame sets it, so frame n shows every
            // animation at exactly n · step after the trigger, however long the frame takes.
            MotionClock.Freeze();
            fire(trigger);
            await SettleAsync(content);

            var count = (int)Math.Floor((options.SeqTo / options.SeqStep) + 1e-9) + 1;
            var frames = new System.Text.StringBuilder("index,t_ms\n");
            for (var n = 0; n < count; n++)
            {
                var seconds = n * options.SeqStep;
                MotionClock.SetElapsed(seconds);
                await SettleAsync(content);
                if (!await FidelityCapture.TryCaptureAsync(target, Path.Combine(dir, FormattableString.Invariant($"{n:0000}.png"))))
                {
                    Environment.ExitCode = 1;
                    break;
                }

                frames.Append(FormattableString.Invariant($"{n},{seconds * 1000:0.###}\n"));
            }

            await File.WriteAllTextAsync(Path.Combine(dir, "frames.csv"), frames.ToString());
            if (trigger == "nowplaying")
            {
                var tiles = new System.Text.StringBuilder("col,row,size,ts_ms\n");
                foreach (var (column, row, span, start) in MosaicAnimator.LastSchedule)
                {
                    tiles.Append(FormattableString.Invariant($"{column},{row},{span},{start:0.###}\n"));
                }

                await File.WriteAllTextAsync(Path.Combine(dir, "tiles.csv"), tiles.ToString());
            }
        }

        if (options.ExitAfterCapture)
        {
            Application.Current.Exit();
        }
    }

    // --trigger without --capture-seq fires the trigger once on the live clock, so the motion
    // can be watched at full speed.
    private static async Task FireLiveTriggerAsync(FrameworkElement content, FidelityOptions options, Action<string> fire)
    {
        if (await WaitForClientSizeAsync(content, options))
        {
            await Task.Delay(options.CaptureDelayMs);
            await FidelityGate.WaitIdleAsync(TimeSpan.FromSeconds(10));
            await PrepareAsync(content, options.Trigger!, fire);
            fire(options.Trigger!);
        }
    }

    // Some triggers need a state to start from, such as a song to change from. Their prepare
    // step runs on the live clock and plays out in full, so t = 0 starts from a page at rest.
    private static async Task PrepareAsync(FrameworkElement content, string trigger, Action<string> fire)
    {
        if (trigger != "trackchange")
        {
            return;
        }

        fire("prepare:" + trigger);
        await SettleAsync(content);
        await Task.Delay(TimeSpan.FromSeconds(BassoonNowPlaying.ChangeSeconds + 0.3));
        await FidelityGate.WaitIdleAsync(TimeSpan.FromSeconds(10));
    }

    // A render copy spans everything its element draws, and it applies clips only from the
    // element's children down. The switch slides pages past the window's edges, which the window
    // hides, so the shell is clipped to the window and its parent, which sees only the clipped
    // shell, is rendered instead. The shell stays mounted for the whole run, so the clip never
    // travels to another element through the control pool.
    private static FrameworkElement ClipToWindow(FrameworkElement content)
    {
        content.Clip = new Microsoft.UI.Xaml.Media.RectangleGeometry
        {
            Rect = new Windows.Foundation.Rect(0, 0, content.ActualWidth, content.ActualHeight),
        };
        return Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(content) is FrameworkElement parent
            && parent.ActualWidth == content.ActualWidth
            && parent.ActualHeight == content.ActualHeight
                ? parent
                : content;
    }

    // Lets the renders, layout passes and image decodes the last step started run to the end:
    // a few turns of the dispatcher below normal priority, then the capture gate's idle check.
    private static async Task SettleAsync(FrameworkElement content)
    {
        var queue = content.DispatcherQueue;
        for (var i = 0; i < 4; i++)
        {
            var turned = new TaskCompletionSource();
            if (!queue.TryEnqueue(DispatcherQueuePriority.Low, () => turned.SetResult()))
            {
                break;
            }

            await turned.Task;
        }

        await FidelityGate.WaitIdleAsync(TimeSpan.FromSeconds(10));
    }

    // A capture at the wrong size would diff as a layout change, so when the client fit doesn't
    // land this reports the size, fails the run and returns false.
    private static async Task<bool> WaitForClientSizeAsync(FrameworkElement content, FidelityOptions options)
    {
        for (var i = 0; i < 100 && !HasClientSize(content, options); i++)
        {
            await Task.Delay(50);
        }

        if (HasClientSize(content, options))
        {
            return true;
        }

        var scale = content.XamlRoot?.RasterizationScale ?? 1;
        Console.Error.WriteLine(FormattableString.Invariant(
            $"capture skipped: the client is {content.ActualWidth * scale:0}x{content.ActualHeight * scale:0} px, expected {options.ClientWidth * scale:0}x{options.ClientHeight * scale:0}"));
        Environment.ExitCode = 1;
        return false;
    }

    private static bool HasClientSize(FrameworkElement content, FidelityOptions options)
    {
        var scale = content.XamlRoot?.RasterizationScale ?? 1;
        return Math.Round(content.ActualWidth * scale) == Math.Round(options.ClientWidth * scale)
            && Math.Round(content.ActualHeight * scale) == Math.Round(options.ClientHeight * scale);
    }
#endif
}
