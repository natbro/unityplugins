# On-Screen Controls

A twin-stick touch layout that produces a real controller, with something to steer with it. Left stick moves, right
stick looks; shoulders and triggers along the top, and Menu puts the capsule back where it started.

Open `VirtualControlsSample.unity`, build to a device, and touch the controls. A capsule drives around a field of
posts, and a panel reports what the controller service is actually producing.

**Landscape.** A twin-stick layout needs two sticks, a face cluster and four shoulders along one edge, and on a phone
held upright there is no arrangement of those a thumb can reach. The scene is laid out for landscape; set the player's
orientation accordingly.

Needs `com.unity.ugui` for the visuals. The plug-in itself does not.

## What to try on device

- **Both sticks at once.** The case naive on-screen controls fail. Move and look should work independently.
- **A stick and a trigger together.** Same reason.
- **Put a thumb down anywhere in a stick's area.** The stick re-centres where you touch, rather than making you find
  it — which is why it can afford to hide itself when idle.
- **Let go of a stick.** Its artwork fades out a quarter second later and the view is clear again. The control is
  still live while hidden: put a thumb back anywhere in its area and it reappears under it.
- **Slide a finger off a stick.** It should keep tracking, because the finger belongs to that control until it lifts.
- **Slide a finger onto a control it did not start on.** It should be ignored — a finger that began on nothing stays
  on nothing, so dragging across the screen cannot grab a stick in passing.
- **Hold `LT` or `RT`.** They ramp over about a third of a second, which is how a touch control reaches an analog
  range at all, and the capsule accelerates as they do.
- **Menu** puts the capsule back where it started, which is the way back if you drive it out of sight.
- **The capsule tints with the triggers**, continuously rather than at a threshold, so the ramp is visible as a range
  instead of a switch.
- **Plug in a real controller.** A second entry appears in the readout, and it steers the capsule too, because the
  on-screen controls are just another controller as far as anything downstream is concerned.

## Why there is a capsule

The readout proves the values arrive; the capsule proves they are usable. A number changing from 0.00 to 0.63 looks
the same whether the stick is smooth or stepped and whether the dead zone eats the first third of the travel; steering
something makes both obvious in seconds.

The posts are not decoration either. A capsule crossing a bare plane has nothing to be measured against and looks like
it is standing still, so a scene with working controls and no landmarks reads as broken.

## What is actually being exercised

The controls feed whichever `IVirtualControllerSink` is registered. On iOS 17 and later that is the Apple sink, so the
values go out through `GCVirtualController` in its hidden mode and come back as a real `GCController`; everywhere else
it is the Input System sink and they arrive as a synthesized gamepad, read back by
`InputSystemGameControllerBackend`. The `sink:` line in the readout says which path is live.

So this exercises the control UI, multi-touch handling, glyph rendering, and the round trip through
`GCControllerService`.

## Glyphs

The buttons label themselves from whatever `ControllerGlyphCollection` is installed, so they show the same artwork as
the rest of a game's prompts. To see them:

1. Import the **Kenney Input Glyphs** sample.
2. Run **Apple > GameController > Build Kenney Glyph Assets**.
3. Put the generated `KenneyGlyphCollection` in a `Resources` folder, or assign it to the `Sample` object's **Glyphs**
   field.

Without a collection the buttons fall back to a text label. The scene holds no reference to the artwork on purpose:
asset references are GUIDs, and the artwork gets new ones each time the sample is imported, so a scene that pointed at
sprites directly would arrive broken.

Change **Present Glyphs As** on the `Sample` object to switch the whole layout between Xbox, DualShock, DualSense and
generic faces.

## Rebuilding the scene

The scene is generated, not hand-authored. Edit `Editor/VirtualControlsSampleBuilder.cs` and run
**Apple > GameController > Rebuild Virtual Controls Sample Scene** to regenerate it in place. That is the easier way
to change the layout, and it keeps the scene free of references that would not survive being imported elsewhere.

Positions in the builder are insets from an anchored corner, and the canvas is scaled to a constant physical size
rather than to a reference resolution. Touch controls have a correct physical size — a thumb's — so asking for that
directly is both simpler than picking a reference resolution and right on every device; a reference resolution has to
pick an orientation, and matching height shrinks a portrait design to nothing when it is rotated.

**The units are not iOS points.** Unity's `Unit.Points` is a seventy-second of an inch; an iOS point is about a
hundred and sixtieth. An iPhone in landscape is roughly 400 by 185 of these units, not 852 by 393 — so a layout
written in iOS points comes out a bit over twice its intended size, which is easy to miss on a control and obvious on
a panel that then runs off both edges of the screen.

Worth checking any layout change against the shortest screen you care about rather than the one in the editor. An SE
in landscape is 295 by 166 units, and a panel that clears the sticks comfortably on a Pro Max will sit on top of them
there.

## Shapes

Controls hit-test as the shape they look like. `VirtualControl.Shape` defaults to `Ellipse`, which inscribes the rect
— a circle on a square control — and `Rectangle` is there for a lozenge such as a shoulder button, where an inscribed
ellipse would throw away about a fifth of the area and leave both ends dead.

It is not only tidiness. A round control with a rectangular touch area has live corners outside its own artwork, and on
a stick those corners sit exactly where a thumb sliding off a neighbouring control passes through, so the wrong control
claims the finger and neither behaves.

The sample draws its plates from Unity's own built-in UI skin — a circle for the sticks, a rounded rectangle for the
shoulders — for the same reason it resolves glyphs at runtime: an imported texture gets a fresh GUID each time the
sample is imported, and a scene referencing one would arrive broken. Note that the UI skin is reached through
`AssetDatabase.GetBuiltinExtraResource`, not `Resources.GetBuiltinResource`, which returns null for it without
complaining and leaves every control drawn as a white box.

## Hiding idle sticks

`VirtualStick.AutoHide` is on by default and hides a stick's artwork `HideAfterSeconds` — a quarter second — after the
last touch. The delay is not zero so the stick does not flicker out between a finger lifting and landing again during
a quick correction.

Only the artwork is hidden, never the component: a disabled control does not hit-test, so hiding it that way would
mean a thumb landing on an idle stick did nothing at all. Activation rather than a fade, because fading needs a
renderer and the plug-in does not assume one; `OnVisualStateChanged` is the hook for a project that wants to fade.

## The uGUI adapter

`GlyphImageBinder` is the piece the plug-in deliberately does not ship: it puts a resolved glyph onto a uGUI `Image`
and swaps in a text label when none resolves. `VirtualControlGlyph` publishes a sprite without knowing what draws it,
because uGUI is an optional package and a project may be using UI Toolkit or its own renderer. This is the uGUI half,
and it is short enough to show what the equivalent costs for anything else.
