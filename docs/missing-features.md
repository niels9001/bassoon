# Bassoon – Missing Framework Features

Features this sample needs that Reactor does not provide yet. Each one is implemented as a small
sample-local helper (mostly in `Effects/`) and is a candidate for the framework.

| Gap | Sample helper | Status |
|---|---|---|
| [`CompositionHost`](#compositionhostsetup-update) | None; the mosaic is one bitmap (`NowPlaying/MosaicRenderer.cs`) | Not used |
| [`.Rotation3D` / `.Perspective`](#rotation3dx-y-z--perspectivedistance) | None | Not needed |
| [`UseInterval` / `UseAnimationFrame`](#useintervalms-callback--useanimationframecallback) | `Effects/Ticker.cs` | In use |
| [`UseIdle`](#useidletimespan-timeout) | Input handlers in `Shell/BassoonShell.cs` | In use |
| [`UseMediaPlayer`](#usemediaplayer--media-session-hook) | `Playback/PlaybackEngine.cs` | In use |
| [`.DecodeSize`](#decodesizewidth-height-on-image) | `Effects/ImagePipeline.cs` | In use (Now Playing) |
| [Images from pixel buffers](#images-from-pixel-buffers) | `Effects/Bitmaps.cs` | In use |
| [Soft shadows](#soft-shadows-with-a-set-blur) | `Effects/Shadows.cs` | In use |
| [Glows around glyphs](#glows-around-glyphs) | `Effects/GlyphGlow.cs`, `Theme/BassoonGlows.cs` | In use |
| [Text shadows](#text-shadows) | `NowPlaying/NowPlayingText.cs` | In use |
| [Device-pixel snapping](#device-pixel-snapping) | `Theme/PixelSnap.cs`, `Theme/BassoonEdges.cs` | In use |
| [Non-client regions](#nonclientregionkind-for-custom-chrome) | `Effects/NonClientRegions.cs` | In use |
| [Client-size `WindowSpec`](#client-size-windowspec) | `Effects/WindowFrame.cs` | In use |
| [System border color](#system-window-border-color) | `Effects/WindowFrame.cs` | In use |
| [Window commands](#window-commands-on-reactorwindow) | `Shell/BassoonChrome.cs` | In use |
| [Corner resize grip](#corner-resize-grip) | None | Open |
| [Pointer events that were handled](#pointer-modifiers-that-see-handled-events) | `Shell/ChromeButton.cs`, `Quickplay/QuickplayPointer.cs` | In use |
| [Custom tooltips](#custom-tooltips) | `Shell/BassoonTooltip.cs` | In use |
| [Text without kerning on whole-DIP advances](#text-without-kerning-on-whole-dip-advances) | `Effects/TextMeasure.cs`, `Theme/BassoonType.cs` | In use |
| [Effects after the subtree mounts](#effects-that-run-after-the-subtree-mounts) | Root element in state | In use |
| [Window capture](#window-capture-for-fidelity-checks) | `Diagnostics/FidelityCapture.cs` | In use (Debug) |
| [Fixed-scale rendering](#fixed-scale-rendering) | `Diagnostics/FidelityScale.cs` | In use (Debug) |
| [Page transitions without a visual handoff](#page-transitions-without-a-visual-handoff) | `NavigationTransition.None` in `Shell/BassoonShell.cs` | In use |
| [Keyframes with a start delay](#keyframes-with-a-start-delay) | `Effects/Clocked.cs`, `Effects/SwitchMotion.cs` | In use |
| [Cached pages that see new props](#cached-pages-that-see-new-props) | Pages take no props | In use |
| [Back navigation from the mouse](#back-navigation-from-the-mouse) | `Shell/BassoonShell.cs` | In use |
| [Selection state for custom items](#selection-state-for-custom-items) | `Shell/ChromeButton.cs` | In use |
| [Draw order separate from tree order](#draw-order-separate-from-tree-order) | `Layer` in `Shell/BassoonShell.cs` | In use |
| [Keyboard-only focus visuals](#keyboard-only-focus-visuals) | `Effects/KeyboardFocus.cs` | In use |
| [Clipping to a rectangle](#clipping-to-a-rectangle) | `Effects/Clipping.cs` | In use |
| [Lists that scroll by whole rows](#lists-that-scroll-by-whole-rows) | `Collection/ListPane.cs`, `Collection/AlbumGrid.cs`, `Collection/PaneScrollbar.cs` | In use |
| [Items inside a one-surface list](#items-inside-a-one-surface-list) | `.ItemStatus(...)` on the pane | In use |
| [Text fades in DIPs](#text-fades-in-dips) | `Theme/BassoonBrushes.cs`, `Theme/BassoonType.cs` | In use |
| [Sized boxes inside a Canvas](#sized-boxes-inside-a-canvas) | `Border` wrapper in `NowPlaying/NowPlayingText.cs` | In use |
| [Opacity masks](#opacity-masks) | Page-coloured overlays in `Shell/BassoonShell.cs` | In use |
| [Font features on text runs](#font-features-on-text-runs) | `Effects/TextMeasure.cs`, `Theme/BassoonType.cs` | In use |
| [Lines and boxes at fractional positions](#lines-and-boxes-at-fractional-positions) | `BassoonGlyphs.ExactRect` in `Glyphs/BassoonGlyphs.cs` | In use |
| [Curves at small radii](#curves-at-small-radii) | `GlyphBuilder.FlattenCurves` in `Glyphs/GlyphBuilder.cs` | In use |
| [Strokes that draw the same every time](#strokes-that-draw-the-same-every-time) | `GlyphBuilder.ClosedStroke` in `Glyphs/GlyphBuilder.cs` | In use |
| [Setters that keep skip-equality](#setters-that-keep-skip-equality) | Shared template in `Theme/BassoonType.cs` | In use |
| [Text antialiasing mode](#text-antialiasing-mode) | None | Open |
| [Audio levels for visualisers](#audio-levels-for-visualisers) | `Playback/GlowAnalysis.cs`, `Shell/BottomGlow.cs` | In use |
| [Reading the cursor position](#reading-the-cursor-position) | `Effects/CursorPosition.cs` | In use |
| [Blend modes](#blend-modes) | `NowPlaying/MosaicAnimator.cs`, `NowPlaying/WashField.cs` | In use |
| [A shared motion clock](#a-shared-motion-clock) | `Effects/MotionClock.cs`, `Effects/FrameClock.cs` | In use |
| [Shape fills that update](#shape-fills-that-update) | `Effects/ShapeFill.cs` | In use |
| [Popup menus](#popup-menus) | `Shell/BassoonMenu.cs` | In use |
| [Context menu requests](#context-menu-requests) | `Shell/ContextMenus.cs` | In use |
| [Graphics capability and remote sessions](#graphics-capability-and-remote-sessions) | `Effects/GraphicsCapability.cs` | In use |
| [Implicit transitions that reset](#implicit-transitions-that-reset) | `.Set(...)` in `Shell/BassoonTooltip.cs` | In use |
| [Text that moves by fractions of a DIP](#text-that-moves-by-fractions-of-a-dip) | None | Open |
| [Shape edges with exact coverage](#shape-edges-with-exact-coverage) | `Effects/ExactInk.cs`, `Effects/Coverage.cs` | In use (Now Playing's Back) |
| [Group opacity](#group-opacity) | `Flatten` in `NowPlaying/AlbumBlock.cs` | In use (Now Playing) |

---

## `CompositionHost(setup, update)`

**What it does:** Hosts a composition visual tree inside a Reactor element, with image surfaces
(`LoadedImageSurface`) and composition animations, so a large animated picture such as the Now
Playing mosaic can move at the display refresh rate without UI-thread work.

**Expected API:**
```csharp
CompositionHost(
    setup: (compositor, root) => { /* build sprite visuals, start animations */ },
    update: (root, props) => { /* react to new props */ })
    .Width(640).Height(360)
```

**Behavior:** Owns a dedicated host element and attaches a `ContainerVisual` with
`ElementCompositionPreview.SetElementChildVisual`. The child visual tracks the host's size. The
framework never calls `GetElementVisual()` on Reactor-managed elements, so implicit transitions and
pooling keep working. Surfaces and animations are disposed on unmount.

**Workaround:** None; the sample doesn't use composition visuals. `RenderTargetBitmap` can't see
visuals attached with `SetElementChildVisual`, so a composition mosaic would be missing from the
fidelity captures. `NowPlaying/MosaicRenderer.cs` decodes the covers off the UI thread and draws
them in parallel into one bitmap at device resolution instead, and the page shows it as a single
brush. The wash under the
covers is a small texture that `NowPlaying/MosaicAnimator.cs` rewrites on a `Ticker` (see
[Blend modes](#blend-modes)), so a frame costs one small upload rather than a redraw of the
covers. A framework host would need a capture path for its visuals as well (see
[Window capture](#window-capture-for-fidelity-checks)).

---

## `.Rotation3D(x, y, z)` / `.Perspective(distance)`

**What it does:** Rotates an element around the X or Y axis with perspective, for card flips.

**Expected API:**
```csharp
Image(cover).Rotation3D(y: angle).Perspective(800)
    .Transition(t => t.Rotation3D(Curve.Ease(400, Easing.CubicBezier(0.16, 1, 0.3, 1))))
```

**Behavior:** Maps to `UIElement.Transform3D` / `PerspectiveTransform3D` or to composition
`RotationAxis` plus a parent `TransformMatrix` with a perspective term. Animatable through the
existing transition system.

**Workaround:** None needed. The original's Now Playing covers change by fading through black,
not by flipping, so nothing in the sample rotates in 3D. The entry stays as a candidate for card
flips in other apps.

---

## `UseInterval(ms, callback)` / `UseAnimationFrame(callback)`

**What it does:** Runs a callback on a fixed interval, or once per rendered frame, for as long as
the component is mounted.

**Expected API:**
```csharp
UseInterval(TimeSpan.FromSeconds(8), () => setSlide(s => s + 1), enabled: isPlaying);
```

**Behavior:** Uses a `DispatcherQueueTimer` on the owning window's dispatcher. Stops on unmount and
when `enabled` is false. The animation-frame variant subscribes to `CompositionTarget.Rendering`
only while enabled.

**Workaround:** `Effects/Ticker.cs` starts a repeating `DispatcherQueueTimer` and returns the
cleanup that stops it, so an effect can return it as is:

```csharp
UseEffect(() => playing ? Ticker.Start(interval, Tick) : () => { }, playing);
```

The bottom glow (`Shell/BottomGlow.cs`) redraws on a `Ticker` at the frame interval while its
bars move and stops once they settle. An animation-frame hook on `CompositionTarget.Rendering`
would keep those redraws in step with the display instead of a 16 ms timer.

`Effects/FrameClock.cs` is the animation-frame variant. Its effect renders the component again on
every frame until an end time, and the render works out each opacity and scale from the sample's
motion clock (`Effects/MotionClock.cs`). The Now Playing entry, its info replay on a song change,
the queue's fades and the outgoing page's fade all run this way: dozens of start times, some of
them random, that keyframes would each have to hold, and that follow one clock the app can read.

The tick reads live state from its store, not from the render that started it. The helper can't
be packaged as a custom hook: custom hooks are `RenderContext` extension methods, and a class
component's `Context` is internal outside the framework, although the hooks guide says class
components can call custom hooks through it.

---

## `UseIdle(TimeSpan timeout)`

**What it does:** Reports when the user has not used the mouse in the window for a given time.
Now Playing uses it to fade out its controls, the bar and the queue once the pointer rests.

**Expected API:**
```csharp
var idle = UseIdle(TimeSpan.FromSeconds(5));
```

**Behavior:** Returns `true` after the timeout and `false` on the next pointer or key input in the
window. Ignores input while the window is not active. It has to hear input that a control has
already handled and input over the caption buttons and the drag band, which reach the window's
non-client regions instead of the XAML tree.

**Workaround:** The shell adds pointer handlers to its root with `handledEventsToo`, and the
non-client regions (`Effects/NonClientRegions.cs`) report pointer activity over the caption
buttons and the drag band. Each one stores the motion clock's time. While Now Playing is up, a
`Ticker` (`Effects/Ticker.cs`) reads the time since then each frame and renders the fade as a
function of it, so a sequence capture can step the fade like every other animation. The app
doesn't switch to Now Playing on its own when idle.

---

## `UseMediaPlayer()` / media-session hook

**What it does:** Exposes a `MediaPlayer` with a playback list, its state and position, and the
System Media Transport Controls (media keys, the Windows media flyout) as Reactor state.

**Expected API:**
```csharp
var player = UseMediaPlayer();
player.Play(queue, startIndex: 0);
var (state, position, duration, current) = player.Snapshot;
```

**Behavior:** One player per app. State changes arrive on background threads and are marshalled to
the owning window's dispatcher. Position updates are throttled. The SMTC display is updated from
the current item.

**Workaround:** `Playback/PlaybackEngine.cs` owns one `MediaPlayer` for the app. It keeps the
queue and the play order itself instead of using `MediaPlaybackList`, so shuffle can start from
the chosen song and a song whose file is missing is skipped. It drives the System Media Transport
Controls by hand (the player's command manager is off), so the media keys and the Windows media
flyout follow the same queue. Player events are posted to the UI thread, and each change publishes
an immutable `PlaybackSnapshot` that components read through `UseExternalStore`. The position isn't
republished every frame: the snapshot carries it forward from a timestamp. `--playing
TRACK@SECONDS` pins the engine to one song and position, so the playing state captures the same way
every time.

---

## `.DecodeSize(width, height)` on `Image`

**What it does:** Decodes an image at the size it is displayed instead of its full size. Album art
in the collection and the player bar is shown at 36–84 px but stored at 300 px or more.

**Expected API:**
```csharp
Image(path).DecodeSize(84, 84)
```

**Behavior:** Sets `BitmapImage.DecodePixelWidth` / `DecodePixelHeight` (scaled by the window's
DPI) before the source loads.

**Workaround:** `Effects/ImagePipeline.cs` decodes art off the UI thread with `BitmapDecoder` and
a `BitmapTransform`, scaled and centre-cropped to the exact device-pixel size it is drawn at, and
caches the premultiplied pixels by path and size. Now Playing draws those pixels through
[`Effects/Bitmaps.cs`](#images-from-pixel-buffers), so the renderer never scales them again. The
collection grid will use the same cache.

---

## Images from pixel buffers

**What it does:** Shows an image whose pixels the app made itself, such as a bitmap rendered off
the UI thread, a blurred shadow or a decoded and cropped cover.

**Expected API:**
```csharp
Image(ImageSource.FromPixels(bgra, width, height)).DevicePixelExact()
```

**Behavior:** `Image` only takes a path or URI. The element would accept an `ImageSource`, or a
premultiplied BGRA buffer that the framework copies into a `WriteableBitmap` on the UI thread. A
device-exact mode would size the element to `width ÷ scale` × `height ÷ scale` DIPs on the
device-pixel grid, so the buffer is drawn pixel for pixel with no resampling.

**Workaround:** `Effects/Bitmaps.cs` copies the buffer into a `WriteableBitmap` and wraps it in
an `ImageBrush` with `Stretch.Fill`. The page fills a `Rectangle` with it, sized and placed from
a `PlacedBrush` record that lands exactly on device pixels. `NowPlaying/PageFadeOut.cs` shows a
`RenderTargetBitmap` the same way, because there is no `Image` for an `ImageSource` either. The
Quickplay glow is drawn the same way: `Quickplay/GlowRenderer.cs` sums six rotated Gaussian blobs off the UI thread, once per
window size and scale. Stacked `RadialGradientBrush` layers would only approximate the Gaussian
falloff, because a gradient interpolates in straight lines between its stops.

---

## Soft shadows with a set blur

**What it does:** Draws a soft shadow under an element with a given blur radius, opacity and
offset, so a measured shadow can be matched exactly.

**Expected API:**
```csharp
Border(art).Shadow(blur: 8, opacity: 0.9, offsetY: 1)
```

**Behavior:** Reactor has `ThemeShadow` depth through `.Translation`, which gives the system's
elevation shadow with no control over its blur or opacity. A framework shadow would be a
composition `DropShadow` on a dedicated sibling visual, so the element's own visual is never
handed out, and it would need to appear in fidelity captures.

**Workaround:** `Effects/Shadows.cs` computes shadows on the CPU at device resolution, off the UI
thread. A box shadow uses the closed form of a blurred rectangle: one pass over the output with
no blur loop. Any other shape blurs the alpha of its pixels with a separable Gaussian. The result
is drawn as a [pixel buffer](#images-from-pixel-buffers) under the element. The glows around the
chrome's glyphs are drawn the same way; see [Glows around glyphs](#glows-around-glyphs).

---

## Glows around glyphs

**What it does:** Draws a soft glow around a vector glyph's ink, with a set colour, blur and
opacity and no offset. The dark pages put a black glow behind the window captions and the Back
button, laid down twice while the pointer is over them. Now Playing's bar puts one behind full
screen and close on hover, and a white one behind close while it is held.

**Expected API:**
```csharp
Path(data).Glow(Colors.Black, sigma: 1.23, opacity: 0.79, passes: 2)
```

**Behavior:** A composition `DropShadow` with no offset comes close, but it needs the element's
own visual, which Reactor-managed elements must not hand out, its blur is not a set Gaussian
sigma, and it does not show in `RenderTargetBitmap` captures. A glow laid down twice darkens what
the first pass left, P·(1 − o·b)², which one shadow at a higher opacity does not reproduce. Parts
of one glyph can also cast at different strengths: the Back ring casts a lighter glow than its
arrow.

**Workaround:** `Effects/GlyphGlow.cs` rasterises the same figures `Glyphs/BassoonGlyphs.cs` draws at
device resolution, eight scanlines to a pixel row (`Effects/Coverage.cs`), blurs their coverage with a separable Gaussian
and draws the result as a [pixel buffer](#images-from-pixel-buffers) under the glyph. Only the
part outside the ink shows. The bitmaps are cached per glow and scale. `Theme/BassoonGlows.cs` holds
the values, and `Shell/ChromeButton.cs` picks the glow for each state. In high contrast there is no
glow.

---

## Text shadows

**What it does:** Draws a soft shadow behind text, following the glyph shapes.

**Expected API:**
```csharp
TextBlock(title).Shadow(blur: 8)
```

**Behavior:** WinUI text has no shadow property. The composition route is
`TextBlock.GetAlphaMask()` with a `DropShadow`, which needs a composition host and is invisible to
`RenderTargetBitmap`.

**Workaround:** `NowPlaying/NowPlayingText.cs` puts the lines in one transparent box. Once it has
rendered, `RenderTargetBitmap` captures it, `Effects/Shadows.cs` blurs its coverage off the UI
thread, and the result is drawn under the text. The capture runs again when the text, its
position or the scale changes.

---

## Device-pixel snapping

**What it does:** Puts thin lines, outlines and small glyph parts on whole device pixels at
fractional scales (125%, 150%), so they stay crisp instead of spreading over two pixels, and keeps
their weight the same at every scale.

**Expected API:**
```csharp
var px = UsePixelSnap();
Rectangle()
    .Height(px.StrokeWidth(1))
    .Fill(px.Ink(lineColor, pageColor, strokeDips: 1))
    .Canvas(0, px.StrokeStart(centreY, 1))
```

**Behavior:** Layout rounding puts each element's origin on a device pixel, but positions and
thicknesses inside an element are not snapped, Canvas children land at the fractional position
they are given, and a 1-DIP line at 150% is 1.5 px wide. The helper would work in device pixels
for the window's current scale:

- A straight stroke `d` DIPs wide covers `max(1, round(d × scale))` whole pixels.
- Its colour moves from the background toward the stroke colour by `d × scale ÷ pixels`, so the
  line carries the same ink at every scale. A 1-DIP line at 150% is 2 px at 75%. At 125% it is
  1 px with 1.25 times the ink, which is darker than the stroke colour.
- A stroke is placed by its centre, so it lands on the same pixels whichever edge it was measured
  from. Rings subtract their stroke width as designed, not the rounded one.
- Rounding works on `dip × scale` with the binary noise removed first. Otherwise 17 DIP at 150%,
  split into a snapped part and a remainder, puts a stroke centre at 1.9999999999999982 px and a
  floor drops a whole row.
- The colour is mixed over the known background and drawn opaque. A translucent fill goes through
  the compositor's 8-bit premultiplied blend and can land a level low: a 2-px line of `#9A9A9A` at
  75% over `#11090F` reads `#777577` instead of `#787677`.

Some lines are one device pixel at every scale instead, with a colour per scale. The window edges
are an example.

**Workaround:** `Theme/PixelSnap.cs` snaps coordinates and stroke widths and gives each stroke's
ink strength, which `BassoonColors.Ink` turns into a colour. The shell builds it from the content's
`XamlRoot.RasterizationScale`, which can differ from the window's DPI (see
[Fixed-scale rendering](#fixed-scale-rendering)), and provides it through a context. The chrome
glyphs, the dividers and the Now Playing frame use it. `Theme/BassoonEdges.cs` holds the window edge
lines per mood and scale. The right and bottom lines are one device pixel thick; the dark pages'
top and left line is one DIP, drawn like any other stroke in its mixed, opaque colour. Where the
left line crosses the accent bar, the bar carries that stretch as a gradient whose stops are mixed
the same way.

---

## `.NonClientRegion(kind)` for custom chrome

**What it does:** Marks parts of custom chrome as non-client regions in a window whose title bar is
collapsed. A caption band drags through the system move loop (Aero Snap, double-click to maximize,
the system menu). Custom glyphs act as real minimize, maximize and close buttons, so Windows can
show the Snap Layouts flyout on maximize. Interactive chrome inside the band punches through it.

**Expected API:**
```csharp
Border(...).NonClientRegion(NonClientRegionKind.Caption)
Button(maximizeGlyph, onMaximize).NonClientRegion(NonClientRegionKind.Maximize)
Button(backGlyph, onBack).NonClientRegion(NonClientRegionKind.Passthrough)

// Caption-button regions take the pointer, so hover and press come back as state:
var caption = UseNonClientPointer();   // (Hovered kind, IsPressed, Held kind, Position in DIPs)
```

**Behavior:** Maps element bounds to `InputNonClientPointerSource.SetRegionRects`, in physical
client pixels, recomputed on layout, size, DPI and `XamlRoot` changes. A region takes the pointer
input, so XAML elements under it never see enter, exit or press. The framework would forward the
source's pointer events so buttons can still draw their hover and pressed states and show
tooltips. A press on a caption button would hold it the way pointer capture holds a XAML element:
pressed while the pointer is over it, hovered while it's away, no other caption button hovering
meanwhile, and a release wherever it happens ending the hold. The source reports a release only
over a region. Today `.IsDragRegion()` only works inside a WinUI `TitleBar`, and nothing marks an
element as a caption button.

**Workaround:** `Effects/NonClientRegions.cs`, one per window, provided to the chrome through a
context. The caption is the top drag band minus the registered elements. Chrome buttons register
themselves as Passthrough, Minimize, Maximize or Close. Updates are batched at low dispatcher
priority. The helper raises the source's pointer events (positions in DIPs), which the caption
buttons use for their colors and tooltips. A mouse press on a caption button starts a hold. A
release away from the caption buttons reaches no region, so while the hold lasts the helper
polls the primary mouse button every 16 ms (`GetAsyncKeyState`, honouring swapped buttons) and
ends the hold when it comes up. `Program.cs` sets `ExtendsContentIntoTitleBar = true` and
`TitleBarHeight = Collapsed`, and does not use `IsMovableByBackground`. The Snap Layouts flyout
on the maximize region still needs a manual check.

---

## Client-size `WindowSpec`

**What it does:** Opens a frameless window whose client area is exactly the requested size in DIPs,
at any display scale. The sample's layout values are measured at a fixed client size.

**Expected API:**
```csharp
new WindowSpec { ClientWidth = 1012, ClientHeight = 693 }
```

**Behavior:** `WindowSpec.Width` and `Height` are outer sizes. They include the invisible resize
borders, so at 150% a 1012 × 693 window has a client 22 device pixels narrower and 11 shorter.
`AppWindow.ResizeClient` doesn't help: it still reserves a caption band when the content is
extended into a collapsed title bar. The framework would size the client at the window's DPI and
keep it when the DPI changes.

**Workaround:** `Effects/WindowFrame.FitClientSize` measures the root element after the first
layout and corrects the outer size by the difference, at most three times and only while the
window is restored, then centers the window. It lands on the exact device pixel.

---

## System window border color

**What it does:** Hides or recolors the 1-px border Windows 11 draws around every window, so custom
chrome can draw its own edge.

**Expected API:**
```csharp
new WindowSpec { BorderColor = WindowBorderColor.None }   // or a Color, or Default
```

**Behavior:** Sets `DWMWA_BORDER_COLOR` with `DwmSetWindowAttribute`: `DWMWA_COLOR_NONE` to hide
it, a color to tint it, `DWMWA_COLOR_DEFAULT` to restore it. The drop shadow stays. Has no effect
before Windows 11.

**Workaround:** `Effects/WindowFrame.SetSystemBorderVisible`, a small P/Invoke. The shell keeps
the system border while high contrast is on.

---

## Window commands on `ReactorWindow`

**What it does:** Minimizes, maximizes and restores the window from custom caption buttons.

**Expected API:**
```csharp
window.Minimize();
window.Maximize();
window.Restore();
```

**Behavior:** `ReactorWindow.State`, `StateChanged` and `UseWindowState()` report the state, but
app code can't change it. The commands would call the `OverlappedPresenter`, and `StateChanged`
would follow as usual.

**Workaround:** `Shell/BassoonChrome.cs` casts `window.AppWindow.Presenter` to `OverlappedPresenter`
and calls `Minimize`, `Maximize` and `Restore` directly.

---

## Corner resize grip

**What it does:** Lets a drawn resize grip in the bottom-right corner resize the window.

**Expected API:**
```csharp
Grip().ResizeGrip(WindowCorner.BottomRight)
```

**Behavior:** `NonClientRegionKind` has border kinds but no corner kinds, so a corner can't be
declared as a non-client region. The framework would start a system resize from the grip, for
example `WM_SYSCOMMAND` with `SC_SIZE` and the bottom-right edge, so the move loop, cursor and
Snap behave as at a real frame corner.

**Workaround:** None yet. The grip is drawn only; the system resize borders outside the client
area still resize the window.

---

## Pointer modifiers that see handled events

**What it does:** Tracks hover and press on a `Button` or any control that marks its pointer
events as handled, and lets a whole page follow the pointer while it moves over the buttons and
tiles on it.

**Expected API:**
```csharp
Button(content, onClick).OnPointerPressed(e => setPressed(true), handledEventsToo: true)
```

**Behavior:** `.OnPointerPressed` and the other pointer modifiers subscribe with `+=`, so they
never fire for the press and release a `Button` has already handled. The option would subscribe
with `AddHandler(..., handledEventsToo: true)`, as the long-press gesture and drag-and-drop already
do, through the same subscribe-once trampoline that pooled controls use.

**Workaround:** `Shell/ChromeButton.cs` attaches its handlers with `AddHandler(..., true)` in
`.OnMount` and removes them in `.OnUnmount`. The handlers read the latest state setters from a
ref, so re-renders never re-subscribe. `Quickplay/QuickplayPointer.cs` does the same on the
Quickplay page's root, so the strip keeps panning while the pointer is over a tile, and captures
the pointer itself on a press that nothing on the page has handled.

---

## Custom tooltips

**What it does:** Tooltips with their own look (size, border, fill, glow, font), their own show
delay, and placement at an offset from the cursor, kept inside the window.

**Expected API:**
```csharp
Button(...).ToolTip("Close", template: text => TooltipBox(text), placement: TooltipPlacement.Cursor(1.5, 21.5))
```

**Behavior:** `.ToolTip(...)` is the stock WinUI `ToolTip`, with its own template, timing and
placement. Tooltips must also work over caption-button regions, where elements receive no XAML
pointer events. On some buttons a press fades the tip out linearly, and the tip stays closed
while the button is held.

**Workaround:** `Shell/BassoonTooltip.cs`. `BassoonTooltipService` tracks enter, move and leave per
owner and shows the tooltip after a delay with a `DispatcherQueueTimer`. `BassoonTooltipLayer` draws
it in an overlay at the cursor offset, clamped to the window. Caption buttons feed it from the
non-client pointer events. An implicit transition can't run linear, so the press fade sets the
tip's opacity each frame from the [motion clock](#a-shared-motion-clock), on a wrapper that
clears any stale transition (see
[Implicit transitions that reset](#implicit-transitions-that-reset)). The layer clips itself to
the client area. The window already hides anything past its edge, but the capture's size check
doesn't: a tip held at the right margin snaps a third of a DIP right at 150 %, and its glow's
faint tail would make the capture one pixel too wide.

---

## Text without kerning on whole-DIP advances

**What it does:** Draws a line of text the way the original player does: no kerning, ligatures or
contextual forms, and every glyph advance rounded to a whole DIP. It also gives the width of such
a line before it is in the tree. Pivots sit in fixed slots sized by their Bold text, so selecting
one never moves the others. Tooltips size to their text, and album captions fade out only when
their text overflows.

**Expected API:**
```csharp
TextBlock("ARTISTS").FontSize(16).SemiBold().Kerning(false).RoundedAdvances()
double width = TextMetrics.Width("ARTISTS", 16, FontWeights.SemiBold, kerning: false, roundedAdvances: true);
```

**Behavior:** `TextBlock` places glyphs on their exact fractional advances and kerns by default,
and `CharacterSpacing` applies one value to the whole block. A rounded-advance mode would move
each glyph pen to the rounded sum of the advances before it. Text that shapes across characters
(Arabic, Indic and similar scripts) would keep its normal layout. The width function would use
the same layout as the control, so a measured width matches what renders, and cache its results.

**Workaround:** `Effects/TextMeasure.cs` measures each glyph's advance with an off-tree
`TextBlock` (one per thread) at the font's units per em, so advances read out in design units. It
then splits the line into runs where the needed spacing changes. Each run gets the
`CharacterSpacing`, in whole 1/1000 em, that moves its glyphs onto the rounded pens, and a carry
keeps every pen within half a thousandth of an em of its target. Advances are cached per glyph and
lines per text and style. `BassoonType.Text` renders the runs in a `RichTextBlock` and adds a mount
action (`OnMountAdd`, so it composes with others) that turns off kerning, ligatures and contextual
forms through `Typography`. The probe turns them off too. Costs and caveats:

- A `RichTextBlock` selects text by default, so each one turns selection off and isn't
  hit-testable, which keeps pointer input on the pivot or row underneath.
- A line has up to one inline per glyph. Lists are virtualized, so only visible rows pay for it.
- Layout sizes boxes from the computed pen position, not from the control's measured width, so a
  box never depends on whether the control counts the spacing after the last glyph.
- Text scaling is off on this text, because scaled text can't keep its pixel layout.

---

## Effects that run after the subtree mounts

**What it does:** Runs an effect once the component's own children have mounted, so it can use
their realized controls, for example to register the root element with a window service or
measure it.

**Expected API:**
```csharp
var root = UseElementState<FrameworkElement>();   // re-renders once the element attaches
UseEffect(() => FitClientSize(window, root.Current), root.Current);
```

**Behavior:** A component's `UseEffect` bodies run when its `Render()` returns, before its own
children mount, so their `.OnMount` callbacks haven't run yet. `UseElementRef` doesn't re-render
when its element attaches, so an effect keyed on it doesn't run again.

**Workaround:** The shell stores its root element in state from `.OnMount`, which costs one extra
render, and keys its window effects on it.

---

## Window capture for fidelity checks

**What it does:** Writes an exact-size PNG of the window's content, for pixel comparison with
reference captures, from a hotkey or from the command line. It works when the window isn't on
top, and when the desktop is locked.

**Expected API:**
```csharp
await window.CaptureAsync("shot.png");
```

**Behavior:** Renders the root with `RenderTargetBitmap` at the window's scale and encodes a PNG
with matching DPI. `RenderTargetBitmap` doesn't capture swap-chain or media content, or
composition visuals attached outside the XAML tree, so a complete capture would need a
`Windows.Graphics.Capture` path as well.

**Workaround:** `Diagnostics/FidelityCapture.cs` and `Diagnostics/FidelityOptions.cs`, Debug
builds only. Ctrl+Shift+F11 saves a PNG to `Pictures\Bassoon fidelity`, and
`--page quickplay|collection|nowplaying --view artists|albums|songs --size WxH --mood dark|white
--capture PATH --capture-delay MS --exit` starts the app in a fixed state, captures it once it
settles, and exits. Captures are at the display scale, so a 1012 × 693 window at 150% is
1518 × 1040 px, unless `--scale` fixes it (see [Fixed-scale rendering](#fixed-scale-rendering)).
`--fixture` pins the content that would otherwise vary between runs, and `--no-shadows` leaves the
soft shadows out, so a capture with and one without give the shadows' exact contribution.
`--playing TRACK@SECONDS` holds the player on one song at a fixed position, such as
`--playing sunset-grid/2@101`, so the playing state captures the same way every time; the
player then ignores every command. `--mute` silences the player, so an automated run that plays
songs makes no sound, and `--autoplay TRACK` starts a song for real once the library loads,
since a test run can't double-click a row.
`--dump-copies` also writes each element copied for an effect, such as the Now Playing text
behind its shadow, with its device-pixel position, so the copy can be checked against the window.
`--check-spacing` lays out a table of strings and reports every glyph pen that misses its
rounded position.
`--menu artists|albums|songs|albums-view` opens that column header's sort menu once
the page has loaded, so the [menu](#popup-menus) shows in the capture.
Other switches hold a state that needs a live pointer, since a capture ignores the real one.
`--pointer X,Y` hovers the Back or caption button under that point with its tooltip open.
`--hover` and `--press` take chrome keys (`back`, `mini`, `min`, `max`, `close`) or a
Quickplay tile, and `--tooltip` takes a bar button. `--hide` leaves chrome buttons out, so a
capture with and one without isolate a glow. `--inactive` and `--maximized` draw the window
unactivated or maximised at the size given. The full list is in
`Diagnostics/FidelityOptions.cs`.

`RenderTargetBitmap` has four traps for fidelity work. Its bitmap covers whatever the root's
subtree draws, not the root's layout size, so an element that draws past the window makes the
capture larger. At 125 % float rounding alone can do that (see
[Clipping to a rectangle](#clipping-to-a-rectangle)). The capture therefore checks the bitmap
against the window's size. On a mismatch it lists the elements that reach past the window and
exits with code 1. It never writes the requested file; the oversized render goes to
`NAME-overflow.png` so the stray drawing can be found by eye. It also ignores the rendered
element's own `Clip`, though it applies clips further down the tree, so a clip meant to keep the
bitmap at the window's size has to sit on a child of the element that is rendered. The other two
traps affect copies made for an effect. The copy's bounds start at the
element's first ink unless it has a background, so the copy shifts by however much empty space
the element starts with. And text in a copy can land a device row away from where the same text
draws on screen when its layout position isn't on a device pixel. The Now Playing text box
therefore has a transparent background and its top snapped to the device grid, which keeps the
copy and the screen on the same rows.

"Settles" includes asynchronous work: decoding art, rendering the mosaic and blurring the text
shadow. `Diagnostics/FidelityGate.cs` counts that work. Each effect takes the gate before it
starts and releases it when its result is published or cancelled, and the capture waits for the
count to reach zero. A framework version would need the same "nothing pending" signal for image
loads and other asynchronous content.

`--capture-seq DIR --trigger NAME --to SECONDS --step SECONDS` writes a frame sequence for
checking motion. Once the window settles, the shell clips itself to the window and the capture
renders the shell's parent, so tiles sliding in from outside can't grow the bitmap. It then
freezes the [motion clock](#a-shared-motion-clock), fires the trigger at t = 0 and, for each
t = n · step up to `--to`, sets the clock, waits for the dispatcher and the gate to go idle, and
writes `DIR\NNNN.png`. `DIR\frames.csv` lists each frame's index and time in milliseconds. The
triggers are `pivot:collection`, `pivot:quickplay` and `nowplaying`; `nowplaying` also writes
`DIR\tiles.csv` with each mosaic tile's column, row, size and drawn start time. On Now Playing,
`autohide` runs out the controls' wait at t = 0 and counts a pointer move 0.23 s later, so the
hide turns round partway, and `queue-hide` and `queue-show` press the queue button. `--no-chrome`
starts Now Playing with its controls already hidden, for still captures of the bare page. Under
`--fixture` the art, counts and lists have loaded before t = 0, so nothing pops in during the
sequence. Without `--capture-seq`, `--trigger` fires once on the live clock, for watching or
recording the motion in real time.

---

## Fixed-scale rendering

**What it does:** Renders a window's content at a chosen display scale, whatever the monitor's
own, so a 150% capture doesn't need a 150% display and a 100% capture can come from a high-DPI
laptop.

**Expected API:**
```csharp
new WindowSpec { Title = "Bassoon", RasterizationScale = 1.5 }
```

**Behavior:** The content would lay out in DIPs and rasterize at the given scale, with the window
sized in device pixels to match. Window chrome stays at the monitor's scale. Code that reads the
scale would see the override through `XamlRoot.RasterizationScale` and `XamlRoot.Changed`.

**Workaround:** `Diagnostics/FidelityScale.cs`, Debug builds only. A window can't be told to
rasterize at another scale, but a XAML island can. With `--scale S`, the shell hosts its content
in a `DesktopWindowXamlSource` that fills the client area
(`ContentSizePolicy.ResizeContentToParentWindow`), sets the island's `SiteBridge.OverrideScale`,
and points the host's `ContentTarget` at a `Border` inside it. The window sizing and everything
below the shell read the scale from the content's `XamlRoot`, never from the window's DPI, so
they follow the island.
A client area is a whole number of device pixels, so `--size 1012x693 --scale 1.5` gives
1518 × 1040 px, which is 693.33 DIPs tall. Content anchored to the bottom edge moves by that
third of a DIP.
`WindowSpec.MinWidth` and `MinHeight` stay in the monitor's DIPs, so on a 150% display a
`--scale 1` client of 1012 × 693 px is below a 760 × 520 minimum and the window is held at
1.5 times it. A scaled run always sets an exact size, so `Program.cs` drops the minimum under
`--scale`, and the capture writes nothing when the client never reaches the requested size.

---

## Page transitions without a visual handoff

**What it does:** Animates between pages without taking the page's own composition visual, so
the page keeps its implicit transitions and stays poolable.

**Expected API:**
```csharp
NavigationHost(nav, route => PageFor(route)) with { Transition = NavigationTransition.Fade(duration) }
// The host animates a container it owns around each page, not the page's root control.
```

**Behavior:** An animated `NavigationHost` transition calls `GetElementVisual` on the incoming
page's root control and marks it compositor-tainted. From then on that control has no XAML
implicit transitions (`OpacityTransition`, `ScaleTransition`, and so on) and is never pooled.
`NavigationTransition.None` swaps pages without touching their visuals.

**Workaround:** The original has no whole-page transition anyway. Its rows, panes and tiles each
slide and fade in on their own clock, so the shell uses `NavigationTransition.None` and each page
animates its own parts (see [Keyframes with a start delay](#keyframes-with-a-start-delay)). Pages
are still wrapped in a `Border`, so if the host ever animates, it takes the wrapper's visual and
the page's own elements keep theirs.

Now Playing is the exception: the page you leave fades out over it, within about a quarter of a
second. With `NavigationTransition.None` the old page is gone as soon as the route changes, and a
fade would need it drawn until the fade ends. So when a tile or the bar opens Now Playing, the
shell takes `RenderTargetBitmap` pictures of the old page, then switches pages and fades the
pictures out over the old page's colour (`NowPlaying/PageFadeOut.cs`). Quickplay leaves as three
pictures, each on its own curve: the glow, the page without its grey headings, and the headings
alone. The headings picture is the difference between a picture with them and one without;
`Quickplay/QuickplayHeadings.cs` hides them for the second one. The window's edge fades are
page-coloured overlays that leave with the page, so each picture has them baked in. Other pages
leave as one picture on the content's curve. The pictures are stills, so whatever moved on the old
page stops at the click, such as the Quickplay glow. Taking them costs a frame or two, so the
switch's motion clock starts once they're ready: the fade and the new page's entry are both timed
from then, not from the click, and their first frame is the page as it was.

---

## Keyframes with a start delay

**What it does:** Starts a keyframe animation after a delay, with the element held at its first
frame until then. A page switch staggers many short slides and fades this way, each item with its
own start time and an exponential settle rather than one shared easing.

**Expected API:**
```csharp
row.Keyframes("enter", trigger, k => k
    .Delay(TimeSpan.FromMilliseconds(100 + (120 * index)))
    .Duration(220)
    .At(0, translateX: -30)
    .At(1, translateX: 0, Easing.ExponentialSettle(tau: 44)))
```

**Behavior:** `KeyframeBuilder` sets a duration and frames but no start delay, so an animation
always begins on its trigger. `.Stagger(delay)` adds a fixed step per child, which can't express
start times that grow by different amounts per channel. The delay would hold the first frame from
the trigger until the start, so the element never shows its final state early.

**Workaround:** The sample doesn't use keyframes for its timed motion. `Effects/Clocked.cs`
renders its content again on every frame from a start time until an end time, and the content
works out each channel from the time since the start with `Effects/SwitchMotion.cs`: a slide
holds its offset until its own start, then settles as From·e^(−t/τ), and a fade follows its curve
between its start and its end. A null start renders the settled state, for the first frame and
for reduced motion. Every value follows the sample's motion clock, so a sequence capture can step
it (see [A shared motion clock](#a-shared-motion-clock)). The cost is a render on the UI thread
every frame for as long as the switch runs, about two seconds.

---

## Cached pages that see new props

**What it does:** Brings a cached page back with the props its route maps to now.

**Expected API:**
```csharp
NavigationHost(nav, route => Page(route, store.Current)) with { CacheMode = NavigationCacheMode.Enabled }
// A cache hit re-runs the route map and reconciles the cached page against it.
```

**Behavior:** On a cache hit the host restores the mounted control and the element it last
rendered. It re-runs the route map only when a connected animation is pending, so a page whose
props come from outside the route shows its old props until the host renders again.

**Workaround:** Pages take no props. They read everything from context and stores, so a cached
page is never stale.

---

## Back navigation from the mouse

**What it does:** Goes back on the Back key, Alt+Left and the mouse's back button, anywhere in
the window, including over controls that handle their own input.

**Expected API:**
```csharp
UseSystemBackButton(nav, root, mouseButtons: true);
```

**Behavior:** `UseSystemBackButton` handles the keyboard only. It subscribes to the window
content's `KeyDown` with `+=`, so keys a focused control marks handled never reach it, and it
needs a `Window`. The extended hook would also go back on `PointerPressed` with
`IsXButton1Pressed`, listen with `handledEventsToo`, and accept a root element.

**Workaround:** The shell adds `KeyDown` and `PointerPressed` handlers to its root element with
`AddHandler(..., handledEventsToo: true)`.

---

## Selection state for custom items

**What it does:** Exposes selection on items that aren't list items, such as pivots and album
tiles, so Narrator announces "selected" and the item supports the selection pattern.

**Expected API:**
```csharp
Button(label, onClick).Selected(isSelected)
```

**Behavior:** The item would get an automation peer with the `SelectionItem` pattern
(`IsSelected`, `Select`), and its container one with the `Selection` pattern.

**Workaround:** `Shell/ChromeButton.cs` sets `.ItemStatus("Selected")` and
`.PositionInSet(position, size)`, so Narrator reads the state and the position. The selection
patterns aren't exposed.

---

## Draw order separate from tree order

**What it does:** Draws a layer above or below its siblings without moving it in the tree, so
tab and reading order stay as written.

**Expected API:**
```csharp
Border(chrome).ZIndex(1)
```

**Behavior:** Sets `Canvas.ZIndex`, which every panel uses for draw order and hit testing. Tab
order still follows the tree.

**Workaround:** `Layer` in `Shell/BassoonShell.cs` calls `Canvas.SetZIndex` from `.Set(...)`.

---

## Keyboard-only focus visuals

**What it does:** Shows a focus outline in the app's own style, and only once the keyboard is in
use, like CSS `:focus-visible`.

**Expected API:**
```csharp
Button(label, onClick).FocusVisual(Border(null).BorderThickness(1).BorderBrush(ring), keyboardOnly: true)
```

**Behavior:** In this sample's captures, WinUI's system focus visual draws around the control
that gets focus at start-up, before any input, even though it reports `FocusState.Pointer`.
Reactor has no modifier for `UseSystemFocusVisuals`, and nothing that says whether focus came
from the keyboard.

**Workaround:** `Shell/ChromeButton.cs` turns `UseSystemFocusVisuals` off with `.Set(...)` and
draws its own outline on `GotFocus` when `Effects/KeyboardFocus.cs` says the keyboard is in use.
The shell records the last input kind from window-wide key and pointer handlers. The Collection
panes do the same on their focus surface, which also clears `FocusVisualPrimaryThickness` and
`FocusVisualSecondaryThickness` because a `Border` has no `UseSystemFocusVisuals`.

---

## Clipping to a rectangle

**What it does:** Cuts a subtree off at a rectangle in its own coordinates, so content that
scrolls past a pane's edge is hidden there rather than at the window's.

**Expected API:**
```csharp
Canvas(tiles).Clip(new Rect(left, top, width, height))
```

**Behavior:** Sets `UIElement.Clip` to a `RectangleGeometry` and updates it when the rectangle
changes. A clip is a XAML property, not a composition one, so it would leave the element's
implicit transitions and pooling alone. It would also reset the clip when the control goes back
to the element pool.

**Workaround:** `Effects/Clipping.cs` adds `ClipTo(rect)` to a canvas, a grid and a border. It
sets the clip with `.Set(...)` and clears it again on unmount: the pool doesn't reset `Clip` when
it takes a `Grid`, `Border` or `Canvas` back, so without that a later use of the same control
would keep an old clip. The sample uses it in these places:

- `Collection/AlbumGrid.cs`: the albums pane draws a tile row while its top is above the pane's
  bottom edge, and the clip cuts the last row there, as the original does.
- `Pages/QuickplayPage.cs` clips its page at the window's edges, because Quickplay's third column
  of small tiles and, once there is history, its pins block and history column run past them.
- `Shell/ChromeButton.cs`: Now Playing's Back ring and its glow run past the button's box on the
  left, the right and below, and only the window's top cuts them. The button draws inside a
  canvas, so layout never clips the drawing, and clips it at the box's top edge only.
- `Shell/BottomGlow.cs`, `Quickplay/QuickplayGlow.cs`, the Now Playing mosaic and scrim, the
  tooltip and the Quickplay captions keep their drawing inside the window or their own box.

At 125 % the window is 692.8 DIP tall, which isn't a whole number of DIPs. Layout's floats can
then put a bottom-aligned element's top plus its height a hair past the window's bottom (the Now
Playing scrim lands at 538.4000244 + 154.3999939), and `RenderTargetBitmap` rounds its bounds
up, so a capture comes out one device row taller than the window although nothing visible is
drawn there. That is why the glow bitmaps and the scrim are clipped to the window. The capture's
list of elements that reach past the window misses this, because it allows half a device pixel;
rendering each layer on its own finds it.

---

## Lists that scroll by whole rows

**What it does:** Scrolls a list or a grid by whole rows, with no inertia and no partial rows at
the top, and draws the app's own scrollbar. The original's panes move a fixed number of rows per
wheel notch and use a square grey thumb with small arrows.

**Expected API:**
```csharp
VirtualList(items, key, view) with { ScrollUnit = ScrollUnit.Row, ScrollBar = ScrollBarStyle.Custom(theme) }
```

**Behavior:** `VirtualList` and `ItemsRepeater` sit in a `ScrollViewer`, which scrolls by DIPs,
animates the wheel and draws the system scrollbar. A row-unit mode would keep the offset a whole
row, map a wheel notch to a row count, page by the rows that fit, and still build only the
visible rows.

**Workaround:** `Collection/ListPane.cs` and `Collection/AlbumGrid.cs` keep the offset in whole
rows and build only the rows in the window, so a long library builds a screenful at a time.
`Collection/PaneScrollbar.cs` draws the thumb and arrows: the arrows step a row, the track pages,
and the thumb drags. One transparent surface per pane takes the wheel, pointer, keyboard and focus.

---

## Items inside a one-surface list

**What it does:** Exposes each row or tile of a list that is drawn and hit-tested as one surface,
so Narrator can move through the items and announce their selection.

**Expected API:**
```csharp
surface.AutomationItems(count, i => new AutomationItem(lines[i].Text, isSelected: selected.Contains(lines[i].Id)))
```

**Behavior:** The surface's automation peer would report a `List` with one `ListItem` child per
visible item, each with `SelectionItem` (`IsSelected`, `Select`) and `ScrollItem`, and the list
would support `Selection` and `Scroll`.

**Workaround:** Each pane is one focusable surface named after the pane (for example "Artists").
`.ItemStatus(...)` carries the current item's text, so Narrator reads the item the arrow keys
moved to. The items themselves aren't in the automation tree. See also
[Selection state for custom items](#selection-state-for-custom-items).

---

## Text fades in DIPs

**What it does:** Fades the end of a line of text to transparent between two positions given in
DIPs, so a name that is too long fades out instead of ending in an ellipsis.

**Expected API:**
```csharp
TextBlock(name).FadeOut(solidUntil: 52, clearAt: 84)
```

**Behavior:** In this sample, a `LinearGradientBrush` with `MappingMode = Absolute` used as a text
`Foreground` placed its stops in device pixels rather than DIPs. At 150% a fade meant for
52–84 DIP landed at about 35–56 DIP, both in a normal window and in a `DesktopWindowXamlSource`
island. A modifier would keep the stops in DIPs at every scale.

**Workaround:** `Theme/BassoonBrushes.cs` builds the fade with `RelativeToBoundingBox` stops, set as
fractions of the measured text width that `Theme/BassoonType.cs` passes in. Relative stops scale
correctly, and they use the bounds of the whole text block even when it is built from one run per
character.

---

## Sized boxes inside a Canvas

**What it does:** Lets a `Canvas`, shape or image placed inside another `Canvas` change its
`Width` or `Height` and be laid out at the new size.

**Expected API:** None. `Canvas(...).Width(w).Height(h)` inside a `Canvas` should just work.

**Behavior:** WinUI treats `Canvas`, shapes and images as non-layout elements. When one of them
sits inside a `Canvas` and its `Width` or `Height` changes, it isn't re-measured unless something
else under it is already waiting for layout, so the parent keeps arranging it at its old size.
Shapes still draw at their new size, but a `Canvas`'s background, hit testing and
`RenderTargetBitmap` bounds use the old one. In this sample the window briefly opens larger at
startup, and the Now Playing text box kept that larger width after the window shrank back. The
reconciler could catch this by calling `InvalidateMeasure()` when it changes the size of a
non-layout element whose parent is a `Canvas`.

**Workaround:** A box that changes size inside a `Canvas` is a `Border` (a layout element) around
its content, so a size change re-measures it. Fidelity captures also check that the render is
exactly the window's size: on a mismatch they list the elements that reach past the window and
write no file, so a stale box can't slip into a capture unnoticed.

---

## Opacity masks

**What it does:** Fades a whole subtree (pictures, outlines and text alike) to transparent along
a gradient. Quickplay fades its content out over the outer 10 DIPs at both sides of the window.

**Expected API:**
```csharp
Canvas(slots, tiles).OpacityMask(LinearGradient(...))
```

**Behavior:** WinUI 3 has no `UIElement.OpacityMask`. The composition route is a
`CompositionMaskBrush` over a `CompositionVisualSurface` of the content, painted on a sibling
`SpriteVisual`. The surface needs the content's own visual, and calling `GetElementVisual()` on a
Reactor-managed element turns off its implicit transitions and keeps it out of the element pool.
A modifier could own the sibling visual and the surface. The masked result would also have to
show up in `RenderTargetBitmap` captures.

**Workaround:** `Shell/BassoonShell.cs` covers each side of the window with a 10-DIP rectangle
filled with a gradient from the page colour to transparent (`BassoonBrushes.EdgeFade`, drawn by
`QuickplayPage.EdgeFade`). Over a solid page colour this gives exactly what a mask would:
page + f × (content − page). The fade belongs to the window, not the page, so content that slides
in darkens under it. During a switch the gradient takes the colour of the wash under it, which is
still one solid colour at any moment. The trick only works while the page under the ramps is one
solid colour: over the Now Playing background, which shows through as Quickplay fades out, the
overlay would show. The overlays sit above the page content and below the window edges and the
chrome, and high contrast turns them off.

Two places can't use the overlays, and both bake the mask into a picture instead.
`PageFadeOut.CaptureAsync(host, edgeFade: true)` takes a `RenderTargetBitmap` of the content,
multiplies every premultiplied pixel at column c of the outer 10 DIPs by (c + 0.5) / 10, and
hands the pixels back as a `WriteableBitmap`. Switching from Quickplay to Collection uses it: the
picture of Quickplay fades out over a wash that is turning white, so a page-coloured overlay
would show as dark bars at both sides. Drawn over anything at opacity o, the picture gives
under + o × f × α × (content − under), which is what a mask on the live content would give.
Opening Now Playing from Quickplay is the other place: the pictures Quickplay leaves as fade out
over the Now Playing background, so `PageFadeOut.FadeEdges` bakes the same ramp into each of them
(see [Page transitions without a visual handoff](#page-transitions-without-a-visual-handoff)).

The overlays also cover what is under the content, not only the content. Over a solid page that
makes no difference, but Quickplay's glow reaches the right-hand edge at some window widths. At
1012 DIPs wide the overlay darkens the glow there by up to one colour level, where a mask would
leave it alone.

---

## Font features on text runs

**What it does:** Turns an OpenType feature on for part of a line. The sample uses one stylistic
set on digits in every weight and another on ampersands in Regular and Bold, because those
alternate forms have the widths of the original's figures and ampersands.

**Expected API:**
```csharp
new RichTextRun("1:41") { StylisticSets = [1] }
TextBlock("1:41").StylisticSet(1)
```

**Behavior:** WinUI sets OpenType features through the `Typography` attached properties, which
work on any text element, including a single `Run`. `RichTextRun` only carries bold, italic,
strikethrough and flow direction, and no modifier sets them on a whole `TextBlock` either. A run
property, or one typography record shared by `TextBlock`, `RichTextBlock` and runs, would cover
it. It would write the off state as well as the on state, so a run that is patched with new text
never keeps a feature from before.

**Workaround:** `Effects/TextMeasure.cs` splits a line so that a run needing a feature holds only
those glyphs. A setter on the label (`BassoonType.Text`) walks the paragraphs after each mount and
update and writes both stylistic sets on every run. The width probe turns on the same features,
so the measured advances match what renders.

---

## Lines and boxes at fractional positions

**What it does:** Draws a hairline or a filled box at a fractional DIP position with anti-aliased
edges. A 1-DIP line at x = 10.3 puts 70% of its ink in one pixel column and 30% in the next at
100%. The original draws the ends of the transport bar's progress track this way; its scrollbars
and pane dividers sit on whole pixels. Pictures need it too: Quickplay's small album tiles sit on
half pixels, so their outer pixel rows and columns are only half covered by the art.

**Expected API:**
```csharp
Rectangle().Width(1).Height(h).Fill(color).Canvas(10.3, top).LayoutRounding(false)
Image(cover).Width(83).Height(83).Canvas(835.5, 184.5).LayoutRounding(false)
```

**Behavior:** Layout rounding puts each element's origin and size on whole device pixels, so a
`Rectangle` at a fractional Canvas position lands on the nearest pixel with crisp edges. That is
right for most lines (see [Device-pixel snapping](#device-pixel-snapping)), but not for these. A
modifier for WinUI's `UseLayoutRounding` on one element, or a shape that keeps an exact position,
would cover them.

**Workaround:** `BassoonGlyphs.ExactRect` puts a `Path` on the whole device pixel at or before the
target and draws the box inside it at the remaining fraction, so the path geometry carries the
fractional part and the renderer anti-aliases the edges. A picture can't use that trick, because
an image brush is snapped with its element. `Quickplay/QuickplayTiles.cs` resamples each
half-pixel tile in managed code instead: it decodes the cover at the tile's device size, spreads
it over every device pixel the box touches with an area filter, and shows the result in a
rectangle on whole pixels, so each edge pixel carries the share of the box that covers it.

---

## Curves at small radii

**What it does:** Draws arcs, rounded corners and small curved shapes whose radius is only a
pixel or two with the edge coverage of the true curve.

**Expected API:** None new. `Path` curves flattened finely enough for their radius.

**Behavior:** The renderer flattens curves into straight segments with a tolerance of about a
quarter of a device pixel. Large shapes don't show it, but small ones change: a 0.45-DIP corner
becomes one chord that cuts about twice the true arc's area off the corner pixel, a hole of
radius 1 becomes a polygon inside the circle, so the pixels beside it read darker, and the
lobes of a 10-DIP filled heart lose up to 0.16 of their edge pixels' coverage. A tolerance
relative to the radius, or exact-area antialiasing of curves, would draw them as designed.

**Workaround:** `GlyphBuilder.FlattenCurves` turns each arc and cubic curve into chords within
0.01 device px of the curve before the path reaches the renderer. The small curved glyphs use
it: the collection header's device icon and heart, the bar's drop targets, repeat and shuffle,
and the transport rings. Glyphs that were checked before it existed keep their geometry. The
device's hole radius is 1.04 rather than 1, so the pixels beside the hole come out half open,
as in the original.

---

## Strokes that draw the same every time

**What it does:** Draws a thin outline, such as a 1-DIP heart, with the same pixels on every run,
whatever else is in the window.

**Expected API:** None new. `Path` strokes realised the same way each time.

**Behavior:** The same stroked path, at the same position and scale, came out with different
pixels in different captures. The bar's 1-DIP heart outline landed in one of two stable states
that differed by up to 24 levels on a few edge pixels, and which one appeared changed with
unrelated content elsewhere in the window, such as an open tooltip. Filled paths in the same
captures never varied. A stroke that is realised the same way each time, or a way to turn a
stroke into fill geometry, would let fidelity captures compare outlines exactly.

**Workaround:** `GlyphBuilder.ClosedStroke` turns a closed outline into fill geometry before it
reaches the renderer: a band along each flattened segment and a round wedge on the outside of
every bend. Together they cover exactly the points within half the stroke width of the centre
line, the shape of a stroke with round joins. The bar and row hearts are drawn this way, and the
fill also lands closer to the true outline than the renderer's stroke did.

---

## Setters that keep skip-equality

**What it does:** Lets a helper attach a `.Set(...)` callback to every element it returns without
making each render patch those elements again.

**Expected API:** None new. `.Set(static x => ...)` with the same static lambda should compare
equal from one render to the next.

**Behavior:** `.Set` copies the setters into a new array with the callback added, and elements
compare setter arrays by reference. Two renders of the same label never compare equal, even when
the callback is the same cached static lambda, so the reconciler patches the control and runs the
setter every time. Comparing the arrays item by item would let unchanged elements skip, because
the delegates of a static lambda are equal.

**Workaround:** `Theme/BassoonType.cs` builds one template `RichTextBlockElement` with its setter
and mount action, and every label is a `with` copy of it. A record copy keeps the same setter
array, so a label whose text, size and brush haven't changed still compares equal and is
skipped.

---

## Text antialiasing mode

**What it does:** Chooses how an element's text is antialiased and how much contrast the
renderer adds, so light text on a dark page can match a design's stroke weight.

**Expected API:**
```csharp
TextBlock("collection").TextAntialiasing(TextAntialiasing.Grayscale, enhancedContrast: 0)
```

**Behavior:** WinUI draws XAML text with grayscale antialiasing and exposes no rendering mode,
gamma or contrast setting. Light text on a dark page therefore renders heavier than in the
original: small captions and labels on the dark pages carry about 7 to 24% more ink at the same
colour, while their peak brightness matches. A per-element setting that reaches DirectWrite's
rendering parameters would close the gap. Drawing the text into a surface with Direct2D could
control it today, but would give up XAML text and its accessibility.

**Workaround:** None. The dark pages keep their measured text colours and accept the heavier
strokes; the fidelity checks expect the difference.

---

## Audio levels for visualisers

**What it does:** Gives a component the loudness of the playing song in a few frequency bands,
so it can draw a visualiser in step with the music.

**Expected API:**
```csharp
var levels = UseAudioLevels(player, bands: 7); // dB per band, updated every frame
```

**Behavior:** `MediaPlayer` plays a file without exposing its samples. A live tap needs an
`IBasicAudioEffect` added to the player, which must be an activatable WinRT component, or an
`AudioGraph`, which replaces the player and its media controls. A hook would hide that choice,
report the levels on the UI thread at the frame rate and line them up with the position the
listener hears.

**Workaround:** `Playback/GlowAnalysis.cs` decodes each song once on a worker thread with
`MediaTranscoder` into a temporary 16-bit WAV file, measures the bands with a small FFT and keeps
the levels for every 4096-sample block in an in-memory cache. The next song in the queue is
measured while the current one plays. `Shell/BottomGlow.cs` looks the levels up by the engine's
position and glides between blocks, so a pinned position always draws the same glow and the
fidelity captures stay repeatable. The glow draws its bars straight into a `WriteableBitmap`
each frame, outside the reconciler, and renders again only when the song, the playback state or
the window changes.

---

## Reading the cursor position

**What it does:** Tells a component where the mouse cursor is right now, relative to its window,
before any pointer event has reached it and even while the cursor is outside the window.

**Expected API:**
```csharp
Point? cursor = window.CursorPosition; // DIPs from the client area's top-left; null when unknown
```

**Behavior:** WinUI reports the pointer only through pointer events, and those start once the
pointer moves over an element. A page that lays itself out from where the cursor is when it
loads has nothing to read until then. The Quickplay strip rests by the cursor's place across the
window, including when the page opens from a pivot or Back with the cursor still over the chrome.
Reactor already polls `GetCursorPos` for its own window drag and placement but doesn't expose it.
The property would convert screen pixels to the client area's DIPs with the content's scale.

**Workaround:** `Effects/CursorPosition.cs` calls `GetCursorPos` and `ScreenToClient` on the
window's handle and divides by the content scale. `Pages/QuickplayPage.Pan.cs` reads it when the
page loads and on each visit; the fidelity captures take the position from `--pointer-x`.

---

## Blend modes

**What it does:** Draws an element onto what's behind it with a blend mode other than plain
"over", such as multiply.

**Expected API:**
```csharp
Rectangle().Fill(coversBrush).BlendMode(BlendMode.Multiply)
```

**Behavior:** XAML composes every element over the ones behind it, and has no blend modes. The
composition route is a `CompositionEffectBrush` with a blend effect over a backdrop brush. That
needs an effect description from Win2D or a hand-written `IGraphicsEffect`, and a backdrop brush
is invisible to `RenderTargetBitmap`. The Now Playing covers are grey and multiply a slowly moving
colour wash.

**Workaround:** For a grey layer, multiplying by a lightness L is the same as drawing black at
opacity 1 − L on top. `NowPlaying/MosaicRenderer.cs` draws the covers that way as one shade
bitmap, and `NowPlaying/MosaicAnimator.cs` lays it over the wash texture from
`NowPlaying/WashField.cs`. The wash has one texel per 4 DIPs and is stretched with the GPU's
linear filtering, so a frame only rewrites a small texture until the covers move. Under
`--fixture` the mosaic is drawn in colour through a fixed wash on the CPU instead.

---

## A shared motion clock

**What it does:** Gives every animation one clock that the app or a test can stop and set, so a
frame sequence renders at exact times with the same animation code that runs live.

**Expected API:**
```csharp
using (MotionClock.Freeze())
{
    for (var n = 0; n <= frames; n++)
    {
        MotionClock.Set(TimeSpan.FromSeconds(n / 60.0));
        await window.CaptureAsync($"{n:D4}.png");
    }
}
```

**Behavior:** Live, the clock is real time. Frozen, it only moves when it's set, and everything
that animates reads it: keyframes, implicit transitions, staggered entrances, interval and
animation-frame hooks, and the composition animations behind them. Composition animations could
follow it by pausing them and setting their progress each step.

**Workaround:** `Effects/MotionClock.cs` is the sample's clock. Animations read `MotionClock.Now`
instead of the system time, and `Effects/FrameClock.cs` renders the component again each frame
and works out every value from that reading. The timed motion therefore uses no keyframes or
implicit transitions: the page switch, the Now Playing entry and its info replay, the queue, the
glow, the wash, the mosaic swaps, the bar clock and the auto-hide timer all follow the clock. A
sequence capture (`--capture-seq`, see [Window capture](#window-capture-for-fidelity-checks))
freezes it, fires a trigger and sets it for each frame. Three things still run on their own time,
because they use an implicit transition or a dispatcher timer: the album tile's press darkening,
the tooltip's delay and its open and close fades (its press fade follows the clock), and the
timer that clears the playback hint. Double-click detection, the caption buttons' held-button
poll, and a few 50 ms debounce, resize-settle and retry delays stay on real time on purpose,
because they don't animate anything.

---

## Shape fills that update

**What it does:** Updates a `Rectangle` or `Ellipse` when only its fill, stroke, stroke thickness
or corner radii change.

**Expected API:** None new. `Rectangle().Fill(brush)` should patch the native shape whenever
`brush` changes.

**Behavior:** Reactor skips a leaf's update when the old and new elements compare equal. For
`RectangleElement` and `EllipseElement` that comparison (`ShallowEquals` in Reactor's
[`Element.cs`][element-cs]) checks only the setters, so a render that changes nothing but the
fill is skipped and the shape keeps its old brush. The `PathElement` arm next to them shows the
fix: compare `Fill` and `Stroke` with `BrushesEqual`, and compare the scalar properties as well.
A shape with a `.Set(...)` callback never compares equal (see
[Setters that keep skip-equality](#setters-that-keep-skip-equality)), which hides the bug.

[element-cs]: https://github.com/microsoft/microsoft-ui-reactor/blob/28a87225540879d357f274c10e29af25cb0aa3bc/src/Reactor/Core/Element.cs

**Workaround:** `Effects/ShapeFill.cs` adds `.Paint(brush)`. It sets the fill and also stamps the
brush into the element's attached data, which the comparison does check. The same brush still
compares equal, so an unchanged shape keeps its skip; `Theme/BassoonBrushes.cs` caches one solid
brush per colour for that reason. Every rectangle and ellipse in the sample uses `.Paint`. Before
it, the Now Playing cover stayed black after its art loaded, the window's corner pixel kept the
previous mood's colour after a page switch, and Quickplay tiles that moved after their first
render kept the cover placed for their earlier position.

---

## Popup menus

**What it does:** A small menu with the app's own look (a flat box with a 1-px border and a soft
shadow, the app's font and row height, a hover band, a dot on the current choice) that opens at a
point in the window, takes the focus, and closes on a press outside it, Escape or Tab. The sort
links on the collection headers open one.

**Expected API:**
```csharp
MenuFlyout(link, RadioMenuItem("a-z", "sort", isChecked: sort == SortOrder.AToZ, onClick: ...), ...)
    .Look(new MenuLook(Background: box, Border: rule, Font: menuFont, ItemHeight: 19, Hover: band))
    .Placement(MenuPlacement.At(x, y))
```

**Behavior:** `MenuFlyout(...)` opens WinUI's `MenuFlyout`, whose look comes from its control
templates and theme resources: padding, rounded corners, the font size and the background. A flat
menu means replacing the `MenuFlyoutPresenter` and `MenuFlyoutItem` templates, which needs XAML.
The flyout also renders in a popup outside the page's visual tree, so `RenderTargetBitmap` of the
root leaves it out and a [fidelity capture](#window-capture-for-fidelity-checks) can't show it.
A framework menu would take a look record or a row template, and either render inside the window
or offer a capture path that includes open popups.

**Workaround:** `Shell/BassoonMenu.cs`. `BassoonMenuService`, provided through a context, holds the one
open menu, and `BassoonMenuLayer` draws it in the window above every page, over a transparent layer
that closes it on a press outside. The box is one focusable surface. The pointer highlights and
invokes rows; the arrow keys, Home, End and an item's first letter move the highlight; Enter or
Space invokes it. Escape, Tab, a press outside, losing the focus, deactivating the window and
changing pages close it, and the focus goes back to the control that opened it. The surface's name
is the highlighted item, and its position in the set is the item's, so Narrator reads it the way it
reads the lists (see [Items inside a one-surface list](#items-inside-a-one-surface-list)); a
framework menu would expose `Menu` and `MenuItem` peers instead. The sort link is a real `Button`
with its chrome cleared, laid over the drawn link with hit testing off, so the keyboard and
Narrator reach a button they can invoke while the header's own surface keeps the pointer.

---

## Context menu requests

**What it does:** Opens an item's own menu when the user asks for one: a right-click, a touch or
pen press-and-hold, the menu key or Shift+F10. A pointer request opens it at the pointer, a key
request under the focused item. Albums, artists and songs have one: play, play a Smart DJ mix, pin
to Quickplay, add to the songs playing now.

**Expected API:**
```csharp
Border(...).OnContextRequested((sender, e) =>
    Open(e.TryGetPosition(sender, out var at) ? RowAt(at) : focusedRow, at))
```

**Behavior:** `.WithContextFlyout(element)` attaches a WinUI flyout and leaves the timing to WinUI,
but the menu then has WinUI's look (see [Popup menus](#popup-menus)), and there is one flyout per
element, where a [one-surface list](#items-inside-a-one-surface-list) has to know which row is
under the pointer. WinUI's `UIElement.ContextRequested` event covers both: it is raised for every
way of asking for a context menu, and it gives the position when the pointer asked. Reactor has no
modifier for it.

**Workaround:** each surface handles the two halves itself. `.OnRightTapped`, which is raised for a
right-click and for a touch or pen press-and-hold, opens the menu at the pointer for the row or
tile under it. The surface's key handler opens it under the focused item when
`ContextMenus.IsMenuKey` sees the menu key or Shift+F10. Both paths go through `ContextMenus` in
`Shell/ContextMenus.cs`, which builds the items and tells `BassoonMenuService` which element gets the
focus back.

---

## Graphics capability and remote sessions

**What it does:** Tells the app when to keep its backgrounds still: in a remote session, where every
frame crosses the network, and on a GPU that is slow at composition effects. In basic graphics the
Now Playing mosaic is drawn once and never swaps a cover or moves its wash, the bottom glow is off,
and every animation collapses to a short fade.

**Expected API:**
```csharp
var graphics = UseGraphicsCapability();   // Full or Basic; re-renders when it changes
var reduced = UseReducedMotion();         // with an app-level override, such as a command-line switch
```

**Behavior:** `UseReducedMotion()` reads the system's animation setting, and nothing can override
it, so a test run that must not depend on the machine's settings can't turn it off, and a user
can't turn it on for one app. Reactor has nothing for the other two signals: whether the session
is remote (`GetSystemMetrics(SM_REMOTESESSION)`) and whether effects are fast
(`CompositionCapabilities.AreEffectsFast`, with its `Changed` event). Each component that animates
also has to read the preference and decide on its own; there is no switch that pauses every
ticker-driven redraw or composition animation at once.

**Workaround:** `Effects/GraphicsCapability.cs` reads both signals and is a store with `Subscribe`,
so the shell reads it through `UseExternalStore`. The compositor's `Changed` event refreshes it, and
so does every change of the window's activation, because a session that turns remote raises no
event. `--graphics auto|full|basic` overrides the choice; a capture's `auto` means full, so the
capture doesn't depend on the machine it runs on. The shell folds basic graphics,
`--reduced-motion` and the system setting into one reduced-motion value and provides it through a
context, and each animated component (the pages' switch, the mosaic, the glow, the tiles, the
tooltips and the bar's equaliser) reads it.

---

## Implicit transitions that reset

**What it does:** Removes an implicit opacity transition from a control once its element stops
declaring one, and before the control goes back to the pool, so a recycled control never fades
with an earlier owner's timing.

**Expected API:** None new. An element without `.OpacityTransition(...)` would mean no
transition, whatever the control had before.

**Behavior:** The reconciler applies only the transitions an element declares, and on update it
re-applies them only when the new element declares some, so a transition that an element drops
stays on its control. The pool turns away a control with a scale, rotation or translation
transition but takes one with an opacity transition, and its clean-up leaves `OpacityTransition`
set, so the next element to rent that control animates every opacity change with the old
timing.

**Workaround:** The tooltip's press fade sets its opacity every frame on a `Border` that sets
`OpacityTransition = null` through `.Set(...)` on every render (`Shell/BassoonTooltip.cs`), so a
stale transition can't smooth the linear fade into a lagging curve.

---

## Text that moves by fractions of a DIP

**What it does:** Lets text slide by fractions of a device pixel, so a heading that rises slowly
moves smoothly instead of a whole pixel at a time.

**Expected API:**
```csharp
TextBlock(heading).TextHinting(TextHinting.Animated).Translation(0, dy, 0)
```

**Behavior:** WinUI snaps each line's baseline to a whole device pixel, even while a composition
translation moves the text block; only the horizontal position stays fractional. Quickplay's
headings rise 38.9 DIP over about a second as the page comes in, so they move in whole-pixel steps
and sit up to half a pixel from their curve between steps. Direct2D has a draw option that turns
this snapping off (`D2D1_DRAW_TEXT_OPTIONS_NO_SNAP`), and WPF has `TextHintingMode.Animated`, but
WinUI exposes neither. A `BitmapCache` on the moving text made no difference in captures.

**Workaround:** None. The headings move with `.Translation(...)` and keep the half-pixel error.
Drawing a heading into a bitmap for the length of the rise, and moving the bitmap with linear
filtering, would follow the curve exactly.

---

## Shape edges with exact coverage

**What it does:** Antialiases a filled shape's edges by the exact area of each pixel the shape
covers, so diagonal and curved edges read the same coverage as a model of the shape.

**Expected API:** None new. `Path` fills antialiased by exact area, or a quality option that
asks for it.

**Behavior:** Horizontal and vertical `Path` edges read their true coverage, but diagonal and
curved edges come out on a coarse grid of about 1/16 steps and miss the true area by up to 0.12.
Measured on Now Playing's Back button against its exact-area coverage, the arrow's tip read
0.42 / 0.32 / 0.81 instead of 0.37 / 0.19 / 0.93, the lower arm's front edge 0.31 instead of
0.19, and the ring's outer edge 0.96 instead of 0.99. The arrow has only straight edges and the
ring was already flattened to within 0.01 device px, so the error is in how the renderer samples
coverage, not in the geometry.

**Workaround:** `Effects/ExactInk.cs` rasterises the Back arrow and ring on the CPU with
`Effects/Coverage.cs`, the scanline code the glyph glows use, at 32 scanlines per pixel row, and
draws the result as a [pixel buffer](#images-from-pixel-buffers) on a whole device pixel. Every
checked pixel then lands within 0.01 of the exact area. The bitmaps are cached per glyph, scale,
offset and colour, so a state change swaps a cached image. High contrast keeps the `Path`, so the
system colour still applies, and other glyphs keep their paths. One side effect is still
unexplained: at 150 % the extra bitmap shifts about 25 pixels elsewhere on the Now Playing page,
around the queue's playing row and the progress track, by up to 3 levels out of 255. Drawing the
same Back as paths leaves those pixels unchanged, and 100 % is unaffected.

---

## Group opacity

**What it does:** Fades a group of overlapping elements as one picture, so the layers inside it
don't show through each other while the group is partly transparent.

**Expected API:**
```csharp
Grid(shadow, frame, art).Opacity(o).GroupOpacity()
```

**Behavior:** A parent's `Opacity` multiplies into each child, and each child then blends on its
own, so partway through a fade the lower layers show through the upper ones. Now Playing's album
fades in over 0.41 s while it grows, and the original fades it as one picture. Faded child by
child, the shadow shows through the white frame and the frame through the art. In the middle of
the fade that is up to 64 levels out of 255 away from a fade of the whole picture. Setting
`CacheMode = BitmapCache` on the group made no difference, in `RenderTargetBitmap` captures or in
a `PrintWindow` grab of the live window.

**Workaround:** `NowPlaying/AlbumBlock.cs` has a `Flatten` prop. While the entry fades or grows
the album, the block composites its shadow, frame and art on the CPU into one premultiplied
[pixel buffer](#images-from-pixel-buffers) and draws that in place of the live layers, which stay
mounted underneath at no opacity. Once the album is at rest, the live layers take over again. At
rest the two draw byte-identical pixels at 100 %, 125 % and 150 %, so the hand-over doesn't show.
The pictures Quickplay leaves as (see
[Page transitions without a visual handoff](#page-transitions-without-a-visual-handoff)) are the
same idea for a whole page.
