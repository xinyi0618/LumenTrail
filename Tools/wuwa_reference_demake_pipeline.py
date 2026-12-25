#!/usr/bin/env python3
"""INTERMEDIATE ONLY — reference-conditioned study for the final pixel-art demake.

(The runtime sprites come from wuwa_pixelart_pipeline.py: 192x240, 64 colours,
hard alpha and Point filtering.  Running this file directly writes only to the
non-runtime Tools/WuwaDerived256 staging folder, never to Assets.)

User states that they hold the copyright/license for these Kuro Games characters.
The six PNGs in Tools/WuwaOfficialRefs are the direct official full-body/weapon
references.  This script does NOT redraw the characters: it crops the transparent
official full-body render, resamples it at 256x320 and derives every in-game frame
from it.  The official signature weapon art is composited for the four signature
frames and as an idle weapon for Lynae / Hsin (Qingxiao's full-body render already
carries her sword).

Output is deterministic (fixed seed), Pillow + numpy only.
"""
from __future__ import annotations
import argparse
import math
import os
import random
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageOps

W, H = 256, 320
RES = Image.Resampling.LANCZOS
BIC = Image.Resampling.BICUBIC


def rgba(im):
    return im.convert("RGBA")


def trim_alpha(im, threshold=8):
    a = np.asarray(im.getchannel("A"))
    ys, xs = np.where(a > threshold)
    if len(xs) == 0:
        return im
    return im.crop((int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1))


def resize_rgba(im, size, resample=RES):
    """Down/up-sample in premultiplied space to avoid dark/white matte halos."""
    w, h = max(1, int(round(size[0]))), max(1, int(round(size[1])))
    arr = np.asarray(im).astype(np.float32) / 255.0
    arr[:, :, :3] *= arr[:, :, 3:4]
    pm = Image.fromarray(np.uint8(np.clip(arr * 255.0 + 0.5, 0, 255)), "RGBA")
    out = np.asarray(pm.resize((w, h), resample)).astype(np.float32) / 255.0
    a = out[:, :, 3:4]
    out[:, :, :3] = np.where(a > 1e-4, out[:, :, :3] / np.maximum(a, 1e-4), 0.0)
    return Image.fromarray(np.uint8(np.clip(out * 255.0 + 0.5, 0, 255)), "RGBA")


def with_alpha(im, k):
    if abs(k - 1.0) < 1e-4:
        return im
    out = im.copy()
    a = out.getchannel("A").point(lambda v: int(max(0, min(255, v * k))))
    out.putalpha(a)
    return out


def fit_body(path, flip, maxw=236, maxh=304):
    im = rgba(Image.open(path))
    if flip:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    im = trim_alpha(im, 12)
    scale = min(maxw / im.width, maxh / im.height)
    return resize_rgba(im, (im.width * scale, im.height * scale))


def fit_weapon(path, size):
    im = rgba(Image.open(path) if isinstance(path, (str, os.PathLike)) else path.copy())
    im = trim_alpha(im, 4)
    return resize_rgba(im, (size, size))


def stamp(canvas, im, cx, cy, angle=0.0, opacity=1.0, trim=True):
    if abs(opacity - 1.0) > 1e-3:
        im = with_alpha(im, opacity)
    if abs(angle) > 1e-4:
        im = im.rotate(angle, resample=BIC, expand=True)
    if trim:
        im = trim_alpha(im, 1)
    canvas.alpha_composite(im, (int(round(cx - im.width / 2.0)), int(round(cy - im.height / 2.0))))
    return im


def place_body(canvas, body, bh, angle=0.0, sx=1.0, sy=1.0, cx=None, base_y=318, dx=0.0, opacity=1.0):
    cx = W / 2.0 if cx is None else cx
    h = bh * sy
    s = h / body.height
    w = body.width * s * sx
    im = resize_rgba(body, (w, h))
    if abs(angle) > 1e-4:
        im = im.rotate(angle, resample=BIC, expand=True)
    im = trim_alpha(im, 1)
    if abs(opacity - 1.0) > 1e-3:
        im = with_alpha(im, opacity)
    x = int(round(cx + dx - im.width / 2.0))
    y = int(round(base_y - im.height))
    canvas.alpha_composite(im, (x, y))
    # bounds of the body for anchoring glows/sparkles
    return (x, y, im.width, im.height)


def blank():
    return Image.new("RGBA", (W, H), (0, 0, 0, 0))


def stamp_fx(canvas, layer, blur=5.0, glow_alpha=0.8, front=False):
    if layer.getbbox() is None:
        return
    if blur > 0:
        gl = layer.filter(ImageFilter.GaussianBlur(blur))
        gl = with_alpha(gl, glow_alpha)
        canvas.alpha_composite(gl)
    canvas.alpha_composite(layer)


def arc(layer, cx, cy, r, a0, a1, color, width=2, mode="normal"):
    d = ImageDraw.Draw(layer)
    box = [cx - r, cy - r, cx + r, cy + r]
    if mode == "normal":
        d.arc(box, a0, a1, fill=color, width=max(1, int(width)))
    elif mode == "chord":
        d.chord(box, a0, a1, fill=color)


def polyline(layer, pts, color, width=1):
    ImageDraw.Draw(layer).line(pts, fill=color, width=max(1, int(width)), joint="curve")


def bezier(p0, p1, p2, p3, n=80):
    out = []
    for i in range(n + 1):
        t = i / n
        u = 1 - t
        x = u * u * u * p0[0] + 3 * u * u * t * p1[0] + 3 * u * t * t * p2[0] + t * t * t * p3[0]
        y = u * u * u * p0[1] + 3 * u * u * t * p1[1] + 3 * u * t * t * p2[1] + t * t * t * p3[1]
        out.append((x, y))
    return out


def gradient_stroke(layer, pts, colors, width=2, alpha=235):
    """Segments with a cycling palette; wide endpoints taper naturally by alpha."""
    d = ImageDraw.Draw(layer)
    n = len(pts) - 1
    for i in range(n):
        c = colors[min(len(colors) - 1, int(i / max(1, n) * len(colors)))]
        w = max(1, int(round(width * (0.62 + 0.38 * math.sin(math.pi * (i + 0.5) / n)))))
        d.line([pts[i], pts[i + 1]], fill=(c[0], c[1], c[2], alpha), width=w)
        r = max(1, w // 2)
        d.ellipse((pts[i + 1][0] - r, pts[i + 1][1] - r, pts[i + 1][0] + r, pts[i + 1][1] + r), fill=(c[0], c[1], c[2], alpha))


def star(layer, x, y, r, color, alpha=255, rot=0.0, slim=0.23):
    d = ImageDraw.Draw(layer)
    pts = []
    for i, (dx, dy) in enumerate([(0, -r), (slim * r, 0), (0, r), (-slim * r, 0)]):
        a = math.radians(rot)
        pts.append((x + dx * math.cos(a) - dy * math.sin(a), y + dx * math.sin(a) + dy * math.cos(a)))
    d.polygon(pts, fill=(color[0], color[1], color[2], alpha))
    # a smaller crossing sparkle makes a bright four-point star
    pts2 = []
    for dx, dy in [(-r * .60, 0), (0, -slim * r * .8), (r * .60, 0), (0, slim * r * .8)]:
        a = math.radians(rot)
        pts2.append((x + dx * math.cos(a) - dy * math.sin(a), y + dx * math.sin(a) + dy * math.cos(a)))
    d.polygon(pts2, fill=(255, 255, 255, min(255, int(alpha * .88))))


def dot_glow(layer, x, y, r, color, alpha=220):
    d = ImageDraw.Draw(layer)
    d.ellipse((x - r, y - r, x + r, y + r), fill=(color[0], color[1], color[2], alpha))


def tint_rgb(im, color, k):
    arr = np.asarray(im).astype(np.float32)
    arr[:, :, 0] = arr[:, :, 0] * (1 - k) + color[0] * k
    arr[:, :, 1] = arr[:, :, 1] * (1 - k) + color[1] * k
    arr[:, :, 2] = arr[:, :, 2] * (1 - k) + color[2] * k
    return Image.fromarray(np.uint8(np.clip(arr, 0, 255)), "RGBA")


def tint_mask_alpha(im, color, k):
    """Colored translucent silhouette, retaining the art's shaded alpha."""
    out = Image.new("RGBA", im.size, (color[0], color[1], color[2], 0))
    out.putalpha(with_alpha(im, k).getchannel("A"))
    return out


# ----------------------------------------------------------------------------
# Official weapon animations (all shapes drawn at 256x320, bilinear at import)
# ----------------------------------------------------------------------------
def linna_fx(front, back, f):
    pal = [(86, 239, 232), (110, 190, 255), (194, 143, 255), (255, 143, 205), (255, 211, 115), (182, 255, 228)]
    # prismatic halo arcs
    if f == 0:
        for i, r in enumerate([116, 105, 95]):
            layer = blank()
            a0, a1 = 204 + i * 2, 338 - i * 2
            steps = 30
            for j in range(steps):
                c = pal[(j + i) % len(pal)]
                aa = a0 + (a1 - a0) * j / steps
                bb = a0 + (a1 - a0) * (j + 1) / steps + 1.0
                arc(layer, 128, 173, r, aa, bb, c + (220,), 3 - i)
            stamp_fx(back, layer, 5.5, 0.72)
        for x, y, r, c, a in [(44, 96, 9, pal[0], 240), (218, 66, 7, pal[3], 230), (230, 180, 8, pal[2], 225), (30, 190, 5, pal[4], 210), (184, 41, 4, pal[1], 210)]:
            l = blank(); star(l, x, y, r, c, a, 10); stamp_fx(front, l, 4.5, .8)
    elif f == 1:
        pts = bezier((-22, 270), (48, 175), (159, 142), (268, 76), 96)
        for i, w in enumerate((15, 10, 5, 2)):
            l = blank()
            gradient_stroke(l, pts, [(c[0], c[1], c[2], 62 + 25 * i) for c in pal], max(2, w - i * 2), 210)
            if i == 1:
                stamp_fx(back, l, 8, .80)
            else:
                back.alpha_composite(l)
        for x, y, r, c, a in [(42, 208, 8, pal[3], 235), (203, 120, 7, pal[0], 235), (229, 72, 5, pal[4], 230), (31, 138, 5, pal[2], 215)]:
            l = blank(); star(l, x, y, r, c, a, 14); stamp_fx(front, l, 4.5, .8)
    elif f == 2:
        for r, c, w in [(119, pal[2], 3), (109, pal[0], 3), (99, pal[3], 2), (89, pal[4], 2)]:
            l = blank(); arc(l, 128, 161, r, 0, 359, c + (210,), w); stamp_fx(back, l, 5.0, .7)
        for k in range(12):
            a = math.radians(k * 30 + 8)
            x, y = 128 + math.cos(a) * 118, 161 + math.sin(a) * 118
            c = pal[k % len(pal)]
            l = blank(); dot_glow(l, x, y, 2.6, c, 240); star(l, x, y, 6, c, 210, 12); stamp_fx(front, l, 3.2, .8)
    else:
        # prismatic muzzle burst on the forward/right side
        for k in range(11):
            a = math.radians(-80 + k * 11.5)
            x2 = 193 + math.cos(a) * (70 + (k % 3) * 19)
            y2 = 135 + math.sin(a) * (70 + (k % 3) * 19)
            l = blank(); polyline(l, [(193, 135), (x2, y2)], pal[k % len(pal)] + (155,), 3 if k % 2 else 2); stamp_fx(back, l, 4.0, .65)
        l = blank()
        for r, c in [(21, pal[0]), (16, pal[4]), (11, pal[3])]:
            arc(l, 193, 135, r, 0, 359, c + (235,), 3)
        stamp_fx(front, l, 4.5, .9)
        for x, y, r, c in [(233, 116, 9, pal[0]), (177, 81, 6, pal[3]), (232, 157, 6, pal[4]), (222, 91, 4, pal[2])]:
            l = blank(); star(l, x, y, r, c, 245); stamp_fx(front, l, 4.0, .8)


def hsin_fx(front, back, f):
    gold = [(255, 232, 165), (255, 200, 109), (240, 125, 93), (190, 49, 73)]
    red = [(255, 150, 128), (224, 70, 86), (166, 37, 66), (255, 226, 172)]
    if f == 0:
        for i, r in enumerate([118, 107, 96]):
            l = blank(); arc(l, 128, 158, r, 202 + i * 3, 342 - i * 2, gold[i % 4] + (215,), 3 - i)
            stamp_fx(back, l, 5.2, .72)
    elif f == 1:
        for i, r in enumerate([118, 108, 98]):
            l = blank(); arc(l, 124, 159, r, 18 + i * 2, 155 - i * 2, gold[(i + 1) % 4] + (210,), 3 - i)
            stamp_fx(back, l, 5.0, .7)
        pts = bezier((-10, 200), (45, 120), (140, 98), (265, 48), 90)
        l = blank(); gradient_stroke(l, pts, gold + red, 6, 175); stamp_fx(back, l, 6, .6)
    elif f == 2:
        for r, c, w in [(121, gold[1], 3), (110, red[1], 2), (100, gold[0], 2)]:
            l = blank(); arc(l, 128, 160, r, 0, 359, c + (205,), w); stamp_fx(back, l, 5.0, .68)
        # nine red-gold fox-fire wisps around the halo
        for k in range(9):
            a = math.radians(k * 40 + 9)
            x, y = 128 + math.cos(a) * 116, 158 + math.sin(a) * 116
            l = blank(); star(l, x, y, 6 if k % 2 else 8, red[0] if k % 2 else gold[1], 235, 10); stamp_fx(front, l, 3.3, .8)
    else:
        # golden lightning/fox-fire vertical strike behind the palace
        for dx, c, a in [(-44, gold[1], 190), (47, red[0], 175), (-72, red[1], 150)]:
            pts = [(128 + dx, 322), (126 + dx * .72, 264), (132 + dx * .78, 234), (118 + dx * .6, 195), (131 + dx * .55, 158), (125 + dx * .38, 108), (134 + dx * .3, 36)]
            l = blank(); polyline(l, pts, c + (a,), 3); stamp_fx(back, l, 6, .65)
        l = blank()
        for r, c in [(21, gold[1]), (14, red[0])]:
            arc(l, 128, 150, r, 0, 359, c + (225,), 2)
        stamp_fx(front, l, 5, .8)


def qing_fx(front, back, f):
    icy = [(184, 255, 247), (110, 230, 242), (120, 191, 255), (228, 250, 255), (94, 178, 234)]
    if f == 0:
        for i, r in enumerate([118, 108, 98]):
            l = blank(); arc(l, 128, 159, r, 154 + i * 4, 302 - i * 3, icy[i % 5] + (215,), 3 - i); stamp_fx(back, l, 5.5, .73)
        l = blank()
        for x, y, r in [(55, 91, 8), (217, 72, 7), (225, 175, 6), (44, 184, 5)]:
            star(l, x, y, r, icy[0], 245, 8)
        stamp_fx(front, l, 4.0, .85)
    elif f == 1:
        for i, r in enumerate([119, 109, 99]):
            l = blank(); arc(l, 128, 161, r, 26 + i * 3, 168 - i * 2, icy[(i + 1) % 5] + (210,), 3 - i); stamp_fx(back, l, 5.2, .73)
        pts = bezier((-18, 65), (65, 146), (141, 111), (270, 177), 95)
        l = blank(); gradient_stroke(l, pts, icy, 5, 185); stamp_fx(back, l, 6.5, .6)
    elif f == 2:
        for r, c, w in [(119, icy[0], 2), (107, icy[1], 3), (94, icy[2], 2), (81, icy[4], 1)]:
            l = blank(); arc(l, 128, 160, r, 0, 359, c + (220,), w); stamp_fx(back, l, 5.5, .72)
        for k in range(10):
            a = math.radians(k * 36 + 4)
            x, y = 128 + math.cos(a) * 115, 160 + math.sin(a) * 115
            l = blank(); star(l, x, y, 5 if k % 2 else 7, icy[k % 5], 235, 12); stamp_fx(front, l, 3.2, .8)
    else:
        # a vertical sword-seal pillar plus descending cloud ribbons
        for c, w, a in [(icy[0], 5, 115), (icy[3], 2, 240), (icy[1], 3, 190)]:
            pts = [(128, 14), (129, 98), (127, 176), (128, 316)]
            l = blank(); polyline(l, pts, c + (a,), w); stamp_fx(back, l, 6.5, .6)
        for k in range(4):
            sx = 128 + (-1 if k % 2 == 0 else 1) * (26 + k * 18)
            pts = bezier((sx, 304), (128 + (sx - 128) * .3, 253), (128 + (sx - 128) * 1.1, 224), (128 + (sx - 128) * .6, 180), 48)
            l = blank(); gradient_stroke(l, pts, icy, 3, 175); stamp_fx(back, l, 5.0, .6)
        l = blank()
        for x, y, r in [(80, 172, 5), (176, 150, 6), (194, 220, 5), (68, 239, 4)]:
            star(l, x, y, r, icy[0], 240, 18)
        stamp_fx(front, l, 3.5, .85)


CONF = {
    "xingrong": dict(full="Lynae_Full_Sprite.png", flip=True, maxw=236, maxh=306, weapon="Weapon_Spectrum_Blaster.png",
                     weapon_base=(193, 165), weapon_size=94, weapon_angle=-9.0, cx=126, fx=linna_fx),
    "luxi": dict(full="Hsin_Full_Sprite.png", flip=False, maxw=230, maxh=304, weapon="Weapon_Blooming_Jadehaven.png",
                 weapon_base=(197, 108), weapon_size=88, weapon_angle=0.0, cx=122, fx=hsin_fx),
    "feiye": dict(full="Qingxiao_Full_Sprite.png", flip=True, maxw=236, maxh=302, weapon="Weapon_Glint_of_Clouds.png",
                  weapon_base=None, weapon_size=0, weapon_angle=0.0, cx=128, fx=qing_fx),
}


def add_base_weapon(canvas, cid, cfg, bh, base_y, dx, angle, scale=1.0, opacity=1.0, weapon=None, wcx=None, wcy=None, wsize=None, wangle=None):
    if cid == "feiye":
        return
    w = weapon if weapon is not None else cfg["weapon_img"]
    base_h = cfg["base_h"]
    s = (bh / base_h) * scale
    x0, y0 = cfg["weapon_base"]
    wx = cfg["cx"] + dx + (x0 - cfg["cx"]) * s if wcx is None else wcx
    wy = base_y - (base_y - y0) * s if wcy is None else wcy
    size = cfg["weapon_size"] * s if wsize is None else wsize
    ang = cfg["weapon_angle"] + angle * 0.55 if wangle is None else wangle
    stamp(canvas, fit_weapon(w, max(1, int(round(size)))), wx, wy, ang, opacity)


def base_frame(cid, cfg, state, idx=0):
    body = cfg["body"]
    base_h = cfg["base_h"]
    cx = cfg["cx"]
    # (bh factor, angle, sx, sy, dx, base_y)
    R = {
        "idle_0": (1.000, 0, 1.00, 1.000, 0, 318),
        "idle_1": (1.003, 0, 1.00, 1.000, 0, 317),
        "jump": (0.972, 4.0, 0.98, 0.97, 0, 308),
        "fall": (0.978, -4.0, 1.00, 0.98, 0, 304),
        "wall": (0.974, 7.0, 0.98, 0.98, -2, 310),
        "dash": (0.964, -10.0, 0.94, 0.98, 2, 309),
        "hurt": (0.984, -5.0, 0.98, 0.97, -2, 312),
        "dead": (0.984, -14.0, 0.97, 0.96, -3, 304),
        "crouch_0": (0.725, 0, 1.36, 1.0, 0, 320),
        "crouch_1": (0.705, -1.0, 1.39, 1.0, 0, 320),
        "slide_0": (0.505, -7.0, 2.00, 1.0, 0, 319),
        "slide_1": (0.480, -4.0, 2.10, 1.0, 1, 319),
        "landing_0": (0.905, 0, 1.13, 1.0, 0, 318),
        "landing_1": (0.865, -1.0, 1.17, 1.0, 0, 318),
    }
    if state == "run":
        run = [(-5.0, 0.992, 1.00, 1.00, 0, 315), (-3.0, 0.990, 1.015, 0.995, 1, 312),
               (-1.0, 0.984, 1.025, 0.985, 2, 311), (-5.0, 0.991, 1.00, 1.00, 1, 314),
               (-3.0, 0.989, 0.99, 1.00, -1, 313), (-1.0, 0.985, 0.98, 1.005, -1, 311)]
        ang, bhf, sx, sy, dx, by = run[idx % 6]
    elif state == "crouchwalk":
        seq = [(-1.0, 0.724, -1.0), (0.0, 0.706, 0.0), (1.0, 0.724, 1.0), (0.0, 0.742, 0.0)]
        ang, bhf, dx = seq[idx % 4]
        sx, sy, by = 1.04 / bhf, 1.0, 320
    else:
        rkey = state if state in R else f"{state}_{idx % 2}"
        bhf, ang, sx, sy, dx, by = R[rkey]
    bh = base_h * bhf
    canvas = blank()
    rect = place_body(canvas, body, bh, ang, sx, sy, cx, by, dx)
    # coloured ghosting on the hurt/dead frames
    if state == "hurt":
        canvas = tint_rgb(canvas, (255, 70, 100), 0.50)
        l = blank(); star(l, cx + 34, by - bh * 0.72, 8, (255, 220, 170), 200, 15); stamp_fx(canvas, l, 4, .7)
    elif state == "dead":
        orig_a = canvas.getchannel("A")
        ghost = ImageOps.grayscale(canvas).convert("RGBA")
        ghost = tint_rgb(ghost, (108, 132, 194), 0.48)
        ghost.putalpha(orig_a.point(lambda v: int(v * 0.86)))
        canvas = ghost
    # Official signature weapon is present throughout traversal as a floating weapon
    # (Linna/Hsin have no weapon in their idle full-body render; Qingxiao already holds hers).
    if state not in ("dead",):
        op = 0.94 if state != "pain" else 1.0
        add_base_weapon(canvas, cid, cfg, bh, by, dx, ang, scale=1.0, opacity=op)
    else:
        add_base_weapon(canvas, cid, cfg, bh, by, dx, ang, scale=.86, opacity=.45)
    # small traversal sparkles around the floating weapon; kept minimal so the official art remains clean
    if cid in ("xingrong", "luxi") and state in ("idle_0", "idle_1", "jump", "dash"):
        l = blank()
        wb = cfg["weapon_base"]
        s = bh / base_h
        wx = cx + dx + (wb[0] - cx) * s
        wy = by - (by - wb[1]) * s
        for k in range(3):
            a = math.radians(k * 120 + (idx * 45))
            star(l, wx + math.cos(a) * cfg["weapon_size"] * s * .46, wy + math.sin(a) * cfg["weapon_size"] * s * .36,
                 3.5 if k else 4.5, (255, 241, 188) if cid == "luxi" else (151, 255, 239), 215, k * 23)
        stamp_fx(canvas, l, 3.0, .55)
    return canvas


def signature_frame(cid, cfg, f):
    body = cfg["body"]
    base_h = cfg["base_h"]
    cx = cfg["cx"]
    back, front = blank(), blank()
    cfg["fx"](front, back, f)

    # subtle translucent fractal/afterimage copies behind the official art
    if cid == "luxi":
        ghost_opts = [(-12, 3.0, .18, .24), (13, -2.0, -.18, .22), (-18, 2.0, .20, .22), (14, -3.0, -.16, .26)]
    elif cid == "feiye":
        ghost_opts = [(9, 2.0, .17, .20), (-12, -2.0, -.17, .20), (12, -1.0, .18, .19), (-10, 2.0, -.18, .22)]
    else:
        ghost_opts = [(8, 1.0, .12, .19), (-9, -1.0, -.12, .18), (10, -1.0, .14, .18), (-8, 1.0, -.14, .20)]
    canvas = blank()
    gdx, gang, gcx, gop = ghost_opts[f]
    place_body(canvas, body, base_h * .945, gang, 1.0, 0.985, cx + gdx, 314, 0, gop)
    # warm/cool ghost silhouette sheen
    sheen_col = (255, 219, 137) if cid == "luxi" else ((166, 241, 255) if cid == "feiye" else (172, 227, 255))
    sheen = tint_mask_alpha(canvas, sheen_col, 0.26)
    # keep ghost copies visible: add a faint pure silhouette shell
    canvas.alpha_composite(sheen)
    stamp_fx(canvas, back, 5.5, .72)

    # body action for each frame
    if cid == "xingrong":
        poses = [(-4.0, .955, 1.0, .985, 0, 314), (5.5, .940, 1.02, .99, 3, 314),
                 (-6.0, .954, 1.01, .985, -1, 314), (3.5, .947, 1.02, .99, 2, 311)]
        wpos = [(197, 135, 116, -8), (195, 117, 123, 23), (190, 153, 124, 70), (188, 141, 114, 12)]
        weapon = cfg["weapon_img"]
        wcx, wcy, wsize, wang = wpos[f]
        ang, bhf, sx, sy, dx, by = poses[f]
        place_body(canvas, body, base_h * bhf, ang, sx, sy, cx, by, dx)
        stamp(canvas, fit_weapon(weapon, wsize), wcx, wcy, wang)
        # bright prism sparks at the gun barrel / bubble
        l = blank()
        if f == 0:
            for x, y, r, c in [(226, 95, 6, (255, 147, 208)), (171, 108, 5, (131, 247, 234)), (218, 180, 5, (255, 223, 137))]:
                star(l, x, y, r, c, 245, 14)
        elif f == 1:
            for x, y, r, c in [(228, 60, 6, (255, 227, 138)), (219, 141, 5, (129, 244, 233)), (55, 179, 5, (255, 146, 208))]:
                star(l, x, y, r, c, 240, 10)
        elif f == 2:
            for x, y, r, c in [(36, 88, 5, (255, 150, 205)), (220, 86, 5, (183, 255, 236)), (229, 225, 6, (255, 220, 134)), (24, 223, 5, (168, 191, 255))]:
                star(l, x, y, r, c, 235, 10)
        else:
            for x, y, r, c in [(226, 113, 8, (255, 244, 182)), (176, 83, 5, (255, 145, 207)), (222, 208, 5, (125, 241, 234))]:
                star(l, x, y, r, c, 245, 10)
        stamp_fx(front, l, 4, .8)
        stamp_fx(canvas, front, 3.0, .66)
    elif cid == "luxi":
        poses = [(-2.0, .956, 1.0, .985, 0, 315), (4.0, .944, 1.01, .99, 3, 313),
                 (-5.0, .955, 1.01, .99, -2, 315), (3.0, .944, 1.02, .99, 2, 312)]
        wpos = [(197, 108, 104, 0), (196, 112, 128, 12), (196, 113, 128, -15), (187, 101, 124, 8)]
        weapon = cfg["weapon_img"]
        wcx, wcy, wsize, wang = wpos[f]
        ang, bhf, sx, sy, dx, by = poses[f]
        place_body(canvas, body, base_h * bhf, ang, sx, sy, cx, by, dx)
        stamp(canvas, fit_weapon(weapon, wsize), wcx, wcy, wang)
        l = blank()
        if f == 0:
            for x, y, r, c in [(225, 70, 6, (255, 238, 170)), (157, 111, 5, (255, 157, 134)), (34, 110, 5, (255, 222, 150)), (232, 153, 5, (242, 99, 104))]:
                star(l, x, y, r, c, 245, 16)
        elif f == 1:
            for x, y, r, c in [(218, 74, 7, (255, 242, 189)), (180, 176, 5, (255, 159, 131)), (43, 143, 5, (255, 217, 139)), (220, 219, 4, (225, 84, 95))]:
                star(l, x, y, r, c, 245, 12)
        elif f == 2:
            for x, y, r, c in [(225, 95, 5, (255, 239, 177)), (170, 129, 5, (255, 140, 126)), (31, 99, 5, (255, 220, 154)), (35, 227, 5, (238, 102, 111))]:
                star(l, x, y, r, c, 245, 15)
        else:
            for x, y, r, c in [(205, 76, 7, (255, 244, 191)), (204, 153, 6, (255, 148, 132)), (56, 96, 4, (255, 217, 146)), (224, 233, 4, (236, 99, 107))]:
                star(l, x, y, r, c, 245, 10)
        stamp_fx(front, l, 4, .8)
        stamp_fx(canvas, front, 3.0, .68)
    else:
        poses = [(0.0, .954, 1.0, .985, 0, 316), (5.0, .944, 1.01, .99, 3, 313),
                 (-5.0, .954, 1.01, .985, -2, 315), (3.0, .943, 1.02, .99, 2, 312)]
        wpos = [(195, 112, 112, -22), (169, 117, 139, 16), (92, 122, 136, -34), (132, 145, 148, 2)]
        ang, bhf, sx, sy, dx, by = poses[f]
        # behind-body larger official weapon for frames 1 and 3, in front for 0/2
        if f in (1, 3):
            wcx, wcy, wsize, wang = wpos[f]
            stamp(back, fit_weapon(cfg["weapon_img"], wsize), wcx, wcy, wang, 0.94)
        place_body(canvas, body, base_h * bhf, ang, sx, sy, cx, by, dx)
        if f in (0, 2):
            wcx, wcy, wsize, wang = wpos[f]
            stamp(canvas, fit_weapon(cfg["weapon_img"], wsize), wcx, wcy, wang, 0.96)
        # second small summoned sword echo
        if f in (1, 2):
            stamp(canvas, fit_weapon(cfg["weapon_img"], 70 if f == 1 else 64), 48 if f == 1 else 215, 198 if f == 1 else 95, 32 if f == 1 else -44, 0.58)
        l = blank()
        if f == 0:
            for x, y, r, c in [(228, 81, 6, (187, 255, 248)), (170, 92, 4, (221, 250, 255)), (35, 106, 5, (121, 203, 255)), (226, 195, 5, (114, 232, 239))]:
                star(l, x, y, r, c, 240, 12)
        elif f == 1:
            for x, y, r, c in [(219, 70, 6, (202, 250, 255)), (64, 92, 5, (129, 228, 249)), (222, 152, 4, (226, 250, 255)), (46, 232, 5, (126, 191, 255))]:
                star(l, x, y, r, c, 240, 14)
        elif f == 2:
            for x, y, r, c in [(33, 100, 5, (206, 250, 255)), (226, 90, 6, (115, 229, 244)), (213, 225, 5, (164, 228, 255)), (38, 220, 4, (222, 251, 255))]:
                star(l, x, y, r, c, 240, 10)
        else:
            for x, y, r, c in [(66, 85, 5, (200, 250, 255)), (192, 87, 5, (125, 224, 246)), (222, 203, 5, (164, 225, 255)), (38, 190, 4, (222, 251, 255))]:
                star(l, x, y, r, c, 240, 12)
        stamp_fx(front, l, 4, .8)
        stamp_fx(canvas, front, 3.0, .68)
    return canvas


def build(refs: Path, out: Path, preview: Path):
    out.mkdir(parents=True, exist_ok=True)
    preview.mkdir(parents=True, exist_ok=True) if not str(preview).lower().endswith((".jpg", ".png")) else None
    for cid, cfg in CONF.items():
        cfg["body"] = fit_body(refs / cfg["full"], cfg["flip"], cfg["maxw"], cfg["maxh"])
        cfg["base_h"] = float(cfg["body"].height)
        cfg["weapon_img"] = rgba(Image.open(refs / cfg["weapon"])) if cfg.get("weapon") else None
        # save the normalised official base for credential/traceability previews
        frames = {}
        frames["idle_0"] = base_frame(cid, cfg, "idle_0")
        frames["idle_1"] = base_frame(cid, cfg, "idle_1", 1)
        for i in range(6):
            frames[f"run_{i}"] = base_frame(cid, cfg, "run", i)
        for state in ("jump", "fall", "wall", "dash", "hurt", "dead"):
            frames[state] = base_frame(cid, cfg, state)
        for i in range(2):
            frames[f"crouch_{i}"] = base_frame(cid, cfg, "crouch", i)
        for i in range(4):
            frames[f"crouchwalk_{i}"] = base_frame(cid, cfg, "crouchwalk", i)
        for i in range(2):
            frames[f"slide_{i}"] = base_frame(cid, cfg, "slide", i)
        for i in range(2):
            frames[f"landing_{i}"] = base_frame(cid, cfg, "landing", i)
        for i in range(4):
            frames[f"signature_{i}"] = signature_frame(cid, cfg, i)
        for fn, im in frames.items():
            im.save(out / f"hero_{cid}_{fn}.png")
        print(cid, "base", cfg["body"].size, "frames", len(frames))
        # previews
        sheet = Image.new("RGB", (W * 4, H + 28), (25, 23, 38))
        dr = ImageDraw.Draw(sheet)
        for f in range(4):
            bg = Image.new("RGBA", (W, H), (25, 23, 38, 255))
            bg.alpha_composite(frames[f"signature_{f}"])
            sheet.paste(bg.convert("RGB"), (f * W, 28))
            dr.text((f * W + 10, 6), f"{cid} signature {f}", fill=(255, 233, 192))
        sheet.save(preview / f"{cid}_signature_sheet.jpg", quality=93)
        poses = ["idle_0", "run_0", "run_2", "run_4", "jump", "fall", "dash", "crouch_0", "crouchwalk_1", "slide_0", "landing_0", "idle_1"]
        ps = Image.new("RGB", (W * 6, (H + 26) * 2), (25, 23, 38))
        dr = ImageDraw.Draw(ps)
        for j, pose in enumerate(poses):
            bg = Image.new("RGBA", (W, H), (25, 23, 38, 255)); bg.alpha_composite(frames[pose])
            ps.paste(bg.convert("RGB"), ((j % 6) * W, (j // 6) * (H + 26) + 26))
            dr.text(((j % 6) * W + 8, (j // 6) * (H + 26) + 5), f"{cid} {pose}", fill=(255, 233, 192))
        ps.save(preview / f"{cid}_poses.jpg", quality=93)


if __name__ == "__main__":
    here = Path(__file__).resolve().parent
    ap = argparse.ArgumentParser()
    ap.add_argument("--refs", default=str(here / "WuwaOfficialRefs"))
    ap.add_argument("--out", default=str(here / "WuwaDerived256"))
    ap.add_argument("--preview", default=str(here / "WuwaSpritePreview"))
    a = ap.parse_args()
    build(Path(a.refs), Path(a.out), Path(a.preview))
