# Bassoon

*Rhymes with a music player you might remember.*

Bassoon plays the music on your PC and looks like the Zune desktop software while it does. It's a
[Reactor](https://github.com/microsoft/microsoft-ui-reactor) showcase with **quickplay**, the
**collection** music browser (artists, albums, songs), **now playing**, and the bottom player bar.
The goal is a faithful look and feel — the typography-first layout, the pivots, the motion and the
full-screen now-playing mosaic — built entirely with Reactor and WinUI 3.

There's no store, no subscription, no sign-in and no social feed. Bassoon only plays music you
already have.

Every asset in this sample is original. Backgrounds are procedural, every glyph is a vector path
written for this sample, the app icon is new, and the demo library is fictional. Text uses Segoe UI
from the operating system; no fonts are bundled.

This is an unofficial sample. It isn't a Microsoft product, and it doesn't contain any code, art,
fonts or sounds from the Zune software. Zune is a trademark of Microsoft Corporation.

## Run it

You need:

- Windows 10 (version 1809 or later) or Windows 11.
- The [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) to build, and the
  [.NET 10 runtime](https://dotnet.microsoft.com/download/dotnet/10.0) to run.
- The [Windows App SDK runtime](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads),
  version 2.2 or later. If it's missing, the app offers to download it when it starts.

```powershell
git clone --recurse-submodules https://github.com/niels9001/bassoon
cd bassoon
dotnet run -p:Platform=x64
```

If you cloned without `--recurse-submodules`, run `git submodule update --init` first.

Reactor is a git submodule in `external/microsoft-ui-reactor`, pinned to the commit this sample was
tested with. The sample needs Reactor changes that are newer than the `Microsoft.UI.Reactor`
0.1.0-preview.18 package on NuGet. Once a package includes them, the sample can switch to it.

## Music

The app scans your **Music** folder and reads each song's tags and album art through Windows. Files
that are only in the cloud, such as OneDrive files that aren't downloaded, are skipped, so a scan
never starts a download. The result is cached in `%LOCALAPPDATA%\Bassoon`: an index in
`library.json` and 300-pixel covers in `Art\`. On later starts the cached library shows at once and
only new or changed files are read again. While the app runs it watches the folder and rescans two
seconds after changes stop. If the folder can't be read, for example on a network or removable drive
that is offline, the app keeps the library it last showed.

When the Music folder holds no songs, the app falls back to a bundled demo library of fictional
artists and albums with generated art. Start the app with `--demo` to show the demo library even
when your Music folder has songs. You can browse the demo library right away; to play it, download
the demo audio first:

```powershell
pwsh scripts/fetch-demo-audio.ps1
```

The script downloads public-domain / CC0 recordings from pinned URLs, checks each file's SHA256,
and stores them under `%LOCALAPPDATA%\Bassoon\DemoAudio`. Audio is never committed to the
repository. See [`Assets/DemoLibrary/ATTRIBUTION.md`](Assets/DemoLibrary/ATTRIBUTION.md). If you
play a demo song before the audio is there, the player bar points you to the script. A song from
your own library whose file is gone or can't be decoded shows "Can't play this song" instead.

To load the same library into another music player, add `-TagInto <folder>`. The script then
writes tagged copies (title, artist, album, track number, year, genre and cover) in an
`Artist\Album\NN Title.mp3` layout, with a `folder.jpg` per album. This option needs `ffmpeg` on
the `PATH`; the plain download does not.

Debug builds also accept `--music <folder>`, which scans that folder instead of your Music folder.
Pointing it at a `-TagInto` folder is a quick way to try the scanner. The cache keeps one library,
so the next normal start scans your Music folder again.

## Motion and graphics

The app follows the Windows animation setting. With animations off, slides and growth become short
fades and the backgrounds hold still: the Now Playing mosaic is drawn once, so its light stops
drifting and its covers stop changing, and the glow under the player bar is off. Start it with
`--reduced-motion` to get the same in this app alone.

In a remote desktop session, or on a GPU that is slow at effects, the app switches to basic
graphics, which looks the same as animations off. `--graphics basic` forces that mode and
`--graphics full` turns it off. Release builds read both switches, as they read `--demo`. A Debug
capture ignores the Windows animation setting and the GPU, so it always renders the same frames
unless one of these switches asks otherwise.

## Between runs

The app remembers the volume, shuffle, repeat, the play queue and the history in
`%LOCALAPPDATA%\Bassoon\state.json`. The last song comes back paused where you left it, and
Play carries on from there. The file is written a second after a change and again when the window
closes. Runs with a debug test switch (any switch except `--demo`, `--graphics` and
`--reduced-motion`) neither read nor write it, so a capture always starts from the same state. To
hide the welcome block on Quickplay, set `"welcome": false` in the file.

The sort link after each column header's count (such as "a-z") opens a menu of orders. The order
you pick lasts until the app closes; it isn't saved.

## Keyboard and accessibility

The keyboard's Back key, Alt+Left and the mouse's back button go back a page, and a focus outline
shows once the keyboard is in use. The keyboard's media keys and the Windows media flyout control
the player. On Now Playing the controls fade out after five seconds without input, unless the
pointer rests on one; any key, click, wheel turn or pointer move brings them back. With a Windows
contrast theme on, the app draws with the system's colours.

## Where to look

| Folder | What it holds |
|---|---|
| `Theme/` | Every colour, size, font weight and motion value. Swap values here, not in views. |
| `Glyphs/` | Original vector path data for icons and transport glyphs. |
| `Shell/` | Window chrome, caption buttons, back button, pivots, menus, tooltips, routing, and the player bar with its clock and glow. |
| `Pages/` | Quickplay, Collection and Now Playing. |
| `Collection/`, `Quickplay/`, `NowPlaying/` | The parts each page is built from. |
| `Library/` | Music folder scanner, index and art caches, the demo library and Smart DJ. |
| `Playback/` | `MediaPlayer` engine, the playback snapshots, and the audio levels behind the glow. |
| `Effects/` | Sample-local helpers for things Reactor does not provide yet. |
| `Diagnostics/` | Debug-only switches and captures for checking the app against its reference. |
| `Assets/` | The app icon and the demo library's covers, artist images and manifest. |
| `scripts/`, `tools/` | The demo audio download, and the script that draws the app icon. |
| `docs/` | Design notes and the list of framework gaps this sample works around. |
| `external/microsoft-ui-reactor/` | Reactor, as a git submodule. |

## Not built yet

- Seeking and setting the volume. On Now Playing, pointing at the time line or the volume shows
  its slider, but neither drags yet.
- Ratings. The heart next to the album reads "Unrated" and doesn't rate songs.
- Sorting the songs view and choosing its columns. The songs view lists every song by title, and
  its column headers and CHOOSE COLUMNS button don't respond to clicks.
- Switching to Now Playing on its own when the app is idle.

## Framework gaps

Some effects need features Reactor does not have yet, such as a frame-timer hook, soft shadows
with a set blur, or font features on text runs. The sample implements small local helpers in
`Effects/` and logs each one in [`docs/missing-features.md`](docs/missing-features.md) as a
candidate for the framework.

## License

The sample is released under the [MIT License](LICENSE). Reactor has its own license, in
`external/microsoft-ui-reactor/LICENSE`.
