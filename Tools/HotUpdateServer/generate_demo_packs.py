"""Build the demo hot-update layers (pure art + strings; no code payloads).
Outputs HTML-served packs into Tools/HotUpdateServer/Updates and a preview sheet.
Requires Pillow + numpy (already available in the local DSH Python runtime).
"""
from __future__ import annotations
import base64, colorsys, hashlib, io, json, math, random, shutil, sys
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
    "newyear": dict(name="跨年夜", title="跨年夜 · 焰火迎新", slogan="钟声敲响零点，愿新一年的每一束光都为你绽放。",
                    halo=(255, 184, 96), main=(255, 196, 92), light=(255, 247, 222), accent=(208, 54, 72),
                    warm=(255, 224, 128), dark=(16, 12, 38), deep=(64, 20, 50), gold="#ffe3a1", mid="#d95255", low="#852036", ink="#26101e", core="#fff0bd"),
    "christmas": dict(name="圣诞星愿", title="圣诞星愿 · 铃响飘雪", slogan="雪落松枝，铃铛轻响，把心愿挂在最亮的那颗星上。",
                      halo=(255, 210, 128), main=(242, 88, 98), light=(255, 247, 226), accent=(42, 132, 92),
                      warm=(255, 222, 128), dark=(11, 33, 31), deep=(21, 62, 52), gold="#ffe2a2", mid="#3b8d64", low="#225a43", ink="#112c25", core="#fff4c6"),
    "spring": dict(name="新春预告", title="新春将至 · 灯火预告", slogan="灯笼先亮一步，团圆正在路上。",
                   halo=(255, 158, 92), main=(244, 86, 78), light=(255, 244, 208), accent=(176, 32, 44),
                   warm=(255, 211, 104), dark=(67, 14, 22), deep=(120, 24, 30), gold="#ffe4a0", mid="#e34b46", low="#982632", ink="#3d0e17", core="#fff3c1"),
    "crossyear": dict(name="跨年夜", title="跨年夜 · 倒计时 2027", slogan="当钟声敲响零点，让所有心愿随焰火升空。",
                      halo=(170, 150, 255), main=(255, 207, 120), light=(255, 242, 218), accent=(86, 70, 200),
                      warm=(255, 222, 140), dark=(12, 11, 42), deep=(50, 40, 130), gold="#ffe4a0", mid="#7d6fe8", low="#29235f", ink="#100d36", core="#fff2cf"),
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
    elif theme == "newyear":
        # 鎏金 + 朱红的跨年铸币：保留弯月轮廓，右上角加一簇三色小焰火。
        im = palette_map(im, {"#fff2a8": "#fff3c4", "#ffd65c": "#ff9f43", "#4b2869": "#761b31"})
        im = hsv_shift(im, hue=None, sat=1.12, val=1.04); px = im.load()
        for dx, dy, c in [(22, 8, "#fff7d6"), (23, 8, "#fff7d6"), (22, 9, "#ffd36a"), (23, 9, "#ffd36a"), (24, 10, "#63ecd6"), (20, 8, "#ff8a7a"), (22, 6, "#ffd36a"), (20, 10, "#ff8a7a")]:
            px[dx, dy] = (*hexrgb(c), 255)
    else:
        im = palette_map(im, {"#fff2a8": "#e6ddff", "#ffd65c": "#9284ff", "#4b2869": "#241a62"})
        im = hsv_shift(im, hue=None, sat=1.08, val=1.08); stamp(im, STAR, 19, 8, hexrgb("#ffd86e"))
        px = im.load()
        for x, y, c in [(25, 10, (255, 242, 178)), (26, 10, (255, 242, 178)), (25, 11, (255, 242, 178)), (24, 11, (255, 242, 178))]: px[x, y] = (*c, 255)
    return im

def lantern(theme, variant=0):
    if theme == "newyear":
        return newyear_lantern(variant)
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

def newyear_lantern(variant=0):
    """Intentionally new silhouette for New Year: round crimson palace lantern with gold caps and tassels."""
    s = 32; im = rgba((s, s)); d = ImageDraw.Draw(im)
    gold = hexrgb("#ffd36a"); pale = hexrgb("#fff2c4"); crimson = hexrgb("#d93d52"); bright = hexrgb("#ff7568")
    deep = hexrgb("#4c102b"); rim = hexrgb("#a51e3b")
    accent = [(255, 211, 106), (99, 236, 214), (255, 150, 134)][variant % 3]
    # hanging cord + top gold cap
    d.line([(16, 0), (16, 4)], fill=(*pale, 255), width=1)
    d.rounded_rectangle((10, 3, 21, 7), radius=2, fill=(*gold, 255), outline=(*deep, 255))
    d.line([(11, 6), (20, 6)], fill=(*pale, 255), width=1)
    # round body: dark outline -> rim -> crimson -> coral highlight
    d.ellipse((3, 6, 28, 27), fill=(*deep, 255))
    d.ellipse((4, 7, 27, 26), fill=(*gold, 255))
    d.ellipse((6, 9, 25, 25), fill=(*crimson, 255))
    d.ellipse((8, 10, 19, 20), fill=(*bright, 255))
    d.ellipse((9, 11, 16, 17), fill=(*pale, 255))
    # curved gold ribs
    for x in (11, 16, 21):
        d.line([(x, 10), (x - (1 if x < 16 else 0), 14), (x, 19), (x + (1 if x > 16 else 0), 24)], fill=(*rim, 255), width=1)
    # tiny firework emblem in the middle
    for k in range(8):
        a = k * math.pi / 4
        r1 = 1.6; r2 = 5.4 if k % 2 == 0 else 3.6
        d.line([(16 + math.cos(a) * r1, 17 + math.sin(a) * r1), (16 + math.cos(a) * r2, 17 + math.sin(a) * r2)], fill=(*([255, 211, 106] if k % 2 == 0 else list(accent)), 255), width=1)
    d.ellipse((15, 16, 17, 18), fill=(255, 248, 222, 255))
    # lower gold cap + swaying tassel (accent varies by variant)
    d.rounded_rectangle((11, 24, 20, 28), radius=1, fill=(*gold, 255), outline=(*deep, 255))
    d.line([(14, 28), (13, 31)], fill=(*accent, 255), width=1)
    d.line([(16, 28), (16, 31)], fill=(*gold, 255), width=1)
    d.line([(18, 28), (19, 31)], fill=(*accent, 255), width=1)
    return im

def newyear_light(frame):
    """跨年岁灯：40×40 collectible light — red-gold round lantern with a tiny burst and breathing halo."""
    s = 40; c = 20.0; t = THEME["newyear"]; im = rgba((s, s))
    im = soft_glow(im, c, 21, 19, t["halo"], 170 + frame * 14)
    layer = rgba((s, s)); d = ImageDraw.Draw(layer)
    gold = (255, 211, 106, 255); pale = (255, 242, 196, 255); deep = (68, 14, 39, 255); crimson = (218, 56, 78, 255); bright = (255, 122, 106, 255)
    accent = [(99, 236, 214), (255, 150, 134), (255, 211, 106)][frame % 3]
    # cord and caps
    d.line([(20, 0), (20, 6)], fill=pale, width=2)
    d.rounded_rectangle((15, 5, 25, 9), radius=2, fill=gold, outline=deep)
    # body
    d.ellipse((5, 8, 35, 33), fill=deep); d.ellipse((6, 9, 34, 32), fill=gold); d.ellipse((8, 11, 32, 31), fill=crimson)
    d.ellipse((10, 12, 25, 25), fill=bright); d.ellipse((11, 13, 20, 21), fill=pale)
    # ribs
    for x, bend in [(13, -1), (20, 0), (27, 1)]:
        pts = [(x, 12), (x + bend, 17), (x, 23), (x + bend, 30)]
        d.line(pts, fill=(133, 24, 55, 255), width=1)
    # golden firework medallion in center of body
    rays = 8; rot = frame * math.pi / 24
    for k in range(rays):
        a = rot + k * 2 * math.pi / rays; r1 = 2.2; r2 = 8.0 if k % 2 == 0 else 5.2
        col = gold if k % 2 == 0 else (*accent, 255)
        d.line([(20 + math.cos(a) * r1, 21 + math.sin(a) * r1), (20 + math.cos(a) * r2, 21 + math.sin(a) * r2)], fill=col, width=2 if k % 2 == 0 else 1)
    d.ellipse((18, 19, 22, 23), fill=(255, 250, 230, 255))
    # bottom cap and tassel
    d.rounded_rectangle((15, 31, 25, 36), radius=2, fill=gold, outline=deep)
    d.line([(18, 36), (17, 39)], fill=(*accent, 255), width=1); d.line([(20, 36), (20, 39)], fill=pale, width=2); d.line([(22, 36), (23, 39)], fill=(*accent, 255), width=1)
    # confetti sparks around frame-specific accents
    for k in range(4):
        a = rot * .6 + k * math.pi / 2
        sx, sy = 20 + math.cos(a) * 16.5, 21 + math.sin(a) * 15.5
        d.point((sx, sy), fill=(*accent, 230)); d.point((sx + 1, sy), fill=(255, 238, 184, 220))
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
    elif theme == "newyear":
        rot = frame * math.pi / 20
        layer = rgba((s, s)); d = ImageDraw.Draw(layer)
        cols = [t["main"], (99, 236, 214), (255, 132, 112), t["light"]]
        for k in range(8):
            a = rot + k * math.pi / 4; r1 = 2.2 + frame * .15; r2 = (8.8 if k % 2 == 0 else 6.2) + frame * .25
            d.line([(cx + math.cos(a) * r1, cy + math.sin(a) * r1), (cx + math.cos(a) * r2, cy + math.sin(a) * r2)], fill=(*cols[k % 4], 255), width=2)
            if k % 2 == 0:
                ex, ey = cx + math.cos(a) * r2, cy + math.sin(a) * r2
                d.ellipse((ex - 1, ey - 1, ex + 1, ey + 1), fill=(*cols[(k + 1) % 4], 255))
        d.ellipse((cx - 2, cy - 2, cx + 2, cy + 2), fill=(255, 246, 218, 255))
        im = Image.alpha_composite(im, layer)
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
    if theme == "newyear":
        return newyear_light(frame)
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
    if theme == "newyear":
        if frame == 0:
            return draw_n_star(im, c, c, 4, 6.8, 2.1, t["main"], rot=.12)
        if frame == 1:
            layer = rgba((s, s)); d = ImageDraw.Draw(layer)
            d.polygon([(c, 1.5), (12.2, c), (c, 13.5), (2.8, c)], fill=(*t["light"], 250))
            d.line([(c, 2.5), (11.0, c), (c, 12.5), (4.0, c), (c, 2.5)], fill=(255, 129, 120, 255), width=1)
            return layer
        if frame == 2:
            return draw_n_star(im, c, c, 5, 6.3, 2.6, (99, 236, 214), rot=.22)
        layer = rgba((s, s)); d = ImageDraw.Draw(layer)
        d.line([(3, 4), (6, 7), (7, 12), (10, 13)], fill=(*t["warm"], 255), width=2)
        d.line([(10, 3), (8, 7)], fill=(255, 145, 116, 240), width=1)
        return layer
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
    if theme == "newyear":
        d = ImageDraw.Draw(im)
        d.line([(c, 0), (c, 11)], fill=(255, 243, 198, 255), width=2); d.line([(1, c), (10, c)], fill=(255, 206, 110, 255), width=1)
        d.line([(2.5, 2.5), (8.5, 8.5)], fill=(99, 236, 214, 230), width=1); d.line([(8.5, 2.5), (2.5, 8.5)], fill=(255, 124, 122, 230), width=1)
        d.ellipse((c - 1.7, c - 1.7, c + 1.7, c + 1.7), fill=(255, 251, 230, 255)); return im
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
    if theme == "newyear":
        if name == "pickup_feather":
            # 焰羽：把冰蓝羽毛改成香槟金/珊瑚红，加一枚跨年小焰星。
            im = hsv_shift(im, hue=.085, sat=1.22, val=1.08); stamp(im, STAR, 13, 7, hexrgb("#b3273f")); px = im.load(); px[16, 10] = (*hexrgb("#fff2b8"), 255)
            for xx, yy, c in [(25, 8, "#63ecd6"), (26, 9, "#63ecd6"), (24, 7, "#ff9f43")]: px[xx, yy] = (*hexrgb(c), 255)
        elif name == "pickup_lucky":
            # 新年彩焰幸运方块：朱红盒身、鎏金边、中央焰星。
            im = hsv_shift(im, hue=None, hue_shift=-.025, sat=1.16, val=1.06); stamp(im, STAR, 12, 10, hexrgb("#fff1b8")); px = im.load()
            for xx, yy, c in [(6, 8, "#63ecd6"), (25, 10, "#63ecd6"), (8, 23, "#ffd36a"), (24, 23, "#ffd36a")]: px[xx, yy] = (*hexrgb(c), 255)
        else:
            # 彩焰普通幸运方块：保留原有彩条并整体偏暖，叠加金星和青绿金粉。
            im = hsv_shift(im, hue=None, hue_shift=.028, sat=1.10, val=1.06); stamp(im, STAR, 12, 11, hexrgb("#fff1b8")); px = im.load()
            for xx, yy, c in [(6, 8, "#63ecd6"), (26, 9, "#ffd36a"), (9, 25, "#ff8a7a"), (25, 24, "#63ecd6")]: px[xx, yy] = (*hexrgb(c), 255)
    elif theme == "blossom":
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

# =====================================================================================
# FINAL THEME LINEUP (replaces the earlier exploratory frost/blossom/star drafts):
#   1.0.5 圣诞星愿   — Christmas: pine green / berry red / snow white / warm gold
#   1.0.6 跨年夜     — Gregorian 2026→2027 countdown: midnight violet / cyan / magenta / champagne, fireworks + clock tower + city
#   1.0.7 过新年预告 — Traditional Lunar New Year preview: vermilion / imperial gold / jade, paper-cut, 福 lanterns, plum blossom
# Elements deliberately disjoint: no red lanterns/福/plum in the countdown theme; no clock tower/champagne/fireworks in the Spring theme.
# =====================================================================================
_FONT_BOLD = r"C:\Windows\Fonts\msyhbd.ttc"
_FONT_CONS = r"C:\Windows\Fonts\consolab.ttf"

def txt_center(img, xy, text, size, color, font_path=_FONT_BOLD):
    try: font = ImageFont.truetype(font_path, size)
    except Exception: font = ImageFont.load_default()
    layer = rgba(img.size); ImageDraw.Draw(layer).text(xy, text, font=font, fill=(*color, 255), anchor="mm")
    return Image.alpha_composite(img, layer)

def holly_leaf(d, cx, cy, ang, scale, color):
    pts = []
    for i in range(20):
        a = 2 * math.pi * i / 20; rr = 1 + .22 * math.cos(4 * a)
        px = math.cos(a) * 9 * scale * rr; py = math.sin(a) * 4.2 * scale * rr
        pts.append((cx + px * math.cos(ang) - py * math.sin(ang), cy + px * math.sin(ang) + py * math.cos(ang)))
    d.polygon(pts, fill=(*color, 255))

# ------------------------------- Christmas assets -------------------------------
def xmas_coin():
    s = 32; im = rgba((s, s)); d = ImageDraw.Draw(im)
    deep, pine, leaf, mint = hexrgb("#102b25"), hexrgb("#1f614b"), hexrgb("#2f8b66"), hexrgb("#7ed3a2")
    red, gold, pale = hexrgb("#d53e4f"), hexrgb("#ffd16f"), hexrgb("#fff2c6")
    d.ellipse((1, 1, 30, 30), fill=(*deep, 255)); d.ellipse((3, 3, 28, 28), fill=(*leaf, 255)); d.ellipse((5, 5, 26, 26), fill=(*pine, 255))
    d.ellipse((10, 10, 21, 21), fill=(0, 0, 0, 0))
    # wreath foliage highlights + berries
    for k in range(14):
        a = k * 2 * math.pi / 14 + .1; rr = 11.0
        x, y = 16 + math.cos(a) * rr, 16 + math.sin(a) * rr
        d.ellipse((x - 1.2, y - 1.2, x + 1.2, y + 1.2), fill=(*(mint if k % 3 == 0 else leaf), 255))
    for k, (x, y) in enumerate([(8, 10), (23, 9), (25, 20), (11, 25), (6, 19)]):
        d.ellipse((x - 2, y - 2, x + 2, y + 2), fill=(*red, 255)); d.point((x - 1, y - 1), fill=(*pale, 255))
    # golden star in the heart of the wreath
    d.polygon(star_poly(16, 16, 5, 7.4, 3.2, -.5), fill=(*gold, 255)); d.polygon(star_poly(16, 16, 5, 4.1, 1.8, -.5), fill=(*pale, 255))
    return im

def xmas_lantern(variant=0):
    s = 32; im = rgba((s, s)); d = ImageDraw.Draw(im)
    deep, pine, leaf, mint = hexrgb("#102b25"), hexrgb("#1f614b"), hexrgb("#2f8b66"), hexrgb("#7ed3a2")
    red, gold, pale = hexrgb("#d53e4f"), hexrgb("#ffd16f"), hexrgb("#fff2c6")
    # small hanging bow + cap
    d.line([(16, 0), (16, 4)], fill=(*gold, 255), width=1)
    holly_leaf(d, 11, 4, -.5, .55, leaf); holly_leaf(d, 21, 4, .5, .55, leaf)
    d.ellipse((14, 3, 18, 7), fill=(*red, 255))
    d.rounded_rectangle((12, 6, 20, 9), radius=1, fill=(*gold, 255), outline=(*deep, 255))
    # glossy evergreen ornament ball
    d.ellipse((3, 8, 28, 31), fill=(*deep, 255)); d.ellipse((4, 9, 27, 30), fill=(*gold, 255)); d.ellipse((6, 11, 25, 28), fill=(*(leaf if variant != 1 else pine), 255))
    d.ellipse((8, 12, 18, 21), fill=(*mint, 230)); d.ellipse((9, 13, 14, 17), fill=(*pale, 220))
    # white/gold snowflake emblem
    col = [pale, red, gold][variant % 3]
    for k in range(6):
        a = k * math.pi / 3 + .26
        d.line([(16, 20), (16 + math.cos(a) * 7.5, 20 + math.sin(a) * 7.5)], fill=(*col, 255), width=1)
    d.ellipse((14, 18, 18, 22), fill=(*pale, 255))
    # little gold foot + red berry
    d.rounded_rectangle((13, 29, 19, 31), radius=1, fill=(*gold, 255)); d.point((8, 25), fill=(*red, 255)); d.point((24, 24), fill=(*red, 255))
    return im

def xmas_light(frame):
    s = 40; c = 20.0; im = rgba((s, s)); im = soft_glow(im, c, 21, 19, (255, 214, 128), 140 + frame * 16)
    layer = rgba((s, s)); d = ImageDraw.Draw(layer)
    deep, pine, leaf, mint = hexrgb("#102b25"), hexrgb("#1f614b"), hexrgb("#2f8b66"), hexrgb("#7ed3a2")
    red, gold, pale = (218, 61, 78), (255, 207, 100), (255, 247, 214)
    # golden five-point Star of Bethlehem with evergreen halo and red bow
    d.polygon(star_poly(c, 21, 5, 16, 6.8, -math.pi / 2), fill=(*deep, 255))
    d.polygon(star_poly(c, 21, 5, 14.4, 6.0, -math.pi / 2), fill=(*gold, 255))
    d.polygon(star_poly(c, 21, 5, 10.2, 4.4, -math.pi / 2), fill=(*pale, 255))
    d.ellipse((c - 2, 19, c + 2, 23), fill=(255, 255, 255, 255))
    d.ellipse((15, 3, 19, 7), fill=(*red, 255)); holly_leaf(d, 12, 6, -.6, .55, leaf); holly_leaf(d, 24, 6, .6, .55, leaf)
    # twinkle dots breathe by frame
    for k in range(4):
        a = frame * .42 + k * math.pi / 2; rr = 17.5
        x, y = c + math.cos(a) * rr, 21 + math.sin(a) * rr * .8
        d.ellipse((x - 1, y - 1, x + 1, y + 1), fill=(*(pale if k % 2 == 0 else mint), 230))
    return Image.alpha_composite(im, layer)

def xmas_endless_dust(frame):
    s = 24; c = 12.0; im = rgba((s, s)); im = soft_glow(im, c, c, 11, (180, 240, 200) if frame != 1 else (255, 214, 128), 105)
    layer = rgba((s, s)); d = ImageDraw.Draw(layer)
    pale, gold, red, mint = (255, 247, 226), (255, 211, 112), (224, 72, 86), (126, 222, 170)
    if frame == 1:
        d.polygon(star_poly(c, c, 4 if True else 4, 9.2, 2.9, .08), fill=(*gold, 255))
        d.polygon(star_poly(c, c, 4, 5.0, 1.7, .08), fill=(*pale, 255))
        d.ellipse((9, 5, 11, 7), fill=(*red, 255)); d.ellipse((14, 16, 16, 18), fill=(*mint, 255))
    else:
        rot = frame * math.pi / 14 + .2
        for k in range(6):
            a = rot + k * math.pi / 3; r = 8.2 if k % 2 == 0 else 6.2
            col = [pale, gold, mint][k % 3]
            d.line([(c, c), (c + math.cos(a) * r, c + math.sin(a) * r)], fill=(*col, 255), width=2)
            if k % 2 == 0:
                bx, by = c + math.cos(a) * r * .62, c + math.sin(a) * r * .62
                for sg in (-1, 1):
                    b = a + sg * math.pi / 3
                    d.line([(bx, by), (bx + math.cos(b) * 2.4, by + math.sin(b) * 2.4)], fill=(*pale, 255), width=1)
        d.ellipse((c - 2.4, c - 2.4, c + 2.4, c + 2.4), fill=(*(red if frame == 2 else gold), 255))
    return Image.alpha_composite(im, layer)

def xmas_dust(frame):
    s = 16; c = 7.5; im = rgba((s, s)); pale, gold, red, mint = (255, 247, 226), (255, 211, 112), (226, 76, 90), (126, 222, 170)
    if frame == 0:
        d = ImageDraw.Draw(im)
        for k in range(6):
            a = k * math.pi / 3 + .15
            d.line([(c, c), (c + math.cos(a) * 6.2, c + math.sin(a) * 6.2)], fill=(*pale, 255), width=1)
        d.ellipse((c - 1.5, c - 1.5, c + 1.5, c + 1.5), fill=(*gold, 255)); return im
    if frame == 1:
        return draw_n_star(im, c, c, 4, 6.5, 2.1, gold, rot=.2)
    if frame == 2:
        d = ImageDraw.Draw(im); d.ellipse((2, 3, 12, 13), fill=(*red, 255)); d.ellipse((4, 4, 7, 7), fill=(*pale, 220)); d.point((10, 10), fill=(*gold, 255)); return im
    return draw_n_star(im, c, c, 5, 6.3, 2.6, mint, rot=.1)

def xmas_sparkle():
    im = rgba((12, 12)); c = 5.5; d = ImageDraw.Draw(im)
    d.line([(c, 0), (c, 11)], fill=(255, 244, 202, 255), width=2); d.line([(1, c), (10, c)], fill=(255, 213, 117, 255), width=1)
    d.line([(3, 3), (8, 8)], fill=(118, 220, 162, 235), width=1); d.line([(8, 3), (3, 8)], fill=(238, 86, 98, 235), width=1)
    d.ellipse((c - 1.7, c - 1.7, c + 1.7, c + 1.7), fill=(255, 251, 232, 255)); return im

def xmas_pickup(name):
    im = Image.open(BASE / (name + ".png")).convert("RGBA"); gold = hexrgb("#ffe1a0"); red = hexrgb("#cf3449"); green = hexrgb("#2e8b62")
    if name == "pickup_feather":
        im = hsv_shift(im, hue=.35, sat=1.15, val=1.08); stamp(im, STAR, 13, 7, hexrgb("#ffe6a0")); px = im.load(); px[16, 10] = (*red, 255)
        for xx, yy in [(8, 14), (24, 12)]: px[xx, yy] = (*red, 255)
    else:
        im = hsv_shift(im, hue=.365 if name != "pickup_lucky_plain" else .365, sat=1.08, val=1.05)
        d = ImageDraw.Draw(im)
        # gold ribbon cross + red bow -> unmistakable Christmas present (green with gold/red, distinct from violet countdown box and red Spring box)
        if name == "pickup_lucky":
            # warm red present with gold ribbon
            im = hsv_shift(Image.open(BASE / (name + ".png")).convert("RGBA"), hue=None, hue_shift=.99, sat=1.14, val=1.03)
            d = ImageDraw.Draw(im); d.rectangle((14, 5, 17, 27), fill=(*gold, 255)); d.rectangle((5, 14, 27, 17), fill=(*gold, 255)); d.ellipse((11, 4, 16, 10), fill=(*red, 255), outline=(*gold, 255)); d.ellipse((16, 4, 21, 10), fill=(*red, 255), outline=(*gold, 255))
        else:
            # emerald box with red ribbon
            im = hsv_shift(Image.open(BASE / (name + ".png")).convert("RGBA"), hue=.36, sat=1.06, val=1.06)
            d = ImageDraw.Draw(im); d.rectangle((14, 6, 17, 26), fill=(*red, 255)); d.rectangle((5, 14, 27, 17), fill=(*red, 255)); d.ellipse((11, 4, 16, 10), fill=(*gold, 255)); d.ellipse((16, 4, 21, 10), fill=(*gold, 255))
    return im

def banner_christmas():
    W, H = 720, 320; t = THEME["christmas"]; im = Image.new("RGB", (W, H), (9, 30, 29)); px = im.load()
    for y in range(H):
        u = y / (H - 1); c = tuple(int(a * (1 - u) + b * u) for a, b in zip((8, 27, 31), (20, 64, 53))); 
        for x in range(W): px[x, y] = c
    im = im.convert("RGBA"); rnd = random.Random(1225)
    # soft warm glow behind tree
    im = soft_glow(im, 555, 165, 150, (120, 190, 140), 45)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    # snow ground
    d.ellipse((-130, 252, 520, 430), fill=(206, 235, 232, 215)); d.ellipse((280, 268, 860, 440), fill=(228, 246, 242, 230)); d.rectangle((0, 292, W, H), fill=(233, 248, 243, 245))
    # stars / falling snow
    for _ in range(70):
        x, y, r = rnd.randrange(10, 710), rnd.randrange(10, 228), rnd.choice([1, 1, 2, 2, 3]); col = (255, 250, 232) if rnd.random() > .35 else (255, 214, 128)
        d.ellipse((x, y, x + r, y + r), fill=(*col, rnd.randrange(70, 190)))
    # evergreen tree: three layered drooping skirts
    layers = [(552, 58, 404, 180), (552, 98, 428, 218), (552, 142, 466, 262)]
    for cx, top, left, right in layers:
        pts = []
        for i in range(31):
            u = i / 30; x = left + (right - left) * u; baseY = 276 if left == 466 else (240 if left == 428 else 205)
            # jagged tier silhouette
            edge = (i % 6 - 2.5) * 4.5 if i not in (0, 30) else 0
            pts.append((x, baseY + edge * .3))
        pts += [(right - 12, 232 if left == 466 else (202 if left == 428 else 170)), (cx, top + 14), (left + 12, 232 if left == 466 else (202 if left == 428 else 170))]
        d.polygon(pts, fill=(17, 76, 59, 255), outline=(10, 48, 40, 255))
        d.line(pts + [pts[0]], fill=(92, 176, 122, 210), width=2)
    # tree center highlights (tiered triangles)
    for cx, top, half, bottom, col in [(552, 62, 73, 182, (27, 105, 78)), (552, 104, 92, 218, (31, 118, 86)), (552, 150, 112, 258, (37, 132, 95))]:
        d.polygon([(cx, top), (cx - half, bottom), (cx, bottom - 22), (cx + half, bottom)], fill=(*col, 235))
    d.rectangle((543, 250, 561, 292), fill=(92, 54, 35, 255)); d.rectangle((547, 250, 553, 292), fill=(132, 82, 48, 255))
    # gold star on top with red ribbon tail
    d.polygon(star_poly(552, 50, 5, 29, 12.5, -math.pi / 2), fill=(255, 215, 118, 255)); d.polygon(star_poly(552, 50, 5, 18, 8, -math.pi / 2), fill=(255, 247, 206, 255))
    for k in range(22):
        yy = 92 + rnd.randrange(0, 168); xx = 552 + rnd.randrange(-int((yy - 44) * .95), int((yy - 44) * .95) + 1)
        if xx < 448 or xx > 656: continue
        col = rnd.choice([(255, 212, 112), (239, 85, 96), (255, 246, 220), (103, 229, 210)])
        rr = rnd.choice([3, 3, 4, 5]); d.ellipse((xx - rr, yy - rr, xx + rr, yy + rr), fill=(*col, 255)); d.ellipse((xx - rr + 1, yy - rr + 1, xx - 1, yy - 1), fill=(255, 255, 255, 130))
    # light garland curves
    for row, yy in enumerate([126, 170, 218]):
        pts = [(552 + math.cos(-math.pi + k * math.pi / 22) * (58 + row * 21), yy + 14 + math.sin(k * math.pi / 22) * 15) for k in range(23)]
        d.line(pts, fill=(255, 223, 137, 180), width=2)
        for k in range(0, 23, 3):
            x, y = pts[k]; col = [(255, 225, 134), (238, 79, 92), (107, 235, 214), (255, 246, 222)][k // 3 % 4]; d.ellipse((x - 3, y - 3, x + 3, y + 3), fill=(*col, 255))
    # presents under the tree
    for bx, by, bw, bh, col, rib in [(456, 242, 52, 45, (196, 52, 66), (255, 217, 125)), (504, 256, 48, 38, (48, 141, 105), (244, 90, 100)), (600, 248, 56, 48, (219, 172, 84), (125, 60, 43)), (637, 265, 36, 32, (179, 55, 71), (255, 218, 134))]:
        d.rounded_rectangle((bx, by, bx + bw, by + bh), radius=3, fill=(*col, 255), outline=(26, 28, 34, 210), width=2); d.rectangle((bx + bw // 2 - 3, by, bx + bw // 2 + 3, by + bh), fill=(*rib, 255)); d.rectangle((bx, by + bh // 2 - 3, bx + bw, by + bh // 2 + 3), fill=(*rib, 255))
        d.ellipse((bx + bw // 2 - 11, by - 6, bx + bw // 2, by + 4), fill=(*rib, 255)); d.ellipse((bx + bw // 2, by - 6, bx + bw // 2 + 11, by + 4), fill=(*rib, 255))
    im = Image.alpha_composite(im, layer)
    # snowflakes and holly on left
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    for sx, sy, sr in [(86, 52, 13), (232, 86, 9), (300, 48, 12), (366, 112, 7), (678, 52, 11), (420, 56, 6)]: draw_snowflake(layer, sx, sy, sr, (224, 248, 242), 2, True)
    holly_leaf(d, 64, 88, -.5, 1.1, (49, 139, 99)); holly_leaf(d, 88, 91, .45, 1.0, (63, 160, 113)); holly_leaf(d, 74, 76, .05, .9, (39, 111, 81))
    for bx, by in [(72, 86), (84, 82), (78, 94)]: d.ellipse((bx - 4, by - 4, bx + 4, by + 4), fill=(220, 59, 79, 255)); d.ellipse((bx - 2, by - 2, bx + 1, by + 1), fill=(255, 220, 212, 170))
    im = Image.alpha_composite(im, layer); d = ImageDraw.Draw(im)
    d.rounded_rectangle((5, 5, W - 6, H - 6), radius=24, outline=(255, 219, 142, 205), width=2); d.rounded_rectangle((12, 12, W - 13, H - 13), radius=19, outline=(255, 250, 232, 38), width=1)
    f_big = ImageFont.truetype(_FONT_BOLD, 68); f_mid = ImageFont.truetype(_FONT_BOLD, 27); f_tiny = ImageFont.truetype(_FONT_CONS, 16)
    d.text((44, 131), "圣诞星愿", font=f_big, fill=(0, 20, 18, 170), stroke_width=2, stroke_fill=(0, 20, 18, 140)); d.text((42, 127), "圣诞星愿", font=f_big, fill=(255, 248, 226, 255), stroke_width=2, stroke_fill=(190, 48, 68, 255))
    d.text((47, 217), "JINGLE & LIGHT  ·  圣诞季", font=f_mid, fill=(255, 222, 145, 255))
    d.line([(46, 253), (286, 253)], fill=(255, 222, 145, 200), width=2); d.text((47, 264), "LUMEN TRAIL  ·  HOT UPDATE  ·  v1.0.5", font=f_tiny, fill=(255, 228, 168, 240))
    return im

# ------------------------------- Countdown 2026→2027 assets -------------------------------
CY_DEEP = (12, 11, 42); CY_VIOLET = (50, 40, 130); CY_INDIGO = (32, 28, 92); CY_GOLD = (255, 207, 120); CY_CHAMP = (255, 232, 174); CY_SILVER = (220, 230, 255); CY_CYAN = (88, 228, 255); CY_MAGENTA = (255, 112, 188); CY_LILAC = (171, 156, 255)

def cy_coin():
    im = Image.open(BASE / "ui_moon_coin.png").convert("RGBA")
    im = palette_map(im, {"#fff2a8": "#fff1c6", "#ffd65c": "#ffd070", "#4b2869": "#211c5a"}); px = im.load()
    # electric cyan / magenta confetti sparks around the champagne crescent
    for xx, yy, c in [(6, 6, CY_CYAN), (7, 6, CY_CYAN), (5, 7, CY_CYAN), (24, 6, CY_MAGENTA), (25, 7, CY_MAGENTA), (26, 8, CY_MAGENTA), (10, 25, CY_CYAN), (11, 26, CY_CYAN)]:
        px[xx, yy] = (*c, 255)
    # 2027 date stamp, modern countdown identity (no red/福/paper-cut)
    layer = rgba((32, 32)); f = ImageFont.truetype(_FONT_CONS, 9); ImageDraw.Draw(layer).text((16, 26), "2027", font=f, fill=(*CY_CHAMP, 255), anchor="mm")
    return Image.alpha_composite(im, layer)

def cy_lantern(variant=0):
    """Art-deco midnight crystal lantern/lamp — sapphire glass, silver-champagne facets, neon accent. No red/Chinese lantern."""
    accent = [CY_CYAN, CY_MAGENTA, CY_CHAMP][variant % 3]; s = 32; im = rgba((s, s)); d = ImageDraw.Draw(im)
    # hanging silver cord and geometric cap
    d.line([(16, 0), (16, 4)], fill=(*CY_SILVER, 230), width=1); d.polygon([(12, 5), (20, 5), (22, 8), (10, 8)], fill=(*CY_CHAMP, 255)); d.line([(10, 8), (22, 8)], fill=(*CY_GOLD, 255))
    # elongated faceted glass
    body = [(16, 6), (24, 11), (26, 20), (21, 27), (16, 29), (11, 27), (6, 20), (8, 11)]
    d.polygon(body, fill=(*CY_VIOLET, 255), outline=(*CY_CHAMP, 255)); d.line(body + [body[0]], fill=(*CY_CHAMP, 255), width=2)
    # cut facets: cyan left glass / magenta right glass
    d.polygon([(16, 7), (12, 14), (13, 26), (16, 28)], fill=(30, 55, 128, 235)); d.polygon([(16, 7), (23, 12), (24, 20), (16, 28)], fill=(82, 36, 120, 230))
    d.line([(16, 7), (16, 28)], fill=(*CY_SILVER, 210), width=1); d.line([(12, 12), (20, 12), (23, 19), (9, 19), (13, 26), (19, 26)], fill=(*CY_CHAMP, 190), width=1)
    # central neon star spark
    for k in range(8):
        a = k * math.pi / 4; r = 5.4 if k % 2 == 0 else 3.2
        d.line([(16, 18), (16 + math.cos(a) * r, 18 + math.sin(a) * r)], fill=(*accent, 255), width=1)
    d.ellipse((15, 17, 17, 19), fill=(255, 250, 238, 255))
    # crystal drop below
    d.line([(16, 29), (16, 31)], fill=(*CY_SILVER, 230)); d.polygon([(16, 30), (18, 32), (16, 34) if False else (16, 32), (14, 32)], fill=(*accent, 255)) if False else d.ellipse((15, 29, 17, 31), fill=(*accent, 255))
    return im

def cy_light(frame):
    """倒计时星焰球: midnight glass orb, rotating cyan/magenta/champagne firework rays, breathing violet glow."""
    s = 40; c = 20.0; im = rgba((s, s)); im = soft_glow(im, c, c, 19, CY_LILAC if frame != 1 else CY_CYAN, 140 + frame * 14)
    layer = rgba((s, s)); d = ImageDraw.Draw(layer)
    # glass orb layers
    d.ellipse((5, 5, 35, 35), fill=(*CY_DEEP, 255)); d.ellipse((6, 6, 34, 34), fill=(*CY_CHAMP, 255)); d.ellipse((8, 8, 32, 32), fill=(38, 34, 118, 255)); d.ellipse((10, 10, 30, 30), fill=(27, 24, 86, 240))
    # clock ticks at 12 points, faint silver (countdown/clock motif)
    for k in range(12):
        a = k * math.pi / 6; r0, r1 = 11.8, (13.8 if k % 3 == 0 else 12.8); d.line([(c + math.cos(a) * r0, c + math.sin(a) * r0), (c + math.cos(a) * r1, c + math.sin(a) * r1)], fill=(*CY_SILVER, 180), width=1)
    # firework burst
    rot = frame * math.pi / 22; cols = [CY_CYAN, CY_CHAMP, CY_MAGENTA, CY_SILVER]
    for k in range(12):
        a = rot + k * math.pi / 6; r1 = 2.5 + frame * .45; r2 = (9.8 if k % 2 == 0 else 7.4) + frame * .25
        d.line([(c + math.cos(a) * r1, c + math.sin(a) * r1), (c + math.cos(a) * r2, c + math.sin(a) * r2)], fill=(*cols[k % 4], 255), width=2 if k % 2 == 0 else 1)
        if k % 2 == 0:
            ex, ey = c + math.cos(a) * r2, c + math.sin(a) * r2; d.ellipse((ex - 1.5, ey - 1.5, ex + 1.5, ey + 1.5), fill=(*cols[(k + 1) % 4], 255))
    d.ellipse((c - 2.8, c - 2.8, c + 2.8, c + 2.8), fill=(255, 255, 255, 255)); d.ellipse((c - 1.2, c - 1.2, c + 1.2, c + 1.2), fill=(*CY_GOLD, 255))
    # champagne highlight glass reflection
    d.arc((9, 8, 31, 30), 202, 255, fill=(255, 255, 255, 155), width=2)
    return Image.alpha_composite(im, layer)

def cy_dust(frame):
    s = 24; c = 12.0; im = rgba((s, s)); glow = [CY_LILAC, CY_CYAN, CY_MAGENTA][frame % 3]; im = soft_glow(im, c, c, 11, glow, 95)
    layer = rgba((s, s)); d = ImageDraw.Draw(layer)
    cols = [CY_CHAMP, CY_CYAN, CY_MAGENTA, CY_SILVER]
    if frame == 0:
        d.polygon(star_poly(c, c, 4, 9.2, 2.9, .12), fill=(*CY_CHAMP, 255)); d.polygon(star_poly(c, c, 4, 4.8, 1.6, .12), fill=(255, 250, 236, 255))
        d.ellipse((5, 5, 8, 8), fill=(*CY_CYAN, 255)); d.ellipse((16, 17, 19, 20), fill=(*CY_MAGENTA, 255))
    elif frame == 1:
        rot = .3
        d.rectangle((3, 9, 16, 13), fill=(*CY_CYAN, 255)); d.polygon([(18, 7), (23, 12), (18, 17), (13, 12)], fill=(*CY_MAGENTA, 255)); d.line([(6, 11), (14, 11)], fill=(255, 255, 255, 170), width=1)
        d.line([(18, 4), (15, 1)], fill=(*CY_CHAMP, 255), width=2); d.line([(22, 15), (23, 19)], fill=(*CY_CHAMP, 255), width=1)
    else:
        rot = frame * math.pi / 16
        for k in range(8):
            a = rot + k * math.pi / 4; r2 = 8.8 if k % 2 == 0 else 6.4
            d.line([(c + math.cos(a) * 2.2, c + math.sin(a) * 2.2), (c + math.cos(a) * r2, c + math.sin(a) * r2)], fill=(*cols[k % 4], 255), width=2 if k % 2 == 0 else 1)
        d.ellipse((c - 2, c - 2, c + 2, c + 2), fill=(255, 252, 238, 255))
    return Image.alpha_composite(im, layer)

def cy_dust_frame(frame):
    s = 16; c = 7.5; im = rgba((s, s))
    if frame == 0:
        d = ImageDraw.Draw(im); d.line([(3, 4), (6, 2), (10, 5), (12, 10), (8, 13)], fill=(*CY_CYAN, 250), width=2); d.line([(5, 5), (8, 4), (10, 7)], fill=(*CY_SILVER, 200), width=1); return im
    if frame == 1:
        d = ImageDraw.Draw(im); d.polygon([(7.5, 1.5), (12.5, 7.5), (7.5, 13.5), (2.5, 7.5)], fill=(*CY_MAGENTA, 255)); d.polygon([(7.5, 4.2), (9.8, 7.5), (7.5, 10.8), (5.2, 7.5)], fill=(255, 210, 236, 210)); return im
    if frame == 2:
        return draw_n_star(im, c, c, 4, 6.5, 2.0, CY_CHAMP, rot=.2)
    d = ImageDraw.Draw(im); d.line([(3, 12), (5, 6), (10, 3), (12, 6), (9, 8)], fill=(*CY_LILAC, 250), width=2); d.ellipse((9, 6, 11, 8), fill=(*CY_CYAN, 255)); return im

def cy_sparkle():
    im = rgba((12, 12)); c = 5.5; d = ImageDraw.Draw(im)
    d.line([(c, 0), (c, 11)], fill=(255, 245, 216, 255), width=2); d.line([(1, c), (10, c)], fill=(*CY_CHAMP, 255), width=1)
    d.line([(3, 3), (8, 8)], fill=(*CY_CYAN, 235), width=1); d.line([(8, 3), (3, 8)], fill=(*CY_MAGENTA, 235), width=1)
    d.ellipse((c - 1.8, c - 1.8, c + 1.8, c + 1.8), fill=(255, 252, 240, 255)); d.ellipse((c - .8, c - .8, c + .8, c + .8), fill=(*CY_GOLD, 255)); return im

def cy_pickup(name):
    im = Image.open(BASE / (name + ".png")).convert("RGBA")
    if name == "pickup_feather":
        im = hsv_shift(im, hue=.70, sat=1.05, val=1.10); d = ImageDraw.Draw(im)
        # champagne star + cyan glint on a midnight-lilac streamer feather
        stamp(im, STAR, 13, 7, hexrgb("#ffe9ac")); px = im.load(); px[16, 10] = (*CY_CYAN, 255); px[25, 7] = (*CY_MAGENTA, 255); px[25, 8] = (*CY_CYAN, 255)
    else:
        # midnight-blue countdown gift box (violet glass, champagne silver ribbons, neon confetti)
        im = hsv_shift(im, hue=.685, sat=1.05, val=1.08); d = ImageDraw.Draw(im)
        d.rectangle((14, 5, 17, 27), fill=(255, 221, 146, 255)); d.rectangle((5, 14, 27, 17), fill=(255, 221, 146, 255)); d.rectangle((15, 6, 16, 26), fill=(255, 245, 214, 220))
        for xx, yy, c in [(7, 8, CY_CYAN), (24, 9, CY_MAGENTA), (8, 23, CY_MAGENTA), (24, 23, CY_CYAN), (9, 7, CY_CYAN), (23, 8, CY_MAGENTA)]: d.rectangle((xx, yy, xx + 1, yy + 1), fill=(*c, 255))
        # tiny clock emblem (countdown, not a festive 福 box)
        d.ellipse((11, 17, 20, 26), outline=(*CY_CYAN, 255), width=1); d.line([(15, 19), (15, 22)], fill=(*CY_SILVER, 255), width=1); d.line([(15, 22), (18, 22)], fill=(*CY_SILVER, 255), width=2)
    return im

def fireworks(draw, cx, cy, r, color, rays=16, rot=0.0, dot=True):
    for k in range(rays):
        a = rot + k * 2 * math.pi / rays; rr = r if k % 2 == 0 else r * .78
        draw.line([(cx + math.cos(a) * rr * .22, cy + math.sin(a) * rr * .22), (cx + math.cos(a) * rr, cy + math.sin(a) * rr)], fill=(*color, 235), width=2 if k % 2 == 0 else 1)
        if dot:
            ex, ey = cx + math.cos(a) * rr, cy + math.sin(a) * rr; draw.ellipse((ex - 2, ey - 2, ex + 2, ey + 2), fill=(255, 250, 235, 220))
    draw.ellipse((cx - r * .26, cy - r * .26, cx + r * .26, cy + r * .26), outline=(*color, 120), width=1)

def banner_crossyear():
    W, H = 720, 320; im = Image.new("RGB", (W, H), (10, 9, 38)); px = im.load(); rnd = random.Random(2027)
    for y in range(H):
        u = y / (H - 1); c = tuple(int(a * (1 - u) + b * u) for a, b in zip((9, 9, 36), (50, 26, 88))); 
        for x in range(W): px[x, y] = c
    im = im.convert("RGBA"); im = soft_glow(im, 400, 228, 260, (86, 64, 200), 42); im = soft_glow(im, 565, 194, 128, (255, 184, 125), 38)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    # night stars
    for _ in range(140):
        x, y, sz = rnd.randrange(W), rnd.randrange(0, 210), rnd.choice([1, 1, 2, 2, 3]); col = rnd.choice([(236, 236, 255), CY_CHAMP, CY_CYAN, CY_LILAC]); d.ellipse((x, y, x + sz, y + sz), fill=(*col, rnd.randrange(60, 190)))
    # fireworks (modern midnight celebration)
    for fx, fy, fr, col, rays, rot in [(112, 92, 53, (255, 210, 125), 20, .14), (242, 64, 34, CY_CYAN, 16, .32), (398, 106, 47, CY_MAGENTA, 18, .08), (468, 58, 23, CY_CHAMP, 14, .38), (688, 102, 34, CY_CYAN, 16, .21), (330, 172, 17, CY_LILAC, 12, .2)]:
        fireworks(d, fx, fy, fr, col, rays, rot)
    # modern city skyline
    blds = [(0, 270, 38, 60), (36, 250, 34, 80), (72, 278, 28, 52), (100, 236, 41, 94), (142, 262, 30, 68), (171, 248, 37, 82), (206, 280, 30, 50), (238, 242, 34, 88), (272, 266, 37, 64), (308, 254, 33, 76), (340, 278, 29, 52), (374, 245, 36, 85), (412, 266, 29, 64), (438, 234, 42, 96), (477, 256, 29, 74), (603, 256, 32, 74), (632, 242, 40, 88), (672, 268, 48, 62)]
    for bx, by, bw, bh in blds:
        d.rectangle((bx, by, bx + bw, H), fill=(17, 15, 52, 255), outline=(70, 64, 150, 180)); d.line([(bx + 3, by + 1), (bx + bw - 3, by + 1)], fill=(154, 148, 244, 140), width=1)
        for wy in range(by + 8, H - 12, 11):
            for wx in range(bx + 6, bx + bw - 5, 9):
                if rnd.random() < .52:
                    col = rnd.choice([(255, 215, 130), (100, 228, 255), (255, 127, 190), (192, 190, 255)]); d.rectangle((wx, wy, wx + 3, wy + 4), fill=(*col, rnd.randrange(120, 235)))
    # clock tower — stepped art-deco spire, midnight glass/silver & champagne face (not a Chinese lantern)
    tower = [(526, 300), (526, 154), (536, 154), (536, 128), (548, 128), (548, 98), (557, 98), (565, 58), (573, 98), (582, 98), (582, 128), (594, 128), (594, 154), (604, 154), (604, 300)]
    d.polygon(tower, fill=(24, 21, 72, 255), outline=(*CY_CHAMP, 255)); d.line(tower + [tower[0]], fill=(*CY_CHAMP, 230), width=2)
    d.line([(565, 30), (565, 60)], fill=(*CY_SILVER, 255), width=2); d.ellipse((562, 27, 568, 33), fill=(*CY_CYAN, 255)); d.ellipse((559, 24, 571, 36), outline=(*CY_CYAN, 130), width=1)
    # tower vertical glass strips + windows
    for tx in (541, 554, 576, 589): d.line([(tx, 162), (tx, 294)], fill=(97, 87, 214, 180), width=1)
    for wy in (174, 210, 244): d.rectangle((558, wy, 572, wy + 18), fill=(116, 102, 235, 190), outline=(*CY_CHAMP, 160))
    # glowing clock
    cx, cy, rr = 565, 142, 37
    for r0, al in [(rr + 12, 40), (rr + 7, 70), (rr + 3, 100)]: d.ellipse((cx - r0, cy - r0, cx + r0, cy + r0), outline=(*CY_CHAMP, al), width=2)
    d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill=(*CY_CHAMP, 255), outline=(*CY_SILVER, 255), width=2); d.ellipse((cx - rr + 4, cy - rr + 4, cx + rr - 4, cy + rr - 4), fill=(25, 21, 76, 255), outline=(*CY_GOLD, 255), width=2)
    for k in range(12):
        a = k * math.pi / 6; r0, r1 = rr - 13, rr - (7 if k % 3 == 0 else 10); d.line([(cx + math.cos(a) * r0, cy + math.sin(a) * r0), (cx + math.cos(a) * r1, cy + math.sin(a) * r1)], fill=(*CY_SILVER, 220), width=2 if k % 3 == 0 else 1)
    # hands at midnight (both up) + one second hand tick toward 11:59:59
    d.line([(cx, cy), (cx, cy - 21)], fill=(255, 244, 210, 255), width=4); d.line([(cx, cy), (cx, cy - 13)], fill=(*CY_CYAN, 255), width=3); d.line([(cx, cy), (cx - 8, cy + 3)], fill=(*CY_MAGENTA, 255), width=1); d.ellipse((cx - 3, cy - 3, cx + 3, cy + 3), fill=(255, 244, 210, 255))
    # 00:00 digits plate on tower body
    f_digits = ImageFont.truetype(_FONT_CONS, 20); d.rounded_rectangle((537, 274, 593, 299), radius=5, fill=(15, 13, 46, 245), outline=(*CY_CYAN, 180), width=1); d.text((565, 286), "00:00", font=f_digits, fill=(*CY_CHAMP, 255), anchor="mm")
    # confetti / streamers in foreground
    for _ in range(62):
        x, y = rnd.randrange(20, 700), rnd.randrange(22, 296); col = rnd.choice([CY_CYAN, CY_MAGENTA, CY_CHAMP, CY_LILAC, (245, 246, 255)])
        if rnd.random() < .5: d.rectangle((x, y, x + rnd.randrange(3, 7), y + 2), fill=(*col, rnd.randrange(100, 210)))
        else: d.line([(x, y), (x + rnd.randrange(-3, 4), y + rnd.randrange(4, 8)), (x + rnd.randrange(-5, 6), y + rnd.randrange(8, 13))], fill=(*col, rnd.randrange(110, 220)), width=2)
    im = Image.alpha_composite(im, layer); d = ImageDraw.Draw(im)
    d.rounded_rectangle((5, 5, W - 6, H - 6), radius=24, outline=(*CY_CHAMP, 200), width=2); d.rounded_rectangle((12, 12, W - 13, H - 13), radius=19, outline=(*CY_CYAN, 34), width=1)
    f_big = ImageFont.truetype(_FONT_BOLD, 66); f_d = ImageFont.truetype(_FONT_CONS, 23); f_mid = ImageFont.truetype(_FONT_BOLD, 25); f_tiny = ImageFont.truetype(_FONT_CONS, 16)
    d.text((44, 133), "跨年夜", font=f_big, fill=(4, 4, 24, 190), stroke_width=2, stroke_fill=(4, 4, 24, 130)); d.text((42, 129), "跨年夜", font=f_big, fill=(255, 246, 225, 255), stroke_width=2, stroke_fill=(82, 57, 190, 255))
    d.text((46, 208), "2026  →  2027", font=f_d, fill=(*CY_CYAN, 255)); d.text((244, 211), "COUNTDOWN", font=f_d, fill=(*CY_CHAMP, 245))
    d.line([(46, 244), (296, 244)], fill=(*CY_CHAMP, 190), width=2); d.text((47, 255), "LUMEN TRAIL  ·  HOT UPDATE  ·  v1.0.6", font=f_tiny, fill=(*CY_SILVER, 230))
    return im

# ------------------------------- Traditional Spring Festival preview assets -------------------------------
SP_DEEP = hexrgb("#4b0c17"); SP_RED = hexrgb("#c92736"); SP_BRIGHT = hexrgb("#f24a4e"); SP_GOLD = hexrgb("#ffd36a"); SP_CREAM = hexrgb("#fff1bc"); SP_PEACH = (255, 176, 168); SP_JADE = (103, 204, 165)

def sp_coin():
    s = 32; im = rgba((s, s)); d = ImageDraw.Draw(im)
    d.ellipse((1, 1, 30, 30), fill=(*SP_DEEP, 255)); d.ellipse((3, 3, 28, 28), fill=(*SP_GOLD, 255)); d.ellipse((5, 5, 26, 26), fill=(255, 234, 160, 255)); d.ellipse((7, 7, 24, 24), fill=(*SP_RED, 255)); d.ellipse((8, 8, 23, 23), outline=(*SP_CREAM, 230), width=1)
    im = txt_center(im, (16, 16), "福", 17, SP_CREAM)
    d = ImageDraw.Draw(im)
    for x, y in [(5, 14), (26, 16), (15, 4), (17, 27)]: d.rectangle((x, y, x + 1, y + 1), fill=(*SP_GOLD, 255))
    return im

def sp_lantern(variant=0):
    """朱红福字宫灯: rectangular palace lantern, gold plank trim, explicit 福 character, jade/gold tassels. No clock/fireworks/champagne."""
    s = 32; im = rgba((s, s)); d = ImageDraw.Draw(im); accent = [SP_GOLD, SP_JADE, SP_PEACH][variant % 3]
    d.line([(16, 0), (16, 3)], fill=(*SP_GOLD, 255), width=1)
    d.rounded_rectangle((9, 2, 22, 6), radius=2, fill=(*SP_GOLD, 255), outline=(*SP_DEEP, 255)); d.rectangle((6, 6, 25, 8), fill=(*SP_CREAM, 255), outline=(*SP_DEEP, 255))
    d.rounded_rectangle((5, 8, 26, 28), radius=3, fill=(*SP_DEEP, 255)); d.rounded_rectangle((7, 10, 24, 26), radius=2, fill=(*SP_RED, 255), outline=(*SP_GOLD, 255), width=1)
    # lattice ribs + warm inner rectangle
    d.line([(9, 10), (9, 26)], fill=(*SP_GOLD, 220), width=1); d.line([(22, 10), (22, 26)], fill=(*SP_GOLD, 220), width=1)
    d.rectangle((10, 11, 21, 25), fill=(*SP_BRIGHT, 220))
    im = txt_center(im, (16, 18), "福", 15, SP_CREAM)
    d = ImageDraw.Draw(im); d.rectangle((6, 27, 25, 29), fill=(*SP_GOLD, 255), outline=(*SP_DEEP, 255))
    for k, tx in enumerate((12, 16, 20)):
        d.line([(tx, 29), (tx + (k - 1), 31)], fill=(*(accent if k != 1 else SP_GOLD), 255), width=1)
    d.point((8, 5), fill=(*SP_PEACH, 255)); d.point((23, 5), fill=(*SP_PEACH, 255)); return im

def sp_light(frame):
    """福灯芯: glowing vermilion lantern with gold 福 and breathing warm halo."""
    s = 40; c = 20; im = rgba((s, s)); im = soft_glow(im, c, 21, 19, (255, 172, 96), 140 + frame * 15)
    layer = rgba((s, s)); d = ImageDraw.Draw(layer); accent = [SP_GOLD, SP_JADE, SP_PEACH][frame % 3]
    d.line([(20, 0), (20, 4)], fill=(*SP_GOLD, 255), width=2); d.rounded_rectangle((13, 3, 27, 8), radius=2, fill=(*SP_GOLD, 255), outline=(*SP_DEEP, 255)); d.rectangle((8, 7, 32, 10), fill=(*SP_CREAM, 255), outline=(*SP_DEEP, 255))
    d.rounded_rectangle((5, 10, 35, 33), radius=4, fill=(*SP_DEEP, 255)); d.rounded_rectangle((7, 12, 33, 31), radius=3, fill=(*SP_RED, 255), outline=(*SP_GOLD, 255), width=2)
    d.rectangle((11, 13, 29, 30), fill=(*SP_BRIGHT, 255)); d.ellipse((11, 13, 23, 23), fill=(255, 132, 112, 190))
    for x in (10, 20, 30): d.line([(x, 12), (x, 31)], fill=(*SP_GOLD, 190), width=1)
    im = txt_center(layer, (20, 22), "福", 18, SP_CREAM)
    d = ImageDraw.Draw(im); d.rounded_rectangle((12, 31, 28, 36), radius=2, fill=(*SP_GOLD, 255), outline=(*SP_DEEP, 255))
    for k, tx in enumerate((15, 20, 25)):
        d.line([(tx, 36), (tx + ((k - 1) * (frame + 1)) // 2, 39)], fill=(*(accent if k != 1 else SP_GOLD), 255), width=2 if k == 1 else 1)
    # little gold plum/petal sparks around
    for k in range(4):
        a = frame * .35 + k * math.pi / 2 + .3; x, y = 20 + math.cos(a) * 16.2, 21 + math.sin(a) * 14.4; d.ellipse((x - 1.4, y - 1.4, x + 1.4, y + 1.4), fill=(*([SP_GOLD, SP_PEACH, SP_JADE, SP_GOLD][k]), 235))
    return Image.alpha_composite(im, layer)

def sp_dust(frame):
    s = 24; c = 12.0; im = rgba((s, s)); im = soft_glow(im, c, c, 11, (255, 151, 106), 100)
    layer = rgba((s, s)); rot = frame * .23 + .2
    for k in range(5):
        a = rot + k * 2 * math.pi / 5; px, py = c + math.cos(a) * 3.2, c + math.sin(a) * 3.2
        layer = draw_petal(layer, px, py, 11.4 if frame != 2 else 9.2, 7.0 if frame != 2 else 6.0, a, SP_RED if k % 2 == 0 else SP_BRIGHT, SP_DEEP, SP_CREAM)
    draw_layer = ImageDraw.Draw(layer); draw_layer.ellipse((c - 2.4, c - 2.4, c + 2.4, c + 2.4), fill=(*SP_GOLD, 255)); draw_layer.ellipse((c - 1.0, c - 1.0, c + 1.0, c + 1.0), fill=(*SP_CREAM, 255))
    return Image.alpha_composite(im, layer)

def sp_dust_frame(frame):
    s = 16; c = 7.5; im = rgba((s, s))
    if frame == 0:
        im = draw_petal(im, 8, 7.5, 11, 7.5, -.5, SP_BRIGHT, SP_DEEP, SP_CREAM); return im
    if frame == 1:
        return draw_n_star(im, c, c, 5, 6.8, 2.8, SP_GOLD, rot=-.2)
    if frame == 2:
        im = draw_petal(im, 8, 7.5, 10, 6.5, .7, SP_RED, SP_DEEP, SP_PEACH); return im
    im = rgba((s, s)); layer = rgba((s, s))
    for k in range(5):
        a = k * 2 * math.pi / 5 - .5; layer = draw_petal(layer, c + math.cos(a) * 2.2, c + math.sin(a) * 2.2, 7.5, 4.3, a, SP_PEACH if k % 2 else SP_GOLD, None, SP_CREAM)
    ImageDraw.Draw(layer).ellipse((c - 1.3, c - 1.3, c + 1.3, c + 1.3), fill=(*SP_RED, 255)); return layer

def sp_sparkle():
    s = 12; im = rgba((s, s)); layer = rgba((s, s)); c = 5.5
    for k in range(5):
        a = k * 2 * math.pi / 5 - .3; layer = draw_petal(layer, c + math.cos(a) * 2.3, c + math.sin(a) * 2.3, 7.2, 4.7, a, SP_GOLD if k % 2 == 0 else SP_BRIGHT, None, SP_CREAM)
    ImageDraw.Draw(layer).ellipse((c - 1.4, c - 1.4, c + 1.4, c + 1.4), fill=(*SP_CREAM, 255)); return layer

def sp_pickup(name):
    im = Image.open(BASE / (name + ".png")).convert("RGBA"); gold = hexrgb("#ffe19a")
    if name == "pickup_feather":
        # 梅羽: berry-rose feather with a plum blossom
        im = hsv_shift(im, hue=.965, sat=1.12, val=1.08); stamp(im, STAR, 13, 7, hexrgb("#ffe19a")); px = im.load(); px[16, 10] = (*SP_CREAM, 255); px[24, 12] = (*SP_JADE, 255); px[8, 12] = (*SP_JADE, 255)
    else:
        # 年礼福盒: vermilion/gold red-packet style box with knot and 福 mark
        im = hsv_shift(im, hue=.995 if name == "pickup_lucky" else .985, sat=1.12, val=1.05); d = ImageDraw.Draw(im)
        d.rectangle((14, 5, 17, 27), fill=(*gold, 255)); d.rectangle((5, 14, 27, 17), fill=(*gold, 255));
        if name == "pickup_lucky":
            d.rectangle((11, 18, 20, 26), fill=(*SP_RED, 255), outline=(*gold, 255)); d.ellipse((13, 20, 18, 25), fill=(*gold, 255)); d.ellipse((14, 21, 17, 24), fill=(*SP_RED, 255))
        else:
            d.ellipse((11, 19, 20, 26), fill=(*gold, 255), outline=(*SP_DEEP, 255)); d.ellipse((14, 21, 17, 24), fill=(*SP_RED, 255)); d.line([(10, 9), (13, 9)], fill=(*SP_JADE, 255), width=2); d.line([(19, 9), (22, 9)], fill=(*SP_JADE, 255), width=2)
    return im

def draw_plum_blossom(d, cx, cy, r, col_petal, col_center, rot=0.0, core=True):
    for k in range(5):
        a = rot + k * 2 * math.pi / 5; px, py = cx + math.cos(a) * r * .52, cy + math.sin(a) * r * .52
        d.ellipse((px - r * .47, py - r * .47, px + r * .47, py + r * .47), fill=(*col_petal, 255))
    if core: d.ellipse((cx - r * .22, cy - r * .22, cx + r * .22, cy + r * .22), fill=(*col_center, 255))

def banner_spring():
    W, H = 720, 320; im = Image.new("RGB", (W, H), (80, 16, 22)); px = im.load(); rnd = random.Random(2027)
    for y in range(H):
        u = y / (H - 1); c = tuple(int(a * (1 - u) + b * u) for a, b in zip((82, 15, 24), (174, 38, 38))); 
        for x in range(W): px[x, y] = c
    im = im.convert("RGBA"); im = soft_glow(im, 566, 148, 138, (255, 190, 108), 78); im = soft_glow(im, 90, 220, 200, (255, 116, 86), 28)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    # subtle gold cloud-scroll paper background
    for _ in range(24):
        x, y, rr = rnd.randrange(-20, 720), rnd.randrange(16, 303), rnd.choice([12, 20, 32, 46]); d.arc((x - rr, y - rr * .45, x + rr, y + rr * .45), 185, 355, fill=(255, 210, 116, 32), width=3); d.arc((x - rr * .55, y - rr * .2, x + rr * .65, y + rr * .45), 190, 350, fill=(255, 228, 154, 25), width=2)
    # plum branch arc from right-top to left-top and down
    d.line([(735, 56), (664, 72), (602, 58), (540, 76), (488, 66), (440, 86)], fill=(75, 25, 24, 255), width=8)
    d.line([(664, 72), (648, 106), (612, 122), (592, 146)], fill=(75, 25, 24, 255), width=5); d.line([(540, 76), (518, 40), (470, 24)], fill=(75, 25, 24, 255), width=5); d.line([(488, 66), (410, 48), (366, 34)], fill=(75, 25, 24, 255), width=4); d.line([(602, 58), (614, 26)], fill=(75, 25, 24, 255), width=3)
    for bx, by, br, rot, col in [(648, 106, 17, .2, (255, 182, 170)), (618, 124, 13, .7, (255, 214, 196)), (592, 146, 14, -.2, (255, 170, 164)), (540, 76, 15, .4, (255, 216, 198)), (516, 42, 13, .8, (255, 185, 174)), (470, 24, 12, .1, (255, 231, 213)), (440, 86, 16, .3, (255, 190, 178)), (410, 48, 12, .9, (255, 228, 206)), (372, 35, 10, .2, (255, 180, 172)), (612, 28, 11, .6, (255, 207, 190))]:
        draw_plum_blossom(d, bx, by, br, col, SP_GOLD, rot)
    # bottom gold cloud band silhouette
    for cx0 in range(-40, 780, 110):
        d.ellipse((cx0 - 35, 286, cx0 + 105, 348), fill=(120, 22, 28, 200), outline=(*SP_GOLD, 95)); d.arc((cx0 - 22, 290, cx0 + 75, 338), 190, 350, fill=(*SP_GOLD, 110), width=2)
    # hanging 福 lanterns left and right of medallion (not in the countdown theme)
    for lx, ly, ll in [(330, 42, 28), (695, 40, 24)]:
        d.line([(lx, 0), (lx, ly - 5)], fill=(*SP_GOLD, 230), width=2); d.rounded_rectangle((lx - 14, ly - 8, lx + 14, ly + 25), radius=6, fill=(*SP_RED, 255), outline=(*SP_GOLD, 255), width=2); d.rounded_rectangle((lx - 9, ly - 12, lx + 9, ly - 7), radius=2, fill=(*SP_GOLD, 255)); d.rounded_rectangle((lx - 9, ly + 23, lx + 9, ly + 28), radius=2, fill=(*SP_GOLD, 255))
        for tx in (lx - 4, lx, lx + 4): d.line([(tx, ly + 28), (tx, ly + ll)], fill=(*SP_GOLD, 255) if tx == lx else (*SP_PEACH, 240), width=2 if tx == lx else 1)
    # big paper-cut medallion on warm golden disc
    cx, cy = 566, 152
    for r0, col in [(107, (255, 206, 112, 70)), (99, (255, 213, 126, 110)), (91, (255, 238, 182, 255)), (86, (255, 219, 137, 255))]: d.ellipse((cx - r0, cy - r0, cx + r0, cy + r0), fill=col)
    d.ellipse((cx - 92, cy - 92, cx + 92, cy + 92), outline=(*SP_RED, 230), width=2)
    # red paper-cut outer petals (16) + inner petals (8) + ring
    for k in range(16):
        a = k * 2 * math.pi / 16; px, py = cx + math.cos(a) * 66, cy + math.sin(a) * 66
        d.ellipse((px - 16, py - 16, px + 16, py + 16), fill=(*SP_RED, 245)); d.ellipse((px - 8, py - 8, px + 8, py + 8), fill=(*SP_BRIGHT, 245)); d.ellipse((px - 3, py - 3, px + 3, py + 3), fill=(*SP_GOLD, 255))
    d.ellipse((cx - 55, cy - 55, cx + 55, cy + 55), fill=(*SP_RED, 255), outline=(*SP_GOLD, 255), width=3); d.ellipse((cx - 48, cy - 48, cx + 48, cy + 48), outline=(*SP_GOLD, 230), width=2)
    for k in range(8):
        a = k * 2 * math.pi / 8 + .2; px, py = cx + math.cos(a) * 35, cy + math.sin(a) * 35; d.ellipse((px - 12, py - 12, px + 12, py + 12), fill=(*SP_BRIGHT, 255), outline=(*SP_GOLD, 220), width=1)
    d.ellipse((cx - 28, cy - 28, cx + 28, cy + 28), fill=(*SP_RED, 255), outline=(*SP_GOLD, 255), width=3)
    # gold falling petals / confetti dots
    for _ in range(35):
        x, y = rnd.randrange(16, 704), rnd.randrange(18, 292); rr = rnd.choice([1, 2, 2, 3]); col = rnd.choice([SP_GOLD, SP_PEACH, SP_CREAM, SP_JADE]); d.ellipse((x, y, x + rr * 2, y + rr), fill=(*col, rnd.randrange(90, 200)))
    im = Image.alpha_composite(im, layer)
    # 福 on the medallion
    im = txt_center(im, (cx, cy - 1), "福", 42, (255, 214, 118)); d = ImageDraw.Draw(im)
    im2 = txt_center(im, (cx, cy - 2), "福", 42, (255, 238, 180)) if False else im; d = ImageDraw.Draw(im)
    # borders
    d.rounded_rectangle((5, 5, W - 6, H - 6), radius=24, outline=(*SP_GOLD, 210), width=3); d.rounded_rectangle((12, 12, W - 13, H - 13), radius=19, outline=(255, 239, 185, 60), width=1)
    # title & copy
    f_big = ImageFont.truetype(_FONT_BOLD, 68); f_mid = ImageFont.truetype(_FONT_BOLD, 25); f_tiny = ImageFont.truetype(_FONT_CONS, 16); f_seal = ImageFont.truetype(_FONT_BOLD, 17)
    d.text((44, 124), "新春将至", font=f_big, fill=(69, 8, 16, 180), stroke_width=2, stroke_fill=(69, 8, 16, 150)); d.text((42, 120), "新春将至", font=f_big, fill=(255, 243, 198, 255), stroke_width=2, stroke_fill=(139, 25, 34, 255))
    d.text((46, 206), "过新年预告 · 2027 丁未羊年", font=f_mid, fill=(255, 218, 126, 255))
    d.rounded_rectangle((48, 247, 103, 276), radius=4, fill=(255, 223, 143, 255), outline=(*SP_DEEP, 255)); d.text((75.5, 261), "预告", font=f_seal, fill=(*SP_RED, 255), anchor="mm")
    d.line([(116, 262), (286, 262)], fill=(255, 221, 140, 200), width=2); d.text((116, 271), "LUMEN TRAIL  ·  HOT UPDATE  ·  v1.0.7", font=f_tiny, fill=(255, 233, 182, 245))
    return im

def final_theme_assets(theme):
    t = THEME[theme]; assets = {}
    if theme == "christmas":
        assets["ui_moon_coin"] = xmas_coin()
        for i in range(3): assets[f"lantern_{i}"] = xmas_lantern(i)
        for i in range(3): assets[f"endless_light_{i}"] = xmas_light(i)
        for i in range(3): assets[f"endless_dust_{i}"] = xmas_endless_dust(i)
        assets["endless_halo_32"] = radial_halo(32, (255, 211, 125), peak=.42, power=1.8); assets["endless_halo_64"] = radial_halo(64, (255, 211, 125), peak=.42, power=1.8)
        assets["sparkle"] = xmas_sparkle()
        for i in range(4): assets[f"dust_{i}"] = xmas_dust(i)
        for n in ("pickup_feather", "pickup_lucky"): assets[n] = xmas_pickup(n)
        assets["hot_event_banner"] = banner_christmas()
    elif theme == "crossyear":
        assets["ui_moon_coin"] = cy_coin()
        for i in range(3): assets[f"lantern_{i}"] = cy_lantern(i)
        for i in range(3): assets[f"endless_light_{i}"] = cy_light(i)
        for i in range(3): assets[f"endless_dust_{i}"] = cy_dust(i)
        assets["endless_halo_32"] = radial_halo(32, (166, 146, 255), peak=.42, power=1.8); assets["endless_halo_64"] = radial_halo(64, (166, 146, 255), peak=.42, power=1.8)
        assets["sparkle"] = cy_sparkle()
        for i in range(4): assets[f"dust_{i}"] = cy_dust_frame(i)
        for n in ("pickup_feather", "pickup_lucky"): assets[n] = cy_pickup(n)
        assets["hot_event_banner"] = banner_crossyear()
    elif theme == "spring":
        assets["ui_moon_coin"] = sp_coin()
        for i in range(3): assets[f"lantern_{i}"] = sp_lantern(i)
        for i in range(3): assets[f"endless_light_{i}"] = sp_light(i)
        for i in range(3): assets[f"endless_dust_{i}"] = sp_dust(i)
        assets["endless_halo_32"] = radial_halo(32, (255, 148, 110), peak=.42, power=1.8); assets["endless_halo_64"] = radial_halo(64, (255, 148, 110), peak=.42, power=1.8)
        assets["sparkle"] = sp_sparkle()
        for i in range(4): assets[f"dust_{i}"] = sp_dust_frame(i)
        for n in ("pickup_feather", "pickup_lucky"): assets[n] = sp_pickup(n)
        assets["hot_event_banner"] = banner_spring()
    else:
        return render_theme(theme)
    return assets

# =====================================================================================
# Full home-screen skins + in-level ambient decor (each theme owns its own backdrop and motifs)
# =====================================================================================
def _grad(w, h, top, bottom):
    im = Image.new("RGB", (w, h), top); px = im.load()
    for y in range(h):
        u = y / (h - 1.0); c = tuple(int(top[i] * (1 - u) + bottom[i] * u) for i in range(3))
        for x in range(w): px[x, y] = c
    return im.convert("RGBA")

def backdrop_xmas():
    W, H = 1280, 720; rnd = random.Random(2505); im = _grad(W, H, (4, 22, 22), (12, 51, 42))
    im = soft_glow(im, 640, 40, 520, (255, 211, 128), 34); im = soft_glow(im, 110, 680, 340, (44, 130, 98), 55); im = soft_glow(im, 1180, 660, 300, (34, 108, 82), 52)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    for _ in range(170):
        x, y, sz = rnd.randrange(W), rnd.randrange(H), rnd.choice([1, 1, 2, 2, 3]); col = rnd.choice([(255, 247, 226), (255, 223, 148), (182, 238, 216)]); d.ellipse((x, y, x + sz, y + sz), fill=(*col, rnd.randrange(40, 140)))
    im = Image.alpha_composite(im, layer)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    # distant snowy evergreen tree line at the sides (keeps the central UI calm)
    for side in (0, 1):
        for j in range(8):
            cx = (26 + j * 48 + rnd.randrange(-8, 8)) if side == 0 else (W - 26 - j * 46 + rnd.randrange(-8, 8))
            top = 470 - rnd.randrange(0, 95) + abs(j - 2) * 13; base = 640 + rnd.randrange(-10, 20)
            d.polygon([(cx, top), (cx - 36, base), (cx + 36, base)], fill=(11, 54, 43, 230)); d.polygon([(cx, top), (cx - 23, base - 34), (cx + 23, base - 34)], fill=(18, 74, 58, 225)); d.line([(cx, top), (cx - 36, base)], fill=(107, 170, 144, 130), width=2)
            d.rectangle((cx - 3, base, cx + 3, base + 28), fill=(69, 44, 30, 255))
    # main hero tree on the right edge behind the shop / side margin
    tx, ty = 1185, 218
    d.ellipse((tx - 230, ty + 110, tx + 250, ty + 370), fill=(255, 205, 110, 22))
    d.rectangle((tx - 10, 625, tx + 12, 690), fill=(76, 49, 35, 255))
    for k, (yy, half, col) in enumerate([(ty, 95, (14, 68, 52)), (ty + 98, 132, (19, 83, 64)), (ty + 208, 170, (24, 100, 76)), (ty + 328, 205, (28, 111, 84))]):
        d.polygon([(tx, yy), (tx - half, yy + 148), (tx + half, yy + 148)], fill=(*col, 245)); d.line([(tx, yy), (tx - half, yy + 148)], fill=(118, 183, 148, 145), width=2); d.line([(tx, yy), (tx + half, yy + 148)], fill=(8, 46, 39, 220), width=2)
        for j in range(8 + k * 4):
            xx = tx + rnd.randrange(-int(half * .85), int(half * .85) + 1); yb = yy + rnd.randrange(30, 145)
            if abs(xx - tx) > (yb - yy) * (half / 148.0) * .88: continue
            col2 = rnd.choice([(255, 214, 124), (236, 78, 95), (255, 246, 222), (97, 227, 195)]); d.ellipse((xx - 3, yb - 3, xx + 3, yb + 3), fill=(*col2, 240))
    # top hanging garland lights (only top strip)
    for x0, x1, sag, col in [(0, 520, 112, "x"), (760, 1280, 122, "x")]:
        pts = [(x, 22 + math.sin((x - x0) / (x1 - x0) * math.pi) * sag) for x in range(x0, x1 + 1, 8)]
        d.line(pts, fill=(34, 105, 78, 255), width=7); d.line([(x, y - 2) for x, y in pts], fill=(98, 176, 127, 130), width=2)
        for i, (x, y) in enumerate(pts[::4]):
            colr = [(255, 220, 128), (247, 100, 110), (106, 229, 204), (255, 247, 222)][i % 4]; d.ellipse((x - 3, y - 3, x + 3, y + 3), fill=(*colr, 255))
    # snow hills bottom
    for cx, cy, rx, ry, col in [(180, 718, 460, 110, (112, 176, 157, 90)), (1080, 728, 520, 130, (142, 199, 180, 105)), (620, 760, 560, 90, (170, 220, 200, 80))]: d.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=col)
    im = Image.alpha_composite(im, layer)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    for sx, sy, sr in [(80, 190, 20), (210, 96, 13), (420, 150, 11), (870, 115, 15), (1090, 250, 17), (1240, 180, 11)]: draw_snowflake(layer, sx, sy, sr, (225, 248, 244), 2, True)
    for bx, by, rr in [(80, 86, 5), (94, 92, 4), (70, 95, 4), (1220, 76, 5), (1206, 86, 4), (1236, 88, 4)]: d.ellipse((bx - rr, by - rr, bx + rr, by + rr), fill=(226, 65, 84, 255)); d.ellipse((bx - rr + 1, by - rr + 1, bx - 1, by - 1), fill=(255, 214, 208, 170))
    # corner snow drifts
    d.ellipse((-190, 590, 320, 900), fill=(176, 222, 207, 28)); d.ellipse((970, 615, 1470, 900), fill=(176, 222, 207, 26))
    return Image.alpha_composite(im, layer)

def backdrop_crossyear():
    W, H = 1280, 720; rnd = random.Random(2627); im = _grad(W, H, (8, 7, 30), (36, 20, 78))
    im = soft_glow(im, 90, 600, 360, (74, 112, 255), 56); im = soft_glow(im, 1180, 610, 360, (206, 64, 181), 45); im = soft_glow(im, 640, 20, 390, (122, 104, 255), 28)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    for _ in range(220):
        x, y, sz = rnd.randrange(W), rnd.randrange(H), rnd.choice([1, 1, 1, 2, 2, 3]); col = rnd.choice([(233, 232, 255), (255, 228, 168), (99, 233, 255), (190, 170, 255)]); d.ellipse((x, y, x + sz, y + sz), fill=(*col, rnd.randrange(45, 180)))
    im = Image.alpha_composite(im, layer)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    # fireworks at edges / upper corners, away from title & cards
    for fx, fy, fr, col, rays, rot in [(120, 200, 78, (255, 214, 144), 20, .12), (1160, 170, 72, (99, 233, 255), 20, .28), (1030, 92, 40, (255, 112, 188), 16, .1), (260, 86, 34, (190, 170, 255), 14, .3), (70, 360, 30, (99, 233, 255), 14, .2), (1210, 390, 34, (255, 204, 128), 16, .35)]: fireworks(d, fx, fy, fr, col, rays, rot)
    # modern skyline bottom
    blds = [(0, 598, 46, 122), (42, 558, 38, 162), (78, 606, 50, 114), (124, 578, 35, 142), (156, 615, 44, 105), (850, 606, 42, 114), (888, 572, 36, 148), (922, 592, 48, 128), (968, 552, 32, 168), (996, 604, 46, 116), (1038, 578, 40, 142), (1076, 616, 38, 104), (1230, 584, 50, 136), (1188, 608, 44, 112)]
    for bx, by, bw, bh in blds:
        d.rectangle((bx, by, bx + bw, H), fill=(13, 12, 46, 255), outline=(83, 76, 170, 160), width=1); d.line([(bx + 3, by + 1), (bx + bw - 3, by + 1)], fill=(177, 170, 255, 140), width=1)
        for wy in range(by + 9, H - 8, 12):
            for wx in range(bx + 6, bx + bw - 5, 10):
                if rnd.random() < .48:
                    col = rnd.choice([(255, 215, 134), (96, 230, 255), (255, 125, 190), (184, 176, 255)]); d.rectangle((wx, wy, wx + 3, wy + 4), fill=(*col, rnd.randrange(125, 235)))
    # tasteful Deco clock tower on left edge (behind cards only a sliver, visible above)
    tx = 58; d.polygon([(tx - 30, 720), (tx - 30, 372), (tx - 18, 372), (tx - 18, 328), (tx - 8, 328), (tx, 268), (tx + 8, 328), (tx + 18, 328), (tx + 18, 372), (tx + 30, 372), (tx + 30, 720)], fill=(18, 16, 62, 245), outline=(255, 222, 160, 205))
    d.line([(tx, 226), (tx, 270)], fill=(255, 224, 166, 220), width=3); d.ellipse((tx - 5, 224, tx + 5, 234), fill=(99, 233, 255, 230))
    d.ellipse((tx - 24, 403, tx + 24, 451), fill=(255, 230, 176, 235), outline=(213, 204, 255, 255), width=3); d.ellipse((tx - 19, 408, tx + 19, 446), fill=(28, 25, 86, 255), outline=(255, 210, 132, 230), width=2); d.line([(tx, 427), (tx, 411)], fill=(255, 242, 212, 255), width=3); d.line([(tx, 427), (tx + 9, 430)], fill=(99, 233, 255, 255), width=2)
    # confetti ribbons in the side margins
    for _ in range(55):
        x = rnd.choice([rnd.randrange(0, 170), rnd.randrange(1110, 1280), rnd.randrange(0, 1280)]) if rnd.random() < .8 else rnd.randrange(0, 1280); y = rnd.randrange(160, 680); col = rnd.choice([CY_CYAN, CY_MAGENTA, CY_CHAMP, CY_LILAC])
        if rnd.random() < .45: d.rectangle((x, y, x + rnd.randrange(3, 8), y + 2), fill=(*col, rnd.randrange(90, 190)))
        else: d.line([(x, y), (x + rnd.randrange(-3, 4), y + rnd.randrange(4, 9)), (x + rnd.randrange(-5, 6), y + rnd.randrange(9, 14))], fill=(*col, rnd.randrange(90, 190)), width=2)
    im = Image.alpha_composite(im, layer)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    # gentle bottom vignette to keep cards readable
    d.rectangle((0, 640, W, H), fill=(6, 5, 24, 60)); return Image.alpha_composite(im, layer)

def backdrop_spring():
    W, H = 1280, 720; rnd = random.Random(2707); im = _grad(W, H, (74, 12, 22), (132, 27, 32))
    im = soft_glow(im, 640, 60, 420, (255, 195, 108), 56); im = soft_glow(im, 90, 680, 350, (224, 78, 55), 55); im = soft_glow(im, 1180, 690, 350, (238, 104, 62), 42)
    layer = rgba((W, H)); d = ImageDraw.Draw(layer)
    # gold repeating cloud / wave scrollwork very subtle behind everything
    for gy in range(80, H, 190):
        for gx in range(-60, W + 100, 190):
            ox = gx + (90 if (gy // 190) % 2 else 0); d.arc((ox - 90, gy - 42, ox + 90, gy + 42), 190, 345, fill=(255, 211, 126, 23), width=4); d.arc((ox - 32, gy - 16, ox + 70, gy + 50), 190, 340, fill=(255, 225, 156, 22), width=3)
    # faint large paper-cut rosettes lower corners
    for cx, cy, rr, col in [(60, 648, 190, (255, 207, 122, 34)), (1224, 650, 205, (255, 207, 122, 30))]:
        d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill=col, outline=(255, 217, 142, 65), width=3)
        for k in range(20):
            a = k * 2 * math.pi / 20; px, py = cx + math.cos(a) * rr * .63, cy + math.sin(a) * rr * .63; re = rr * .23; d.ellipse((px - re, py - re, px + re, py + re), fill=(255, 192, 112, 26), outline=(255, 224, 154, 55))
    # plum branches from top-right and bottom-left, away from content text
    branch = [(1340, 20), (1225, 58), (1140, 88), (1070, 68), (1000, 108), (930, 102)]
    d.line(branch, fill=(61, 19, 23, 245), width=13); d.line([(1225, 58), (1200, 140), (1130, 180)], fill=(61, 19, 23, 235), width=7); d.line([(1140, 88), (1120, 36), (1050, 20)], fill=(61, 19, 23, 235), width=6); d.line([(0, 600), (68, 588), (128, 608), (188, 584)], fill=(61, 19, 23, 220), width=8)
    for bx, by, br, col, rot in [(1232, 58, 24, (255, 174, 168), .1), (1198, 140, 18, (255, 208, 190), .4), (1130, 180, 21, (255, 182, 180), .1), (1120, 38, 20, (255, 216, 198), .3), (1048, 20, 17, (255, 175, 170), .6), (1000, 108, 19, (255, 206, 192), .2), (930, 102, 17, (255, 170, 170), .5), (68, 588, 20, (255, 192, 184), .2), (128, 608, 17, (255, 212, 194), .5), (188, 584, 16, (255, 172, 168), .3), (1066, 70, 14, (255, 222, 204), .4), (1180, 98, 12, (255, 178, 180), .2)]:
        draw_plum_blossom(d, bx, by, br, col, (255, 213, 120), rot)
    # hanging lanterns in top corners
    for lx, ly, sc in [(72, 90, 1.0), (1204, 84, .9)]:
        d.line([(lx, 0), (lx, ly - 18 * sc)], fill=(255, 215, 136, 230), width=3); d.rounded_rectangle((lx - 24 * sc, ly - 18 * sc, lx + 24 * sc, ly + 28 * sc), radius=10, fill=(205, 38, 48, 245), outline=(255, 224, 148, 255), width=3); d.rounded_rectangle((lx - 15 * sc, ly - 24 * sc, lx + 15 * sc, ly - 13 * sc), radius=4, fill=(255, 211, 119, 255)); d.rounded_rectangle((lx - 13 * sc, ly + 25 * sc, lx + 13 * sc, ly + 34 * sc), radius=3, fill=(255, 211, 119, 255))
        for tx in (lx - 8 * sc, lx, lx + 8 * sc): d.line([(tx, ly + 34 * sc), (tx, ly + 72 * sc)], fill=(255, 214, 134, 235) if tx == lx else (255, 148, 112, 225), width=3 if tx == lx else 2)
    # gold coins / petals / luminous dust
    for _ in range(110):
        x, y = rnd.randrange(W), rnd.randrange(H); rr = rnd.choice([1, 1, 2, 2, 3, 4]); col = rnd.choice([(255, 213, 120), (255, 239, 188), (255, 175, 156), (255, 142, 128)]); d.ellipse((x, y, x + rr * 2, y + rr), fill=(*col, rnd.randrange(35, 150)))
    # subtle dark vignette at bottom for card contrast
    d.rectangle((0, 630, W, H), fill=(66, 8, 18, 35))
    return Image.alpha_composite(im, layer)

def xmas_ambient(idx):
    if idx == 0: return xmas_endless_dust(0).resize((32, 32), Image.Resampling.NEAREST)
    if idx == 1: return xmas_light(0).resize((32, 32), Image.Resampling.NEAREST)
    s = 32; im = rgba((s, s)); d = ImageDraw.Draw(im)
    for bx, by, rr in [(17, 14, 6), (25, 20, 5), (12, 21, 5)]: d.ellipse((bx - rr, by - rr, bx + rr, by + rr), fill=(216, 61, 80, 255)); d.ellipse((bx - rr + 1, by - rr + 1, bx - 1, by - 1), fill=(255, 208, 200, 190))
    holly_leaf(d, 10, 17, -2.6, 1.25, (62, 156, 111)); holly_leaf(d, 24, 18, -.5, 1.15, (48, 132, 94)); holly_leaf(d, 17, 7, -1.6, 1.0, (82, 178, 128))
    return im

def cy_ambient(idx):
    if idx == 0: return cy_dust(0).resize((32, 32), Image.Resampling.NEAREST)
    if idx == 1: return cy_dust(1).resize((32, 32), Image.Resampling.NEAREST)
    s = 32; im = rgba((s, s)); d = ImageDraw.Draw(im); c = 16
    d.ellipse((c - 14, c - 14, c + 14, c + 14), fill=(24, 20, 76, 255), outline=(255, 223, 156, 255), width=2); d.ellipse((c - 10, c - 10, c + 10, c + 10), fill=(47, 39, 130, 255), outline=(99, 233, 255, 230), width=1)
    for k in range(12):
        a = k * math.pi / 6; r0, r1 = 8, (11 if k % 3 == 0 else 9.2); d.line([(c + math.cos(a) * r0, c + math.sin(a) * r0), (c + math.cos(a) * r1, c + math.sin(a) * r1)], fill=(224, 228, 255, 240), width=2 if k % 3 == 0 else 1)
    d.line([(c, c), (c, c - 7)], fill=(255, 245, 214, 255), width=2); d.line([(c, c), (c + 5, c + 2)], fill=(255, 112, 188, 255), width=2); d.ellipse((c - 1, c - 1, c + 1, c + 1), fill=(255, 255, 255, 255)); return im

def sp_ambient(idx):
    if idx == 0: return sp_dust(0).resize((32, 32), Image.Resampling.NEAREST)
    if idx == 1: return sp_dust(1).resize((32, 32), Image.Resampling.NEAREST)
    s = 32; im = rgba((s, s)); im = draw_petal(im, 11, 17, 22, 12, -1.0, (255, 150, 142), SP_DEEP, SP_CREAM); im = draw_petal(im, 20, 13, 19, 11, .55, (255, 188, 176), SP_DEEP, SP_PEACH); return im

def add_home_and_ambient(assets, theme):
    if theme == "christmas":
        assets["hot_menu_backdrop"] = backdrop_xmas(); [assets.__setitem__(f"hot_ambient_{i}", xmas_ambient(i)) for i in range(3)]
    elif theme == "crossyear":
        assets["hot_menu_backdrop"] = backdrop_crossyear(); [assets.__setitem__(f"hot_ambient_{i}", cy_ambient(i)) for i in range(3)]
    elif theme == "spring":
        assets["hot_menu_backdrop"] = backdrop_spring(); [assets.__setitem__(f"hot_ambient_{i}", sp_ambient(i)) for i in range(3)]

def final_main():
    if OUT.exists(): shutil.rmtree(OUT)
    OUT.mkdir(parents=True)
    strings_by = {
        "1.0.5": {"event_title": "圣诞星愿 · 铃响飘雪", "event_slogan": "雪落松枝，铃铛轻响，把心愿挂在最亮的那颗星上。", "event_tip": "本期圣诞主题：无尽光屑→雪花松星、光点→伯利恒金星；装饰灯→松绿圣诞球；月相币→冬青花环币；尘屑/爆闪→雪晶与星愿；花翎→松枝星羽，幸运方块→圣诞礼物盒。\n纯外观，不改掉落概率、能力、数值或玩法。"},
        "1.0.6": {"event_title": "跨年夜 · 倒计时 2027", "event_slogan": "当钟声敲响零点，让所有心愿随焰火升空。", "event_tip": "本期公历跨年（2026→2027）主题：无尽光屑→星火彩纸、光点→倒计时星焰球；灯笼→午夜蓝紫水晶灯；月相币→2027 鎏金星愿币；尘屑/爆闪→彩带与霓虹星芒；花翎/幸运方块→星愿流羽/倒数礼盒。\n现代午夜庆典风：钟楼、霓虹焰火、香槟金与彩纸。纯外观，不改玩法。"},
        "1.0.7": {"event_title": "过新年预告 · 灯火将明", "event_slogan": "灯笼先亮一步，团圆正在路上。", "event_tip": "本期是传统春节的预告主题：无尽光屑→梅瓣、光点→福灯芯；灯笼→朱红福字宫灯；月相币→压岁福字金币；尘屑/爆闪→梅瓣与金梅星愿；花翎→梅羽，幸运方块→年礼福盒。\n剪纸团花、福字、梅花与宫灯；纯外观预告，不代表活动或奖励已开启，不改玩法、掉落或数值。"},
    }
    notes_by = {
        "1.0.5": ["新主题「圣诞星愿」：松夜雪景、三层圣诞树、金星、彩灯、礼物盒的 720×320 横幅与活动文案", "新美术：月相币→冬青花环币；装饰灯→松绿金盖圣诞球；无尽光屑→雪花松星、光点→伯利恒金星（松绿暖光晕）", "尘屑/爆闪→雪晶/红果/金绿四芒星；换装：松枝星羽（羽毛）、红金圣诞礼物盒（幸运方块）", "视觉元素：松枝、冬青红果、雪晶、铃铛/礼物盒；不改概率、Buff、数值与玩法"],
        "1.0.6": ["新主题「跨年夜 · 倒计时 2027」：2026→2027 现代午夜庆典，午夜紫蓝/霓虹青/洋红/香槟金，720×320 城市钟楼焰火横幅", "新美术：月相币→2027 鎏金星愿币；装饰灯→午夜蓝紫水晶灯（现代几何玻璃灯，不是红灯笼）；无尽光屑→星火彩纸、光点→倒计时星焰球（青/洋红/香槟金焰火，紫色光晕）", "尘屑/爆闪→霓虹彩带/纸屑/银钻星芒；换装：星愿流羽（紫罗兰羽毛）、跨年倒数礼盒（午夜蓝盒+香槟金丝带+小时钟章）", "视觉元素：零点钟楼、2027 数字、霓虹焰火、彩纸/香槟杯般的晶格；没有红灯笼/福字/梅花/剪纸等春节元素；纯外观"],
        "1.0.7": ["新主题「过新年预告 · 灯火将明」：传统春节预热，朱红/宫金/梅粉/少量翡翠绿，720×320 福字剪纸团花、梅花枝、福字宫灯横幅", "新美术：月相币→压岁福字金币；装饰灯→朱红福字宫灯（金边、流苏）；无尽光屑→梅瓣、光点→福灯芯（红金暖光）", "尘屑/爆闪→梅花瓣/金梅星/金梅纸花；换装：梅羽（绛红羽毛+梅星）、年礼福盒（朱红金丝带+金梅结章）", "视觉元素：福字、朱红宫灯、剪纸团花、梅花、压岁钱、年礼盒；没有钟楼/倒计时数字/霓虹焰火/香槟彩纸；纯外观预告，不代表奖励或活动已开启、不改数值"],
    }
    summary_by = {
        "1.0.5": "圣诞节：松绿/莓红/雪白/暖金，冬青花环、圣诞星、礼物盒与松夜雪景。",
        "1.0.6": "公历跨年 2026→2027：午夜紫蓝/霓虹青洋红/香槟金，钟楼倒计时、现代焰火与彩纸。",
        "1.0.7": "传统春节预告：朱红/宫金，福字剪纸团花、宫灯、梅花、压岁钱与年礼盒。",
    }
    # Full main-menu UI palettes (consumed by UiKit.ApplyHotPalette before BuildAll) + themed subtitle + ambient mode.
    palette_by = {
        "christmas": {"palette_ink": "#071916f5", "palette_panel": "#0b2622f2", "palette_panel_hi": "#164b3df7", "palette_panel_lo": "#061411ee",
                      "palette_gold": "#ffe1a0ff", "palette_gold_soft": "#fff0c4ff", "palette_green": "#66d49aff", "palette_blue": "#43b892ff",
                      "palette_text_main": "#fff8e9ff", "palette_text_dim": "#b8d6c8ff", "palette_red": "#ff6b78ff", "palette_cyan": "#8fe8c4ff",
                      "menu_subtitle": "LUMEN TRAIL  ·  圣诞星愿  ·  松夜铃响，挂一颗最亮的星", "ambient_mode": "snow"},
        "crossyear": {"palette_ink": "#0b0924f2", "palette_panel": "#11103bf2", "palette_panel_hi": "#28215ff7", "palette_panel_lo": "#08071fee",
                      "palette_gold": "#ffe0a0ff", "palette_gold_soft": "#fff1c8ff", "palette_green": "#63ecd6ff", "palette_blue": "#7b6cffff",
                      "palette_text_main": "#f7f3ffff", "palette_text_dim": "#b9b1e6ff", "palette_red": "#ff70aeff", "palette_cyan": "#63e9ffff",
                      "menu_subtitle": "LUMEN TRAIL  ·  跨年夜 2026 → 2027  ·  00:00 COUNTDOWN", "ambient_mode": "confetti"},
        "spring": {"palette_ink": "#2b0910f2", "palette_panel": "#3d0d17f2", "palette_panel_hi": "#74232bf7", "palette_panel_lo": "#21070cee",
                   "palette_gold": "#ffd780ff", "palette_gold_soft": "#fff0bcff", "palette_green": "#78d6aaff", "palette_blue": "#c94a4dff",
                   "palette_text_main": "#fff6e3ff", "palette_text_dim": "#e2baaeff", "palette_red": "#ff8d7eff", "palette_cyan": "#ffd688ff",
                   "menu_subtitle": "LUMEN TRAIL  ·  新春将至  ·  灯火将明，团圆正在路上", "ambient_mode": "petals"},
    }
    versions = []; all_renders = {}
    for ver, theme in [("1.0.5", "christmas"), ("1.0.6", "crossyear"), ("1.0.7", "spring")]:
        assets = final_theme_assets(theme); add_home_and_ambient(assets, theme); all_renders[ver] = assets
        combined = dict(strings_by[ver]); combined.update(palette_by[theme])
        info, raw = save_pack(ver, THEME[theme]["name"], theme, notes_by[ver], summary_by[ver], assets, combined, "2026-12-26")
        versions.append(info); print(ver, THEME[theme]["name"], len(raw), hashlib.sha256(raw).hexdigest()[:12], len(assets), "art")
    manifest = {"schema": 1, "latest": "1.0.7", "channel": "stable", "generatedAt": "2026-12-26T20:00:00+08:00", "versions": versions}
    (OUT / "manifest.json").write_text(json.dumps(manifest, ensure_ascii=False, indent=2), encoding="utf-8")
    keys = ["ui_moon_coin", "lantern_0", "endless_dust_0", "endless_light_0", "dust_0", "sparkle", "pickup_feather", "pickup_lucky"]
    sheet = Image.new("RGB", (len(keys) * 112, 3 * 130 + 16), (19, 25, 43)); d = ImageDraw.Draw(sheet); f = ImageFont.truetype(r"C:\Windows\Fonts\msyh.ttc", 14)
    for row, (ver, theme) in enumerate([("1.0.5", "christmas"), ("1.0.6", "crossyear"), ("1.0.7", "spring")]):
        d.text((8, 4 + row * 130), ver + " " + THEME[theme]["name"], font=f, fill=(235, 220, 175))
        for col, key in enumerate(keys):
            im = all_renders[ver].get(key)
            if im is None: continue
            scale = max(1, 80 // im.width); big = im.resize((im.width * scale, im.height * scale), Image.Resampling.NEAREST)
            x = col * 112 + (112 - big.width) // 2; y = row * 130 + 32 + (88 - big.height) // 2; sheet.paste(big, (x, y), big)
    sheet.save(DEV / "theme_contacts_final.png")
    for ver in all_renders: all_renders[ver]["hot_event_banner"].save(DEV / f"final_banner_{ver}.png")
    # banner preview sheet
    bs = Image.new("RGB", (1100, 3 * 250), (12, 14, 24)); yy = 0
    for ver, theme in [("1.0.5", "christmas"), ("1.0.6", "crossyear"), ("1.0.7", "spring")]:
        im = all_renders[ver]["hot_event_banner"].convert("RGB"); im.thumbnail((1080, 240)); bs.paste(im, (10, yy + 5)); yy += 250
    bs.save(DEV / "final_banners_sheet.png")
    print("manifest", (OUT / "manifest.json").stat().st_size, "latest", manifest["latest"], "versions", [v["version"] for v in versions])

if __name__ == "__main__":
    final_main()
