# Bassoon — design notes

This document describes how the sample is put together and the rules it follows. It is written for
contributors who want to change a screen, tune a value, or lift a helper into the framework.

## Scope

| In scope | Out of scope |
|---|---|
| Quickplay (Smart DJ row, pinned items, new and recent history) | Online services (store, sign-in, social), device sync |
| Collection > Music: artists, albums and songs views | Videos, pictures, podcasts, channels (shown, inert) |
| Now Playing: mosaic, optional artist slideshow (off by default), track text, queue | Visualizations, lyrics, switching to Now Playing on its own when idle |
| Bottom player bar in dark and white variants | Settings pages |
| Mini player (stretch goal) | Burning, ripping, tag editing |

## Moods

The app has two moods. Collection pages use a **white** mood: white background, black selected
text, grey unselected text. Quickplay and Now Playing use a **dark** mood: a near-black purple base
with white text. The window chrome and the player bar follow the mood of the current page; on Now
Playing the bar sits over the picture with white text. `Theme/BassoonColors.cs` holds the raw colour
values, and `Theme/BassoonPalette.cs` maps each colour role to a value per mood. When Windows uses a
contrast theme, a high-contrast palette built from the system colours replaces both moods.

## Values live in `Theme/`

Views never hard-code a colour, size, weight or duration. They read from:

- `BassoonColors` — the raw colour values.
- `BassoonPalette` — the colour roles per mood and for high contrast, and the contexts the shell
  provides to every screen.
- `BassoonBrushes` — brushes created once per thread and shared, so a render never allocates one.
- `BassoonEdges` — the window's edge lines at each display scale.
- `BassoonType` — the type ramp (size and weight per role) and baseline helpers.
- `BassoonMetrics` — margins, bands, pens and baselines, row pitches, tile sizes and the player-bar
  geometry.
- `BassoonQuickplay` — the Quickplay page: tile positions, headings, copy, the glow and the pan.
- `BassoonNowPlaying` — Now Playing: the mosaic and its wash, the album block, the track text, the
  queue and the auto-hide timings.
- `BassoonMotion` — durations, curves and each item's start time.
- `PixelSnap` — puts 1-pixel lines and box edges on whole device pixels at every display scale.

This keeps the visual tuning in one place: when a measured value changes, one line changes.

## Layout model

The shell is a fixed set of horizontal bands, measured from the top of the window: the caption
row, the back button, the top-level pivots, the second-level pivots, the view pivots, the column
headers and the content. The player bar is a fixed-height band at the bottom. Content columns that
scale with the window width use simple linear rules defined in `BassoonMetrics`, so the layout reflows
the same way at every window size.

## Effects and threading

Every timed animation reads one motion clock (`Effects/MotionClock.cs`). A page switch renders its
content again each frame while it runs (`Effects/Clocked.cs`), and each item works out its slide
and fade from the time since the switch started (`Effects/SwitchMotion.cs`). The Quickplay pan,
the glows, the Now Playing wash and cover swaps, the bar's clock and the auto-hide tick on the same
clock through `Effects/Ticker.cs`. Live, the clock follows real time. In a Debug sequence capture it
moves only when the capture steps it, so every frame lands at an exact time with the same code.
Implicit transitions are left for small state changes: a tile darkening while pressed and the
tooltip fades.

The large pictures are bitmaps, drawn off the UI thread at device resolution. The Now Playing
mosaic is one image (`NowPlaying/MosaicRenderer.cs`) under a small wash texture that
`NowPlaying/MosaicAnimator.cs` rewrites each frame; a cover changes by fading through black about
every six seconds. The Quickplay glow (`Quickplay/GlowRenderer.cs`) and the glow above the player
bar (`Shell/BottomGlow.cs`) are drawn the same way. Bitmaps keep the window capture complete,
because a capture can't see composition visuals. Reactor-managed elements never have
`GetElementVisual()` called on them, because that permanently disables their implicit transitions
and element pooling.

When the system asks for reduced motion, or `--reduced-motion` does, slides and growth become
short fades and the backgrounds hold still: the mosaic is drawn once and never swaps a cover or
moves its wash, and the bottom glow is off. Basic graphics turns reduced motion on. The app picks
basic graphics in a remote session or when the compositor says effects are slow, and
`--graphics full|basic` overrides that choice.

## Music library

`Library/` scans the user's Music folder with `StorageFile` and `MusicProperties`, reads album art
with `GetThumbnailAsync`, and keeps a JSON index plus resized art in a per-user cache so later
launches start instantly. A file watcher rescans after the folder changes. When the Music folder is
empty the app loads the bundled demo library instead. Sorting, grouping and Smart DJ selection are
pure functions over the in-memory index.

## Playback

`Playback/PlaybackEngine.cs` owns the queue and one `MediaPlayer`, and opens each song as its turn
comes. It publishes the current track, position, queue and state as immutable snapshots, and
components read them with `UseExternalStore`. Media events arrive on worker threads and are posted
to the UI thread before a snapshot changes. The engine drives the System Media Transport Controls
itself, so the keyboard's media keys and the Windows media flyout follow its queue.

## Fidelity checks

Debug builds accept switches that start the app in a fixed state, so two runs render the same
pixels. `--size` and `--scale` fix the client size and the display scale, `--page`, `--view` and
`--mood` pick the screen, `--fixture` uses the demo library and a fixed Now Playing mosaic, and
`--playing TRACK@SECONDS` shows a song frozen at a position, and `--no-chrome` shows Now Playing
with its controls already hidden. `--capture FILE` writes a PNG of the
window at its exact client size once it has settled. `--capture-seq DIR` steps the motion clock
after a `--trigger` and writes one PNG per step, for checking motion frame by frame. Ctrl+Shift+F11
writes a capture of the running window to the Pictures folder. `Diagnostics/FidelityOptions.cs`
lists every switch. Comparing captures against reference captures is done with tools outside this
repository.

## Accessibility

Every interactive element has a name, pivots and lists are keyboard-navigable, the player bar
responds to media keys, high contrast swaps the palette for system colours, and reduced motion
replaces movement with fades and keeps the backgrounds still. Basic graphics, chosen in remote
sessions and on slow GPUs, turns it on.

## Brand and legal review

The sample hasn't had a brand or legal review yet. Items for that review:

- The look, which follows the Zune desktop software closely. The README names Zune to describe
  that look and to note the trademark.
- The app's name and window title, "Bassoon".
