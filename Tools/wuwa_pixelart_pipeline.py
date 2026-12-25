#!/usr/bin/env python3
"""Final runtime 2D pixel-art sprites for 琳奈 / 心月狐 / 清宵.

The user explicitly rejected the raw high-resolution official pictures as "direct
screenshots" and asked for 2D pixel art consistent with the rest of LumenTrail.
This pipeline therefore does not install the high-res reference images in Assets.
It uses them only as drawing/reference input and outputs a strict limited-palette,
hard-alpha, hard-outline pixel-art demake:
  192x240, max 64 colours shared by all 28 frames per character, no antialias
  alpha, 1px dark silhouette outline, Point filtered, PPU192 => 1.0x1.25 world cells.
The build contains only these pixel-art PNGs, never the official screenshots.
"""
from __future__ import annotations
import argparse
import sys
import tempfile
from pathlib import Path
from PIL import Image, ImageFilter

sys.path.insert(0, str(Path(__file__).resolve().parent))
import wuwa_reference_demake_pipeline as ref

W, H = 192, 240
INK_EDGE = (34, 25, 43)
BG_KEY = (25, 23, 38)
TMP_BG = (37, 31, 48)


def resized(im):
    return im.convert("RGBA").resize((W, H), Image.Resampling.BOX)


def palette_for(path):
    """One 64-colour palette per character, sampled from its front artwork; transparent
    pixels are replaced by a single key colour so palette slots are spent on the art."""
    im = resized(Image.open(path))
    a = im.getchannel("A").point(lambda v: 255 if v > 38 else 0)
    rgb = Image.new("RGB", (W, H), TMP_BG)
    rgb.paste(im.convert("RGB"), (0, 0), a)
    q = rgb.quantize(colors=64, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    pal = Image.new("P", (1, 1))
    pal.putpalette(q.getpalette())
    return pal


def redraw(src, pal, outline=False):
    im = resized(Image.open(src))
    alpha = im.getchannel("A").point(lambda v: 255 if v > 38 else 0)
    # hard quantisation (no dithering, no smooth alpha): crisp pixel clusters
    rgb = im.convert("RGB").quantize(palette=pal, dither=Image.Dither.NONE).convert("RGB")
    a = rgb.convert("RGBA")
    a.putalpha(alpha)
    if outline:
        grown = alpha.point(lambda v: 255 if v > 32 else 0).filter(ImageFilter.MaxFilter(3))
        edge = Image.new("RGBA", (W, H), INK_EDGE + (0,))
        edge.putalpha(grown.point(lambda v: 238 if v else 0))
        edge.alpha_composite(a)
        a = edge
    return a


def main():
    here = Path(__file__).resolve().parent
    repo = here.parent
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(repo / "Assets/LumenTrail/Resources/LumenTrail"))
    ap.add_argument("--preview", default=str(here / "WuwaPixelArtPreview"))
    args = ap.parse_args()
    out, preview = Path(args.out), Path(args.preview)
    out.mkdir(parents=True, exist_ok=True); preview.mkdir(parents=True, exist_ok=True)

    with tempfile.TemporaryDirectory(prefix="lumen_wuwa_refs_") as td:
        work = Path(td)
        ref.build(here / "WuwaOfficialRefs", work, work)
        for cid, cfg in ref.CONF.items():
            pal = palette_for(work / f"hero_{cid}_idle_0.png")
            pngs = sorted(work.glob(f"hero_{cid}_*.png"))
            if len(pngs) != 28:
                raise RuntimeError(f"{cid}: expected 28 reference frames, got {len(pngs)}")
            frames = {}
            for p in pngs:
                stem = p.stem
                pix = redraw(p, pal, outline=("_signature_" not in stem))
                pix.save(out / p.name)
                frames[stem.split(f"hero_{cid}_", 1)[1]] = pix
            print(f"{cid}: 28 frames -> 192x240 limited-64 pixel art")
            for f in range(4):
                bg = Image.new("RGBA", (W, H), BG_KEY + (255,)); bg.alpha_composite(frames[f"signature_{f}"])
                bg.convert("RGB").save(preview / f"{cid}_signature_{f}_on_dark.png")
            # enlarged pinned preview (nearest keeps every hard pixel)
            ps = ["idle_0", "run_0", "run_2", "jump", "fall", "dash", "crouch_0", "crouchwalk_1", "slide_0", "landing_0", "hurt", "dead"]
            sheet = Image.new("RGB", (len(ps) * W, H), BG_KEY)
            for i, pose in enumerate(ps):
                bg = Image.new("RGBA", (W, H), BG_KEY + (255,)); bg.alpha_composite(frames[pose]); sheet.paste(bg.convert("RGB"), (i * W, 0))
            sheet.save(preview / f"{cid}_poses.jpg", quality=94)
            sig = Image.new("RGB", (W * 4, H), BG_KEY)
            for f in range(4):
                bg = Image.new("RGBA", (W, H), BG_KEY + (255,)); bg.alpha_composite(frames[f"signature_{f}"]); sig.paste(bg.convert("RGB"), (f * W, 0))
            sig.save(preview / f"{cid}_signature_sheet.jpg", quality=94)


if __name__ == "__main__":
    main()
