using System.Globalization;

namespace Bassoon;

/// <summary>
/// Command-line switches that start the app in a fixed, repeatable state, so a capture can be
/// compared pixel for pixel with a reference. Only Debug builds read them, apart from --demo,
/// --graphics and --reduced-motion; a Release build otherwise always starts with the defaults.
/// </summary>
/// <remarks>
/// <code>
/// Bassoon.exe --size 1012x693 --mood white --capture shot.png --capture-delay 2500 --exit
/// </code>
/// <list type="table">
/// <item><term>--size WxH</term><description>Client area in DIPs. Defaults to the size every value in Theme/ was measured at.</description></item>
/// <item><term>--page quickplay|collection|nowplaying</term><description>The page to start on. Defaults to Quickplay. Any other page opens with Quickplay behind it, so Back is live.</description></item>
/// <item><term>--back</term><description>Start Quickplay with Collection behind it, so Back is live there too.</description></item>
/// <item><term>--view artists|albums|songs</term><description>The Collection music view to start on. Defaults to Artists.</description></item>
/// <item><term>--mood dark|white</term><description>Force a mood. Defaults to the page's own: white for Collection, dark otherwise.</description></item>
/// <item><term>--capture PATH</term><description>Write a PNG of the window once it has settled. Until then the window ignores the pointer, so nothing shows hovered wherever the pointer rests or moves.</description></item>
/// <item><term>--capture-delay MS</term><description>How long to let start-up motion settle first. Defaults to 2500, which outlasts the slowest page entrance.</description></item>
/// <item><term>--exit</term><description>Close the app after the capture.</description></item>
/// <item><term>--fixture</term><description>Use the demo library and the fixed reference mosaic on Now Playing instead of a generated one.</description></item>
/// <item><term>--demo</term><description>Use the demo library even when the Music folder has songs. Release builds read this switch too. A capture uses the demo library unless --music names a folder.</description></item>
/// <item><term>--graphics auto|full|basic</term><description>Basic graphics, for a remote session or a GPU that is slow at effects, turns on reduced motion. Auto, the default, picks basic in a remote session or where the GPU is slow at effects; a capture's auto means full. Release builds read this switch too.</description></item>
/// <item><term>--reduced-motion</term><description>Collapse the animations to short fades and keep the backgrounds still: no bottom glow, and a Now Playing mosaic that never swaps a cover or moves its wash. The system's animation setting does the same; a capture ignores that setting, so it needs this switch to show reduced motion. Release builds read this switch too.</description></item>
/// <item><term>--music DIR</term><description>Scan DIR instead of the Music folder, for trying a large or unusual library without moving it, even in a capture. The scan's index and covers replace the Music folder's, so the next normal run reads that folder again.</description></item>
/// <item><term>--no-shadows</term><description>Hide the Now Playing album and text shadows, for differential checks.</description></item>
/// <item><term>--no-glyph-glows</term><description>Leave out the glows glyphs cast (the chrome's, the bar's and Now Playing's hover and press glows), so a capture reads a glyph's own edge coverage against --hide's base.</description></item>
/// <item><term>--no-chrome</term><description>Start Now Playing with its controls hidden, as after the auto-hide.</description></item>
/// <item><term>--check-spacing</term><description>Lay out reference strings and report the glyph positions to standard error. With --exit and no --capture, close once reported.</description></item>
/// <item><term>--scale S</term><description>Render at display scale S (for example 1.5) whatever the monitor's own scale, so a 150 % capture doesn't need a 150 % display.</description></item>
/// <item><term>--dump-copies</term><description>With --capture, also write the bitmaps copied for effects (the Now Playing text shadow) next to the capture, and report where they sit.</description></item>
/// <item><term>--dump-baselines</term><description>With --capture, report every text block's left edge and laid baseline in device pixels.</description></item>
/// <item><term>--playing TRACK@SECONDS[/LENGTH]</term><description>Show TRACK (an id such as sunset-grid/2) as playing, frozen at SECONDS. LENGTH, in seconds, stands in for the song's own length. Nothing is heard, so the playing state captures the same way every time.</description></item>
/// <item><term>--mute</term><description>Silence the player, so an automated run that plays songs makes no sound. The volume shown doesn't change.</description></item>
/// <item><term>--autoplay TRACK</term><description>Start TRACK playing for real once the library loads, with its album as the queue, as a double-click would. Pair it with --mute for a silent run.</description></item>
/// <item><term>--history ALBUM[,ALBUM…]</term><description>Start with these albums (ids such as sunset-grid) in Quickplay's history, the last played first, as if they had been played.</description></item>
/// <item><term>--pins KIND:ID[,KIND:ID…]</term><description>Start with these items pinned to Quickplay, the last pinned first. KIND is album, artist or track, so album:sunset-grid or track:sunset-grid/2.</description></item>
/// <item><term>--tooltip previous|play|next|repeat|shuffle|queue|full-screen|close|heart|volume|progress</term><description>Hold that bar button hovered with its tooltip open, placed for a pointer at the button's centre. queue, full-screen and close are Now Playing's own buttons, and heart is its album heart. volume and progress hold Now Playing's slider and progress thumb up; they have no tooltip.</description></item>
/// <item><term>--menu artists|albums|songs|albums-view</term><description>Open that column header's sort menu once the page loads, as a click on its sort link would. albums and songs are the panes of the artists view; albums-view is the header of the albums view.</description></item>
/// <item><term>--pointer-x X</term><description>Place Quickplay as if the pointer were at X DIPs from the window's left edge when the page loads, instead of reading the real pointer.</description></item>
/// <item><term>--no-welcome</term><description>Hide Quickplay's welcome block, as its setting would.</description></item>
/// <item><term>--hover [new:|history:|pins:]N</term><description>Hold Quickplay tile N (0 is the large tile) of the new column, of history or of the pins, hovered whatever the pointer does.</description></item>
/// <item><term>--press [new:|history:|pins:]N</term><description>Hold that tile pressed, as while the mouse button is down on it.</description></item>
/// <item><term>--hover back|mini|min|max|close[,…]</term><description>Hold these chrome buttons hovered, without their tooltips: Back, or the mini player, minimise, maximise and close caption buttons.</description></item>
/// <item><term>--press back|mini|min|max|close[,…]</term><description>Hold these chrome buttons pressed, as while the mouse button is down on them, without their tooltips.</description></item>
/// <item><term>--hide back|mini|min|max|close[,…]</term><description>Leave these chrome buttons out, glows and all, so the capture shows the page under them: the base for measuring a glow.</description></item>
/// <item><term>--pointer X,Y</term><description>Put the pointer at X,Y DIPs from the window's top-left corner: the Back or caption button under it shows hovered, with its tooltip open as after the hover delay. It also places Quickplay as --pointer-x X would, unless --pointer-x is given.</description></item>
/// <item><term>--no-art ALBUM[,ALBUM…]</term><description>Treat these demo albums (ids such as sunset-grid) as having no cover, everywhere.</description></item>
/// <item><term>--inactive</term><description>Draw the window as it looks without activation. A capture otherwise shows the active window, whatever has the focus while it runs.</description></item>
/// <item><term>--maximized</term><description>Draw the chrome as a maximised window has it, with restore in place of maximise and no edge lines or grip, while the window keeps the --size given.</description></item>
/// <item><term>--capture-seq DIR</term><description>Write a frame sequence instead of one capture: once the window has settled, stop the motion clock, fire --trigger at t = 0, then write DIR\NNNN.png for t = n · step up to --to, and DIR\frames.csv (index, t_ms). Uses the same size guard as --capture, and combines with --fixture, --scale, --size, --mood and --page.</description></item>
/// <item><term>--trigger pivot:collection|pivot:quickplay|nowplaying|autohide|queue-hide|queue-show|trackchange</term><description>What the sequence starts at t = 0. The pivots switch from Quickplay to Collection and back (start on --page collection for the reverse). nowplaying opens Now Playing from Quickplay with the newest album's first song shown as playing, unheard, and also writes DIR\tiles.csv (col, row, size, ts_ms). The rest start on --page nowplaying: autohide runs out the controls' wait at t = 0 and counts a pointer move 0.23 s later, so the hide turns round partway; queue-hide and queue-show release the queue button over a showing queue or a hidden one; trackchange shows the first song of a two-song demo album before t = 0 and moves to the second at t = 0, as when a song ends. Without --capture-seq, the trigger fires once on the live clock after the window settles, for watching the motion in real time or recording it.</description></item>
/// <item><term>--to SECONDS</term><description>Where the sequence ends. Defaults to 2.</description></item>
/// <item><term>--step SECONDS</term><description>Time between frames, as a number or a fraction such as 1/60. Defaults to 1/60.</description></item>
/// </list>
/// </remarks>
internal sealed record FidelityOptions
{
    public double ClientWidth { get; init; } = BassoonMetrics.ReferenceWidth;
    public double ClientHeight { get; init; } = BassoonMetrics.ReferenceHeight;
    public BassoonPage? Page { get; init; }
    public bool Back { get; init; }
    public MusicView? View { get; init; }
    public BassoonMood? Mood { get; init; }
    public string? CapturePath { get; init; }
    public int CaptureDelayMs { get; init; } = 2500;
    public bool ExitAfterCapture { get; init; }
    public bool UseFixture { get; init; }
    public bool UseDemo { get; init; }
    public string? MusicFolder { get; init; }
    public bool NoShadows { get; init; }
    public bool NoGlyphGlows { get; init; }
    public bool NoChrome { get; init; }
    public bool CheckSpacing { get; init; }
    public bool DumpCopies { get; init; }
    public bool DumpBaselines { get; init; }
    public double? Scale { get; init; }
    public (string TrackId, double Seconds, double? Length)? Playing { get; init; }
    public bool Mute { get; init; }
    public string? Autoplay { get; init; }
    public IReadOnlyList<string>? History { get; init; }
    public IReadOnlyList<QuickplayPin>? Pins { get; init; }
    public string? Tooltip { get; init; }
    public string? Menu { get; init; }
    public double? PointerX { get; init; }
    public bool NoWelcome { get; init; }
    public (string Column, int Index)? Hover { get; init; }
    public (string Column, int Index)? Press { get; init; }
    public ChromeKey HoverChrome { get; init; }
    public ChromeKey PressChrome { get; init; }
    public ChromeKey HideChrome { get; init; }
    public Windows.Foundation.Point? Pointer { get; init; }
    public IReadOnlyList<string>? NoArt { get; init; }
    public bool Inactive { get; init; }
    public bool Maximized { get; init; }
    public string? CaptureSeqDir { get; init; }
    public string? Trigger { get; init; }
    public double SeqTo { get; init; } = 2;
    public double SeqStep { get; init; } = 1.0 / 60;
    public GraphicsMode Graphics { get; init; }
    public bool ReducedMotion { get; init; }

    /// <summary>Whether this run writes a capture, either one frame or a sequence.</summary>
    public bool Capturing => CapturePath is not null || CaptureSeqDir is not null;

    /// <summary>The graphics mode to run in. A capture doesn't depend on the machine it runs on, so its auto means full.</summary>
    public GraphicsMode EffectiveGraphics => Graphics == GraphicsMode.Auto && Capturing ? GraphicsMode.Full : Graphics;

    /// <summary>
    /// Whether to draw the window as active. A capture is drawn active unless --inactive says
    /// otherwise, so the result doesn't depend on which window has the focus while it runs.
    /// </summary>
    public bool DrawActive(bool active) => !Inactive && (Capturing || active);

    /// <summary>The Quickplay tile in <paramref name="column"/> ("new", "history" or "pins") held lit, if any.</summary>
    public int? LitTile(string column)
        => (Press ?? Hover) is { } tile && tile.Column == column ? tile.Index : null;

    /// <summary>Whether <see cref="LitTile"/> is held pressed rather than hovered.</summary>
    public bool PressedTile(string column) => Press is { } tile && tile.Column == column;

    /// <summary>Where Quickplay reads the pointer at load: --pointer-x, else --pointer's x.</summary>
    public double? EffectivePointerX => PointerX ?? Pointer?.X;

    /// <summary>A start-up capture takes no pointer input, so no hover or tooltip can land in it.</summary>
    public bool IgnorePointer => Capturing;

    public static FidelityOptions Current { get; } =
#if DEBUG
        Parse(Environment.GetCommandLineArgs().Skip(1).ToArray());
#else
        ReleaseOptions(Parse(Environment.GetCommandLineArgs().Skip(1).ToArray()));

    // The switches a user might pass. The rest are for checking the app against its reference.
    private static FidelityOptions ReleaseOptions(FidelityOptions all) => new()
    {
        UseDemo = all.UseDemo,
        Graphics = all.Graphics,
        ReducedMotion = all.ReducedMotion,
    };
#endif

    /// <summary>
    /// Whether to skip the Music folder: captures must always see the same library, unless
    /// --music names the folder to show.
    /// </summary>
    public bool DemoLibraryOnly => MusicFolder is null && (UseDemo || UseFixture || Capturing);

    public static FidelityOptions Parse(IReadOnlyList<string> args)
    {
        var options = new FidelityOptions();
        for (var i = 0; i < args.Count; i++)
        {
            var value = i + 1 < args.Count ? args[i + 1] : null;
            switch (args[i].ToLowerInvariant())
            {
                case "--size" when TryParseSize(value, out var width, out var height):
                    options = options with { ClientWidth = width, ClientHeight = height };
                    i++;
                    break;
                case "--page" when TryParseName<BassoonPage>(value, out var page):
                    options = options with { Page = page };
                    i++;
                    break;
                case "--back":
                    options = options with { Back = true };
                    break;
                case "--view" when TryParseName<MusicView>(value, out var view):
                    options = options with { View = view };
                    i++;
                    break;
                case "--mood" when TryParseName<BassoonMood>(value, out var mood):
                    options = options with { Mood = mood };
                    i++;
                    break;
                case "--capture" when !string.IsNullOrWhiteSpace(value):
                    options = options with { CapturePath = Path.GetFullPath(value) };
                    i++;
                    break;
                case "--capture-delay" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var delay):
                    options = options with { CaptureDelayMs = delay };
                    i++;
                    break;
                case "--exit":
                    options = options with { ExitAfterCapture = true };
                    break;
                case "--demo":
                    options = options with { UseDemo = true };
                    break;
                case "--graphics" when TryParseName<GraphicsMode>(value, out var graphics):
                    options = options with { Graphics = graphics };
                    i++;
                    break;
                case "--reduced-motion":
                    options = options with { ReducedMotion = true };
                    break;
                case "--music" when !string.IsNullOrWhiteSpace(value):
                    options = options with { MusicFolder = Path.GetFullPath(value) };
                    i++;
                    break;
                case "--fixture":
                    options = options with { UseFixture = true };
                    break;
                case "--no-shadows":
                    options = options with { NoShadows = true };
                    break;
                case "--no-glyph-glows":
                    options = options with { NoGlyphGlows = true };
                    break;
                case "--no-chrome":
                    options = options with { NoChrome = true };
                    break;
                case "--check-spacing":
                    options = options with { CheckSpacing = true };
                    break;
                case "--dump-copies":
                    options = options with { DumpCopies = true };
                    break;
                case "--dump-baselines":
                    options = options with { DumpBaselines = true };
                    break;
                case "--scale" when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var scale)
                    && scale is >= 0.5 and <= 4:
                    options = options with { Scale = scale };
                    i++;
                    break;
                case "--playing" when TryParsePlaying(value, out var playing):
                    options = options with { Playing = playing };
                    i++;
                    break;
                case "--mute":
                    options = options with { Mute = true };
                    break;
                case "--autoplay" when !string.IsNullOrWhiteSpace(value):
                    options = options with { Autoplay = value };
                    i++;
                    break;
                case "--history" when !string.IsNullOrWhiteSpace(value):
                    options = options with
                    {
                        History = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
                    };
                    i++;
                    break;
                case "--pins" when TryParsePins(value, out var pins):
                    options = options with { Pins = pins };
                    i++;
                    break;
                case "--tooltip" when value?.ToLowerInvariant() is "previous" or "play" or "next" or "repeat" or "shuffle"
                    or "queue" or "full-screen" or "close" or "heart" or "volume" or "progress":
                    options = options with { Tooltip = value.ToLowerInvariant() };
                    i++;
                    break;
                case "--menu" when value?.ToLowerInvariant() is "artists" or "albums" or "songs" or "albums-view":
                    options = options with { Menu = value.ToLowerInvariant() };
                    i++;
                    break;
                case "--pointer-x" when double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var pointerX)
                    && double.IsFinite(pointerX):
                    options = options with { PointerX = pointerX };
                    i++;
                    break;
                case "--no-welcome":
                    options = options with { NoWelcome = true };
                    break;
                case "--hover" when TryParseChrome(value, out var hoveredChrome):
                    options = options with { HoverChrome = hoveredChrome };
                    i++;
                    break;
                case "--press" when TryParseChrome(value, out var heldChrome):
                    options = options with { PressChrome = heldChrome };
                    i++;
                    break;
                case "--hide" when TryParseChrome(value, out var hiddenChrome):
                    options = options with { HideChrome = hiddenChrome };
                    i++;
                    break;
                case "--hover" when TryParseTile(value, out var hovered):
                    options = options with { Hover = hovered };
                    i++;
                    break;
                case "--press" when TryParseTile(value, out var held):
                    options = options with { Press = held };
                    i++;
                    break;
                case "--pointer" when TryParsePoint(value, out var pointer):
                    options = options with { Pointer = pointer };
                    i++;
                    break;
                case "--no-art" when !string.IsNullOrWhiteSpace(value):
                    options = options with
                    {
                        NoArt = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
                    };
                    i++;
                    break;
                case "--inactive":
                    options = options with { Inactive = true };
                    break;
                case "--maximized":
                    options = options with { Maximized = true };
                    break;
                case "--capture-seq" when !string.IsNullOrWhiteSpace(value):
                    options = options with { CaptureSeqDir = Path.GetFullPath(value) };
                    i++;
                    break;
                case "--trigger" when value?.ToLowerInvariant() is "pivot:collection" or "pivot:quickplay" or "nowplaying"
                    or "autohide" or "queue-hide" or "queue-show" or "trackchange":
                    options = options with { Trigger = value.ToLowerInvariant() };
                    i++;
                    break;
                case "--to" when value is not null && TryParseSeconds(value, out var to):
                    options = options with { SeqTo = to };
                    i++;
                    break;
                case "--step" when TryParseStep(value, out var step):
                    options = options with { SeqStep = step };
                    i++;
                    break;
            }
        }

        return options;
    }

    // By exact name only: Enum.TryParse also takes numbers and comma lists.
    private static bool TryParseName<TEnum>(string? value, out TEnum result)
        where TEnum : struct, Enum
    {
        result = default;
        return Enum.GetNames<TEnum>().Any(name => string.Equals(name, value, StringComparison.OrdinalIgnoreCase))
            && Enum.TryParse(value, ignoreCase: true, out result);
    }

    private static bool TryParseSize(string? value, out double width, out double height)
    {
        width = height = 0;
        var parts = value?.Split('x', 'X');
        return parts is { Length: 2 }
            && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out width)
            && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out height)
            && width > 0
            && height > 0;
    }

    // TRACK@SECONDS[/LENGTH]. Track ids contain '/', so split at the last '@' first.
    private static bool TryParsePlaying(string? value, out (string TrackId, double Seconds, double? Length) playing)
    {
        playing = default;
        var at = value?.LastIndexOf('@') ?? -1;
        if (value is null || at <= 0)
        {
            return false;
        }

        var time = value.AsSpan(at + 1);
        var slash = time.IndexOf('/');
        double? length = null;
        if (slash >= 0)
        {
            if (!TryParseSeconds(time[(slash + 1)..], out var parsed) || parsed <= 0)
            {
                return false;
            }

            length = parsed;
            time = time[..slash];
        }

        if (!TryParseSeconds(time, out var seconds))
        {
            return false;
        }

        playing = (value[..at], seconds, length);
        return true;
    }

    // [new:|history:|pins:]N, where N counts from the large tile.
    private static bool TryParseTile(string? value, out (string Column, int Index) tile)
    {
        tile = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var colon = value.IndexOf(':');
        var column = colon < 0 ? "new" : value[..colon].Trim().ToLowerInvariant();
        if (column is not ("new" or "history" or "pins")
            || !int.TryParse(value.AsSpan(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || index > 5)
        {
            return false;
        }

        tile = (column, index);
        return true;
    }

    // back|mini|min|max|close[,…]. Any other word fails the whole list, so a tile index falls
    // through to TryParseTile.
    private static bool TryParseChrome(string? value, out ChromeKey keys)
    {
        keys = ChromeKey.None;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (var item in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            ChromeKey? key = item.ToLowerInvariant() switch
            {
                "back" => ChromeKey.Back,
                "mini" => ChromeKey.Mini,
                "min" or "minimize" or "minimise" => ChromeKey.Minimize,
                "max" or "maximize" or "maximise" or "restore" => ChromeKey.Maximize,
                "close" => ChromeKey.Close,
                _ => null,
            };
            if (key is not { } known)
            {
                keys = ChromeKey.None;
                return false;
            }

            keys |= known;
        }

        return keys != ChromeKey.None;
    }

    // X,Y in DIPs from the client area's top-left corner.
    private static bool TryParsePoint(string? value, out Windows.Foundation.Point point)
    {
        point = default;
        var parts = value?.Split(',');
        if (parts is not { Length: 2 }
            || !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            || !double.IsFinite(x)
            || !double.IsFinite(y))
        {
            return false;
        }

        point = new Windows.Foundation.Point(x, y);
        return true;
    }

    // KIND:ID[,KIND:ID…], the last pinned first. The kind ends at the first ':'.
    private static bool TryParsePins(string? value, out IReadOnlyList<QuickplayPin> pins)
    {
        var parsed = new List<QuickplayPin>();
        pins = parsed;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (var item in value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var colon = item.IndexOf(':');
            if (colon <= 0 || colon == item.Length - 1 || !TryParseName<QuickplayPinKind>(item[..colon], out var kind))
            {
                return false;
            }

            parsed.Add(new QuickplayPin(kind, item[(colon + 1)..].Trim()));
        }

        return parsed.Count > 0;
    }

    // A number of seconds, or a fraction such as 1/60.
    private static bool TryParseStep(string? value, out double step)
    {
        step = 0;
        if (value is null)
        {
            return false;
        }

        var slash = value.IndexOf('/');
        if (slash < 0)
        {
            return TryParseSeconds(value, out step) && step > 0;
        }

        if (!TryParseSeconds(value.AsSpan(0, slash), out var numerator)
            || !TryParseSeconds(value.AsSpan(slash + 1), out var denominator)
            || denominator <= 0)
        {
            return false;
        }

        step = numerator / denominator;
        return step > 0;
    }

    private static bool TryParseSeconds(ReadOnlySpan<char> value, out double seconds) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out seconds)
        && double.IsFinite(seconds)
        && seconds >= 0;
}

/// <summary>The top chrome's buttons that <c>--hover</c> and <c>--press</c> can hold in a state.</summary>
[Flags]
internal enum ChromeKey
{
    None = 0,
    Back = 1,
    Mini = 2,
    Minimize = 4,
    Maximize = 8,
    Close = 16,
}
