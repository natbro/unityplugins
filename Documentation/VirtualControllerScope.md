# Scope: on-screen touch controls via GCVirtualController

On-screen controls for Apple.GameController, built on `GCVirtualController` in its `hidden` mode, where Unity draws
the controls and the framework translates values into `GCController` events.

Not currently supported: the string never appears in this repository, in any commit, on either of Apple's upstream
branches (`main`, `2025-beta1`), or in a GitHub code search across `apple/unityplugins`. The native wrapper exports
eight functions and all of them are read-side, for physical controllers.

| [Home](../README.md) | [Quick Start Guide](Quickstart.md) | [Redistribution](Redistribution.md) |
| :---: | :---: | :---: |

## Why the engine draws the controls

`GCVirtualControllerConfiguration.hidden` exists for exactly this. With it false, the system draws the controls in a
touchable full-screen overlay; with it true, the app draws its own UI and calls `-setValue:forButtonElement:` and
`-setPosition:forDirectionPadElement:`, which the framework turns into ordinary `GCController` events.

The overlay is not just intrusive. It carries two costs that matter specifically to games:

- **A composition phase.** Putting a `UIView` overlay above the game's surface pulls the Apple system compositor into
  the frame path, which costs roughly a frame of latency.
- **Feedback that drifts out of sync with input.** UIKit rendering can happen in animation-loop frames ahead of the
  game's own. The input itself arrives on time, but the on-screen control's visual response can land out of step with
  it. That reads to a player as input lag even when the input is not late, and apparent input lag is as bad as real
  input lag as far as the player is concerned.

The second is the more insidious, because profiling will not show it as latency. Both go away when the engine owns the
drawing, which is what `hidden` is for.

This is settled, not a comparison: **Mode B (`hidden = true`) is the design.** It requires iOS 17.

## Platform reach

From the SDK header, which is the authoritative source since Apple's web documentation renders client-side:

```objc
API_AVAILABLE(ios(15.0)) API_UNAVAILABLE(macos, tvos) API_UNAVAILABLE(visionos)
```

iOS only, and `setValue` / `setPosition` are iOS 17+. The plug-in builds native libraries for five platforms, so the
native additions fence to iOS and the C# reports the feature unavailable everywhere else. The existing wrapper already
uses `@available` and `#if os(...)`, so there is a pattern to follow.

## Architecture: the control UI is only a value producer

The important property, on both platforms, is that **nothing in the existing read path changes.**

```
        Unity-drawn on-screen controls  (platform neutral)
                        |
                normalized values per input
                        |
        +---------------+----------------+
        |                                |
   iOS 17+                          everywhere else
   setValue / setPosition           Unity OnScreenButton / OnScreenStick
        |                                |
   appears as a GCController        appears as a Gamepad
        |                                |
   AppleNativeGameControllerBackend  InputSystemGameControllerBackend
        |                                |
        +---------------+----------------+
                        |
             GCControllerService, unchanged
```

On iOS, a virtual controller *is* a `GCController`, so `GameControllerWrapper_GetConnectedControllers` and
`PollController` pick it up with no changes at all.

Off iOS the symmetry is exact, and it is not a coincidence worth passing up. Unity's `OnScreenControl` calls
`InputSystem.AddDevice(layoutName)` and tags the result with usage `"OnScreen"`, so a control path of
`<Gamepad>/buttonSouth` synthesizes a real `Gamepad`. `InputSystemGameControllerBackend` already enumerates
`Gamepad.all`, so it sees the synthesized device with **zero changes**.

So on both paths the control UI produces values, the platform's own mechanism turns them into a controller, and the
backend that already exists reads that controller. `IGameControllerBackend` does not change. That is what makes this
one feature rather than two.

The consequence for the build: write the control UI against a small sink interface rather than against the native
calls, and let the existing backend selection decide where values go.

```csharp
public interface IVirtualControllerSink
{
    bool IsAvailable { get; }
    void SetButton(GCControllerInputName input, float value);
    void SetDirectionPad(GCControllerInputName input, Vector2 position);
}
```

## Reusing the glyph artwork

The on-screen controls should label themselves from the `ControllerGlyphCollection` that already ships, rather than
carrying a second set of art. The curated Kenney subset already contains everything the faces need: `xbox_button_a/b/x/y`,
`playstation_button_cross/circle/square/triangle`, `generic_button`, the d-pads, sticks, and triggers, each with an
`_outline` variant.

The question a virtual controller raises is *which family to show*, since it belongs to none of them. The answer should
be the game's choice rather than a fixed one: a game that shows Xbox prompts in its menus should show Xbox faces on its
on-screen stick. So the control UI takes a `GCControllerType` to present, defaulting to the collection's generic
fallback, and asks the existing collection for each glyph. Nothing new to author, and a project that has already
swapped in its own art gets that art here too.

This also settles a question left open when the glyph system was built. `GetSymbolForInputName` returns `Texture2D`,
matching the native API, but uGUI's `Image` wants a `Sprite`. The cheapest resolution is in the importer: have
`ControllerGlyphTexturePostprocessor` set `textureType = Sprite`, which leaves the `Texture2D` as the main asset and
adds a `Sprite` sub-asset. Both are then loadable from one authored file, `GetSymbolForInputName` keeps its signature,
and the control UI binds the sprite directly with no runtime `Sprite.Create` and no second copy of the art.

One caveat: `Kenney's` full pack has a `Touch` set (28 gesture glyphs -- taps, swipes, pinch) that is *not* in the
curated subset. It is for documenting gestures rather than labelling buttons, so it is not needed here, but it is worth
knowing it exists if the on-screen layer ever wants to show gesture hints.

## What still needs answering

The overlay touch question that dominated the earlier version of this scope is **moot**: with `hidden = true` there is
no overlay, so there is nothing to double-count or swallow touches.

What remains is smaller and does not gate the architecture:

- **Which elements a virtual controller accepts.** The header types `elements` as a set of `GCInput*` names but does
  not enumerate the supported subset. Confirm against the real API before finalizing the configuration builder.
- **Multi-touch behavior of the Unity control UI.** Two thumbsticks plus a face button at once is the normal case for
  a twin-stick game, and it is a known sharp edge in uGUI. This is a Unity problem rather than a `GCVirtualController`
  problem, but it is the most likely source of bugs in the control UI.
- **Haptics.** The plug-in's controller-haptics path expects a physical device. Whether a virtual controller reports
  haptics capability is untested; if it does not, the controls should fall back to `UIFeedbackGenerator` through
  Apple.CoreHaptics, which the fork already exposes.

## Status

Built and verified in the Editor, with no device and no native code:

- `IVirtualControllerSink`, `NullVirtualControllerSink`, `VirtualControllerSinks` -- main assembly, no dependencies.
- `VirtualTouch` -- a touch abstraction with a legacy-`Input` source, so the controls work under either Unity input
  backend, and the mouse stands in for a finger so the whole UI is developable in the Editor.
- `InputSystemVirtualControllerSink` and `InputSystemTouchSource` -- in the existing optional Input System assembly.
- `VirtualControl`, `VirtualControlSurface`, `VirtualStick`, `VirtualButton` -- a new optional
  `Apple.GameController.VirtualControls` assembly that depends only on `Apple.GameController`.

One deviation from the plan above, decided during the build: the Input System sink synthesizes a `Gamepad` directly
through `InputSystem.AddDevice` and `QueueStateEvent` rather than going through Unity's `OnScreenButton` and
`OnScreenStick`. Those components bundle their own touch handling and UI behavior, so using them would have meant a
second control UI for the Apple path. Synthesizing the device keeps one control UI for both platforms, and the
outcome is the same: the pad appears in `Gamepad.all` carrying the `OnScreen` usage, exactly as Unity's own do.

Touch routing is deliberately not built on uGUI's event system. A finger is matched to a control when it goes down
and stays with that control until it lifts, even if it slides outside the rect. That is what a thumbstick needs, it
lets two sticks and a face button work at once, and it sidesteps the single-pointer assumptions that are the usual
cause of on-screen controls dropping the second stick.

Verified with a headless Editor harness, 17 assertions, all passing: the device appears with the right usage,
buttons and sticks and triggers read back, a trigger sets its axis without falsely setting the shoulder bit, an axis
pair thresholds into d-pad bits, release clears rather than latches, and disconnect removes the device. Critically it
also asserts the architectural claim end to end -- `InputSystemGameControllerBackend`, unmodified, enumerates the
synthesized pad and `PollController` returns the values that were written.

### Glyph binding

The on-screen controls label themselves from the `ControllerGlyphCollection` that already ships, so an on-screen
button shows the same face as the prompt in the pause menu and a project that swapped in its own art gets that art
here too.

The `Texture2D` versus `Sprite` question left open when the glyph system was built is resolved as planned, in the
importer: `textureType = Sprite` leaves the texture as the main asset, which keeps `GetSymbolForInputName`'s
signature, and adds a sprite sub-asset for UI. Both halves come from one authored file, nothing is built at runtime,
and nothing is duplicated. `KenneyGlyphImporter` also re-imports any glyph texture that predates this change, since
the postprocessor only seeds settings on first import and would otherwise leave half the pipeline empty.

`VirtualControlGlyph` takes the input from whatever control it sits on, asks the collection, and publishes the
result. It is deliberately not bound to a renderer: uGUI is an optional package rather than a guaranteed one, and a
project may be drawing with UI Toolkit or its own system, so forcing a package dependency to set one field would be
the wrong trade. The sprite is exposed as a property and through a `UnityEvent<Sprite>`; wiring that to a uGUI
`Image` is one line in the inspector and the same event serves any other renderer.

Which family to present is the game's choice, since a virtual controller belongs to none. Verified with a headless
harness, 11 assertions passing: the texture path is unchanged, sprites resolve from the same textures, family
selection and template mode work, the binder reads its input from the control it sits on and republishes when the
family changes, and an input the family genuinely lacks resolves to null rather than to the wrong art.

### One finding worth keeping

The Input System applies its **own** stick dead zone when a value is read back (defaults 0.125 to 0.925). Writing
(0.5, -0.25) and reading it returns (0.485, -0.243): the raw queued state is exact, and the difference is entirely
that processor. So a dead zone in `VirtualStick` is applied on top of one the Input System will apply anyway, which
compresses the usable range roughly twice over. `VirtualStick.DeadZone` therefore defaults to zero, and is documented
as worth setting on the Apple path, where `GCVirtualController` applies no equivalent processing. The test harness
asserts against `ReadUnprocessedValue` so it measures the sink rather than the processor.

## Work breakdown

| Piece | Rough size | Notes |
| :--- | :--- | :--- |
| Native: create, connect, disconnect, `setValue`, `setPosition` | 2-3 days | Small API, iOS-fenced, follows existing wrapper patterns |
| C# lifecycle API, availability reporting, `IVirtualControllerSink` | 2-3 days | Plus honest "unsupported" on tvOS, macOS, visionOS, and pre-iOS-17 |
| Input System sink via `OnScreen*` | 1-2 days | Mostly configuration; the device synthesis is Unity's |
| Glyph importer change to `textureType = Sprite` | half a day | Plus a `Sprite` accessor on `ControllerGlyphMap` |
| Unity control UI: stick, d-pad, buttons, triggers | 1-2 weeks | The real cost. Art, layout, safe areas, multi-touch, per-device scaling |
| Sample scene and documentation | 2-3 days | |

Call it three weeks for the cross-platform version, and the Unity control UI is both the dominant cost and the estimate
most likely to be wrong, because it is the one with taste in it. The native work is genuinely small; the API is about
six functions.

Sequencing note: build the control UI against `IVirtualControllerSink` from the first day, with the Input System sink
implemented first. It needs no device, no iOS 17, and no native build, so the whole control UI can be developed and
iterated in the Editor before any of the native work exists.
