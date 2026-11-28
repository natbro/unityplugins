# Kenney Input Glyphs

Controller input artwork for platforms where the operating system does not supply input symbols.

On Apple platforms the GameController framework returns SF Symbols drawn for the exact controller the player is holding,
and none of this is used. Everywhere else there is no such service, so a game that wants to show "press A" has to bring
its own art. That is what this sample is for.

## Using it

1. Run **Apple > GameController > Build Kenney Glyph Assets**. It reads the filenames here and writes a
   `ControllerGlyphMap` per controller family plus a `KenneyGlyphCollection` asset alongside them.
2. Add a **Controller Glyph Source** component to an object in your first scene and assign `KenneyGlyphCollection`.
   From code, `ControllerGlyphs.Collection = myCollection;` does the same thing.

`GCController.GetSymbolForInputName` then returns artwork on non-Apple platforms, and keeps returning SF Symbols on
Apple ones.

## What is here

128x128 PNGs for the inputs `GCControllerInputName` addresses, across Xbox, DualShock 4, DualSense, and a generic
fallback. Glyphs ending in `_outline` are used for `GCControllerRenderingMode.AlwaysTemplate`.

This is a curated subset of Kenney's Input Prompts, which covers far more devices and inputs than this plug-in exposes.
If you need Switch, Steam Deck, keyboard and mouse, or touch gestures, download the full pack from
<https://kenney.nl/assets/input-prompts>, drop the files in here, and extend the table in `KenneyGlyphImporter.cs`.

Two inputs have no artwork by design. An Xbox controller has no touchpad, and Kenney's generic set has no d-pad or
lettered face buttons, so those requests return null rather than showing art that would mislead a player. Check
`GameControllerBackend.Current.SupportsSymbols` and fall back to a text prompt.

There is no Siri Remote set. That only matters on tvOS, where the Apple backend supplies real SF Symbols anyway.

## Higher resolutions

The bundled PNGs are 128x128, which suits prompts drawn at 32-64 points on a 2x display. Drawn much larger -- a tutorial
overlay, a control-remapping screen, a 3x display -- they will soften.

`Vector/` holds the SVG source for every bundled glyph so that is fixable without re-downloading anything:

```bash
python3 rasterize_glyphs.py --size 512
```

That overwrites the PNGs here at 512x512. Use `--out <dir>` to write elsewhere, `--only xbox` to do one family, and
`--size` for any square size. It needs one of rsvg-convert, Inkscape, ImageMagick, or cairosvg; the script names the
install commands if it cannot find one.

Re-import the folder afterwards and run **Apple > GameController > Build Kenney Glyph Assets** again so the maps point
at the new art.

Rasterizing larger is always the safe direction. Unity downscales at build time through the texture importer's Max Size,
per platform, and cannot invent detail going the other way. Glyphs import with mipmaps enabled, so one 512px asset can
serve both a small inline prompt and a large remapping screen without aliasing.

## Build size

Nothing here is in a `Resources` folder, so Unity includes a glyph in your build only if something references it. If you
never assign the collection, none of this art ships.

## License

Kenney's Input Prompts are released under Creative Commons Zero (CC0) - public domain, free for commercial use, no
attribution required. Crediting Kenney is appreciated but optional. See `Kenney License.txt` and <https://kenney.nl>.

The button symbols depicted are trademarks of their respective console makers. Showing them to tell a player which
button to press is ordinary functional use, which is what shipped games rely on.
