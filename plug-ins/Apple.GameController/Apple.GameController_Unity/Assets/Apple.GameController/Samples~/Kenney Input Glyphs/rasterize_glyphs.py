#!/usr/bin/env python3
"""Render the bundled glyph vectors to PNG at whatever resolution a project needs.

The sample ships 128px PNGs, which suit prompts drawn at 32-64 points on a 2x display. Games that draw glyphs larger
than that -- a tutorial overlay, a control-remapping screen, a 3x display -- will see them soften. The SVG source in
Vector/ is here so that is fixable without re-downloading anything: rasterize at 256 or 512 and Unity's texture importer
scales back down per platform from there.

Rasterizing larger is always the right direction. Unity can downscale at build time through the texture importer's
Max Size, per platform, and cannot invent detail going the other way.

Usage:
    python3 rasterize_glyphs.py --size 512
    python3 rasterize_glyphs.py --size 256 --out ../HighResGlyphs
    python3 rasterize_glyphs.py --size 512 --only xbox

Needs one of rsvg-convert, Inkscape, ImageMagick, or the cairosvg Python package. Install whichever is easiest:
    brew install librsvg        # rsvg-convert, fastest and most accurate
    brew install imagemagick    # magick
    pip3 install cairosvg
"""

import argparse
import pathlib
import re
import shutil
import subprocess
import sys

# SVG user units are interpreted at 96 dpi, the CSS reference pixel, so this is the factor that turns a desired pixel
# size into a density. Getting this wrong renders at the wrong size and the difference is easy to miss.
CSS_DPI = 96.0
DEFAULT_SVG_SIZE = 64.0

SCRIPT_DIR = pathlib.Path(__file__).resolve().parent
VECTOR_DIR = SCRIPT_DIR / "Vector"


def svg_width(path):
    """The SVG's declared width in user units, so density is computed from the real source size."""
    try:
        head = path.read_text(encoding="utf-8", errors="ignore")[:1024]
        match = re.search(r'width\s*=\s*"([0-9.]+)', head)
        if match:
            return float(match.group(1))
    except OSError:
        pass
    return DEFAULT_SVG_SIZE


def find_renderer():
    """Pick the best available rasterizer. Order is by output quality on these particular files."""
    if shutil.which("rsvg-convert"):
        return "rsvg-convert"
    if shutil.which("inkscape"):
        return "inkscape"
    if shutil.which("magick") or shutil.which("convert"):
        return "imagemagick"
    try:
        import cairosvg  # noqa: F401
        return "cairosvg"
    except ImportError:
        return None


def render(renderer, source, target, size):
    if renderer == "rsvg-convert":
        subprocess.run(["rsvg-convert", "-w", str(size), "-h", str(size), "-o", str(target), str(source)], check=True)
        return

    if renderer == "inkscape":
        subprocess.run(["inkscape", str(source), "--export-type=png", f"--export-filename={target}",
                        f"--export-width={size}", f"--export-height={size}"],
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        return

    if renderer == "imagemagick":
        # Render straight at the target density rather than rendering small and scaling up, which blurs the edges.
        density = int(round(CSS_DPI * size / svg_width(source)))
        binary = "magick" if shutil.which("magick") else "convert"
        subprocess.run([binary, "-background", "none", "-density", str(density), str(source),
                        "-resize", f"{size}x{size}", str(target)],
                       check=True, stderr=subprocess.DEVNULL)
        return

    if renderer == "cairosvg":
        import cairosvg
        cairosvg.svg2png(url=str(source), write_to=str(target), output_width=size, output_height=size)
        return

    raise RuntimeError(f"unknown renderer {renderer}")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--size", type=int, default=256,
                        help="Pixel size of the square output. Powers of two compress best (default: 256).")
    parser.add_argument("--out", type=pathlib.Path, default=None,
                        help="Where to write. Defaults to overwriting the PNGs next to this script, which is what you "
                             "want when replacing the bundled 128px art in place.")
    parser.add_argument("--only", default=None,
                        help="Render only glyphs whose filename contains this, e.g. xbox or playstation.")
    args = parser.parse_args()

    if not VECTOR_DIR.is_dir():
        sys.exit(f"error: no Vector/ directory next to this script (looked in {VECTOR_DIR}).")

    if args.size < 16 or args.size > 4096:
        sys.exit("error: --size should be between 16 and 4096.")

    renderer = find_renderer()
    if renderer is None:
        sys.exit("error: no SVG rasterizer found. Install one of:\n"
                 "    brew install librsvg        # rsvg-convert, recommended\n"
                 "    brew install imagemagick\n"
                 "    pip3 install cairosvg")

    out_dir = args.out if args.out is not None else SCRIPT_DIR
    out_dir.mkdir(parents=True, exist_ok=True)

    sources = sorted(VECTOR_DIR.glob("*.svg"))
    if args.only:
        sources = [s for s in sources if args.only.lower() in s.stem.lower()]

    if not sources:
        sys.exit("error: no matching .svg files to render.")

    print(f"Rendering {len(sources)} glyph(s) at {args.size}x{args.size} using {renderer} -> {out_dir}")

    failures = []
    for source in sources:
        target = out_dir / f"{source.stem}.png"
        try:
            render(renderer, source, target, args.size)
        except (subprocess.CalledProcessError, OSError) as error:
            failures.append(f"{source.name}: {error}")

    rendered = len(sources) - len(failures)
    print(f"Rendered {rendered} file(s).")

    if failures:
        print(f"\n{len(failures)} failed:", file=sys.stderr)
        for failure in failures[:10]:
            print(f"  {failure}", file=sys.stderr)
        return 1

    if out_dir == SCRIPT_DIR:
        print("\nBack in Unity, re-import the sample folder, then run "
              "Apple > GameController > Build Kenney Glyph Assets to point the maps at the new art.")
    else:
        print(f"\nMove or copy the PNGs from {out_dir} next to the glyph maps, then re-run "
              "Apple > GameController > Build Kenney Glyph Assets.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
