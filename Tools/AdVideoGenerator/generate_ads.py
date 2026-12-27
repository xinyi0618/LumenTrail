# -*- coding: utf-8 -*-
"""
Lumen Trail original reward-ad films (3 x 15.0s, 1280x720, 30 fps, H.264 + AAC).
All imagery comes from the project's own art/screenshots or is drawn procedurally here;
all music/SFX are synthesized below. No third-party advertising footage or music is used.

Run:
  python generate_ads.py --out <UnityProject>/Assets/StreamingAssets/Ads --preview
  python generate_ads.py --out <UnityProject>/Assets/StreamingAssets/Ads --encode
--encode needs imageio-ffmpeg on PYTHONPATH (or installed), Pillow and numpy.
"""
import argparse, math, os, random, subprocess, sys, tempfile, time, wave
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageEnhance
import numpy as np

W, H, FPS, DURATION = 1280, 720, 30, 15.0
ROOT = Path(__file__).resolve().parent
ASSETS = ROOT / "source"
FONT_DIR = Path(r"C:\Windows\Fonts")
F_SANS = str(FONT_DIR / "msyh.ttc")
F_BOLD = str(FONT_DIR / "msyhbd.ttc")
F_SERIF = str(FONT_DIR / "NotoSerifSC-VF.ttf")
F_BRUSH = str(FONT_DIR / "STXINGKA.TTF")
F_SONG = str(FONT_DIR / "simsun.ttc")
F_LATIN = str(FONT_DIR / "bahnschrift.ttf")
F_LATIN_B = str(FONT_DIR / "seguibl.ttf")
_fonts = {}

def font(path, size):
    key = (path, size)
    if key not in _fonts:
        _fonts[key] = ImageFont.truetype(path, size)
    return _fonts[key]

def clamp(x, a=0.0, b=1.0): return max(a, min(b, x))
def lerp(a, b, t): return a + (b - a) * t
def ease_out(t): t = clamp(t); return 1 - (1 - t) ** 3
def ease_in(t): t = clamp(t); return t ** 3
def ease_io(t):
    t = clamp(t); return t * t * (3 - 2 * t)
def window(t, a, b, fade_in=0.4, fade_out=0.4):
    """Smooth visibility window, 0 outside [a,b]."""
    if t <= a or t >= b: return 0.0
    return clamp((t - a) / max(0.001, fade_in)) * clamp((b - t) / max(0.001, fade_out))
def rgba(c, a=255): return (int(c[0]), int(c[1]), int(c[2]), int(max(0, min(255, a))))

def gradient_bg(top, bottom):
    y = np.linspace(0, 1, H)[:, None, None]
    a = np.array(top, dtype=np.float32)[None, None, :]
    b = np.array(bottom, dtype=np.float32)[None, None, :]
    arr = (a * (1 - y) + b * y)
    arr = np.repeat(arr, W, axis=1)
    return arr

def glow_rgb(arr, cx, cy, rx, ry, col, strength):
    """Additive elliptical glow on float RGB ndarray."""
    # bounded box for speed
    x0, x1 = max(0, int(cx - rx)), min(W, int(cx + rx) + 1)
    y0, y1 = max(0, int(cy - ry)), min(H, int(cy + ry) + 1)
    if x0 >= x1 or y0 >= y1: return
    yy, xx = np.ogrid[y0:y1, x0:x1]
    g = np.exp(-(((xx - cx) / max(1, rx)) ** 2 + ((yy - cy) / max(1, ry)) ** 2) * 2.5) * strength
    arr[y0:y1, x0:x1, :] += g[:, :, None] * np.array(col, dtype=np.float32)[None, None, :]

def to_img(arr):
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")

def text(overlay, xy, s, f, fill, alpha=255, anchor="mm", stroke=0, stroke_fill=None, spacing=4):
    d = ImageDraw.Draw(overlay)
    d.text(xy, s, font=f, fill=rgba(fill, alpha), anchor=anchor, stroke_width=stroke,
           stroke_fill=rgba(stroke_fill or (0, 0, 0), alpha) if stroke else None, spacing=spacing)

def spaced(text_s, n=2):
    return (" " * n).join(list(text_s))

def shadow_text(overlay, xy, s, f, fill, alpha=255, anchor="mm", off=(3, 4), shadow=(0, 0, 0, 190), spacing=4):
    text(overlay, (xy[0] + off[0], xy[1] + off[1]), s, f, shadow[:3], int(alpha * shadow[3] / 255), anchor, spacing=spacing)
    text(overlay, xy, s, f, fill, alpha, anchor, spacing=spacing)

def rounded_mask(size, radius):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), radius, fill=255)
    return m

def cover_image(im, w, h, zoom=1.0, cx=0.5, cy=0.5):
    iw, ih = im.size
    scale = max(w / iw, h / ih) * zoom
    nw, nh = int(iw * scale + 0.5), int(ih * scale + 0.5)
    im2 = im.resize((nw, nh), Image.Resampling.LANCZOS)
    x = int((nw - w) * cx); y = int((nh - h) * cy)
    return im2.crop((x, y, x + w, y + h))

def add_rgba(base, layer):
    return Image.alpha_composite(base.convert("RGBA"), layer).convert("RGB")

def draw_soft_circle(layer, cx, cy, rad, color, alpha, soft=1.8):
    d = ImageDraw.Draw(layer)
    for k, a in ((soft, 0.20), (1.35, 0.34), (1.0, 0.77), (0.55, 1.0)):
        rr = rad * k
        d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill=rgba(color, alpha * a))

def vignette_rgba(alpha=110, color=(2, 6, 16)):
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.sqrt(((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2)
    a = np.clip((d - 0.48) / 0.9, 0, 1) ** 1.8 * alpha
    arr = np.zeros((H, W, 4), dtype=np.uint8); arr[:, :, :3] = color; arr[:, :, 3] = a.astype(np.uint8)
    return Image.fromarray(arr, "RGBA")

# ======================================================================= 01 霜境来信

def frost_frames():
    src = Image.open(ASSETS / "授权重绘_霜绯96x120_美术动作对照.png").convert("RGB")
    frames = []
    for row in range(2):
        for col in range(4):
            a = np.array(src.crop((col * 384, row * 498, (col + 1) * 384, (row + 1) * 498)))
            rgb = a[:, :, :3].astype(np.int16)
            bg = (((rgb[:, :, 0] == 26) & (rgb[:, :, 1] == 24) & (rgb[:, :, 2] == 38)) |
                  ((rgb[:, :, 0] == 20) & (rgb[:, :, 1] == 16) & (rgb[:, :, 2] == 30)))
            al = np.where(bg, 0, 255).astype(np.uint8)
            # erase tiny frame labels baked into the source sprite sheet, never part of the costume
            al[:24, :] = 0
            al[476:, :88] = 0
            fr = Image.fromarray(np.dstack([rgb.astype(np.uint8), al]), "RGBA")
            frames.append(fr)
    return frames   # 0 idle0,1 idle1,2 run1,3 jump,4..7 signature0..3

class FrostFilm:
    def __init__(self):
        self.base = gradient_bg((5, 14, 29), (11, 34, 52))
        self.hero = frost_frames()
        rng = random.Random(12071)
        self.snow = [(rng.uniform(0, W), rng.uniform(0, H), rng.uniform(14, 46), rng.uniform(1.0, 3.4),
                      rng.uniform(0, 6.28), rng.uniform(.6, 1.6)) for _ in range(120)]
        self.spark = [(rng.uniform(0, W), rng.uniform(0, H), rng.uniform(0, 6.28), rng.uniform(.5, 1.0)) for _ in range(36)]
        self.vign = vignette_rgba(145, (1, 6, 17))
        # faint frost filigree precomputed mask (drawn from procedural ice branches)
        self.frost_mask = self._make_frost_mask()
        self.ice_tint = Image.new("RGBA", (W, H), (155, 229, 255, 0))
        self.ice_tint.putalpha(self.frost_mask)
        self.ice_bloom = Image.new("RGBA", (W, H), (79, 183, 255, 0))
        self.ice_bloom.putalpha(self.frost_mask)

    def _make_frost_mask(self):
        mask = Image.new("L", (W, H), 0); d = ImageDraw.Draw(mask)
        def branch(x, y, ang, ln, dep, wd):
            if dep <= 0 or ln < 3: return
            x2 = x + math.cos(ang) * ln; y2 = y + math.sin(ang) * ln
            d.line((x, y, x2, y2), fill=min(255, 90 + dep * 18), width=max(1, int(wd)))
            for f in (0.48, 0.72):
                bx = lerp(x, x2, f); by = lerp(y, y2, f)
                for sgn in (-1, 1):
                    branch(bx, by, ang + sgn * 0.72, ln * 0.44, dep - 1, max(1, wd * .75))
            branch(x2, y2, ang, ln * 0.68, dep - 1, max(1, wd * .8))
        for ox, oy, base in ((0, 0, 0.18), (W, 0, math.pi - 0.18), (0, H, -0.12), (W, H, math.pi + 0.12)):
            for off in (-0.62, -0.25, 0.12, 0.50, 0.86):
                branch(ox, oy, base + off * (1 if ox == 0 else -1), 160 if off in (-0.25, .12) else 112, 4, 2)
            # crystalline diamonds at roots
            for rr, a in ((34, 50), (20, 100), (8, 180)):
                d.ellipse((ox - rr, oy - rr, ox + rr, oy + rr), outline=a, width=1)
        return mask

    def render(self, t):
        arr = self.base.copy()
        breath = 0.5 + 0.5 * math.sin(t * .7)
        glow_rgb(arr, 390, 350, 470, 390, (48, 143, 200), .33 + .05 * breath)
        glow_rgb(arr, 860, 170, 520, 260, (77, 104, 199), .10)
        glow_rgb(arr, 760, 620, 500, 170, (166, 75, 121), .06 + .02 * math.sin(t * .9))
        base = to_img(arr)
        # frost branches grow in cold open, then breathe gently behind the scene
        grow = ease_io(clamp(t / 2.4))
        fa = int((0.55 + .18 * math.sin(t * .9)) * grow * 255)
        ambient = self.ice_tint.copy()
        ambient.putalpha(self.frost_mask.point(lambda v: int(v * fa / 255)))
        base = add_rgba(base, ambient)

        overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(overlay)
        # stars fixed twinkle
        for sx, sy, ph, sc in self.spark:
            a = int((.25 + .65 * (.5 + .5 * math.sin(t * 1.7 + ph))) * 170)
            rr = 1.1 * sc
            d.ellipse((sx - rr, sy - rr, sx + rr, sy + rr), fill=(211, 238, 255, a))
        # snow, with stronger diagonal gale during the signature movement
        gale = ease_io(clamp((t - 6.8) / .8)) * (1 - ease_io(clamp((t - 11.2) / 1.0)))
        for i, (x0, y0, sp, rr, ph, dep) in enumerate(self.snow):
            y = (y0 + t * sp * (1 + .2 * math.sin(t + i))) % (H + 30) - 15
            x = (x0 + math.sin(t * .7 + ph) * 22 + t * gale * (22 + i % 5 * 12)) % (W + 20) - 10
            float_y = y + math.sin(t * 1.9 + ph) * 2.0
            tw = .45 + .40 * math.sin(t * 2.1 + ph)
            if i % 9 == 0 and rr > 2.3:
                # a few delicate six-point flakes
                a = int((.38 + .3 * tw) * 175 * (1 - gale * .3))
                for k in range(3):
                    an = t * .5 + ph + k * math.pi / 3
                    dx, dy = math.cos(an) * rr * 2.4, math.sin(an) * rr * 2.4
                    d.line((x - dx, float_y - dy, x + dx, float_y + dy), fill=(192, 235, 255, a), width=1)
            else:
                a = int((.38 + .45 * tw) * (105 + rr * 33) * (1 - gale * .25))
                col = (216, 241, 255) if i % 4 else (255, 211, 228)
                d.ellipse((x - rr, float_y - rr, x + rr, float_y + rr), fill=rgba(col, a))
                if rr > 2.5: d.ellipse((x - rr * 2.6, float_y - rr * 2.6, x + rr * 2.6, float_y + rr * 2.6), fill=rgba(col, int(a * .11)))
        # right-hand vertical rule and tiny episode captions
        phase_title = window(t, 0.15, 3.0, .6, .5)
        if phase_title > 0:
            a = int(255 * phase_title)
            text(overlay, (640, 160), "L U M E N   T R A I L   ·   角 色 映 像", font(F_BOLD, 21), (151, 216, 244), a * .9)
            # brush-calligraphy main title with glow shadow layers
            for off, al in (((0, 8), 70), ((0, 3), 100)):
                text(overlay, (640 + off[0], 313 + off[1]), "霜境来信", font(F_BRUSH, 134), (0, 10, 25), int(a * al / 255))
            text(overlay, (640, 313), "霜境来信", font(F_BRUSH, 134), (239, 246, 255), a)
            # ornamental rule grows out from centre
            lw = int(230 * ease_out(clamp((t - .5) / 1.2)))
            d.line((640 - lw, 414, 640 + lw, 414), fill=(139, 221, 255, int(a * .72)), width=2)
            d.polygon([(640, 405), (649, 414), (640, 423), (631, 414)], fill=(255, 216, 150, int(a * .95)))
            text(overlay, (640, 465), "一 封 来 自 雪 境 的 邀 约", font(F_SERIF, 29), (164, 211, 228), int(a * .92))
        # protagonist reveal
        vis = clamp((t - 2.05) / 1.05)
        if vis > 0 and t < 12.0:
            hero_a = ease_out(vis) * (1 - ease_io(clamp((t - 11.25) / .75)))
            sig = ease_io(clamp((t - 6.4) / .65)) * (1 - ease_io(clamp((t - 11.0) / .7)))
            # idle alternates, signature cycles through 4 original action frames with little pause
            if sig > .5:
                seq = [4, 5, 6, 7, 6, 5, 4, 5, 6, 7]
                fr = self.hero[seq[int((t - 6.55) * 9.4) % len(seq)]] if t > 6.55 else self.hero[4]
                # showcase glow behind raised blade
                glow_rgb(arr, 390 + 18 * math.sin(t * 11), 365, 290, 295, (255, 85, 162), .10 + .08 * (.5 + .5 * math.sin(t * 10)))
                base = to_img(arr)
            else:
                fr = self.hero[0 if (t * 1.55) % 2 < 1 else 1]
            # frost-ground shadow and reflection haze
            d.ellipse((228, 602, 552, 654), fill=(5, 18, 32, int(155 * hero_a)))
            d.ellipse((268, 612, 512, 642), fill=(91, 202, 233, int(54 * hero_a)))
            hero = fr.copy()
            if hero_a < .999:
                hero.putalpha(hero.getchannel("A").point(lambda v: int(v * hero_a)))
            # gentle breathing bob (not during action)
            bob = int((3.0 * math.sin(t * 1.4)) * (1 - sig)) + int((1 - ease_out(vis)) * 24)
            hx, hy = 190, 122 + bob
            # rim-light duplicate offset behind for icy aura (cheap, crisp)
            if hero_a > .05:
                aura = Image.new("RGBA", hero.size, (131, 232, 255, 0)); aura.putalpha(hero.getchannel("A").point(lambda v: int(v * .28 * hero_a * (1 - sig))))
                overlay.alpha_composite(aura, (hx + 5, hy + 2))
                base = add_rgba(base, overlay)
                base.paste(hero, (hx, hy), hero)
                overlay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(overlay)
        # right side copy — reveal name
        name_a = window(t, 2.85, 7.35, .6, .45)
        if name_a > 0:
            a = int(255 * name_a)
            text(overlay, (760, 191), "雪 巫 剑 姬", font(F_BOLD, 24), (135, 224, 249), int(a * .92), anchor="lm")
            shadow_text(overlay, (756, 284), "霜绯", font(F_BOLD, 116), (242, 250, 255), a, anchor="lm", off=(5, 7), shadow=(4, 27, 48, 220))
            # thin rose underline
            d.line((766, 355, 766 + int(250 * ease_out((t - 3.0) / .8)), 355), fill=(255, 147, 184, int(a * .88)), width=3)
            text(overlay, (760, 413), "一袭雪衣，踏过长夜。", font(F_SERIF, 35), (225, 238, 247), int(a * .96), anchor="lm")
            text(overlay, (760, 473), "霜 华 所 至   ·   长 夜 皆 明", font(F_BOLD, 19), (132, 190, 216), int(a * .76), anchor="lm")
        act_a = window(t, 7.35, 11.35, .45, .45)
        if act_a > 0:
            a = int(255 * act_a)
            text(overlay, (760, 188), "霜 绯  ·   招 牌 演 出", font(F_BOLD, 23), (255, 163, 201), int(a * .94), anchor="lm")
            shadow_text(overlay, (756, 263), "霜华祓舞", font(F_BOLD, 79), (255, 244, 249), a, anchor="lm", off=(4, 6), shadow=(88, 18, 55, 220))
            d.line((766, 320, 766 + int(320 * ease_out((t - 7.5) / .8)), 320), fill=(255, 140, 187, int(a * .9)), width=3)
            text(overlay, (760, 382), "冰晶绽作花，月华落成刃。", font(F_SERIF, 34), (246, 229, 240), int(a * .97), anchor="lm")
            text(overlay, (760, 448), "游 戏 内 实 装 技 能   ·   角 色 图 鉴 可 见", font(F_BOLD, 18), (223, 165, 195), int(a * .82), anchor="lm")
            # tiny action line accents
            for k in range(3):
                ax = 760 + k * 34; ay = 486
                d.line((ax, ay, ax + 72 + 20 * math.sin(t * 5 + k), ay - 10), fill=(255, 117, 168, int(a * (.35 + k * .15))), width=2)
        # end card — quietly fade the hero to neutral blue and focus on call to action
        end_a = window(t, 12.0, 15.01, .6, .25)
        if end_a > 0:
            a = int(255 * clamp(end_a))
            text(overlay, (640, 150), "L U M E N   T R A I L   ·   跃 光 小 径", font(F_BOLD, 21), (133, 206, 234), int(a * .9))
            shadow_text(overlay, (640, 249), "霜境来信", font(F_BRUSH, 104), (240, 247, 255), a, off=(0, 5), shadow=(0, 12, 28, 180))
            text(overlay, (640, 339), "霜 绯   ·   雪 巫 剑 姬", font(F_BOLD, 34), (164, 232, 253), a)
            d.line((430, 389, 850, 389), fill=(156, 221, 247, int(a * .55)), width=1)
            text(overlay, (640, 430), "踏雪寻珍，让霜蝶为你拾起沿途的光。", font(F_SERIF, 29), (235, 242, 249), a)
            pill = [515, 490, 765, 546]
            d.rounded_rectangle(pill, 28, fill=(23, 76, 101, int(a * .86)), outline=(158, 226, 247, int(a * .82)), width=2)
            text(overlay, (640, 517), "角色图鉴  ·  想认识她更多", font(F_BOLD, 24), (243, 238, 226), a)
            text(overlay, (640, 592), "枕 雪 而 行   ·   以 光 为 信", font(F_BOLD, 17), (107, 171, 198), int(a * .9))
            # six-point ornament star line
            for sx in range(4):
                x = 538 + sx * 68
                for k in range(3):
                    an = k * math.pi / 3 + t * .35
                    d.line((x - math.cos(an) * 7, 463 - math.sin(an) * 7, x + math.cos(an) * 7, 463 + math.sin(an) * 7), fill=(255, 222, 165, int(a * .66)), width=1)
        # small legal/disclosure line inside film (the player also overlays its own badge)
        text(overlay, (W - 34, H - 27), "本地演示广告  ·  ORIGINAL THEMED SHORT  ·  LUMEN TRAIL", font(F_BOLD, 15), (137, 179, 206), 138, anchor="rm")
        base = add_rgba(base, overlay)
        return base

    def thumbnail(self):
        return self.render(4.35)

# ======================================================================= 02 破晓星轨

def make_synth_sun(radius=154):
    size = radius * 2 + 8
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)
    dist = np.sqrt((xx - size / 2) ** 2 + (yy - size / 2) ** 2)
    mask = np.clip((radius - dist) / 2.2, 0, 1)
    v = np.clip((yy - (size / 2 - radius)) / (radius * 2), 0, 1)
    top = np.array([255, 238, 155], np.float32); bot = np.array([255, 74, 157], np.float32)
    rgb = top[None, None, :] * (1 - v[:, :, None]) + bot[None, None, :] * v[:, :, None]
    # retro-future sun cut by horizontal scan stripes in its lower half
    stripe = np.ones_like(mask)
    for idx, (off, thick) in enumerate(((0.06, 2), (0.18, 4), (0.31, 6), (0.45, 8), (0.59, 10))):
        yline = size * (0.50 + idx * 0.085)
        stripe *= 1 - np.clip((thick - np.abs(yy - yline)) / 1.4, 0, 1)
    alpha = (mask * stripe * 192).astype(np.uint8)
    arr = np.dstack([rgb.astype(np.uint8), alpha])
    return Image.fromarray(arr, "RGBA")

class RailFilm:
    def __init__(self):
        self.shot = Image.open(ASSETS / "星轨疾行_起跑实机.png").convert("RGB")
        self.sun = make_synth_sun(154)
        rng = random.Random(424242)
        self.stars = [(rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(0, 1), rng.choice([(115, 233, 255), (255, 122, 198), (255, 237, 177), (255, 255, 255)])) for _ in range(92)]
        self.dust = [(rng.uniform(900, 1250), rng.uniform(160, 570), rng.uniform(0, 6.28), rng.uniform(.4, 1.0)) for _ in range(28)]
        self.vign = vignette_rgba(150, (3, 1, 13))

    def _synth_bg(self, t, intensity=1.0):
        arr = gradient_bg((7, 5, 23), (22, 12, 52))
        glow_rgb(arr, 640, 360, 560, 380, (92, 41, 186), .26 * intensity)
        glow_rgb(arr, 640, 365, 280, 190, (255, 79, 153), .10 * intensity)
        return arr

    def _retro_scene(self, t, warpidx=1.0, sun_y=252, sun_a=1.0, grid=1.0, horizon=422):
        arr = self._synth_bg(t)
        base = to_img(arr)
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
        # sun and neon halo
        if sun_a > .003:
            halo = Image.new("RGBA", (W, H), (0, 0, 0, 0)); dh = ImageDraw.Draw(halo)
            for rr, a in ((240, 18), (200, 25), (178, 34)):
                dh.ellipse((640 - rr, sun_y - rr, 640 + rr, sun_y + rr), fill=(255, 91, 173, int(a * sun_a)))
            halo = halo.filter(ImageFilter.GaussianBlur(22))
            base = add_rgba(base, halo)
            sun = self.sun.copy()
            if sun_a < .999: sun.putalpha(sun.getchannel("A").point(lambda v: int(v * sun_a)))
            base.paste(sun, (640 - sun.width // 2, int(sun_y) - sun.height // 2), sun)
            d = ImageDraw.Draw(ov)
        # horizon glow line
        d.line((0, horizon, W, horizon), fill=(255, 115, 200, int(140 * grid)), width=2)
        d.line((0, horizon + 2, W, horizon + 2), fill=(102, 234, 255, int(70 * grid)), width=1)
        # perspective synth grid
        flow = (t * .58) % 1.0
        for i in range(-15, 16):
            xb = 640 + i * 47
            a = int((55 + 45 * grid) * (1 - abs(i) / 22))
            d.line((640 + i * 17, horizon, 640 + i * 150, H + 40), fill=(212, 67, 213, a), width=1)
        for k in range(13):
            p = ((k + flow) / 13.0) ** 2.3
            yy = horizon + p * (H - horizon + 75)
            d.line((0, yy, W, yy), fill=(112, 206, 255, int((38 + 75 * p) * grid)), width=1)
        # speed-warp star streaks emanating from vanishing point
        for i, (dx, dy, seed, col) in enumerate(self.stars):
            ang = math.atan2(dy, dx) + math.sin(t * .31 + seed * 5) * .05
            speed = .21 + .31 * seed
            rr = ((t * speed * warpidx + seed * 1.37) % 1.0)
            r0 = (rr ** 2.15) * 920
            r1 = r0 + (5 + rr * 32) * warpidx
            x0 = 640 + math.cos(ang) * r0 * 1.16; y0 = 350 + math.sin(ang) * r0 * .69
            x1 = 640 + math.cos(ang) * r1 * 1.16; y1 = 350 + math.sin(ang) * r1 * .69
            a = int((.20 + .60 * rr) * 205)
            if warpidx < .08: a = int(a * .4)
            d.line((x0, y0, x1, y1), fill=rgba(col, a), width=1 if i % 4 else 2)
            if i % 6 == 0 and rr > .18:
                cz = 1.0 + 1.2 * (1 - rr)
                d.ellipse((x0 - cz, y0 - cz, x0 + cz, y0 + cz), fill=rgba(col, min(255, a + 30)))
        base = add_rgba(base, ov)
        return base

    def _glitch_title(self, base, t, cx, cy, text_s, fnt, amp=4, a=255):
        layer = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        # chromatic ghosts behind the white-hot face
        text(layer, (cx - amp, cy + 1), text_s, fnt, (65, 238, 255), int(a * .62))
        text(layer, (cx + amp, cy - 1), text_s, fnt, (255, 65, 174), int(a * .68))
        text(layer, (cx, cy + 5), text_s, fnt, (28, 4, 56), int(a * .92))
        text(layer, (cx, cy), text_s, fnt, (255, 245, 252), a)
        return add_rgba(base, layer)

    def _showcase(self, t):
        # Deep violet vignette and a softly blurred live version of the screenshot as ambient atmosphere
        arr = self._synth_bg(t, .7)
        base = to_img(arr)
        bg = cover_image(self.shot, W, H, 1.085 + (t - 5.0) * .003, .5, .5).filter(ImageFilter.GaussianBlur(15))
        bg = ImageEnhance.Brightness(bg).enhance(.30)
        base = add_rgba(base, bg.convert("RGBA"))
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
        # sweeping neon horizon line frames the actual in-game capture
        intro = ease_out(clamp((t - 5.02) / .60))
        exitf = ease_io(clamp((t - 10.55) / .42))
        slide = (1 - intro) * -110 + exitf * -140
        panel_x, panel_y, panel_w, panel_h = 72 + int(slide), 143, 820, 461
        panel_a = int(255 * intro * (1 - exitf))
        if panel_a > 0:
            # neon backing glow and hard-edged shadow
            for r, al in ((24, 36), (16, 52), (8, 80)):
                d.rounded_rectangle((panel_x - r, panel_y - r, panel_x + panel_w + r, panel_y + panel_h + r), 25 + r, fill=(108, 72, 255, int(al * panel_a / 255)))
            d.rounded_rectangle((panel_x + 9, panel_y + 12, panel_x + panel_w + 9, panel_y + panel_h + 12), 22, fill=(0, 0, 10, int(190 * panel_a / 255)))
            shot = cover_image(self.shot, panel_w, panel_h, 1.045 + (t - 5.0) * .004, .50 + .035 * math.sin((t - 5) * .42), .50)
            shot = ImageEnhance.Brightness(shot).enhance(1.34)
            shot = ImageEnhance.Color(shot).enhance(1.12); shot = ImageEnhance.Contrast(shot).enhance(1.035)
            mask = rounded_mask((panel_w, panel_h), 22)
            if panel_a < 255: mask = mask.point(lambda v: int(v * panel_a / 255))
            base.paste(shot, (panel_x, panel_y), mask)
            d = ImageDraw.Draw(ov)
            # cyan / magenta split rim
            d.rounded_rectangle((panel_x - 2, panel_y - 2, panel_x + panel_w + 1, panel_y + panel_h + 1), 23, outline=(70, 226, 255, int(205 * intro)), width=2)
            d.rounded_rectangle((panel_x + 1, panel_y + 1, panel_x + panel_w + 4, panel_y + panel_h + 4), 23, outline=(255, 75, 175, int(145 * intro)), width=2)
            # little red recording light and label above the monitor
            if intro > .45:
                blink = .55 + .45 * math.sin(t * 8.5)
                d.ellipse((panel_x + 22, panel_y - 38, panel_x + 35, panel_y - 25), fill=(255, 90, 127, int(235 * blink * intro)))
                text(ov, (panel_x + 46, panel_y - 31), "G A M E P L A Y   ·   实 机 画 面", font(F_BOLD, 21), (226, 239, 255), int(235 * intro), anchor="lm")
        # right column copy
        rx = 938
        col_in = ease_out(clamp((t - 5.20) / .55)); col_out = ease_io(clamp((t - 10.35) / .4))
        ca = int(255 * col_in * (1 - col_out))
        if ca > 0:
            text(ov, (rx, 150), "E N D L E S S   R A I L", font(F_LATIN_B, 18), (94, 227, 255), int(ca * .86), anchor="lm")
            text(ov, (rx, 184), "今夜，去追一道光", font(F_BOLD, 28), (255, 238, 247), int(ca * .96), anchor="lm")
            d.line((rx, 213, rx + int(280 * col_in), 213), fill=(255, 89, 187, int(ca * .75)), width=2)
            rows = [("01", "永不停步", "自动奔跑 · 越远越快", (82, 231, 255), 244),
                    ("02", "拾光成轨", "光屑 ×10  ·  光点 ×50", (255, 111, 197), 344),
                    ("03", "榜上有名", "全服榜 · 每人只留最高分", (255, 216, 120), 444)]
            for i, (num, head, sub, ac, yy) in enumerate(rows):
                ra = int(255 * ease_out(clamp((t - (6.0 + i * .72)) / .48)) * (1 - col_out))
                if ra <= 0: continue
                dx = int((1 - ease_out(clamp((t - (6.0 + i * .72)) / .48))) * 25)
                # accent bar and big number
                d.rounded_rectangle((rx + dx, yy - 25, rx + dx + 4, yy + 51), 2, fill=rgba(ac, int(ra * .93)))
                text(ov, (rx + 18 + dx, yy), num, font(F_LATIN_B, 45), ac, ra, anchor="lm")
                text(ov, (rx + 96 + dx, yy - 14), head, font(F_BOLD, 34), (249, 247, 255), ra, anchor="lm")
                text(ov, (rx + 96 + dx, yy + 24), sub, font(F_SANS, 21), (184, 186, 219), int(ra * .93), anchor="lm")
        # drifting gold/cyan pixel sparks over the showcase
        for x0, y0, ph, sz in self.dust:
            x = x0 + 12 * math.sin(t * .9 + ph); y = (y0 - (t - 5.0) * 14) % 430 + 145
            a = int((.25 + .55 * (.5 + .5 * math.sin(t * 3 + ph))) * 180 * intro * (1 - exitf))
            if a > 0:
                d.rectangle((x, y, x + 3 * sz, y + 3 * sz), fill=(255, 224, 139, a))
                d.rectangle((x - 3, y + 1.5 * sz, x + 6, y + 1.5 * sz), fill=(255, 224, 139, int(a * .6)))
                d.rectangle((x + 1.5 * sz, y - 3, x + 1.5 * sz, y + 6), fill=(255, 224, 139, int(a * .6)))
        base = add_rgba(base, ov)
        # fade white flash at scene entry/exit edges
        if t < 5.3 or t > 10.45:
            flash = max(window(t, 4.95, 5.33, .08, .25), window(t, 10.48, 10.95, .22, .3))
            if flash > 0:
                base = Image.blend(base, Image.new("RGB", (W, H), (232, 229, 255)), .30 * flash)
        return base

    def render(self, t):
        if 5.0 <= t <= 10.95:
            return self._showcase(t)
        # Opening and closing share the synth scene, with different sun/title staging.
        opening = t < 5.0
        fade_in = ease_out(clamp(t / .55))
        if opening:
            warp = .35 + 1.3 * ease_io(clamp(t / 1.0)) * (1 - ease_io(clamp((t - 4.25) / .65)))
            rise = ease_out(clamp(t / 2.1))
            sun_y = int(lerp(365, 244, rise)); sun_a = clamp(t / .8) * (1 - ease_io(clamp((t - 4.35) / .55)))
            grid = .85 + .15 * math.sin(t * 1.4)
            base = self._retro_scene(t, warp, sun_y, sun_a, grid, 430)
        else:
            warp = .22 + .55 * ease_io(clamp((t - 10.8) / .7)) * (1 - ease_io(clamp((t - 14.25) / .65)))
            con = ease_out(clamp((t - 10.8) / .9))
            sun_y = int(lerp(385, 344, con)); sun_a = ease_out(clamp((t - 10.75) / .8)) * .58
            base = self._retro_scene(t, warp, sun_y, sun_a, .9, 445)
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
        if opening:
            a = int(255 * ease_out(clamp((t - .22) / .62)))
            # pre-title letterbox hint
            text(ov, (640, 132), "L U M E N   T R A I L   ·   N I G H T   R E E L   /   0 2", font(F_BOLD, 19), (130, 224, 255), int(a * .92))
            # title slices rise with easing and a small chromatic pulse
            ta = int(255 * ease_out(clamp((t - .42) / .62)) * (1 - ease_io(clamp((t - 4.37) / .5))))
            slide = int((1 - ease_out(clamp((t - .42) / .65))) * 28)
            if ta > 0:
                base = self._glitch_title(base, t, 640, 232 + slide, "破晓星轨", font(F_BOLD, 116), 4 + int(1.3 * math.sin(t * 5)))
                ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
                # fine lines above and below
                lw = int(320 * ease_out(clamp((t - .85) / .9)))
                d.line((640 - lw, 312, 640 + lw, 312), fill=(96, 234, 255, int(ta * .65)), width=1)
                shadow_text(ov, (640, 341), "R A I L   T O   D A W N", font(F_LATIN, 27), (255, 191, 233), ta, off=(2, 3), shadow=(13, 4, 28, 230), spacing=3)
                shadow_text(ov, (640, 391), "当长夜没有终点，就把自己跑成一道光。", font(F_SERIF, 29), (246, 244, 255), int(ta * .98), off=(2, 3), shadow=(9, 4, 24, 235))
                # micro caption cards at lower safe area
                pa = int(ta * .88)
                for i, s in enumerate(("无 尽 星 轨", "光 屑 成 分", "全 服 留 名")):
                    px = 418 + i * 156
                    d.ellipse((px - 47, 452, px + 47, 482), fill=(14, 13, 42, int(pa * .68)), outline=(149, 112, 240, int(pa * .72)), width=1)
                    text(ov, (px, 467), s, font(F_BOLD, 17), (207, 221, 255), pa)
            # short lead-in lines, like a magazine opener
            if t < 1.15:
                la = int(255 * window(t, .02, 1.1, .16, .32))
                text(ov, (640, 462), "准 备 发 车   ·   T I C K E T   T O   T H E   S T A R S", font(F_LATIN, 19), (199, 201, 239), int(la * .74))
        else:
            a = int(255 * ease_out(clamp((t - 11.0) / .75)))
            if a > 0:
                text(ov, (640, 142), "N E X T   S T O P   ·   下 一 站", font(F_BOLD, 21), (116, 227, 255), int(a * .92))
                slide = int((1 - ease_out(clamp((t - 11.0) / .8))) * 24)
                base = self._glitch_title(base, t, 640, 205 + slide, "破晓星轨", font(F_BOLD, 107), 3 + int(math.sin(t * 4)), a)
                ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
                shadow_text(ov, (640, 304), "向 榜 首 ， 再 跑 一 程 。", font(F_BOLD, 39), (255, 242, 247), a, off=(2, 3), shadow=(18, 5, 34, 220))
                lw = int(350 * ease_out(clamp((t - 11.45) / .9)))
                d.line((640 - lw, 346, 640 + lw, 346), fill=(255, 110, 193, int(a * .68)), width=2)
                shadow_text(ov, (640, 386), "在终点之前，每一米都算数。", font(F_SERIF, 29), (244, 238, 255), int(a * .98), off=(2, 3), shadow=(13, 4, 28, 220))
                # CTA pill
                pill_a = int(a * ease_out(clamp((t - 11.9) / .65)))
                d.rounded_rectangle((348, 432, 932, 490), 29, fill=(15, 18, 52, int(pill_a * .90)), outline=(255, 144, 214, int(pill_a * .92)), width=2)
                text(ov, (640, 461), "主菜单  →  星轨疾行 · 无尽跑酷", font(F_BOLD, 26), (250, 243, 250), pill_a)
                text(ov, (640, 519), "无 尽 奔 跑    ·    拾 光 成 分    ·    全 服 留 名", font(F_BOLD, 18), (178, 181, 235), int(pill_a * .96))
        text(ov, (W - 32, H - 27), "本地演示广告  ·  ORIGINAL SYNTH SHORT  ·  LUMEN TRAIL", font(F_BOLD, 15), (168, 157, 211), 142, anchor="rm")
        base = add_rgba(base, self.vign)
        base = add_rgba(base, ov)
        if t < .35: base = Image.blend(Image.new("RGB", (W, H), (3, 2, 13)), base, .25 + .75 * fade_in)
        if t > 14.7: base = Image.blend(base, Image.new("RGB", (W, H), (7, 4, 20)), ease_in((t - 14.7) / .3) * .42)
        return base

    def thumbnail(self):
        return self.render(3.45)

# ======================================================================= original soundtracks (fully synthesized)

SR = 44100
NS = int(SR * DURATION)
TAU = 2 * math.pi

def _add(buf, sig, start, gain=1.0, pan=0.0):
    i = int(start * SR)
    if i >= NS: return
    if i < 0: sig = sig[-i:]; i = 0
    n = min(len(sig), NS - i)
    if n <= 0: return
    # equal-power pan; pan 0 => centre
    l = math.sqrt((1 - pan) / 2); r = math.sqrt((1 + pan) / 2)
    buf[i:i + n, 0] += sig[:n] * gain * l
    buf[i:i + n, 1] += sig[:n] * gain * r

def _tt(d): return np.arange(int(SR * d), dtype=np.float64) / SR
def _fade(sig, fi=.02, fo=.05):
    n = len(sig); a = min(n, int(SR * fi)); b = min(n, int(SR * fo))
    if a > 1: sig[:a] *= np.linspace(0, 1, a) ** 1.4
    if b > 1: sig[-b:] *= np.linspace(1, 0, b) ** 1.3
    return sig

def bell(freq, dur=2.6, amp=.26, bright=.7, tau=1.1, detune=.0):
    t = _tt(dur); ph = TAU * freq * (1 + detune) * t
    s = np.sin(ph) * np.exp(-t / tau)
    s += .42 * bright * np.sin(ph * 2.756) * np.exp(-t / (tau * .42))
    s += .22 * bright * np.sin(ph * 5.404) * np.exp(-t / (tau * .22))
    s += .10 * bright * np.sin(ph * 8.93) * np.exp(-t / (tau * .12))
    att = np.clip(t / .008, 0, 1)
    return s * att * amp

def plucked(freq, dur=1.4, amp=.22, bright=.6, tau=.48):
    t = _tt(dur)
    # tiny pitch settle gives a plucked-string speech-like onset
    vibr = 1 + .0035 * np.exp(-t * 11)
    ph = TAU * np.cumsum(freq * vibr) / SR
    s = np.sin(ph) * np.exp(-t / tau)
    s += .48 * bright * np.sin(2 * ph) * np.exp(-t / (tau * .56))
    s += .23 * bright * np.sin(3.01 * ph) * np.exp(-t / (tau * .31))
    s += .10 * bright * np.sin(5.02 * ph) * np.exp(-t / (tau * .17))
    return s * np.clip(t / .006, 0, 1) * amp

def mixdown(*parts):
    out = np.zeros(max(len(p) for p in parts), dtype=np.float64)
    for p in parts: out[:len(p)] += p
    return out

def synth_pad(freqs, dur, amp=.075, attack=.65, release=.8, warm=True, shimmer=.0):
    t = _tt(dur); env = np.clip(t / attack, 0, 1) * np.clip((dur - t) / release, 0, 1)
    env = env * env * (3 - 2 * env)
    L = np.zeros(len(t)); R = np.zeros(len(t))
    for j, f in enumerate(freqs):
        ph = TAU * f * t + j * 1.31
        vib = .0018 * np.sin(TAU * (.13 + j * .027) * t + j)
        carL = np.sin(ph * (1 + vib + .0014)); carR = np.sin(ph * (1 + vib - .0014))
        if warm: carL += .22 * np.sin(2 * ph * 1.001) + .08 * np.sin(3 * ph); carR += .22 * np.sin(2 * ph * .999) + .08 * np.sin(3 * ph * 1.001)
        L += carL; R += carR
    a = amp / max(1, len(freqs)) * env
    return L * a, R * a

def add_pad(buf, freqs, start, dur, amp=.075, attack=.65, release=.8, shimmer=.0):
    L, R = synth_pad(freqs, dur, amp, attack, release)
    i = int(start * SR)
    if i < 0:
        # pad pre-roll crossing t=0: keep the part that actually lands in the film
        skip = min(len(L), -i); L = L[skip:]; R = R[skip:]; i = 0
    n = min(len(L), NS - i)
    if n > 0:
        buf[i:i + n, 0] += L[:n]; buf[i:i + n, 1] += R[:n]

def noise_band(dur, lo, hi, seed=1, amp=.2, env=None):
    n = int(SR * dur)
    rng = np.random.default_rng(seed)
    x = rng.normal(0, 1, n)
    sp = np.fft.rfft(x); f = np.fft.rfftfreq(n, 1 / SR)
    # smooth band envelope in log-frequency
    ff = np.maximum(f, 1e-3)
    g = np.exp(-0.5 * ((np.log2(ff) - np.log2(max(1, math.sqrt(lo * hi)))) / max(.05, math.log2(max(hi / lo, 1.01)) * .55)) ** 2)
    g[0] = 0
    y = np.fft.irfft(sp * g, n); y /= max(1e-9, np.sqrt(np.mean(y * y)))
    if env is None: env = np.ones(n)
    return y * env * amp

def kick(fstart=150, fend=42, dur=.42, amp=.75, decay=15.0):
    t = _tt(dur); f = fend + (fstart - fend) * np.exp(-t * 34)
    ph = TAU * np.cumsum(f) / SR
    body = np.sin(ph) * np.exp(-t * decay)
    body += .14 * np.sin(2 * ph + .2) * np.exp(-t * 42)
    click = .10 * np.exp(-t * 180) * np.sin(TAU * 1650 * t)
    return (body + click) * amp

def clap(dur=.24, amp=.25, seed=4, lo=800, hi=5200):
    t = _tt(dur); env = np.exp(-t * 24) * (.55 + .45 * np.abs(np.sin(t * 105)) ** 4)
    return noise_band(dur, lo, hi, seed, 1.0, env) * amp

def hat(dur=.08, amp=.12, seed=9, lo=4800, hi=12500):
    t = _tt(dur); env = np.clip(t / .002, 0, 1) * np.exp(-t * 65)
    return noise_band(dur, lo, hi, seed, 1.0, env) * amp

def write_wav(path, stereo, peak=.88):
    # gentle soft knee + exact peak normalisation, DC removal, short de-click edges
    y = stereo.astype(np.float64); y -= np.mean(y, axis=0, keepdims=True)
    y[:220] *= np.linspace(0, 1, 220)[:, None]; y[-441:] *= np.linspace(1, 0, 441)[:, None] ** 1.5
    mx = float(np.max(np.abs(y))) or 1.0
    y = np.tanh(y / mx * 1.15) / np.tanh(1.15) * peak
    pcm = (np.clip(y, -1, 1) * 32767).astype("<i2")
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes(pcm.tobytes())

def _notes(spec):
    names = {"C": 0, "C#": 1, "D": 2, "D#": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "G#": 8, "A": 9, "A#": 10, "B": 11}
    def nf(token):
        name = token[:-1]; octv = int(token[-1]); return 440.0 * (2 ** ((names[name] + (octv + 1) * 12 - 69) / 12.0))
    return [nf(x.strip()) for x in spec.split()]

def sound_frost(path):
    buf = np.zeros((NS, 2), dtype=np.float64)
    # slowly moving ice cathedral pads: D(add9) / Bb maj7 / Fmaj9 / C(add9)
    chords = [["D3", "A3", "E4", "F4", "A4"], ["A#2", "F3", "A3", "D4", "C5"], ["F3", "C4", "E4", "G4", "A4"], ["C3", "G3", "D4", "E4", "G4"]]
    for i, ch in enumerate(chords):
        add_pad(buf, _notes(" ".join(ch)), i * 3.75 - .25, 4.75, amp=.125, attack=.9, release=1.35)
    # glassy distant choir/upper mist
    for t0, f, a in ((.25, 587.33, .022), (2.0, 880, .017), (6.2, 698.46, .021), (9.4, 783.99, .017), (12.0, 587.33, .024)):
        tt = _tt(3.9); env = np.clip(tt / 1.5, 0, 1) * np.clip((3.9 - tt) / 1.8, 0, 1)
        sig = (np.sin(TAU * f * tt + .4 * np.sin(TAU * 4.7 * tt)) + .32 * np.sin(TAU * f * 2.003 * tt)) * env * a
        _add(buf, sig, t0, 1.0, -.25 if f != 698.46 else .25)
    # celesta / ice chime motif (original pentatonic melody)
    melody = [(.38, "D5", .21), (1.0, "A4", .16), (1.7, "F5", .19), (2.55, "E5", .14), (3.2, "D5", .19), (3.86, "A5", .15), (4.52, "F5", .18),
              (5.36, "G5", .16), (6.08, "A5", .18), (6.76, "D6", .15), (7.42, "C6", .15), (8.02, "A5", .18), (8.68, "G5", .15), (9.36, "A5", .17),
              (10.02, "F5", .17), (10.72, "D5", .19), (11.36, "C5", .15), (12.08, "D5", .19), (12.82, "A4", .14), (13.46, "D5", .18), (14.06, "A5", .11)]
    for i, (st, name, a) in enumerate(melody):
        f = _notes(name)[0]
        sig = bell(f, 4.3, a, .62, 1.55)
        _add(buf, sig, st, 1.0, math.sin(i * 1.7) * .22)
        # airy feedback echoes, each softer and panned opposite
        for k, (dly, g) in enumerate(((0.215, .29), (.43, .17), (.64, .09))):
            _add(buf, sig, st + dly, g, (-.35 if k % 2 else .35))
    # delicate high crystal tinkles, almost like frost forming
    for k in range(22):
        st = .32 + k * .67 + .11 * math.sin(k * 4.7)
        f = [2093, 2637, 2349, 3136, 3520, 2794][k % 6]
        sig = bell(f, .8, .025 + .017 * (k % 3), .22, .20)
        _add(buf, sig, st, 1.0, math.sin(k) * .52)
    # original swash / snow-wind designed to match the signature blade frames
    # rising breath 6.25-6.95, luminous strike at 6.76, second accent at 8.0
    for st, dur, seed, a in ((6.15, .78, 31, .075), (9.35, .48, 52, .035)):
        tt = _tt(dur); env = (tt / dur) ** 2.2 * np.clip((dur - tt) / .13, 0, 1)
        sw = noise_band(dur, 250, 5200, seed, 1.0, env) * a
        _add(buf, sw, st, 1.0, -.25); _add(buf, noise_band(dur, 180, 3900, seed + 1, 1.0, env) * a, st + .035, 1.0, .28)
    # sub bloom and icy shimmer on the two action accents
    for st, g in ((6.72, .48), (7.99, .22)):
        tt = _tt(1.1); sub = np.sin(TAU * (73.4 * tt + 7 * np.exp(-tt * 8))) * np.exp(-tt * 4.2) * g
        _add(buf, sub, st, 1.0, 0)
    for k, (dt, name, a) in enumerate(((0.0, "D6", .12), (.075, "A6", .10), (.15, "D7", .065), (.30, "A5", .09), (.42, "F6", .075), (.75, "D6", .08))):
        sig = bell(_notes(name)[0], 2.1, a, .58, .65)
        _add(buf, sig, 6.74 + dt, 1.0, -.34 + k * .13)
    # winter wind bed
    wind = noise_band(15.0, 180, 880, 77, .036, np.sin(np.linspace(0, math.pi, NS)) ** 1.2 * (1 + .2 * np.sin(TAU * .13 * np.arange(NS) / SR)))
    buf[:, 0] += wind; buf[:, 1] += np.roll(wind, 421) * .92
    # final sparkle cadence
    for st, name, a in ((14.0, "D6", .065), (14.18, "A6", .05), (14.34, "F6", .04)):
        _add(buf, bell(_notes(name)[0], 1.1, a, .48, .5), st, 1.0, .2)
    buf *= np.minimum(1.0, np.clip(T_S / .4, 0, 1) * np.clip((15.0 - T_S) / .45, 0, 1))[:, None]
    write_wav(path, buf, .84)

def sound_rail(path):
    buf = np.zeros((NS, 2), dtype=np.float64)
    # 120 bpm, 30 beats. Original minor-key synthwave in D minor.
    root_by_bar = ["D", "D", "A#", "A#", "F", "F", "C", "C"]   # 8 bars; last bar wraps/ends in generous tail
    arps = [
        ["D4", "F4", "A4", "D5", "A4", "F4", "A4", "D5", "F5", "A4", "D5", "A4"],
        ["D4", "F4", "A4", "D5", "A4", "F4", "A4", "D5", "F5", "A4", "D5", "A4"],
        ["A#3", "D4", "F4", "A#4", "F4", "D4", "F4", "A#4", "D5", "F4", "A#4", "F4"],
        ["A#3", "D4", "F4", "A#4", "F4", "D4", "F4", "A#4", "D5", "F4", "A#4", "F4"],
        ["F3", "A3", "C4", "F4", "C4", "A3", "C4", "F4", "A4", "C4", "F4", "C4"],
        ["F3", "A3", "C4", "F4", "C4", "A3", "C4", "F4", "G4", "C4", "F4", "C4"],
        ["C4", "E4", "G4", "C5", "G4", "E4", "G4", "C5", "E5", "G4", "C5", "G4"],
        ["C4", "E4", "G4", "C5", "G4", "E4", "G4", "C5", "D5", "G4", "C5", "G4"],
    ]
    roots = {"D": 73.42, "A#": 58.27, "F": 43.65, "C": 65.41}
    # Warm detuned pad per bar, re-articulated at section starts
    for bar in range(8):
        r = root_by_bar[bar]
        chord = {"D": "D3 F3 A3 C4 E4", "A#": "A#2 D3 F3 A3 C4", "F": "F2 C3 F3 A3 C4", "C": "C3 E3 G3 B3 D4"}[r]
        add_pad(buf, _notes(chord), bar * 2.0, 2.45, amp=.095 if bar < 2 else .085, attack=.18, release=.5, shimmer=.2)
    # Kick: four-on-the-floor, light fill at bar edges; never overpowers voice-over
    for b in range(30):
        st = b * .5
        _add(buf, kick(amp=.56), st, 1.0, 0)
    for st in (3.25, 3.5, 4.0, 7.25, 7.5, 11.25, 11.5, 14.0, 14.25, 14.5):
        _add(buf, clap(.22, .10, int(st * 10) + 2), st, 1.0, .08 if int(st * 2) % 2 else -.08)
    # Snare / palm clack on backbeat
    for b in range(30):
        if b % 2 == 1:
            _add(buf, clap(.23, .21, 20 + b), b * .5, 1.0, .0)
    # hats on eighth notes, brighter as energy rises
    for k in range(60):
        st = k * .25
        g = .055 + .035 * (k % 4 == 2) + .025 * (st > 5 and st < 11)
        _add(buf, hat(.075, g, 15 + k), st, 1.0, .16 * math.sin(k * 1.9))
    # Driving octave bass; side-chained to kick for a breathing pulse
    for bar in range(8):
        f = roots[root_by_bar[bar]]
        for k in range(8):
            if bar == 7 and k > 3: continue
            st = bar * 2.0 + k * .25
            tt = _tt(.24)
            fq = f * (1 if k % 4 not in (2,) else 2)
            ph = TAU * fq * tt
            sig = .52 * np.sin(ph) + .27 * np.sin(2 * ph + .1) + .12 * np.sin(3 * ph)
            env = np.clip(tt / .012, 0, 1) * np.exp(-tt * 6.8) * (0.62 + .38 * np.exp(-((tt % .5) / .11) ** 2) * 0)
            # sidechain pump relative to beat clock
            pump = .55 + .45 * np.minimum(1, ((st + tt) % .5) / .075)
            _add(buf, sig * env * pump, st, .49, 0)
    # Glowing arpeggio sixteenth notes, with stereo ping-pong echo
    for bar in range(8):
        for k in range(12):
            st = bar * 2.0 + k / 6.0
            if st >= 14.72: break
            f = _notes(arps[bar][k])[0]
            tt = _tt(.32); ph = TAU * f * tt
            saw = .5 * np.sin(ph) + .31 * np.sign(np.sin(ph)) * .33 + .22 * np.sin(2 * ph) + .09 * np.sin(3 * ph)
            env = np.clip(tt / .012, 0, 1) * np.exp(-tt * 10.5)
            sig = saw * env * (.121 if bar > 0 else .105)
            pan = .43 * math.sin(k * 2.15 + bar * .7)
            _add(buf, sig, st, 1.0, pan)
            _add(buf, sig, st + .333, .31, -pan)
            _add(buf, sig, st + .666, .14, pan)
    # High lead answering phrase in the showcase window, sparse enough to feel like a soundtrack
    lead = [(5.0, "D5", .105), (5.5, "A5", .11), (6.0, "F5", .095), (6.5, "E5", .09), (7.0, "D5", .11), (7.5, "C5", .095), (8.0, "D5", .105), (8.5, "A5", .11),
            (9.0, "G5", .095), (9.5, "F5", .095), (10.0, "E5", .10), (10.5, "G5", .10), (11.0, "C6", .115), (11.5, "B5", .095), (12.0, "G5", .105), (12.5, "E5", .09)]
    for i, (st, name, a) in enumerate(lead):
        f = _notes(name)[0]; tt = _tt(.7)
        vib = 1 + .004 * np.sin(TAU * 5.6 * tt) * np.clip(tt / .12, 0, 1)
        ph = TAU * np.cumsum(f * vib) / SR
        sig = (np.sin(ph) + .27 * np.sign(np.sin(ph)) * .33 + .14 * np.sin(2 * ph)) * np.exp(-tt * 5.0) * np.clip(tt / .018, 0, 1) * a
        _add(buf, sig, st, 1.0, .12 * math.sin(i * 2.1)); _add(buf, sig, st + .34, .27, -.25)
    # Neon riser into first showcase cut (4.4-5.02) and soft impact at 10.82
    dur = .65; tt = _tt(dur); env = (tt / dur) ** 2.0 * np.clip((dur - tt) / .07, 0, 1)
    for p, seed in ((-.32, 101), (.32, 102)):
        _add(buf, noise_band(dur, 1600, 9800, seed, 1.0, env) * .095, 4.38, 1.0, p)
    _add(buf, kick(92, 36, .9, .46, 4.5), 10.82, 1.0, 0)
    # Intro & ending energy arc
    buf *= np.clip(T_S / .18, 0, 1)[:, None] * np.clip((15.0 - T_S) / .55, 0, 1)[:, None]
    # subtle tape-style saturation keeps peaks creamy
    buf = np.tanh(buf * 1.08) / 1.08
    write_wav(path, buf, .84)

def sound_lantern(path):
    buf = np.zeros((NS, 2), dtype=np.float64)
    # Overture: soft bronze gong + rising pentatonic invitation
    tt = _tt(3.5)
    gong = (np.sin(TAU * 130.81 * tt) * np.exp(-tt * 1.4) + .36 * np.sin(TAU * 196.0 * tt + .6) * np.exp(-tt * 2.2) + .19 * np.sin(TAU * 323.1 * tt) * np.exp(-tt * 4.3))
    gong *= np.clip(tt / .015, 0, 1) * .21
    _add(buf, gong, .03, 1.0, 0)
    for i, (st, name, a) in enumerate(((0.12, "D4", .13), (.39, "F4", .10), (.64, "G4", .11), (.89, "A4", .10), (1.10, "D5", .10))):
        _add(buf, plucked(_notes(name)[0], 2.2, a, .7, .75), st, 1.0, -.33 + i * .16); _add(buf, bell(_notes(name)[0] * 2, 1.5, a * .23, .45, .55), st, 1.0, .2)
    # shared warm bed
    add_pad(buf, _notes("D3 A3 E4 A4"), .05, 15.2, amp=.115, attack=.7, release=.9)
    # ---------- Act I: Christmas, original celesta waltz-like sleigh motif in C
    for i, (st, name, a) in enumerate(((1.28, "C5", .15), (1.58, "E5", .13), (2.03, "G5", .14), (2.33, "E5", .11), (2.78, "A5", .13), (3.08, "G5", .12), (3.53, "E5", .12), (3.83, "D5", .11), (4.28, "C5", .13), (4.63, "G5", .11), (4.92, "C6", .10))):
        f = _notes(name)[0]; sig = mixdown(bell(f, 2.7, a, .55, 1.0) * .85, plucked(f, 1.6, a * .22, .8, .65))
        _add(buf, sig, st, 1.0, .24 * math.sin(i * 1.4)); _add(buf, sig, st + .24, .21, -.26)
    # sleigh bells: light metallic rustle on the eighth-note grid
    rng = np.random.default_rng(1225)
    for k in range(13):
        st = 1.3 + k * .30
        dur = .12; tt = _tt(dur); env = np.exp(-tt * 42)
        n = noise_band(dur, 5600, 11500, 300 + k, 1.0, env)
        _add(buf, n * .034 * (1.0 if k % 2 else .62), st, 1.0, .33 if k % 2 else -.33)
        _add(buf, bell(2637 if k % 3 else 3136, .22, .028, .25, .1), st, 1.0, .29 if k % 2 else -.29)
    # ---------- Act II: midnight city, airy fireworks arpeggio
    for i, name in enumerate(("D5", "F5", "A5", "D6", "A5", "G5", "F5", "A5", "C6", "A5", "G5", "E5", "D5", "F5", "A5", "C6")):
        st = 5.28 + i * .225
        f = _notes(name)[0]; sig = bell(f, 1.9, .105 + .015 * (i % 3), .42, .56)
        _add(buf, sig, st, 1.0, .42 * math.sin(i * 2.3)); _add(buf, sig, st + .19, .25, -.36 * math.sin(i * 2.3))
    # soft fireworks crackle and sparkle at each burst cue
    for ci, st in enumerate((6.0, 6.62, 7.35, 8.02, 8.55)):
        tt = _tt(.33); env = np.exp(-tt * 9.5) * (.3 + .7 * rng.random(len(tt)) ** 3)
        _add(buf, noise_band(.33, 1800, 9000, 510 + ci, 1.0, env) * .063, st, 1.0, (-.4, .4, -.1, .25, .46)[ci])
        tt = _tt(.35); boom = np.sin(TAU * (68 + 17 * np.exp(-tt * 25)) * tt) * np.exp(-tt * 13) * .13
        _add(buf, boom, st, 1.0, 0)
    # ---------- Act III: Spring, plucked pentatonic melody + light festive percussion
    mel = ((9.27, "D5", .18), (9.57, "A4", .13), (9.87, "G4", .12), (10.17, "A4", .13), (10.47, "D5", .16), (10.77, "E5", .14), (11.07, "G5", .15), (11.37, "E5", .12), (11.67, "D5", .14), (11.97, "A4", .12), (12.27, "C5", .13), (12.57, "D5", .15), (12.82, "G5", .12))
    for i, (st, name, a) in enumerate(mel):
        f = _notes(name)[0]
        sig = mixdown(plucked(f, 1.6, a, .72, .52), bell(f * 2, 1.1, a * .21, .42, .45))
        _add(buf, sig, st, 1.0, .24 * math.sin(i * 1.5)); _add(buf, sig, st + .16, .19, -.28)
    # warm low pulse & wood clappers under the lantern parade
    for i in range(16):
        st = 9.28 + i * .24
        if st > 13.05: break
        if i % 2 == 0:
            tt = _tt(.28); bass = (np.sin(TAU * 73.42 * tt) + .28 * np.sin(TAU * 146.83 * tt)) * np.exp(-tt * 11) * .19
            _add(buf, bass, st, 1.0, 0)
        if i % 4 == 2: _add(buf, clap(.13, .062, 200 + i, 900, 2900), st, 1.0, -.15)
    for i in range(8):
        st = 9.28 + i * .48; tt = _tt(.12)
        wood = (np.sin(TAU * 740 * tt) + .5 * np.sin(TAU * 1110 * tt)) * np.exp(-tt * 52) * .085
        _add(buf, wood, st, 1.0, .21 if i % 2 else -.21)
    # Finale chimes
    for i, (st, name, a) in enumerate(((13.24, "D5", .15), (13.42, "A5", .13), (13.60, "D6", .10), (13.9, "A5", .08), (14.2, "D5", .07))):
        sig = bell(_notes(name)[0], 2.3, a, .6, 1.1)
        _add(buf, sig, st, 1.0, -.3 + i * .15)
    # soft gong aftertaste at finale
    tt = _tt(2.2); sig = (np.sin(TAU * 146.83 * tt) + .25 * np.sin(TAU * 293.66 * tt)) * np.exp(-tt * 2.2) * .105
    _add(buf, sig, 13.18, 1.0, 0)
    buf *= np.minimum(1.0, np.clip(T_S / .3, 0, 1) * np.clip((15.0 - T_S) / .55, 0, 1))[:, None]
    write_wav(path, buf, .84)

T_S = np.arange(NS, dtype=np.float64) / SR

# ======================================================================= 03 三幕灯火

class LanternFilm:
    """Oriental lacquer / paper-cut editorial triptych across three real project themes."""
    ACTS = [
        dict(start=1.25, end=5.25, id="christmas", title="圣诞星愿", tag="雪落松间，灯火成诗。", eyebrow="第 一 幕   /   A C T  I",
             film="星轨疾行_主菜单_1.0.5圣诞星愿.png", accent=(159, 244, 191), gold=(255, 221, 139), bg=(17, 36, 37), tagline="主题 1.0.5  ·  圣诞星愿"),
        dict(start=5.25, end=9.25, id="newyear", title="跨年夜", tag="烟火升空，星河作序。", eyebrow="第 二 幕   /   A C T  I I",
             film="星轨疾行_主菜单_1.0.6跨年夜.png", accent=(174, 213, 255), gold=(255, 180, 225), bg=(24, 20, 52), tagline="主题 1.0.6  ·  跨年夜"),
        dict(start=9.25, end=13.15, id="spring", title="新春将启", tag="梅影入灯，团圆在路上。", eyebrow="第 三 幕   /   A C T  I I I",
             film="星轨疾行_主菜单_1.0.7新春预告.png", accent=(255, 192, 159), gold=(255, 221, 139), bg=(48, 15, 23), tagline="主题 1.0.7  ·  新春将启"),
    ]

    def __init__(self):
        rng = random.Random(7575)
        self.petals = [(rng.uniform(0, W), rng.uniform(0, H), rng.uniform(8, 25), rng.uniform(.65, 1.7), rng.uniform(0, 6.28), rng.uniform(0, 1)) for _ in range(52)]
        self.gold_dust = [(rng.uniform(0, W), rng.uniform(80, 560), rng.uniform(0, 6.28), rng.uniform(.5, 1.3)) for _ in range(46)]
        self.bursts = [(6.0, (1008, 224), (255, 188, 231)), (6.62, (1126, 306), (139, 229, 255)), (7.35, (900, 190), (198, 169, 255)),
                       (8.02, (1070, 228), (255, 220, 147)), (8.55, (1192, 174), (255, 149, 218))
                      ] if False else [(6.0, 1008, 224, (255, 188, 231)), (6.62, 1126, 306, (139, 229, 255)), (7.35, 900, 190, (198, 169, 255)),
                       (8.02, 1070, 228, (255, 220, 147)), (8.55, 1192, 174, (255, 149, 218))]
        self.scenes = {}
        for a in self.ACTS:
            src = Image.open(ASSETS / a["film"]).convert("RGB")
            self.scenes[a["id"]] = src.resize((1600, 900), Image.Resampling.LANCZOS)
        # Lacquer backdrop with radial gilded glow for the overture/end card
        arr = gradient_bg((19, 6, 18), (42, 11, 25))
        glow_rgb(arr, 640, 320, 530, 360, (198, 113, 60), .26)
        glow_rgb(arr, 640, 320, 270, 240, (255, 194, 110), .08)
        self.lacquer = to_img(arr)
        e = np.linspace(0, 1, W)[None, :]
        dark_alpha = (214 * np.exp(-(e * W / 520.0) ** 1.7))
        yy = np.linspace(0, 1, H)[:, None]
        dark_alpha = dark_alpha + 70 * yy ** 2.2
        da = np.clip(dark_alpha, 0, 235).astype(np.uint8)
        o = np.zeros((H, W, 4), np.uint8); o[:, :, 0] = 6; o[:, :, 1] = 9; o[:, :, 2] = 20; o[:, :, 3] = da
        self.left_veil = Image.fromarray(o, "RGBA")

    def _warm_embers(self, d, t, alpha=1.0):
        for x0, y0, ph, sz in self.gold_dust:
            y = (y0 - t * (8 + 10 * sz) + 30 * math.sin(t * .4 + ph)) % 540 + 80
            x = x0 + 22 * math.sin(t * .33 + ph)
            a = int((.14 + .5 * (.5 + .5 * math.sin(t * 1.5 + ph))) * 205 * alpha)
            if a <= 0: continue
            rr = 1.1 * sz
            d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=(255, 221, 156, a))
            if sz > 1.0: d.ellipse((x - rr * 2.7, y - rr * 2.7, x + rr * 2.7, y + rr * 2.7), fill=(255, 183, 119, int(a * .11)))

    def _gold_threads(self, d, t, a):
        # Art-deco / Chinese lattice inspired line ornaments behind the overture title
        cx, cy = 640, 250
        for rr, al in ((326, 28), (290, 46), (256, 26)):
            d.ellipse((cx - rr, cy - rr * .63, cx + rr, cy + rr * .63), outline=(242, 188, 107, int(a * al / 255)), width=1)
        for k in range(24):
            ang = k * math.pi / 12 + t * .03
            r0, r1 = 291, 325
            d.line((cx + math.cos(ang) * r0, cy + math.sin(ang) * r0 * .63, cx + math.cos(ang) * r1, cy + math.sin(ang) * r1 * .63), fill=(255, 205, 128, int(a * .20)), width=1)
        # three seal medallions
        for i, (s, x) in enumerate((("壹", 478), ("贰", 640), ("叁", 802))):
            pulse = .75 + .25 * math.sin(t * 2.1 + i * 1.3)
            d.ellipse((x - 25, 463 - 25, x + 25, 463 + 25), fill=(40, 14, 22, int(a * .62)), outline=(255, 205, 128, int(a * .72 * pulse)), width=2)
            d.text((x, 463), s, font=font(F_BRUSH, 27), fill=(255, 223, 163, int(a * .94)), anchor="mm")

    def _overture(self, t):
        base = self.lacquer.copy()
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
        ga = ease_io(clamp(t / .7)) * 255
        self._gold_threads(d, t, int(ga * .9))
        self._warm_embers(d, t, .8)
        # large faint character 灯 as a gilded echo behind the title
        text(ov, (640, 262), "灯", font(F_BRUSH, 335), (202, 108, 64), int(ga * .10))
        # ornamental top/bottom fine rules
        lw = int(360 * ease_out(clamp((t - .05) / .75)))
        d.line((640 - lw, 113, 640 + lw, 113), fill=(255, 205, 128, int(ga * .62)), width=1)
        for side in (-1, 1):
            x = 640 + side * lw
            d.polygon([(x, 105), (x + 8, 113), (x, 121), (x - 8, 113)], fill=(255, 221, 157, int(ga * .9)))
        text(ov, (640, 159), "L U M E N   T R A I L   ·   T H E   F E S T I V E   R E E L", font(F_BOLD, 19), (222, 178, 127), int(ga * .88))
        ta = int(255 * ease_out(clamp((t - .08) / .62)))
        ty = 264 + int((1 - ease_out(clamp((t - .08) / .72))) * 18)
        for off, al in (((0, 6), 145), ((0, 1), 170)):
            text(ov, (640 + off[0], ty + off[1]), "三幕灯火", font(F_BRUSH, 138), (23, 4, 12), int(ta * al / 255))
        text(ov, (640, ty), "三幕灯火", font(F_BRUSH, 138), (255, 218, 153), ta)
        # highlight glint travelling across title
        glint = clamp((t - .55) / .55)
        if .01 < glint < .99:
            gx = int(380 + glint * 520)
            d.line((gx, 217, gx - 26, 315), fill=(255, 251, 223, int(100 * math.sin(glint * math.pi))), width=2)
        sa = int(255 * ease_out(clamp((t - .52) / .5)))
        text(ov, (640, 392), "一 夜 三 境   ·   灯 火 星 轨", font(F_SERIF, 31), (247, 224, 195), sa)
        text(ov, (640, 512), "三 帧 雪 夜   ·   三 种 团 圆", font(F_BOLD, 18), (224, 171, 127), int(sa * .92))
        text(ov, (W - 34, H - 27), "本地演示广告  ·  ORIGINAL FESTIVAL SHORT  ·  LUMEN TRAIL", font(F_BOLD, 15), (213, 165, 139), 140, anchor="rm")
        base = add_rgba(base, ov)
        if t < .25: base = Image.blend(Image.new("RGB", (W, H), (12, 4, 12)), base, .15 + .85 * ease_out(t / .25))
        return base

    def _theme_scene(self, t, idx, local):
        a = self.ACTS[idx]; src = self.scenes[a["id"]]; dur = a["end"] - a["start"]
        p = clamp(local / dur)
        zoom = 1.015 + .085 * ease_io(p)
        cw, ch = int(1600 / zoom), int(900 / zoom)
        cx = int(lerp((1600 - cw) * .56, (1600 - cw) * .44, ease_io(p)))
        cy = int((900 - ch) * .5)
        im = src.crop((cx, cy, cx + cw, cy + ch)).resize((W, H), Image.Resampling.LANCZOS)
        # Turn the live UI capture into a painterly colour field: the film's foreground typography owns
        # the left side, while the real theme still supplies its unmistakable seasonal palette and motifs.
        im = im.filter(ImageFilter.GaussianBlur(4.2))
        im = ImageEnhance.Brightness(im).enhance(.82)
        # Color grade toward the act's lacquer tint but leave the real theme visible.
        tint = Image.new("RGB", (W, H), a["bg"])
        im = Image.blend(im, tint, .17)
        base = add_rgba(im, self.left_veil)
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
        if idx == 0:
            # snowy holiday drift
            rng = random.Random(2005)
            for i in range(72):
                x0 = rng.uniform(0, W); y0 = rng.uniform(0, H); sp = rng.uniform(10, 35); rr = rng.uniform(1, 3.4); ph = rng.uniform(0, 6.28)
                x = (x0 + math.sin(t * .8 + ph) * 19 + t * 6) % W; y = (y0 + t * sp) % (H + 12) - 6
                al = int((.30 + .5 * (.5 + .5 * math.sin(t * 2 + ph))) * 175)
                d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=(255, 247, 224, al))
                if i % 13 == 0: d.ellipse((x - rr * 3, y - rr * 3, x + rr * 3, y + rr * 3), fill=(255, 222, 152, int(al * .15)))
            # warm bokeh near right tree
            for k in range(8):
                x = 1010 + 32 * math.sin(k * 2.4) + 10 * math.sin(t * .6 + k); y = 170 + 48 * k * .55 + 13 * math.cos(t * .5 + k)
                al = int((.23 + .27 * (.5 + .5 * math.sin(t * 2 + k))) * 255)
                d.ellipse((x - 14, y - 14, x + 14, y + 14), fill=(255, 220, 137, al))
        elif idx == 1:
            # procedural lavender/cyan/gold fireworks over the violet city
            for start, bx, by, col in self.bursts:
                age = t - start
                if age < 0 or age > 1.55: continue
                q = age / 1.55; ease = 1 - (1 - q) ** 2.6; fade = (1 - q) ** 1.1
                n = 30
                for k in range(n):
                    an = k * 2 * math.pi / n + (.12 if k % 2 else 0)
                    rad = (54 + 20 * (k % 3) / 2) * ease
                    rr = rad * (.86 + .14 * math.sin(k * 7.1))
                    x = bx + math.cos(an) * rr * 1.12; y = by + math.sin(an) * rr * .88 + q * q * 19
                    x0 = bx + math.cos(an) * rr * .76 * 1.12; y0 = by + math.sin(an) * rr * .76 * .88 + q * q * 12
                    d.line((x0, y0, x, y), fill=rgba(col, int(220 * fade)), width=2 if k % 3 == 0 else 1)
                    if k % 2 == 0: d.ellipse((x - 2.2, y - 2.2, x + 2.2, y + 2.2), fill=(255, 238, 252, int(240 * fade)))
                if age < .24:
                    d.ellipse((bx - 6, by - 6, bx + 6, by + 6), fill=(255, 246, 255, int(220 * (1 - age / .24))))
            # extra twinkling stars across upper violet sky
            rng = random.Random(2026)
            for k in range(46):
                x = rng.uniform(690, 1230); y = rng.uniform(80, 325); ph = rng.uniform(0, 6.28)
                al = int((.20 + .60 * (.5 + .5 * math.sin(t * 2.7 + ph))) * 200)
                rr = rng.choice((1, 1, 1.5, 2))
                d.ellipse((x - rr, y - rr, x + rr, y + rr), fill=(235, 228, 255, al))
        else:
            # crimson-and-gold spring: drifting plum petals and lantern embers
            rng = random.Random(1987)
            for i in range(56):
                x0 = rng.uniform(0, W); y0 = rng.uniform(0, H); sp = rng.uniform(14, 38); sz = rng.uniform(2.5, 5.8); ph = rng.uniform(0, 6.28)
                x = (x0 + 24 * math.sin(t * .8 + ph) + t * 13) % (W + 12) - 6; y = (y0 + t * sp) % (H + 14) - 7
                ang = t * (.7 + .25 * math.sin(ph)) + ph
                w = sz * (1.0 + .3 * math.sin(t * 2 + ph))
                pts = [(x + math.cos(ang + q) * (w if q in (0, math.pi) else sz * .6), y + math.sin(ang + q) * (w if q in (0, math.pi) else sz * .6)) for q in (0, math.pi / 2, math.pi, 3 * math.pi / 2)]
                al = int(145 + 70 * math.sin(t * 1.4 + ph)); fill = (255, 170, 180, max(35, al))
                d.polygon(pts, fill=fill)
                if i % 11 == 0:
                    d.ellipse((x - w * 2.6, y - w * 2.6, x + w * 2.6, y + w * 2.6), fill=(255, 163, 126, 26))
            for k in range(11):
                x = 1010 + 26 * math.sin(k * 2.2) + 7 * math.sin(t * .8 + k); y = 140 + k * 31 + 10 * math.cos(t * .6 + k)
                d.ellipse((x - 3, y - 3, x + 3, y + 3), fill=(255, 225, 147, int(120 + 90 * math.sin(t * 2 + k))))
        self._warm_embers(d, t, .62)
        # fade on dark at act cuts, looks like a soft theatrical dimmer rather than a hard slide switch
        pea = int(255 * clamp((local - .06) / .48))
        peout = 1 - ease_io(clamp((local - (dur - .38)) / .38))
        pa = int(pea * peout)
        if pa <= 0: return to_img(np.array(base, dtype=np.float32))
        accent = a["accent"]; gold = a["gold"]
        x = 96
        # fine vertical spindle
        d.line((x - 24, 152, x - 24, 392), fill=rgba(gold, int(pa * .68)), width=2)
        d.ellipse((x - 29, 148, x - 19, 158), fill=rgba(gold, int(pa * .95)))
        d.ellipse((x - 28, 263, x - 20, 271), fill=rgba(accent, int(pa * .9)))
        text(ov, (x, 162), a["eyebrow"], font(F_BOLD, 21), accent, int(pa * .93), anchor="lm")
        # softly offset theme-colored echo + dark shadow, then warm ivory face
        text(ov, (x + 4, 239 + 5), a["title"], font(F_BRUSH, 101), (20, 8, 19), int(pa * .65), anchor="lm")
        text(ov, (x, 239), a["title"], font(F_BRUSH, 101), (255, 249, 232), pa, anchor="lm")
        lw = int(280 * ease_out(clamp((local - .35) / .7)))
        d.line((x, 304, x + lw, 304), fill=rgba(gold, int(pa * .88)), width=2)
        d.polygon([(x + lw + 12, 298), (x + lw + 18, 304), (x + lw + 12, 310), (x + lw + 6, 304)], fill=rgba(gold, int(pa * .9)))
        text(ov, (x, 347), a["tag"], font(F_SERIF, 34), (250, 246, 238), int(pa * .98), anchor="lm")
        # small theme label pill
        label = a["tagline"]; pf = font(F_BOLD, 20); tw = int(d.textlength(label, font=pf))
        d.rounded_rectangle((x, 400, x + tw + 44, 444), 22, fill=(9, 11, 24, int(pa * .54)), outline=rgba(accent, int(pa * .70)), width=1)
        text(ov, (x + 22, 421), label, font(F_BOLD, 20), accent, int(pa * .96), anchor="lm")
        # lower tiny caption for aspirational festival line
        sub2 = ("一 夜 暖 光  ·  把 冬 天 点 亮", "一 夜 星 河  ·  把 新 年 写 给 远 方", "一 夜 团 圆  ·  把 春 意 带 回 家")[idx]
        text(ov, (x, 480), sub2, font(F_BOLD, 19), gold, int(pa * .83), anchor="lm")
        text(ov, (W - 34, H - 27), "本地演示广告  ·  ORIGINAL FESTIVAL SHORT  ·  LUMEN TRAIL", font(F_BOLD, 15), (231, 205, 185), 140, anchor="rm")
        base = add_rgba(base, ov)
        # dimmer fade from/to near-black with a slight warm tint
        shade = max(1 - clamp(local / .16), clamp((local - (dur - .22)) / .22))
        if shade > 0: base = Image.blend(base, Image.new("RGB", (W, H), (21, 8, 18)), ease_io(shade) * .82)
        return base

    def _arc_mask(self, w, h, radius):
        m = Image.new("L", (w * 2, h * 2), 0)
        # draw at 2x for smooth rounded corners, then downsample
        ImageDraw.Draw(m).rounded_rectangle((0, 0, w * 2 - 1, h * 2 - 1), radius * 2, fill=255)
        return m.resize((w, h), Image.Resampling.LANCZOS)

    def _end_triptych(self, t):
        lt = t - 13.15
        arr = gradient_bg((17, 5, 16), (40, 10, 24))
        glow_rgb(arr, 640, 320, 560, 300, (211, 123, 67), .20)
        base = to_img(arr)
        ov = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ov)
        self._warm_embers(d, t, .85)
        # ornamental corner fans
        for ox, oy in ((0, 0), (W, 0)):
            for rr in (80, 110, 144, 182):
                d.ellipse((ox - rr, oy - rr, ox + rr, oy + rr), outline=(221, 154, 92, 32), width=1)
        a0 = ease_out(clamp((t - 13.2) / .55))
        text(ov, (640, 100), "T H E   F E S T I V E   R E E L   ·   C O M P L E T E", font(F_BOLD, 17), (221, 167, 121), int(255 * a0 * .88))
        text(ov, (640, 162), "三幕灯火", font(F_BRUSH, 92), (255, 221, 158), int(255 * a0))
        text(ov, (640, 219), "一 程 三 境   ·   在「热更新中心」遇见你的星夜", font(F_BOLD, 25), (246, 225, 202), int(255 * ease_out(clamp((t - 13.36) / .55)) * .97))
        accents = [(139, 237, 195), (167, 196, 255), (255, 190, 150)]
        titles = ["圣诞星愿", "跨年夜", "新春将启"]
        for i, a in enumerate(self.ACTS):
            ease = ease_out(clamp((t - (13.23 + i * .14)) / .62)); al = int(255 * ease)
            if al <= 0: continue
            w, h = 270, 282; x = 205 + i * 300; y = 253 + int((1 - ease) * 40)
            # soft gilded backing glow (kept translucent: never cover the actual theme picture below)
            d.rounded_rectangle((x - 8, y - 8, x + w + 8, y + h + 8), 26, fill=(255, 178, 111, int(22 * ease)))
            sr = self.scenes[a["id"]]
            zoom = 1.22
            cw, ch = int(1600 / zoom), int(900 / zoom)
            # bias each crop to a decorative region of the real screenshot
            bias = ((.50, .42), (.50, .50), (.50, .45))[i]
            cxx = int((1600 - cw) * bias[0]); cyy = int((900 - ch) * bias[1])
            crop = sr.crop((cxx, cyy, cxx + cw, cyy + ch)).resize((w, h), Image.Resampling.LANCZOS).filter(ImageFilter.GaussianBlur(1.05))
            crop = ImageEnhance.Brightness(crop).enhance(1.12)
            # tint toward its own palette, then darken lower third for the label
            crop = Image.blend(crop, Image.new("RGB", (w, h), a["bg"]), .12)
            grad = Image.new("RGBA", (w, h), (0, 0, 0, 0)); gd = ImageDraw.Draw(grad)
            for yy in range(95, h):
                gd.line((0, yy, w, yy), fill=(16, 7, 17, int(230 * ((yy - 95) / (h - 95)) ** 1.2)))
            crop = add_rgba(crop, grad).convert("RGBA")
            mask = self._arc_mask(w, h, 20)
            if al < 255: mask = mask.point(lambda v: int(v * al / 255))
            base.paste(crop.convert("RGB"), (x, y), mask)
            d = ImageDraw.Draw(ov)
            gold = (255, 202, 136, int(al * .88)); ac = accents[i]
            # corner frames inside each card
            d.rounded_rectangle((x + 1, y + 1, x + w - 1, y + h - 1), 20, outline=gold, width=2)
            # small roman medallion
            d.ellipse((x + 18, y + 17, x + 72, y + 71), fill=(25, 9, 18, int(al * .82)), outline=rgba(ac, int(al * .9)), width=2)
            text(ov, (x + 45, y + 43), ("I", "II", "III")[i], font(F_LATIN_B, 23), (255, 229, 185), al)
            text(ov, (x + w / 2, y + 202), titles[i], font(F_BRUSH, 48), (255, 241, 216), al)
            text(ov, (x + w / 2, y + 248), a["tagline"], font(F_BOLD, 16), ac, int(al * .9))
        fa = int(255 * ease_out(clamp((t - 13.9) / .55)))
        if fa > 0:
            lw = int(170 * ease_out(clamp((t - 13.9) / .55)))
            d.line((640 - lw, 561, 640 + lw, 561), fill=(255, 204, 139, int(fa * .66)), width=1)
            text(ov, (640, 588), "三 款 主 题   ·   同 一 段 星 轨", font(F_BOLD, 21), (247, 208, 161), int(fa * .93))
        text(ov, (W - 34, H - 27), "本地演示广告  ·  ORIGINAL FESTIVAL SHORT  ·  LUMEN TRAIL", font(F_BOLD, 15), (220, 173, 142), 140, anchor="rm")
        base = add_rgba(base, ov)
        if t > 14.72: base = Image.blend(base, Image.new("RGB", (W, H), (19, 6, 16)), ease_in((t - 14.72) / .28) * .62)
        return base

    def render(self, t):
        if t < 1.25: return self._overture(t)
        if t >= 13.15: return self._end_triptych(t)
        for i, a in enumerate(self.ACTS):
            if a["start"] <= t < a["end"]: return self._theme_scene(t, i, t - a["start"])
        return self._overture(t)

    def thumbnail(self):
        return self.render(3.45)

# ======================================================================= render / encode CLI

def _ffmpeg_exe():
    try:
        import imageio_ffmpeg
        exe = imageio_ffmpeg.get_ffmpeg_exe()
        if Path(exe).exists(): return exe
    except Exception as e:
        print("imageio_ffmpeg not available:", e)
    import shutil
    exe = shutil.which("ffmpeg")
    if not exe: raise RuntimeError("ffmpeg not found; install imageio-ffmpeg or put ffmpeg on PATH")
    return exe

def encode_film(name, film, audio_wav, out_dir, ffmpeg, crf=17, preset="medium", logdir=None):
    out = Path(out_dir) / (name + ".mp4")
    logdir = Path(logdir or out_dir); logdir.mkdir(parents=True, exist_ok=True)
    log = open(logdir / (name + "_ffmpeg.log"), "w", encoding="utf-8", errors="replace")
    total = int(round(DURATION * FPS))
    cmd = [ffmpeg, "-y", "-hide_banner", "-loglevel", "info",
           "-f", "rawvideo", "-vcodec", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS), "-i", "pipe:0",
           "-i", str(audio_wav),
           "-map", "0:v:0", "-map", "1:a:0",
           "-c:v", "libx264", "-preset", preset, "-crf", str(crf), "-pix_fmt", "yuv420p",
           "-profile:v", "high", "-level", "4.0", "-x264-params", "keyint=60:min-keyint=30:scenecut=0",
           "-c:a", "aac", "-b:a", "192k", "-ar", "44100", "-ac", "2",
           "-t", "15.0", "-frames:v", str(total), "-shortest", "-movflags", "+faststart",
           "-metadata", "title=" + name, "-metadata", "comment=Lumen Trail original local demo advertisement; generated from project-owned artwork and synthesized audio.",
           str(out)]
    t0 = time.time()
    p = subprocess.Popen(cmd, stdin=subprocess.PIPE, stdout=subprocess.DEVNULL, stderr=log)
    try:
        for i in range(total):
            frame = film.render(i / FPS + 1e-6)
            p.stdin.write(frame.convert("RGB").tobytes())
            if i % 75 == 0:
                print(f"  {name}: frame {i}/{total}  ({time.time()-t0:.1f}s)", flush=True)
        p.stdin.close()
        rc = p.wait()
    except Exception:
        p.kill(); raise
    finally:
        log.close()
    if rc != 0: raise RuntimeError(f"ffmpeg exit {rc}; see {logdir / (name + '_ffmpeg.log')}")
    print(f"encoded {out.name}: {out.stat().st_size} bytes in {time.time()-t0:.1f}s", flush=True)
    return out

def previews(out_dir, ffmpeg=None):
    out = Path(out_dir); out.mkdir(parents=True, exist_ok=True)
    films = {"frost": (FrostFilm(), [1.35, 4.35, 8.5, 13.3]), "rail": (RailFilm(), [1.4, 3.45, 7.9, 12.8]), "lantern": (LanternFilm(), [.85, 3.35, 7.6, 11.3, 14.4])}
    for key, (film, times) in films.items():
        for i, t in enumerate(times):
            im = film.render(t); im.save(out / f"{key}_{i+1}_{t:.2f}.jpg", quality=95)
        film.thumbnail().save(out / f"{key}_thumbnail.jpg", quality=95, subsampling=0)
    print("preview stills written to", out)

def main():
    global ASSETS
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT.parent.parent / "Assets" / "StreamingAssets" / "Ads"))
    ap.add_argument("--assets", default=str(ASSETS))
    ap.add_argument("--preview", action="store_true")
    ap.add_argument("--encode", action="store_true")
    ap.add_argument("--only", default="")
    ap.add_argument("--crf", type=int, default=17)
    ap.add_argument("--preset", default="medium")
    args = ap.parse_args(); ASSETS = Path(args.assets); out = Path(args.out); out.mkdir(parents=True, exist_ok=True)
    if args.preview:
        previews(out / "_previews"); return
    if not args.encode: return
    ffmpeg = _ffmpeg_exe()
    print("ffmpeg:", ffmpeg, flush=True)
    with tempfile.TemporaryDirectory(prefix="lumen_ad_audio_") as td:
        audio = {"frost": (sound_frost, "ad_01_frost_letter"), "rail": (sound_rail, "ad_02_rail_to_dawn"), "lantern": (sound_lantern, "ad_03_lantern_triptych")}
        films = {"frost": FrostFilm, "rail": RailFilm, "lantern": LanternFilm}
        import hashlib, json
        manifest = []
        for key in ("frost", "rail", "lantern"):
            if args.only and key not in args.only.split(","): continue
            snd, name = audio[key]
            wav = Path(td) / (name + ".wav")
            t = time.time(); snd(str(wav)); print(f"audio {name}: {time.time()-t:.1f}s {wav.stat().st_size} bytes", flush=True)
            film = films[key]()
            film.thumbnail().save(out / (name + ".jpg"), quality=94, subsampling=0)
            mp4 = encode_film(name, film, wav, out, ffmpeg, args.crf, args.preset, out / "_logs")
            manifest.append({"id": name, "sha256": hashlib.sha256(mp4.read_bytes()).hexdigest(), "bytes": mp4.stat().st_size,
                             "width": W, "height": H, "fps": FPS, "durationSeconds": 15.0, "video": "H.264 High yuv420p", "audio": "AAC stereo 192kbps / original synthesis", "thumbnail": name + ".jpg"})
        if len(manifest) == 3:
            (out / "ad_manifest.json").write_text(json.dumps({"formatVersion": 1, "note": "Three original local demo advertisements for Lumen Trail's Star Supply Station. No third-party footage, brands or music.", "films": manifest}, ensure_ascii=False, indent=2), encoding="utf-8")

if __name__ == "__main__":
    main()
