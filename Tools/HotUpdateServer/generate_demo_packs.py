"""Build the demo hot-update layers (pure art + strings; no code payloads).
Outputs HTML-served packs into Tools/HotUpdateServer/Updates and a preview sheet.
Requires Pillow + numpy (already available in the local DSH Python runtime).
"""
from __future__ import annotations
import base64, colorsys, hashlib, io, json, math, shutil, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

BASE = Path(r"D:\UnityProjects\LumenTrail_Coop\Assets\LumenTrail\Resources\LumenTrail")
OUT = Path(r"D:\UnityProjects\LumenTrail_Coop\Tools\HotUpdateServer\Updates")
DEV = Path(r"D:\UnityProjects\hotupdate_dev")
DEV.mkdir(exist_ok=True)

def rgba(size, color=(0, 0, 0, 0)):
    return Image.new("RGBA", size, color)

def hexrgb(h):
    h = h.lstrip("#"); return tuple(int(h[i:i+2], 16) for i in (0, 2, 4))

def hsv_shift(img, hue=None, hue_shift=0.0, sat=1.0, val=1.0):
    out = img.convert("RGBA").copy(); px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            if a == 0: continue
            h, s, v = colorsys.rgb_to_hsv(r / 255.0, g / 255.0, b / 255.0)
            if hue is not None and s > 0.18: h = hue
            elif hue_shift: h = (h + hue_shift) % 1.0
            s = min(1.0, max(0.0, s * sat)); v = min(1.0, max(0.0, v * val))
            rr, gg, bb = colorsys.hsv_to_rgb(h, s, v)
            px[x, y] = (round(rr * 255), round(gg * 255), round(bb * 255), a)
    return out

def palette_map(img, mapping):
    out = img.convert("RGBA").copy(); px = out.load()
    for y in range(out.height):
        for x in range(out.width):
            r, g, b, a = px[x, y]
            if a == 0: continue
            key = "#%02x%02x%02x" % (r, g, b)
            if key in mapping:
                rr = hexrgb(mapping[key]); px[x, y] = (*rr, a)
    return out

THEME = {
    "frost": dict(name="霜灯节", title="霜灯节 · 提灯照雪", slogan="雪落灯明，愿每一粒霜光都照见归途。",
                  halo=(96, 205, 255), main=(122, 218, 255), light=(240, 253, 255), accent=(46, 125, 191),
                  warm=(255, 237, 196), dark=(13, 35, 67), deep=(18, 49, 88), gold="#dff8ff", mid="#78c9eb", low="#3e7fa9", ink="#101b32", core="#f5feff"),
    "blossom": dict(name="花朝巡行", title="花朝巡行 · 拾瓣成诗", slogan="风过花朝，沿路拾起一整个春天。",
                    halo=(255, 132, 186), main=(255, 153, 196), light=(255, 242, 247), accent=(182, 63, 112),
                    warm=(255, 224, 140), dark=(50, 18, 43), deep=(86, 30, 60), gold="#ffe4ed", mid="#ee8fb6", low="#9c456b", ink="#32162d", core="#fff4e2"),
    "star": dict(name="星夜巡礼", title="星夜巡礼 · 与光同游", slogan="把夜色铺成星图，每一次跃起都摘下一颗星。",
                 halo=(146, 120, 255), main=(183, 173, 255), light=(255, 248, 218), accent=(95, 76, 190),
                 warm=(255, 221, 128), dark=(12, 11, 42), deep=(31, 27, 82), gold="#f4e7ff", mid="#a99af0", low="#5c50a0", ink="#171238", core="#fff5d6"),
}

def stamp(img, pattern, x0, y0, color, alpha=255):
    px = img.load()
    for j, row in enumerate(pattern):
        for i, ch in enumerate(row):
            if ch == "#":
                x, y = x0 + i, y0 + j
                if 0 <= x < img.width and 0 <= y < img.height: px[x, y] = (*color[:3], alpha)
    return img

SNOW = ["...#...", "#..#..#", ".#.#.#.", "..###..", ".#.#.#.", "#..#..#", "...#..."]
BLOSSOM = [".#.#.#.", "#######", ".#####.", "#######", ".#.#.#."]
STAR = ["...#...", "...#...", "#..#..#", ".#####.", "#..#..#", ".#####.", "...#..."]

def coin(theme):
    t = THEME[theme]; im = Image.open(BASE / "ui_moon_coin.png").convert("RGBA")
    if theme == "frost":
        im = palette_map(im, {"#fff2a8": "#c4efff", "#ffd65c": "#71c9f1", "#4b2869": "#1d4b7d"})
        im = hsv_shift(im, hue=None, sat=1.15, val=1.03); stamp(im, SNOW, 19, 7, hexrgb("#2a87b8")); stamp(im, SNOW, 22, 19, hexrgb("#ffffff"))
    elif theme == "blossom":
        im = palette_map(im, {"#fff2a8": "#ffe6ef", "#ffd65c": "#ff94bd", "#4b2869": "#8d315d"})
        im = hsv_shift(im, hue=None, sat=1.0, val=1.04); stamp(im, BLOSSOM, 20, 8, hexrgb("#9c3867")); px = im.load(); px[23, 11] = (*hexrgb("#ffe07a"), 255)
    else:
        im = palette_map(im, {"#fff2a8": "#e6ddff", "#ffd65c": "#9284ff", "#4b2869": "#241a62"})
        im = hsv_shift(im, hue=None, sat=1.08, val=1.08); stamp(im, STAR, 19, 8, hexrgb("#ffd86e"))
        px = im.load()
        for x, y, c in [(25, 10, (255, 242, 178)), (26, 10, (255, 242, 178)), (25, 11, (255, 242, 178)), (24, 11, (255, 242, 178))]: px[x, y] = (*c, 255)
    return im

def lantern(theme, variant=0):
    t = THEME[theme]; im = Image.open(BASE / f"lantern_{variant}.png").convert("RGBA")
    im = palette_map(im, {"#ffe890": t["gold"], "#c8a850": t["mid"], "#8a702a": t["low"], "#14101e": t["ink"], "#fff8c0": t["core"]})
    if theme == "frost":
        stamp(im, SNOW, 13, 14, hexrgb("#2f85b8")); px = im.load(); px[16, 17] = (*hexrgb("#f7feff"), 255)
    elif theme == "blossom":
        stamp(im, BLOSSOM, 13, 15, hexrgb("#a33b69")); px = im.load(); px[16, 17] = (*hexrgb("#ffe27e"), 255)
    else:
        stamp(im, STAR, 13, 14, hexrgb("#ffd568")); px = im.load(); px[16, 17] = (*hexrgb("#fff8df"), 255)
    return im

def star_poly(cx, cy, n, r1, r2, rot=0.0):
    pts = []
    for k in range(n * 2):
        a = rot + k * math.pi / n; r = r1 if k % 2 == 0 else r2
        pts.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    return pts

def radial_halo(size, color, inner=0.0, peak=0.48, power=1.7):
    import numpy as np
    yy, xx = np.mgrid[0:size, 0:size].astype("float32")
    c = (size - 1) / 2.0; d = np.sqrt((xx - c) ** 2 + (yy - c) ** 2) / (size * 0.5)
    a = np.clip(1.0 - d, 0, 1) ** power
    arr = np.zeros((size, size, 4), dtype="uint8"); arr[..., 0] = color[0]; arr[..., 1] = color[1]; arr[..., 2] = color[2]; arr[..., 3] = np.clip(a * 255 * peak * 2.0, 0, 255).astype("uint8")
    return Image.fromarray(arr, "RGBA")

def soft_glow(im, cx, cy, radius, color, alpha):
    layer = rgba(im.size); d = ImageDraw.Draw(layer)
    for r in range(radius, 0, -2):
        a = int(alpha * (1 - (r / (radius + 1))) ** 1.4)
        d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=(*color, a))
    return Image.alpha_composite(im, layer)

def draw_snowflake(im, cx, cy, radius, color, width=2, twigs=True):
    d = ImageDraw.Draw(im)
    for k in range(6):
        a = k * math.pi / 3
        x2, y2 = cx + math.cos(a) * radius, cy + math.sin(a) * radius
        d.line([(cx, cy), (x2, y2)], fill=(*color, 255), width=width)
        if twigs:
            for sign in (-1, 1):
                b = a + sign * math.pi / 3
                bx, by = cx + math.cos(a) * radius * .60, cy + math.sin(a) * radius * .60
                d.line([(bx, by), (bx + math.cos(b) * radius * .32, by + math.sin(b) * radius * .32)], fill=(*color, 255), width=1)
    d.ellipse((cx - 2, cy - 2, cx + 2, cy + 2), fill=(255, 255, 255, 255))
    return im

def draw_petal(im, cx, cy, length, width, angle, fill, edge=None, hi=None):
    layer = rgba(im.size); d = ImageDraw.Draw(layer)
    pts = []
    for i in range(24):
        a = 2 * math.pi * i / 24
        px = math.cos(a) * length * .52; py = math.sin(a) * width * .5 * (0.72 + 0.28 * (1 + math.cos(a)))
        x = cx + px * math.cos(angle) - py * math.sin(angle); y = cy + px * math.sin(angle) + py * math.cos(angle)
        pts.append((x, y))
    d.polygon(pts, fill=(*fill, 255))
    if edge:
        d.line(pts + [pts[0]], fill=(*edge, 255), width=1)
    if hi:
        d.ellipse((cx - length * .22, cy - width * .17, cx + length * .05, cy + width * .15), fill=(*hi, 200))
    return Image.alpha_composite(im, layer)

def draw_n_star(im, cx, cy, n, r1, r2, color, rot=0.0, core=True):
    layer = rgba(im.size); d = ImageDraw.Draw(layer); d.polygon(star_poly(cx, cy, n, r1, r2, rot), fill=(*color, 255))
    if core: d.ellipse((cx - 2.2, cy - 2.2, cx + 2.2, cy + 2.2), fill=(255, 255, 255, 255))
    return Image.alpha_composite(im, layer)

def endless_dust(theme, frame):
    t = THEME[theme]; s = 24; cx = cy = 12.0; im = rgba((s, s))
    im = soft_glow(im, cx, cy, 11, t["halo"], 90)
    if theme == "frost":
        a = frame * math.pi / 12
        # six-armed shard, rotate a little each frame
        layer = rgba((s, s)); d = ImageDraw.Draw(layer)
        for k in range(6):
            ang = a + k * math.pi / 3; r = 8.0 if k % 2 == 0 else 6.0
            d.line([(cx - math.cos(ang) * r, cy - math.sin(ang) * r), (cx + math.cos(ang) * r, cy + math.sin(ang) * r)], fill=(*t["light"], 255), width=2)
        d.ellipse((cx - 3, cy - 3, cx + 3, cy + 3), fill=(255, 255, 255, 255))
        im = Image.alpha_composite(im, layer)
        im = Image.alpha_composite(im, layer.copy())
    elif theme == "blossom":
        for k, (ang0, rad) in enumerate([(-.9, 0), (.2, 1), (1.0, -1)]):
            if k > frame: continue
            im = draw_petal(im, cx + rad * 2, cy - rad, 13, 8, ang0 + frame * .18, t["main"], t["accent"], t["light"])
    else:
        n = 4 if frame == 0 else (5 if frame == 1 else 4); r1 = 9.0 + frame * .4
        im = draw_n_star(im, cx, cy, n, r1, 2.8, t["main"], rot=frame * math.pi / 16)
        im = draw_n_star(im, cx, cy, n, r1 * .55, 1.6, t["light"], rot=frame * math.pi / 16, core=False)
    return im.resize((s, s), Image.Resampling.NEAREST) if im.size != (s,s) else im

def endless_light(theme, frame):
    t = THEME[theme]; s = 40; c = 20.0; im = rgba((s, s))
    im = soft_glow(im, c, c, 19, t["halo"], 160)
    if theme == "frost":
        rot = frame * math.pi / 18
        layer = rgba((s, s)); d = ImageDraw.Draw(layer)
        for k in range(6):
            a = rot + k * math.pi / 3
            d.line([(c - math.cos(a) * 15, c - math.sin(a) * 15), (c + math.cos(a) * 15, c + math.sin(a) * 15)], fill=(*t["main"], 255), width=3)
            d.line([(c - math.cos(a) * 14, c - math.sin(a) * 14), (c + math.cos(a) * 14, c + math.sin(a) * 14)], fill=(*t["light"], 255), width=1)
            bx, by = c + math.cos(a) * 9, c + math.sin(a) * 9
            for sg in (-1, 1):
                b = a + sg * math.pi / 3
                d.line([(bx, by), (bx + math.cos(b) * 6, by + math.sin(b) * 6)], fill=(*t["light"], 255), width=2)
        im = Image.alpha_composite(im, layer)
        im = Image.alpha_composite(im, draw_n_star(rgba((s, s)), c, c, 4, 6, 1.7, t["warm"], rot=frame * .4))
    elif theme == "blossom":
        rot = -.5 + frame * .16
        for k in range(5):
            ang = rot + k * 2 * math.pi / 5
            px, py = c + math.cos(ang) * 8.2, c + math.sin(ang) * 8.2
            im = draw_petal(im, px, py, 19, 15, ang, t["main"] if k % 2 else (255, 183, 211), t["accent"], t["light"])
        im = Image.alpha_composite(im, draw_n_star(rgba((s, s)), c, c, 5, 6.4, 3.3, t["warm"], rot=frame * .22))
        d = ImageDraw.Draw(im); d.ellipse((c - 1.5, c - 1.5, c + 1.5, c + 1.5), fill=(255, 255, 255, 255))
    else:
        rot = frame * math.pi / 24
        im = Image.alpha_composite(im, draw_n_star(rgba((s, s)), c, c, 8, 16, 4.2, t["main"], rot=rot))
        im = Image.alpha_composite(im, draw_n_star(rgba((s, s)), c, c, 4, 13, 2.1, t["light"], rot=rot))
        d = ImageDraw.Draw(im); d.ellipse((c - 3.2, c - 3.2, c + 3.2, c + 3.2), fill=(255, 255, 255, 255)); d.ellipse((c - 1.2, c - 1.2, c + 1.2, c + 1.2), fill=(*t["warm"], 255))
    return im

def dust_frame(theme, frame):
    t = THEME[theme]; s = 16; c = 7.5; im = rgba((s, s))
    if theme == "frost":
        rot = frame * math.pi / 16; layer = rgba((s, s)); d = ImageDraw.Draw(layer)
        for k in range(3):
            a = rot + k * math.pi / 3
            d.line([(c - math.cos(a) * 6, c - math.sin(a) * 6), (c + math.cos(a) * 6, c + math.sin(a) * 6)], fill=(*t["light"], 255), width=2)
        layer = draw_n_star(layer, c, c, 4, 4.0, 1.2, t["main"], rot=rot)
        return layer
    if theme == "blossom":
        return draw_petal(im, c, c, 12 - (frame % 2), 7, -.6 + frame * .23, t["main"], t["accent"], t["light"])
    return draw_n_star(im, c, c, 4 if frame % 2 == 0 else 5, 6.2, 2.5, t["main"] if frame % 2 == 0 else t["warm"], rot=frame * .3)

def sparkle_small(theme):
    t = THEME[theme]; s = 12; c = 5.5; im = rgba((s, s))
    if theme == "frost":
        d = ImageDraw.Draw(im)
        d.line([(c, 0), (c, 11)], fill=(*t["light"], 255), width=2); d.line([(1, c), (10, c)], fill=(*t["light"], 255), width=1)
        d.line([(3, 3), (8, 8)], fill=(*t["main"], 255), width=1); d.line([(8, 3), (3, 8)], fill=(*t["main"], 255), width=1)
        d.ellipse((c - 1.5, c - 1.5, c + 1.5, c + 1.5), fill=(255, 255, 255, 255)); return im
    if theme == "blossom":
        for k in range(4):
            a = k * math.pi / 2 + .35
            im = draw_petal(im, c + math.cos(a) * 2.6, c + math.sin(a) * 2.6, 6.5, 4.2, a, t["main"], None, t["light"])
        return im
    im = draw_n_star(im, c, c, 4, 6, 1.5, t["light"], rot=.15); return im

def pickup(theme, name):
    im = Image.open(BASE / (name + ".png")).convert("RGBA")
    if theme == "blossom":
        if name == "pickup_feather":
            im = hsv_shift(im, hue=.94, sat=1.15, val=1.06); stamp(im, BLOSSOM, 13, 7, hexrgb("#8e2f60")); px = im.load(); px[16, 10] = (*hexrgb("#ffe27e"), 255)
        else:
            im = hsv_shift(im, hue=None, hue_shift=-.06, sat=1.08, val=1.06); stamp(im, BLOSSOM, 12, 11, hexrgb("#a23c68")); px = im.load(); px[15, 14] = (*hexrgb("#ffe27e"), 255)
    else:
        if name == "pickup_feather":
            im = hsv_shift(im, hue=.73, sat=1.15, val=1.08); stamp(im, STAR, 13, 7, hexrgb("#ffe27e"))
        else:
            im = hsv_shift(im, hue=.68, sat=1.08, val=1.08); stamp(im, STAR, 12, 11, hexrgb("#fff1b0"))
    return im

def banner(theme):
    t = THEME[theme]; W, H = 720, 320; im = Image.new("RGB", (W, H), t["dark"]); px = im.load()
    top, bot = t["deep"], t["dark"]
    for y in range(H):
        u = y / (H - 1); c = tuple(int(top[i] * (1 - u) + bot[i] * u) for i in range(3))
        for x in range(W): px[x, y] = c
    im = im.convert("RGBA")
    # stars / snow dots / petals background
    import random
    rnd = random.Random({"frost": 102, "blossom": 203, "star": 304}[theme])
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    for _ in range(120):
        x, y, sz = rnd.randrange(W), rnd.randrange(H), rnd.choice([1, 1, 2, 2, 3])
        col = t["light"] if rnd.random() > .3 else t["main"]
        a = rnd.randrange(45, 190); d.ellipse((x, y, x + sz, y + sz), fill=(*col, a))
    im = Image.alpha_composite(im, layer)
    # big moon right
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    mx, my, mr = 548, 150, 98
    for rr, al in [(mr + 26, 25), (mr + 16, 45), (mr + 8, 80)]:
        d.ellipse((mx - rr, my - rr, mx + rr, my + rr), fill=(*t["halo"], al))
    if theme == "star":
        d.ellipse((mx - mr, my - mr, mx + mr, my + mr), fill=(*t["warm"], 255)); d.ellipse((mx - mr + 36, my - mr - 14, mx + mr + 36, my + mr - 14), fill=(*t["dark"], 255))
    else:
        d.ellipse((mx - mr, my - mr, mx + mr, my + mr), fill=(*t["light"], 245)); d.ellipse((mx - mr + 6, my - mr + 10, mx - mr + 48, my - mr + 36), fill=(*t["main"], 110)); d.ellipse((mx + 20, my + 22, mx + 48, my + 43), fill=(*t["main"], 90)); d.ellipse((mx - 48, my + 38, mx - 22, my + 62), fill=(*t["main"], 95))
    # hills silhouette
    hill = [(0, H)] + [(0, 254), (120, 236), (230, 268), (350, 244), (480, 272), (610, 246), (720, 260), (720, H)]
    d.polygon(hill, fill=(*t["dark"], 240))
    im = Image.alpha_composite(im, layer)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    if theme == "frost":
        # hanging lanterns and snowflakes
        for lx, ly, s in [(80, 116, 1.0), (152, 176, .72), (602, 228, .65)]:
            d.line([(lx, 0), (lx, ly - 34 * s)], fill=(168, 215, 244, 220), width=2)
            d.rounded_rectangle((lx - 23 * s, ly - 30 * s, lx + 23 * s, ly + 30 * s), radius=7, fill=(45, 111, 154, 255), outline=(192, 240, 255, 255), width=2)
            d.ellipse((lx - 15 * s, ly - 18 * s, lx + 15 * s, ly + 16 * s), fill=(255, 242, 202, 255))
            stamp_snow_vector(layer, lx, ly, 11 * s, (42, 123, 166))
        for sx, sy, sr in [(260, 92, 15), (335, 158, 10), (435, 88, 12), (684, 88, 13), (638, 44, 8)]:
            draw_snowflake(layer, sx, sy, sr, t["main"], 2, True)
    elif theme == "blossom":
        # branch + blossoms
        d.line([(0, 110), (90, 92), (150, 114), (230, 158), (285, 154)], fill=(78, 35, 54, 255), width=6)
        d.line([(90, 92), (106, 48), (140, 34)], fill=(78, 35, 54, 255), width=5); d.line([(150, 114), (176, 78), (215, 64)], fill=(78, 35, 54, 255), width=4)
        for bx, by, sz, ang in [(105, 44, 24, -.4), (142, 34, 20, .3), (178, 78, 24, .2), (216, 64, 17, -.2), (250, 145, 20, .7), (70, 103, 17, -.3)]:
            draw_flower(layer, bx, by, sz, ang, t)
        for _ in range(26):
            x, y = rnd.randrange(20, 500), rnd.randrange(20, 230); a = rnd.random() * 2
            draw_petal(layer, x, y, rnd.randrange(7, 15), rnd.randrange(4, 8), a, t["main"] if rnd.random() > .4 else (255, 187, 212))
    else:
        # constellation lines and comet
        pts = [(46, 86), (118, 132), (170, 76), (240, 120), (302, 62), (370, 110), (448, 72)]
        d.line(pts, fill=(170, 160, 255, 150), width=2)
        for i, (x, y) in enumerate(pts):
            r = [5, 4, 6, 4, 5, 4, 6][i]; d.ellipse((x - r, y - r, x + r, y + r), fill=(255, 244, 200, 255)); d.ellipse((x - r - 1, y - r - 1, x + r + 1, y + r + 1), outline=(*t["main"], 190), width=1)
            draw_n_star(layer, x, y, 4, r + 8, 2.0, t["light"], rot=.0, core=False)
        # comet left-lower
        d.line([(294, 250), (180, 210), (88, 176)], fill=(*t["main"], 160), width=8)
        d.line([(294, 250), (180, 210), (88, 176)], fill=(*t["light"], 220), width=3)
        draw_n_star(layer, 295, 250, 4, 24, 5, t["warm"], rot=.45)
        for sx, sy, sr in [(476, 248, 8), (390, 188, 5), (628, 70, 9), (325, 180, 4)]:
            draw_n_star(layer, sx, sy, 4, sr, sr * .28, t["light"], rot=.1)
    im = Image.alpha_composite(im, layer)
    # border
    d = ImageDraw.Draw(im); d.rounded_rectangle((5, 5, W - 6, H - 6), radius=24, outline=(*t["main"], 190), width=2); d.rounded_rectangle((12, 12, W - 13, H - 13), radius=19, outline=(255, 255, 255, 36), width=1)
    # title typography
    try:
        f_big = ImageFont.truetype(r"C:\Windows\Fonts\msyhbd.ttc", 66); f_small = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 21); f_tiny = ImageFont.truetype(r"C:\Windows\Fonts\consola.ttf", 16)
    except Exception:
        f_big = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 66); f_small = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 21); f_tiny = ImageFont.load_default()
    # soft title shadow
    d.text((44, 126), t["name"], font=f_big, fill=(0, 0, 0, 170), stroke_width=2, stroke_fill=(0, 0, 0, 120))
    d.text((42, 122), t["name"], font=f_big, fill=(*t["light"], 255), stroke_width=2, stroke_fill=(*t["accent"], 210))
    d.line([(46, 212), (330, 212)], fill=(*t["main"], 180), width=2)
    d.text((47, 228), "LUMEN TRAIL  ·  HOT UPDATE  ·  v" + {"frost": "1.0.2", "blossom": "1.0.3", "star": "1.0.4"}[theme], font=f_tiny, fill=(*t["main"], 235))
    return im.convert("RGB").convert("RGBA")

def stamp_snow_vector(layer, cx, cy, rad, color):
    d = ImageDraw.Draw(layer)
    for k in range(6):
        a = k * math.pi / 3
        d.line([(cx, cy), (cx + math.cos(a) * rad, cy + math.sin(a) * rad)], fill=(*color, 255), width=2)

def draw_flower(layer, cx, cy, radius, rot, t):
    for k in range(5):
        a = rot + k * 2 * math.pi / 5
        px, py = cx + math.cos(a) * radius * .5, cy + math.sin(a) * radius * .5
        d = ImageDraw.Draw(layer); d.ellipse((px - radius * .46, py - radius * .46, px + radius * .46, py + radius * .46), fill=(*THEME["blossom"]["main"], 240))
    d = ImageDraw.Draw(layer); d.ellipse((cx - radius * .18, cy - radius * .18, cx + radius * .18, cy + radius * .18), fill=(*THEME["blossom"]["warm"], 255))

def render_theme(theme):
    assets = {}
    for i in range(3): assets[f"endless_dust_{i}"] = endless_dust(theme, i)
    for i in range(3): assets[f"endless_light_{i}"] = endless_light(theme, i)
    assets["endless_halo_32"] = radial_halo(32, THEME[theme]["halo"], peak=.44, power=1.8)
    assets["endless_halo_64"] = radial_halo(64, THEME[theme]["halo"], peak=.44, power=1.8)
    for i in range(3): assets[f"lantern_{i}"] = lantern(theme, i)
    assets["ui_moon_coin"] = coin(theme)
    for i in range(4): assets[f"dust_{i}"] = dust_frame(theme, i)
    assets["sparkle"] = sparkle_small(theme)
    if theme in ("blossom", "star"):
        for n in ("pickup_feather", "pickup_lucky", "pickup_lucky_plain"):
            try: assets[n] = pickup(theme, n)
            except FileNotFoundError: pass
    assets["hot_event_banner"] = banner(theme)
    return assets

def save_pack(version, title, theme, notes, summary, assets, strings, published):
    packs = OUT / "packs"; packs.mkdir(parents=True, exist_ok=True)
    payloads = []; arts = []
    for key in sorted(assets):
        buf = io.BytesIO(); assets[key].save(buf, format="PNG", optimize=True); data = buf.getvalue()
        fname = key + ".png"; h = hashlib.sha256(data).hexdigest()
        payloads.append({"file": fname, "sha256": h, "base64": base64.b64encode(data).decode("ascii")})
        arts.append({"key": key, "file": fname, "sha256": h})
    pack = {"schema": 1, "version": version, "layer": {"version": version, "title": title, "art": arts, "strings": [{"key": k, "value": v} for k, v in strings.items()]}, "payload": payloads}
    raw = json.dumps(pack, ensure_ascii=False, separators=(",", ":")).encode("utf-8")
    out = packs / f"hot_{version}.json"; out.write_bytes(raw)
    sha = hashlib.sha256(raw).hexdigest()
    return {"version": version, "title": title, "publishedAt": published, "size": len(raw), "sha256": sha, "url": f"packs/hot_{version}.json", "summary": summary, "notes": notes}, raw

def main():
    if OUT.exists(): shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    strings_by = {
        "1.0.2": {"event_title": "霜灯节 · 提灯照雪", "event_slogan": "雪落灯明，愿每一粒霜光都照见归途。", "event_tip": "本期热更：无尽光屑→霜晶、光点→雪灯芯；全五关灯笼、尘屑微粒与月相币换霜蓝新铸。\n纯外观，不改变拾取、计分、数值或商店价格。"},
        "1.0.3": {"event_title": "花朝巡行 · 拾瓣成诗", "event_slogan": "风过花朝，沿路拾起一整个春天。", "event_tip": "本期热更：无尽光屑→花瓣、光点→花灯芯；灯笼换桃粉花灯，微粒换花瓣；月相币、花翎、幸运花种与幸运方块换春装。\n纯外观，不改变掉落概率、能力或玩法。"},
        "1.0.4": {"event_title": "星夜巡礼 · 与光同游", "event_slogan": "把夜色铺成星图，每一次跃起都摘下一颗星。", "event_tip": "本期热更：无尽光屑→星屑、光点→星辉；全五关灯笼、粒子与月相币换星夜外观；花翎与幸运方块换星羽/星愿外观。\n纯外观，不改变掉落概率、能力或玩法。"},
    }
    notes_by = {
        "1.0.2": ["开放「霜灯节」热更主题：主菜单与热更中心换霜夜活动横幅、活动文案", "新美术：月相币→霜蓝月币；全五关灯笼→冰蓝霜灯（灯芯保留暖光）", "无尽模式：光屑→霜晶微粒、光点→雪灯芯，配套冰蓝光晕", "尘屑与爆闪粒子→雪晶形；全部为同 key 覆盖，不改碰撞/拾取/价格"],
        "1.0.3": ["新主题「花朝巡行」：桃粉活动横幅与「拾瓣成诗」活动文案", "新美术：无尽光屑→花瓣、光点→花灯芯，光晕换桃粉", "全五关灯笼→桃粉花灯；月相币→花朝月币；尘屑/爆闪→花瓣/花星", "新增换装：花翎（羽毛冲刺）、花朝幸运方块（幸运方块类拾取物）", "纯外观热更，沿用 1.0.2 以来的皮肤层叠加规则"],
        "1.0.4": ["新主题「星夜巡礼」：靛紫活动横幅、星座连线与「与光同游」文案", "新美术：无尽光屑→四芒/五芒星屑、光点→星辉核心，配套星紫光晕", "全五关灯笼→星夜提灯；月相币→星愿月币；尘屑/爆闪→星屑/星芒", "升级换装：星羽（羽毛冲刺）、星愿幸运方块（幸运方块类拾取物）", "当前最新热更版本；不改程序集、存档、数值与原有玩法框架"],
    }
    summary_by = {
        "1.0.2": "首发热更：霜灯节主题活动外观与全套冰蓝粒子。",
        "1.0.3": "春季主题：桃粉花朝皮肤全替换，新增花翎/幸运方块花期外观。",
        "1.0.4": "当前最新：星夜巡礼主题，星屑/星辉/星灯/星愿月币全套外观。",
    }
    versions = []
    all_renders = {}
    for ver, theme, pub in [("1.0.2", "frost", "2026-12-26"), ("1.0.3", "blossom", "2026-12-26"), ("1.0.4", "star", "2026-12-26")]:
        assets = render_theme(theme); all_renders[ver] = assets
        info, raw = save_pack(ver, THEME[theme]["name"], theme, notes_by[ver], summary_by[ver], assets, strings_by[ver], pub)
        versions.append(info); print(ver, THEME[theme]["name"], len(raw), hashlib.sha256(raw).hexdigest()[:12], len(assets), "art")
    manifest = {"schema": 1, "latest": "1.0.4", "channel": "stable", "generatedAt": "2026-12-26T19:00:00+08:00", "versions": versions}
    (OUT / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    # screenshot-ready contact sheet of each theme key art
    keys = ["ui_moon_coin", "lantern_0", "endless_dust_0", "endless_light_0", "dust_0", "sparkle", "pickup_feather", "pickup_lucky", "pickup_lucky_plain"]
    sheet = Image.new("RGB", (len(keys) * 112, 3 * 130 + 30), (19, 25, 43)); d = ImageDraw.Draw(sheet); f = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 14)
    for row, ver in enumerate(["1.0.2", "1.0.3", "1.0.4"]):
        d.text((8, 4 + row * 130), ver + " " + THEME[{"1.0.2": "frost", "1.0.3": "blossom", "1.0.4": "star"}[ver]]["name"], font=f, fill=(235, 220, 175))
        for col, key in enumerate(keys):
            im = all_renders[ver].get(key)
            if im is None: continue
            scale = max(1, 80 // im.width); big = im.resize((im.width * scale, im.height * scale), Image.Resampling.NEAREST)
            x = col * 112 + (112 - big.width) // 2; y = row * 130 + 32 + (88 - big.height) // 2
            sheet.paste(big, (x, y), big)
    sheet.save(DEV / "theme_contacts.png")
    for ver in all_renders:
        all_renders[ver]["hot_event_banner"].save(DEV / f"banner_{ver}.png")
    print("manifest", (OUT / "manifest.json").stat().st_size)

if __name__ == "__main__":
    main()
