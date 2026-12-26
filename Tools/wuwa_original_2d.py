#!/usr/bin/env python3
"""Original hand-shaped 2D sprites for LumenTrail's three licensed Wuthering Waves characters.

All silhouettes, faces, hair strands, outfits, weapons and effects are authored below
as vector/pixel shapes; no downloaded image is opened, sampled, composited or shipped.
The public front portraits/full-body art were used only when choosing colours/features.
Render: logical 96x120 @3x supersampling -> 192x240 RGBA, clean outer ink contour,
PPU192 / Point. 28 states per character incl. four signature poses.
"""
from __future__ import annotations
import math, os, random, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

LW, LH = 96, 120
SS = 3
FW, FH = LW * 2, LH * 2
INK = (38, 29, 48, 255)


def C(h, a=255):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), a)


def mix(a, b, t):
    return tuple(round(a[i] * (1 - t) + b[i] * t) for i in range(3)) + (255,)


class P:
    def __init__(self, w=LW, h=LH):
        self.w, self.h = w, h
        self.im = Image.new("RGBA", (w * SS, h * SS), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)

    def E(self, cx, cy, rx, ry, fill, out=None, w=0.45):
        self.d.ellipse([(cx-rx)*SS,(cy-ry)*SS,(cx+rx)*SS,(cy+ry)*SS], fill=fill, outline=out, width=max(1,round(w*SS)) if out else 0)

    def Poly(self, pts, fill, out=None, w=0.45):
        q = [(x*SS,y*SS) for x,y in pts]
        self.d.polygon(q, fill=fill)
        if out:
            self.d.line(q+[q[0]], fill=out, width=max(1,round(w*SS)), joint="curve")

    def L(self, pts, col, w=0.55, joint="curve"):
        self.d.line([(x*SS,y*SS) for x,y in pts], fill=col, width=max(1,round(w*SS)), joint=joint)
        if w >= 1.1:
            r = w*SS/2
            for x,y in pts:
                self.d.ellipse([x*SS-r,y*SS-r,x*SS+r,y*SS+r], fill=col)

    def R(self, x, y, w, h, fill, out=None, ow=0.4, rad=0):
        box = [x*SS,y*SS,(x+w)*SS,(y+h)*SS]
        if rad:
            self.d.rounded_rectangle(box, radius=rad*SS, fill=fill, outline=out, width=max(1,round(ow*SS)) if out else 0)
        else:
            self.d.rectangle(box, fill=fill, outline=out, width=max(1,round(ow*SS)) if out else 0)

    def Arc(self, cx, cy, rx, ry, a0, a1, col, w=0.6):
        self.d.arc([(cx-rx)*SS,(cy-ry)*SS,(cx+rx)*SS,(cy+ry)*SS], a0, a1, fill=col, width=max(1,round(w*SS)))

    def Chord(self, cx, cy, rx, ry, a0, a1, fill):
        self.d.chord([(cx-rx)*SS,(cy-ry)*SS,(cx+rx)*SS,(cy+ry)*SS], a0, a1, fill=fill)

    def C(self, other, opacity=1.0):
        im = other.im if opacity == 1 else alpha_mul(other.im, opacity)
        self.im.alpha_composite(im)

    def finish(self, outline=True):
        im = self.im.resize((FW, FH), Image.Resampling.LANCZOS)
        if not outline:
            return im
        # 1.5px clean dark outer contour, alpha kept crisp/anti-aliased inside
        a = im.getchannel("A").point(lambda v: 255 if v > 92 else 0)
        grown = a.filter(ImageFilter.MaxFilter(5))
        edge = Image.new("RGBA", (FW, FH), INK[:3] + (0,))
        edge.putalpha(grown.point(lambda v: 245 if v else 0))
        # slightly softer inner silhouette for AA
        return Image.alpha_composite(edge, im)


def alpha_mul(im, k):
    o = im.copy(); o.putalpha(im.getchannel("A").point(lambda v: int(v * k))); return o


def eye(p, cx, cy, iris, iris2, lash, sassy=False, slit=False):
    """Large front-facing anime eye at logical scale (about 8x5 logical px)."""
    p.E(cx, cy, 4.05, 2.72, C("FFFDF9"), lash, 0.55)
    p.E(cx + (0.15 if sassy else 0), cy - 0.18, 2.35, 2.62, iris)
    p.E(cx, cy + 0.48, 1.95, 1.78, iris2)
    p.E(cx, cy - 0.18, 1.02, 1.72, C("251E3A"))
    if slit:
        p.L([(cx, cy-1.6), (cx, cy+1.45)], C("3A1D22"), 0.45)
    p.E(cx - 0.95, cy - 0.9, 0.58, 0.70, (255, 255, 255, 250))
    p.E(cx + 1.05, cy + 0.78, 0.34, 0.36, (239, 250, 255, 220))
    # sweeping upper lashes, winged corner
    p.L([(cx-4.6,cy-0.45),(cx-3.4,cy-2.1),(cx-0.4,cy-2.75),(cx+2.5,cy-2.15),(cx+4.8,cy-0.15)], lash, 0.72)
    p.L([(cx+4.35,cy-0.55),(cx+6.35,cy-1.65)], lash, 0.48)
    p.L([(cx-3.7,cy+2.2),(cx-0.7,cy+2.95),(cx+2.4,cy+2.3)], C("B77F8D"), 0.3)
    p.L([(cx-3.0,cy-3.85),(cx-0.4,cy-4.5),(cx+3.05,cy-3.8)], lash, 0.38)


def star_shape(p, x, y, r, col, rot=0):
    pts = []
    for dx,dy in [(0,-r),(r*.26,0),(0,r),(-r*.26,0)]:
        a = math.radians(rot); pts.append((x+dx*math.cos(a)-dy*math.sin(a), y+dx*math.sin(a)+dy*math.cos(a)))
    p.Poly(pts, col)


# ============================================================================
# 琳奈 · 折光溢彩 — front-facing original 2D pixel illustration
# ============================================================================
def linna_body():
    skin=C("FCE2D6"); skinS=C("E4B5A9"); skinH=C("FFF5EB"); blush=C("F5AAB4")
    hair=C("E8CABB"); hairH=C("FFF4E6"); hairS=C("BD9A8F"); hairD=C("8F6B65")
    white=C("FCF9FC"); whiteS=C("CED5E6"); whiteD=C("96A1BC")
    black=C("251F2D"); blackH=C("51425A"); blackD=C("130E1B")
    aqua=C("58DDD4"); aquaH=C("B5FFF0"); aquaD=C("258E9E")
    pink=C("FF8DC7"); pinkH=C("FFD3EA"); violet=C("876EE5"); blue=C("68A3EB")
    gold=C("F0CA84"); goldH=C("FFF0B7"); lash=C("33252D")

    # ---- long back hair & asymmetric high side-tail (screen right) ----
    b=P()
    b.E(48,29,16.5,16,hair)
    # sweeping side ponytail thick loops
    tail=[(59,22,5.7),(64,22,6.4),(70,24,7),(76,27,7),(81,31,6.4),(83,36,6),(80,41,5.4),(75,45,5),(71,49,4.3),(66,52,3.5),(62,54,2.5)]
    for x,y,r in tail: b.E(x,y,r,r*1.15,hair)
    for x,y,r in tail: b.E(x-r*.22,y-r*.28,r*.58,r*.62,hairH if y<40 else hairS)
    for x,y,r in tail[3:]: b.E(x+r*.38,y+r*.2,r*.3,r*.50,hairS)
    # ribbons/bun tie
    b.E(58.5,23.5,4.8,4.4,hairS,INK,0.5); b.E(58.2,23,2.8,2.5,hairH)
    b.L([(58,21),(70,15),(82,17),(90,22)],black,2.1); b.L([(59,22),(72,24),(81,30),(88,34)],C("414757"),1.1)
    b.L([(60,20),(72,17),(83,19)],C("8292AB"),0.45)
    b.E(59,22.3,2.3,2.8,aqua,aquaD,0.45); b.E(58.6,21.5,1.2,1.3,aquaH)
    # long left side lock behind shoulder with mint inner strands
    b.L([(35,31),(28,43),(25,55),(29,63),(33,67)],hair,5.5)
    b.L([(33,34),(29,45),(28,53),(30,60)],hairS,2.2); b.L([(33,35),(30,43),(29,49)],hairH,0.8)
    b.L([(32,27),(20,38),(17,52),(24,61),(31,66)],C("AEEBDD"),1.45)
    b.L([(20,39),(17,51),(22,60)],hairH,0.5)

    # ---- legs: pale thighs, black over-knee stockings, chunky boots ----
    l=P()
    for side,bx in enumerate((42,54)):
        fx=bx+(-2 if side==0 else 2)
        for i in range(37):
            t=i/36; y=73+i; x=bx+(fx-bx)*t
            col=skin if y<94 else black
            # shaped thigh -> knee -> calf -> ankle (never stick-thin)
            w=7.55-2.25*t + .72*math.sin(math.pi*max(0,min(1,(t-.40)/.60)))
            l.L([(x,y),(x,y+1.15)],col,w)
            if y>=93:
                l.L([(x-w*.30,y),(x-w*.34,y+1.05)],C("57465F"),w*.42)
                l.L([(x+w*.27,y),(x+w*.30,y+1.05)],blackD,w*.30)
        l.L([(bx-1.8,77),(bx-1.9,88)],skinH,0.88)
        l.L([(fx-1.8,99),(fx-1.4,106)],C("50405B"),0.74)
        # lace top, garter, star tattoo (viewer-left thigh)
        l.R(fx-4.5,91.3,9,1.5,blackD,blackH,0.32,0.5)
        l.L([(fx-3.9,92),(fx+3.9,92)],C("6E5D82"),0.38)
        l.E(fx-1,96.1,3.4,3.0,black,blackD,0.45); l.E(fx-1.6,95.4,1.8,1.45,blackH)
        l.R(fx-6.2,113.8,12.4,2.9,blackD,INK,0.5,0.9)
        l.E(fx-1,109.2,6.3,5.9,black,blackD,0.6)
        l.L([(fx-4.9,107.4),(fx-4.7,113)],blackH,1.25)
        if side==0:
            l.R(35.8,101,9.8,1.65,black,blackD,0.4); l.E(37.8,101.8,1.45,1.08,gold)
            l.L([(41.5,92),(43,94),(44,93)],hairD,0.36)
            star_shape(l,39.0,107.5,1.7,pinkH,8); star_shape(l,39.0,107.5,0.8,pink,8)
        else:
            l.Arc(fx-1,108.5,2.4,2.2,20,160,aqua,0.65)
            star_shape(l,fx-2,109,1.2,aquaH,8)
    # ---- black pleated miniskirt ----
    s=P()
    s.Poly([(37,57),(61,57),(71,72),(64,75),(57,73),(50,76),(43,74),(36,77),(25,72)],black,INK,0.75)
    for i,x in enumerate([31,38,45,53,61]):
        s.L([(43+(x-43)*.42,59),(x,74)],blackD if i%2 else C("43364B"),1.1 if i%2 else 0.8)
        s.L([(42+(x-43)*.42,59.7),(x-0.6,73)],blackH if i%2==0 else C("6D5B7D"),0.35)
    s.R(38,57,20,2.2,blackD,C("76667F"),0.4,0.5)
    s.R(42,58,13,1, C("44364D"),rad=0.4)
    for i in range(9): s.E(32.5+i*1.95,73.2+math.sin(i*1.3)*.35,.43,.43,whiteS if i%2 else gold)
    s.E(43.5,58.8,1.0,1.0,whiteS,blackD,0.3); s.E(43.3,58.5,0.42,0.42,aquaH)
    s.Poly([(31,68),(33,70),(32,72.2),(30.5,71.5)],aqua,aquaD,0.3)
    s.Poly([(44,70),(46.5,73),(48,71),(48.5,75.2),(44.2,77),(41.6,74)],C("DDEDF0"),C("8BA3B1"),0.3)
    s.L([(43,73.1),(46.8,74.1)],aqua,0.65)

    # ---- body: white cropped techwear jacket, iridescent prism knit, harness ----
    t=P()
    # neck
    t.R(43,32,10,12,skin,skinS,0.3,1.5); t.L([(44.3,34),(44.6,41)],skinS,0.6)
    t.R(42.5,38.4,11,2.2,black,C("61516B"),0.35,0.5); t.L([(44,39.5),(52,39.5)],whiteS,0.65)
    t.E(46,39.3,.75,.75,aquaH); t.R(42.6,38.6,0.9,1.3,gold)
    # puffed shoulders and top
    t.E(36,44,8.8,6.4,white,INK,0.65); t.E(60,44,8.8,6.4,white,INK,0.65)
    t.Poly([(32,43),(42,41),(54,41),(64,43),(61,59),(55,56),(49,59),(42,56),(35,59),(30,54)],white,INK,0.7)
    t.L([(32,46),(36,51),(36,57)],whiteS,0.9); t.L([(64,46),(60,52),(62,57)],whiteS,0.9)
    t.L([(35,43.5),(41,42),(45,45)],white,0.55); t.L([(61,43.5),(55,42),(52,45)],white,0.55)
    # iridescent diagonal bands
    prism=[aquaH,aqua,C("78B6F4"),C("A49AFF"),C("DCA2FA"),pink,C("FFD27E"),C("FFEDBE")]
    for yy in range(43,60):
        for xx in range(38,59):
            if abs(xx-48.5)>7.4-max(0,yy-54)*.55: continue
            t.d.point((int(xx*SS),int(yy*SS)), fill=prism[int((xx-38)*.76+yy*.82)%len(prism)])
    for xx in range(40,58,2):
        t.L([(xx,43.5),(xx+.4,56.5)],C("FFFFFF",75),0.28)
    # bluish-white jacket lapels crossing the knit
    t.Poly([(35,42),(43,41),(48,49),(41,54),(34,46)],white,INK,0.55)
    t.Poly([(54,49),(57,41),(63,43),(65,48),(58,54)],white,INK,0.55)
    t.L([(37,44),(44,49)],whiteS,0.5); t.L([(61,45),(56,49)],whiteS,0.5)
    # zipper + black chest harness
    t.L([(30,57),(43,43)],black,1.15); t.L([(31,56.5),(41,46)],blackH,0.45)
    t.L([(65,56),(56,43)],black,1.15)
    for i in range(5):
        t.R(43.7+i*.1,47.2+i*1.45,3.5-i*.2,.55,C("D8DFEA")); t.E(44.4+i*.1,47.5+i*1.45,.36,.36,white)
    t.R(39,56.7,19,2.2,black,blackD,0.45,0.7)
    t.E(42.5,57.8,1.6,1.75,aqua,aquaD,0.45); t.E(42.3,57.3,.78,.83,aquaH)
    star_shape(t,42.5,57.8,2.0,pinkH,0)
    t.R(53,56.6,3.4,1.7,C("D3D8E7"),blackD,0.35)
    # mint kinetic strap fluttering to viewer-left
    t.L([(39,55),(28,57),(18,61),(23,68),(33,70)],C("8FF1C9"),2.8)
    t.L([(39,55),(30,57),(22,61)],C("D1FFE2"),0.6)
    t.L([(25.5,65.6),(31.5,66.8)],C("2F9B80"),0.55); t.L([(27.4,63.9),(33.6,65.6)],C("2F9B80"),0.55)
    t.L([(34,69),(37,63.5)],C("65CBA9"),0.5)

    # ---- arms: white puffy sleeves with nails, one holds pistol ----
    a=P()
    a.Poly([(33,42),(38,42),(35,53),(29,64),(22,65),(24,57),(28,49)],white,INK,0.65)
    a.E(27.5,55.5,4.4,5.5,white); a.L([(24,61),(22,65),(27,66),(31,63)],whiteS,0.8)
    a.Arc(27.2,56,3.3,4,85,250,whiteS,0.65)
    a.E(21.8,66.8,2.55,2.2,skin,INK,0.5); a.L([(20.2,68.5),(20.1,70)],skinS,0.38)
    for k in range(3): a.L([(20+k*1.1,68.9),(19.8+k*1.15,70.1)],skinS,0.32)
    a.L([(20.8,67),(22.1,67)],gold,0.3)
    a.Poly([(61,42),(66,44),(72,51),(76,55),(73,61),(66,55),(61,52),(59,48)],white,INK,0.65)
    a.Arc(69.5,52,4.4,4.2,80,250,whiteS,0.8); a.L([(64,43.5),(70,49),(74.5,53)],white,0.65)
    a.E(74.5,56,2.7,2.35,skin,INK,0.5); a.L([(73.6,56),(73,54.6)],skinS,0.38)
    for k in range(3): a.L([(74.2+k*.9,56.8),(75.1+k*.8,58.2)],skinS,0.32)
    a.L([(73.4,55.3),(75.5,55.4)],gold,0.3)

    # ---- head: front-facing, both eyes, heterochromia, bubblegum ----
    f=P()
    f.E(36.7,29.5,2.3,3.1,skin,skinS,0.4); f.E(59.3,29.5,2.3,3.1,skin,skinS,0.4)
    f.E(37,30,1,1.7,skinS); f.E(59,30,1,1.7,skinS)
    f.E(48,29,11.1,12.3,skin,skinS,0.6)
    f.Poly([(39,32),(42,38),(48,41.5),(54,38),(57.5,32),(54,36),(48,39),(42,36)],skin)
    f.E(40.2,34.1,3.65,1.55,blush); f.E(55.8,34.1,3.65,1.55,blush)
    eye(f,41.1,29.5,violet,C("4B3D8C"),lash,True,False)
    eye(f,54.9,29.5,blue,C("3F659B"),lash,False,False)
    f.L([(48,31.2),(48.5,32.4)],skinS,0.42)
    f.L([(45.4,35.1),(47.8,35.65),(50.4,35.05)],C("D37E89"),0.5)
    f.L([(46.5,35.9),(49.3,36.0)],C("FAC5C9"),0.28)
    # hairline & bangs sweeping across
    f.E(48,19.2,13.5,9.7,hair)
    f.Poly([(35.5,21),(31.2,29),(31.4,39),(35,45.6),(38.4,43.7),(36.4,36),(37.9,27)],hair,INK,0.55)
    f.Poly([(60,21),(64.8,29),(64.1,36),(61.3,42.8),(58.1,44.3),(57.2,39),(59.3,32.5),(58.5,25)],hair,INK,0.55)
    f.L([(34,23),(32,32),(35,41.2)],hairS,0.62); f.L([(63.2,24),(63.2,33),(59.5,41)],hairS,0.55)
    f.Poly([(36,18.5),(39,23),(45.2,27.7),(45.7,22),(41.1,16.9)],hair,INK,0.5)
    f.Poly([(42.2,16),(48,23.9),(48.1,29),(51,24),(48.6,16),(45.3,15.2)],hair,INK,0.5)
    f.Poly([(48,15.5),(49.3,23),(53.2,29.3),(56.3,23.4),(54.6,17.5),(51.5,15.5)],hair,INK,0.5)
    f.Poly([(55.2,16.4),(58.4,23.4),(61.6,27.1),(62.1,20.5),(59.2,16.5)],hair,INK,0.5)
    f.L([(38.2,20),(41.2,24.2),(44.3,26.4)],hairS,0.72); f.L([(49.2,20),(51.3,24.8),(52.6,26.8)],hairS,0.62)
    f.L([(43.1,17.8),(45.2,21.8),(47.7,25.1)],hairH,1.05); f.L([(54.4,18.4),(56.1,22.2)],hairH,0.92)
    f.L([(39.5,19.3),(41.6,22.3)],hairH,0.55); f.L([(57.2,19),(59.1,22.8)],hairS,0.55)
    f.L([(39.6,19.2),(42.3,20.1)],aqua,0.55); f.L([(40.4,20.8),(42.8,21.4)],aquaH,0.32)
    f.L([(57,18.6),(60,19.2)],pink,0.6); f.L([(55.4,17.6),(57.8,18)],aqua,0.45)
    # right side bun, skull clip, aqua star earring
    f.E(64.5,23.1,5.0,4.9,hair,INK,0.55); f.E(64.2,22.4,3.55,3.3,hairH)
    f.Arc(64.5,23.1,3.9,3.9,178,340,hairS,0.72); f.Arc(64.4,23,2.15,2.15,20,235,hairS,0.45)
    f.E(66.4,24.4,2.1,2.8,hair,hairS,0.38); f.L([(65.2,22.9),(67.3,23.8)],hairH,0.55)
    f.E(53.2,18.4,2.05,2.0,C("FFF1DE"),hairD,0.38)
    f.E(52.5,18.6,.67,.72,hairD); f.E(53.8,18.6,.67,.72,hairD); f.L([(52.9,19.8),(53.6,19.8)],hairD,0.3)
    f.Poly([(38,31.2),(39.6,34.1),(38,36.9),(36.5,34.1)],aqua,aquaD,0.35); f.E(38,34.1,.65,.7,aquaH)
    f.E(59.2,32.3,1.05,1.1,gold,goldH,0.3)
    # glossy bubblegum at viewer-left mouth
    f.E(39.2,33.8,4.75,4.75,pink,C("C95998"),0.6)
    f.E(37.65,32.15,2.05,1.55,pinkH); f.E(37.2,31.8,.76,.55,(255,255,255,238))
    f.Arc(40.2,34.0,3.2,3.2,15,150,C("EC6CB1"),0.7); f.E(41.1,35.8,.55,.55,(255,255,255,175))
    return [b,l,s,t,a,f]


def composite(parts, outline=True):
    p=P()
    for x in parts: p.C(x)
    return p.finish(outline)


def linna_gun_layer():
    g=P()
    # rear holographic fans
    for i in range(4):
        g.Poly([(65+i*1.2,53-i*0.2),(57+i*1.1,47.8-i*1.8),(67+i*1.4,50.5-i*1.2),(71+i*1.2,55-i*.4)],C("E9F9FC"),C("9CC7D5"),0.3)
        g.L([(59+i*1.1,48.2-i*1.8),(67+i*1.3,52.6-i*.9)],C("71E0DA"),0.25)
    # grip
    g.Poly([(73,55),(77.5,57),(74.5,65),(70.3,63.2),(72,58)],C("29303F"),INK,0.5)
    g.L([(72.4,60),(74,58)],C("7A8BA1"),0.5); g.E(75,56.3,1.4,1.3,C("E6C488"),C("8F7048"),0.35)
    # white main body, teal glass and dark inner stripe
    g.Poly([(70,51),(78,46),(89,42.5),(94,43),(92.6,47.5),(84.4,51.2),(76.8,54.6),(72.2,54)],C("F6FBFD"),INK,0.6)
    g.Poly([(74.4,51.4),(88.2,44.7),(91.1,44.2),(90,47),(82.4,50.8),(77.4,52.1)],C("62D9D5"),C("318C9D"),0.28)
    g.Poly([(77.3,51.2),(87.9,46),(89.3,46.4),(82.4,50),(77.4,52)],C("235268"))
    g.L([(76.1,50.8),(86.1,45.8)],C("DFFFF8"),0.42); g.L([(78.6,51.3),(87,47)],C("7AFFF0"),0.3)
    g.E(76.4,51.8,1.65,1.65,C("56D5D1"),C("E5FFFD"),0.5); g.E(76.1,51.5,.85,.85,aquaH:=C("B5FFF0"))
    g.L([(70,52),(76.4,49)],C("FFFFFF"),0.45); g.R(85.2,44.1,2.8,1.15,C("FFF7FD"),C("829AA8"),0.27,0.25)
    g.R(85.7,44.35,1.5,.55,pink:=C("FF8DC7"),rad=0.2)
    # muzzle glow & dangling charm
    g.L([(92.5,43.8),(95.1,43.1)],C("ECFFFC"),0.75); g.L([(91.8,45.5),(94.3,46.6)],C("69EDE2"),0.42)
    g.L([(70.7,62.3),(71.5,67),(73.6,69.8)],C("7088A0"),0.6)
    star_shape(g,74.1,69.6,1.8,C("8FFBE8"),12); g.E(74.1,69.6,.58,.58,C("FFFFFF"))
    return g


# ============================================================================
# 心月狐 · 万相照心 — white fox ears / red-gold eyes / red-white-black dress
# ============================================================================
def fox_body():
    skin=C("FBEDE5"); skinS=C("E3C2B7"); skinH=C("FFF8EF"); blush=C("F2B3AE")
    hair=C("F6F1E9"); hairH=C("FFFFFF"); hairS=C("C7D6E3"); hairD=C("98AFC5")
    white=C("FBFCFA"); whiteS=C("D3DFE5"); whiteD=C("A0B5C3")
    red=C("B9233C"); redH=C("F35467"); redD=C("691523")
    black=C("251E28"); blackH=C("514354"); blackD=C("120D16")
    gold=C("E5BC70"); goldH=C("FFF2BF"); goldS=C("9B6E35")
    jade=C("72E5D8"); jadeH=C("C8FFF8"); eyeR=C("EF4E51"); eyeG=C("FFCA61")
    teal=C("59DDD4"); tealH=C("BDFFF4"); tealD=C("287787")
    lash=C("4A2830")

    # --- nine fox tails fanned behind: icy-white tips, warm gold roots ---
    b=P()
    tails=[((43,63),(22,68),(14,53),(17,40),11),((42,63),(19,58),(7,46),(12,31),10),
           ((44,63),(25,46),(12,39),(21,24),10),((45,63),(25,34),(9,28),(24,17),8),
           ((53,63),(73,46),(86,39),(77,24),10),((52,63),(76,58),(90,46),(84,31),10),
           ((53,63),(77,68),(88,54),(85,40),11),((54,63),(81,61),(91,51),(89,37),9)]
    def curve(p0,p1,p2,p3,n=30):
        out=[]
        for i in range(n+1):
            t=i/n; u=1-t
            out.append((u**3*p0[0]+3*u*u*t*p1[0]+3*u*t*t*p2[0]+t**3*p3[0],u**3*p0[1]+3*u*u*t*p1[1]+3*u*t*t*p2[1]+t**3*p3[1]))
        return out
    for p0,p1,p2,p3,r in tails:
        pts=curve(p0,p1,p2,p3)
        for i,(x,y) in enumerate(pts):
            tt=i/(len(pts)-1); rr=r*(0.30+0.76*math.sin(math.pi*(.12+.84*tt)))*(1-.60*tt*tt)
            col=mix(redH,white,.38+.48*tt) if i<len(pts)*.55 else mix(white,hairS,tt*.55)
            if i>len(pts)*.86: col=redH if (p3[0]<p0[0]) else mix(white,redH,.30)
            b.E(x,y,rr,rr*.77,col)
        b.L(pts[max(0,len(pts)//3):int(len(pts)*.78)],C("FFFFFF",135),0.45)
    # dark red back ribbons behind shoulders
    b.L([(28,49),(18,57),(10,66),(9,77),(17,83)],redD,3.1)
    b.L([(68,49),(78,57),(88,64),(89,74),(81,80)],redD,2.7)

    # --- hair back: silver-white long waves, grey-blue underside ---
    b.E(48,29,15,16,hair)
    left=[(38,31,5.2),(32,35,6),(28,41,5.8),(25,49,5.4),(22,58,4.4),(24,67,3.4),(29,73,2.4)]
    right=[(58,31,5.2),(64,35,6),(69,41,5.7),(72,49,5.4),(75,58,4.2),(72,66,3.2),(67,72,2.3)]
    for arr in (left,right):
        for x,y,r in arr: b.E(x,y,r,r*1.12,hair if y<57 else hairS)
        for x,y,r in arr: b.E(x-r*.25,y-r*.15,r*.58,r*.64,hairH)
        for x,y,r in arr[3:]: b.E(x+r*.4,y+r*.2,r*.32,r*.48,hairS)
    b.L([(29,57),(20,66),(22,75)],hairD,0.6); b.L([(72,54),(77,64),(70,72)],hairD,0.55)
    # white fluffy shoulder fur
    for cx,cy in [(29,45),(23,48),(33,47),(65,45),(72,47),(62,47)]: b.E(cx,cy,3.6,2.8,hairH,whiteS,0.35)
    for cx,cy in [(26,47),(69,47)]: b.L([(cx-2,cy),(cx,cy+1),(cx+2,cy)],whiteS,0.35)

    # --- legs / white stocking & gold foot ornament ---
    l=P()
    # back long gown train
    l.Poly([(36,61),(25,67),(19,77),(16,88),(30,85),(40,76)],red,INK,0.6)
    l.Poly([(60,61),(70,67),(79,79),(84,88),(68,84),(56,74)],C("27202D"),INK,0.6)
    for i in range(5):
        l.L([(37-i*2.4,64),(20+i*1.8,85)],redH if i%2==0 else redD,0.6)
        l.L([(61+i*2.5,65),(76+i*1.9,85)],C("534659") if i%2 else blackH,0.55)
    # both shapely legs visible below the split gown: warm skin + sheer white stockings
    for side,bx,fx in ((0,43.1,41.8),(1,53.4,52.0)):
        for i in range(42):
            t=i/41; y=71+i; x=bx+(fx-bx)*t
            w=7.45-2.05*t + .72*math.sin(math.pi*max(0,min(1,(t-.42)/.58)))
            col=(mix(skin,white,.52) if y<107 else C("F1E8E5")) if side==0 else skin
            l.L([(x,y),(x,y+1.15)],col,w)
            l.L([(x-w*.31,y),(x-w*.26,y+1.05)], skinH if side else white, w*.34)
            l.L([(x+w*.27,y),(x+w*.30,y+1.05)], skinS, w*.30)
        # gold anklet chain + pearl and soft gold slipper with crossed straps
        l.R(fx-5.9,105.2,11.8,1.45,gold,goldS,0.36,0.55)
        l.E(fx-2.6,106.0,1.25,1.35,jade,jadeH,0.3); l.E(fx+2.4,106.0,1.0,1.0,redH,goldH,0.28)
        l.Poly([(fx-6.0,112.8),(fx-2.2,109.1),(fx+2.4,106.7),(fx+5.7,108.2),(fx+6.2,111.3),(fx+4.6,115.0),(fx-3.0,115.3),(fx-6.5,114.4)],gold,goldS,0.52)
        l.Poly([(fx-4.1,112.6),(fx+.3,108.7),(fx+2.1,106.8),(fx+2.7,107.5),(fx-1.5,112),(fx-3.2,114.1)],goldH)
        l.L([(fx-4.5,114),(fx+3.6,113.2)],C("865F33"),0.5)
        l.L([(fx-2.8,108.6),(fx+3.9,111.8)],red,0.55); l.E(fx+3.9,111.9,.67,.67,jade,tealD,0.25)
        l.E(fx-.3,111.8,.83,.98,teal,tealD,0.26); l.E(fx-.4,111.6,.33,.4,tealH)
    # long white/red outer skirt panels with gold motifs
    l.Poly([(36,58),(26,69),(22,82),(29,88),(33,78),(41,66),(44,59)],white,INK,0.6)
    l.Poly([(61,58),(71,67),(76,83),(68,88),(65,77),(56,68),(53,58)],red,INK,0.6)
    l.Poly([(33,64),(31,75),(35,80),(41,68)],C("F5F4F1"),whiteS,0.35)
    l.L([(35,61),(26,81)],gold,0.57); l.L([(59,60),(69,83)],goldH,0.5)
    l.L([(63,64),(72,78),(70,82)],redD,0.6); l.L([(38,65),(32,76)],whiteS,0.55)
    l.E(35.5,73.2,1.4,1.9,redH); l.L([(35.5,70.8),(35.5,75.6)],redD,0.25)
    l.L([(37,77),(39,74),(38,71)],goldH,0.42)

    # --- torso: black strapless bodice, red sash + blue/red jewel, bare shoulders ---
    t=P()
    t.R(43,32,10,11,skin,skinS,0.3,1.4); t.L([(45,35),(45.3,40)],skinS,0.55)
    t.E(34,44.8,4,2.1,skin,skinS,0.3); t.E(62,44.8,4,2.1,skin,skinS,0.3)
    t.Poly([(34,43),(40,41),(56,41),(62,43),(58,58),(50,61),(38,58)],skin,skinS,0.4)
    # black corset top
    t.Poly([(35,43.5),(40,41.3),(48,43.8),(56,41.3),(61,43.5),(59,55),(53,60.1),(43,60.1),(37,55)],black,INK,0.55)
    t.Poly([(38,42),(40,41.5),(48,43.8),(44,45.2),(39,44)],C("47404C"))
    t.Arc(41.2,48.3,6,6.8,100,246,C("574655"),0.7); t.Arc(55,48.3,6,6.8,-66,82,C("574655"),0.7)
    t.L([(37,54.5),(43,58.5),(48,54.5),(53,58.5),(59,54.5)],gold,0.55)
    t.L([(38.3,56.2),(43,59.2),(48,55.7),(53,59.2),(57.7,56.2)],goldH,0.3)
    # bust bows: white ribbon + red sash + oval gem
    t.Poly([(37.5,45),(40,42.8),(39.2,48.4),(42.1,49.1),(38.2,50.4)],red,redD,0.35)
    t.Poly([(58.5,45),(56,42.8),(56.8,48.4),(53.9,49.1),(57.8,50.4)],red,redD,0.35)
    t.Poly([(48,44),(41.2,43.1),(41.8,48),(48,51.1),(54.2,48),(54.8,43.1)],redH,redD,0.35)
    t.Poly([(48,44),(43.5,44),(44,47.5),(48,49.8),(52,47.5),(52.5,44)],red)
    t.E(48,46.7,2.05,2.8,gold,blackD,0.45); t.E(48,46.5,1.45,2.2,jade,goldH,0.35)
    t.E(48,47.3,0.86,1.25,redH); t.E(47.7,46.6,.46,.66,(255,255,255,205))
    t.L([(48,50.4),(48,57.5)],gold,0.68); t.E(48,54,1.0,1.05,gold,goldS,0.3); t.E(48,54,.48,.5,jadeH)
    t.Poly([(48,57),(45,61),(50.5,61)],gold,goldS,0.35); t.E(48.1,59.2,.82,.9,redH)
    # waist belt gold links + sash tails down over gown
    t.R(38.5,57.7,19,2.2,gold,goldS,0.35,0.5)
    for i in range(6): t.E(40.6+i*2.8,58.8,.67,.67,jade if i%2==0 else goldH)
    t.Poly([(39,59),(37.5,68),(41,73),(43,63)],white,whiteS,0.4)
    t.Poly([(42,60),(43.4,71),(47.4,77),(47,64)],C("F2F3F3"),whiteS,0.4)
    t.Poly([(52,60),(52.8,72),(50.1,79),(49,64)],red,redD,0.4)
    t.Poly([(54.5,60),(57.4,69),(55.8,78),(52.8,66)],redH,redD,0.35)
    t.L([(41.2,63),(40.3,71)],gold,0.4); t.L([(52,64),(50.6,75)],goldH,0.38)

    # --- neck torc / earrings / fox ears ---
    t.R(43,37.5,10,3.2,redD,gold,0.42,0.8); t.Arc(48,39.3,4.3,3.1,12,168,gold,0.68)
    t.Poly([(48,40.3),(45.6,42),(48,44),(50.4,42)],gold,goldH,0.36); t.E(48,42,0.8,1.1,jade)
    for x in (40.5,55.5): t.L([(x,39.3),(x,41)],gold,0.35); t.E(x,41.7,.65,.9,jade)

    # --- head: front-facing, red-gold eyes, red forehead mark, soft smile ---
    f=P()
    f.E(37.1,29.8,2.2,3.0,skin,skinS,0.4); f.E(58.9,29.8,2.2,3.0,skin,skinS,0.4)
    f.E(48,29.4,11.0,12.4,skin,skinS,0.58)
    f.Poly([(39.2,32.4),(42,38),(48,41.3),(54,38),(56.8,32.4),(53.8,36),(48,38.9),(42.2,36)],skin)
    f.E(40.4,34.3,3.6,1.5,blush); f.E(55.6,34.3,3.6,1.5,blush)
    eye(f,41.2,29.5,eyeR,eyeG,lash,True,True); eye(f,54.8,29.5,eyeR,eyeG,lash,True,True)
    # red eye shadow make-up & confident cat-like smile
    f.L([(36.5,27.8),(40.2,26.4),(44.1,27.8)],C("C55964"),0.42)
    f.L([(52.2,27.8),(56.2,26.4),(59.8,27.8)],C("C55964"),0.42)
    f.L([(48,31.1),(48.4,32.35)],skinS,0.42)
    f.L([(44.4,35.1),(46.9,36.1),(48.2,35.7),(50.1,36.1),(52.1,35.1)],C("C15463"),0.58)
    f.L([(46.7,36.55),(49.5,36.48)],C("F6C0BF"),0.25)
    # forehead flame/crescent mark
    f.Poly([(48,21.9),(46.45,24.4),(47.2,26.7),(48,25.75),(48.8,26.7),(49.55,24.4)],red,C("E47779"),0.27)
    f.L([(48,21.9),(48.2,25.2)],goldH,0.34)
    # silver hair cap, center-split fringe and locks
    f.E(48,19.3,13.7,10.25,hair)
    f.Poly([(35.2,21),(31.7,29),(30.8,39),(34.8,46.5),(38,42.8),(36.1,36),(38.2,27)],hair,INK,0.5)
    f.Poly([(60.8,21),(64.6,29),(64.8,38),(61,44.8),(58,43),(60.2,37),(58.9,27)],hair,INK,0.5)
    f.Poly([(36,16.2),(35,22),(40.5,27.2),(45.2,25.4),(42.6,19.6),(39,15.5)],hair,INK,0.48)
    f.Poly([(46.7,15),(44,22.7),(46.6,28.4),(48.1,24.1),(48.1,16.1)],hair,INK,0.48)
    f.Poly([(48.6,16),(48.9,24.4),(51.2,28.6),(53.7,22.4),(52.3,16.1)],hair,INK,0.48)
    f.Poly([(53,15.3),(56.2,21.8),(59.5,26.3),(61.2,18.6),(58.3,14.8)],hair,INK,0.48)
    f.L([(36.3,17),(36.4,21),(42.2,26)],hairS,0.68); f.L([(49,18),(49.3,25.1)],hairS,0.62)
    f.L([(55.6,18),(57.2,22.1),(58.3,24)],hairS,0.62)
    f.L([(35.5,23),(32.6,34),(34.4,43)],hairS,0.62); f.L([(62.8,25),(63.1,36),(60.8,43)],hairS,0.55)
    f.L([(37.4,17.2),(40,20.7),(44.5,24.1)],hairH,0.96); f.L([(54.5,17),(57.3,21.7)],hairH,0.9)
    f.L([(45.4,18),(46.6,21),(48.4,24.1)],hairH,0.62); f.L([(53.4,23.2),(56,20.7)],hairH,0.55)
    # side bun on her right (viewer left), gold blossom & dangling tassels
    f.E(33.7,19.5,5.0,4.9,hair,INK,0.55); f.E(33.1,19,3.4,3.2,hairH)
    f.Arc(33.7,19.5,4.0,4.0,185,338,hairS,0.6); f.Arc(33.4,19.3,2.1,2.2,20,235,hairS,0.42)
    for k in range(5):
        a=math.radians(k*72+12); x=38.7+math.cos(a)*2.35; y=18.1+math.sin(a)*2.35
        f.E(x,y,1.1,.82,gold if k%2 else goldH,goldS,0.27)
    f.E(38.7,18.1,.88,.88,redH,goldH,0.25)
    f.L([(42.6,22),(43.2,29),(42.4,34)],gold,0.36)
    for k in range(3): f.L([(42.3+k*.27,25+k*.8),(41+k*.5,29+k*1.1)],goldH,0.28); f.E(41+k*.5,29+k*1.1,.38,.42,jade)
    # gold-and-jade dangling earrings
    for x,sgn in [(36.2,-1),(59.8,1)]:
        f.L([(x,32),(x+sgn*.4,38.2)],gold,0.42); f.E(x+sgn*.4,38.9,1.1,1.6,jade,gold,0.33); f.E(x+sgn*.4,38.6,.38,.55,jadeH)
        f.Poly([(x+sgn*.4,40.1),(x-1.1,sgn*.8+40.4),(x+sgn*.4,42.1),(x+1.1+sgn*.4,40.4)],gold,goldS,0.25)
    # two great white fox ears with black tips & red inner
    for s in (1,-1):
        if s==1:
            f.Poly([(31.7,24.1),(27.8,18.8),(27.5,13.9),(29.6,7.4),(33.7,12.4),(38,16.5),(37.2,22.5)],hair,INK,0.62)
            f.Poly([(29.6,7.4),(28.5,12.8),(31,16.5),(34.2,15.8),(32.4,11.6)],C("2D2935"),INK,0.45)
            f.Poly([(34.2,20.2),(32.2,14.4),(34,13),(36.3,17.6),(36.2,21.2)],C("B74450"),redD,0.35)
            f.L([(30,11),(29.4,14.7),(32.1,19.5)],hairH,0.55); f.L([(32,20),(37,21.8)],gold,0.44)
        else:
            f.Poly([(58.6,22.3),(59.3,15.9),(63.5,11.7),(68.5,8.1),(68.3,14.4),(66,19.8),(62.5,24)],hair,INK,0.62)
            f.Poly([(68.5,8.1),(67.2,12.3),(65.2,15.3),(62.4,14.1),(64.7,11.3)],C("2D2935"),INK,0.45)
            f.Poly([(59.2,20.7),(60.6,17),(62.8,13.6),(64.4,17.1),(62.6,22.4)],C("B74450"),redD,0.35)
            f.L([(65.3,12.8),(63,17.8),(61.1,21.1)],hairH,0.55); f.L([(59,22),(55.9,22)],gold,0.44)
    # gold forehead chain bead
    f.E(48.1,16.0,1.25,1.4,gold,goldS,0.32); f.E(48,16,.58,.65,redH)
    # --- arms: left hand rests on heart, right arm raised under the jade palace ring ---
    a=P()
    # graceful bare upper arms with soft anatomical shading
    a.Poly([(34,43),(39,43.5),(37.3,49),(34.1,54.8),(29.4,55.1),(29.6,49.5)],skin,skinS,0.42)
    a.L([(35.4,45),(33,51.8),(31.2,54.3)],skinH,0.78)
    a.Poly([(62,43),(57.5,43.5),(59.9,49),(63.1,52.4),(68,49.2),(67.5,45.5)],skin,skinS,0.42)
    a.L([(61.2,45),(64.8,48.4),(66.3,48.8)],skinH,0.72)
    # left red-white flutter sleeve bell
    a.Poly([(34.2,43),(29.5,45.4),(25.7,50.5),(23.1,58.1),(27.6,60.1),(32.9,56.4),(35.7,51.1),(38,46.2)],white,INK,0.55)
    a.Poly([(25.8,51),(23.2,58),(27.5,59.8),(32.7,56.2),(34.6,52.2),(30.3,53.8)],redH,redD,0.38)
    a.L([(34.5,44),(29.8,49.8),(25.3,57.2)],red,0.65); a.L([(33,45.1),(29,50.3)],whiteS,0.45)
    a.E(28.3,58.3,1.45,1.1,gold,goldS,0.33); a.E(28.0,58.1,.7,.45,goldH)
    # left forearm crosses to chest, hand/fingers over bodice jewel
    a.L([(29.8,55.6),(35.2,55.3),(42.4,52.9)],skin,4.45); a.L([(31.8,54.5),(36.1,54.1),(41.3,52.3)],skinH,1.15)
    a.Poly([(42.2,52.3),(46.9,50.6),(49.3,51.7),(48,53.5),(44.8,54.7),(42.4,54.6)],skin,skinS,0.4)
    for k in range(4):
        a.L([(44.5+k*.74,53.8-k*.29),(47.5+k*.55,52.25-k*.27)],skinS,0.5)
        a.E(47.7+k*.5,52.1-k*.24,.35,.38,C("3E86AA"),C("235875"),0.2)
    a.L([(43.3,54.2),(45.8,54.6)],gold,0.38)
    # right red-white blouse sleeve, raised elbow, bare forearm & delicate raised hand
    a.Poly([(61.2,43.1),(66.1,43.7),(70.1,47.2),(73.1,52),(70.1,57),(65.4,53.2),(61.9,51.2),(59.1,48)],redH,INK,0.55)
    a.Poly([(62,43.7),(66.1,44.6),(69.3,48.2),(70.6,53.1),(66.2,52.1),(62.8,48.6),(60.3,47.2)],white,whiteS,0.42)
    a.L([(63.5,44.5),(68.5,48.2),(70,52.2)],redH,0.78); a.L([(61.3,46.2),(64.3,49.9)],whiteS,0.45)
    a.L([(67.1,51.1),(68.2,47.7),(71.8,45.4)],skin,4.15); a.L([(68.0,49.1),(69,46.8),(71.9,45.3)],skinH,1.05)
    a.E(72.0,44.9,2.4,2.5,skin,skinS,0.42)
    # fingers curl up beside the gold ring
    a.L([(71.1,43.6),(70.6,41.35)],skin,1.05); a.L([(72.4,43.3),(72.5,40.7)],skin,1.03)
    a.L([(73.7,43.6),(74.7,41.6)],skin,1.0); a.L([(74.4,44.6),(76.1,43.2)],skin,0.95)
    a.E(71.0,40.7,.66,.67,skinS,skinS,0.23); a.E(72.5,40.0,.66,.67,skinS,skinS,0.23); a.E(74.7,41.1,.56,.6,skinS,skinS,0.23)
    a.L([(70.9,45.3),(72,46),(73.4,45.7)],gold,0.38); a.E(74.8,45.1,.52,.6,teal,tealD,0.24); a.E(74.7,45,.22,.28,tealH)
    return [b,l,t,a,f]


def fox_ring_layer():
    """Blooming Jadehaven / 玉阙玄华 — floating red-gold lotus palace ring, hand drawn."""
    g=P(); cx,cy=75.5,43.5
    red=C("B9233C"); redH=C("F35467"); redD=C("691523")
    gold=C("E5BC70"); goldH=C("FFF2BF"); goldS=C("9B6E35")
    jade=C("72E5D8"); jadeH=C("C8FFF8")
    g.E(cx,cy,11.6,11.1,C("FFE7A0",42))
    # outer flame-petal coronet
    for k in range(12):
        a=k*30; arad=math.radians(a)
        tip=(cx+math.cos(arad)*(11.8+(k%2)*1.1), cy+math.sin(arad)*(11.3+(k%2)*1.0))
        left=(cx+math.cos(arad-.27)*7.2,cy+math.sin(arad-.27)*7)
        right=(cx+math.cos(arad+.27)*7.2,cy+math.sin(arad+.27)*7)
        g.Poly([left,tip,right],red if k%3 else redH,redD,0.33)
        if k%2==0: g.L([left,tip],goldH,0.35)
    g.E(cx,cy,8.2,7.9,redD)
    g.Arc(cx,cy,8.2,7.9,0,360,gold,0.9); g.Arc(cx,cy,6.6,6.25,0,360,goldH,0.45)
    g.Arc(cx,cy,5.0,4.8,0,360,gold,0.55)
    # small white-gold jade palace silhouette in the heart
    g.Poly([(cx-2.9,cy+2.2),(cx-2.9,cy-.3),(cx-1.4,cy-1.2),(cx-1.4,cy-2.9),(cx,cy-4),(cx+1.4,cy-2.9),(cx+1.4,cy-1.2),(cx+2.9,cy-.3),(cx+2.9,cy+2.2)],gold,redD,0.36)
    g.Poly([(cx-4.3,cy+.25),(cx-2,cy-1.35),(cx,cy-2.3),(cx+2,cy-1.35),(cx+4.3,cy+.25),(cx+2.2,cy+1.8),(cx-2.2,cy+1.8)],C("FFD980"),goldS,0.34)
    g.L([(cx-2.8,cy-.9),(cx+2.8,cy-.9)],C("B4263B"),0.55); g.L([(cx,cy-1.8),(cx,cy+1.8)],C("B4263B"),0.55)
    g.E(cx,cy+.65,1.35,1.75,jade,jadeH,0.32); g.E(cx-.35,cy+.2,.45,.55,(255,255,255,220))
    for x,y in [(cx-4.4,cy+3.3),(cx+4.5,cy+3.1),(cx-3.3,cy-3.2),(cx+3.1,cy-3.5)]: g.E(x,y,.85,.85,jadeH,gold,0.28)
    # dangling bead strands
    for dx,dy,ln in [(-8.2,3.4,3.6),(8.2,3.3,3.9),(-5.7,6.5,2.6),(5.9,6.4,2.8)]:
        g.L([(cx+dx,cy+dy),(cx+dx+dx*.08,cy+dy+ln)],gold,0.38); g.E(cx+dx+dx*.08,cy+dy+ln,.63,.74,redH,goldH,0.25)
    return g


# ============================================================================
# 清宵 · 天地弦心剑 — pale-blue long hair, jade cloud horns, white-blue robes, sword
# ============================================================================
def qing_body():
    skin=C("F9EDE8"); skinS=C("DDC4C7"); skinH=C("FFFFF9"); blush=C("EDBCC0")
    hair=C("87B2E9"); hairH=C("CEEBFF"); hairS=C("5279BF"); hairD=C("35518E")
    white=C("F6FBFF"); whiteS=C("D1E2F2"); whiteD=C("9DB6D3")
    navy=C("17364F"); navyH=C("2D6279"); teal=C("59DDD4"); tealH=C("BDFFF4"); tealD=C("287787")
    gold=C("E6C57D"); goldH=C("FFF1BE"); goldS=C("9D7944"); silver=C("CEECF5")
    eyeA=C("6FC8EB"); eyeB=C("387FAF"); lash=C("2B405E")

    b=P()
    # flowing blue back hair (two wide windswept wings)
    b.E(48,28,16.2,16,hair)
    left=[(38,31,5.6),(32,34,6.2),(27,39,5.9),(22,45,5.4),(17,52,4.4),(14,60,3.6),(12,67,2.6)]
    right=[(58,31,5.6),(64,34,6.2),(70,38,6),(76,44,5.3),(81,51,4.5),(85,58,3.6),(88,65,2.6)]
    for arr in (left,right):
        for x,y,r in arr: b.E(x,y,r,r*1.10,hair if y<50 else mix(hair,hairS,.25))
        for x,y,r in arr: b.E(x-r*.25,y-r*.2,r*.58,r*.63,hairH)
        for x,y,r in arr[3:]: b.E(x+r*.38,y+r*.18,r*.30,r*.49,hairS)
    b.L([(23,43),(14,52),(10,62),(15,68)],hairS,0.65); b.L([(72,42),(82,51),(88,62),(84,68)],hairS,0.65)
    # long white-blue gauze streamers looping around silhouette
    b.L([(37,19),(27,11),(17,10),(10,17),(15,24),(25,20)],C("C1F5F1"),1.0)
    b.L([(25,12),(16,11),(11,17)],hairH,0.37); b.L([(11,18),(15,23)],teal,0.36)
    b.L([(60,19),(72,10),(82,11),(90,18),(84,24)],C("C2F3F5"),0.9)
    b.L([(85,13),(90,18),(84,23)],teal,0.35)
    b.L([(44,18),(34,8),(43,11),(50,15)],C("B5F1EA"),0.75)
    # sleeves / trailing blue-white ribbons behind body
    b.Poly([(34,44),(26,54),(17,68),(10,83),(15,94),(27,88),(30,72),(39,55)],C("E5F3F9"),whiteD,0.5)
    b.Poly([(62,44),(71,53),(79,68),(86,83),(81,94),(69,88),(66,72),(57,54)],C("E5F3FB"),whiteD,0.5)
    b.L([(33,46),(25,66),(15,86),(14,93)],teal,0.8); b.L([(63,47),(72,68),(83,86),(82,93)],teal,0.8)
    b.L([(27,62),(21,74),(18,86)],C("8BDCE9"),0.52); b.L([(70,62),(77,76),(80,88)],C("8BDCE9"),0.52)
    b.Poly([(27,84),(20,93),(29,98),(36,89),(31,76)],white,whiteS,0.4)
    b.Poly([(70,84),(77,93),(68,98),(61,89),(66,76)],C("D9EEF8"),whiteS,0.4)

    # legs in white stockings, blue-gold shoes
    l=P()
    for side,bx in enumerate((43,53)):
        fx=bx+(-1.4 if side==0 else 1.4)
        for i in range(40):
            t=i/39; y=73+i; x=bx+(fx-bx)*t
            w=7.35-1.95*t + .68*math.sin(math.pi*max(0,min(1,(t-.45)/.55)))
            col=skin if y<83 else white if y<110 else C("E8F3FA")
            l.L([(x,y),(x,y+1.12)],col,w)
            if y>=84:
                l.L([(x-w*.29,y),(x-w*.27,y+1.04)],C("FFFFFF"),w*.40)
                l.L([(x+w*.29,y),(x+w*.30,y+1.04)],C("B8D2E7"),w*.28)
        l.L([(bx-1.9,75),(bx-1.8,82)],skinH,0.82)
        l.R(fx-5.4,82.3,10.8,1.35,white, C("9CC8DF"),0.37,0.45)
        l.L([(fx-4.3,83.1),(fx+4.2,83.1)],tealH,0.44)
        # blue cloud embroidery down stocking
        l.Arc(fx-.4,90,1.45,1.0,20,245,teal,0.38); l.L([(fx-1.5,94),(fx+.5,95),(fx+1.8,92.6)],C("7DCBD4"),0.38)
        l.L([(fx-2.5,99),(fx-2.9,108)],whiteS,0.65)
        # pointed shoe with teal gem & gold cloud
        l.Poly([(fx-5.1,110.8),(fx+4.3,110.8),(fx+7.2,116.4),(fx+3.7,117.7),(fx-3.8,117.2),(fx-6.5,113.5)],C("4A8FB2"),C("204D69"),0.6)
        l.Poly([(fx-2.2,111.4),(fx+2.2,111.4),(fx+4.5,116.2),(fx,116.4),(fx-4.2,114.4)],C("E6F8FD"),C("82BDD6"),0.38)
        l.E(fx+.15,113.5,1.15,1.42,teal,tealD,0.34); l.E(fx-.1,113.1,.42,.52,tealH)
        l.L([(fx-2.6,115.5),(fx+2.9,115.5)],gold,0.44)

    # bodice: white qipao-robe with navy high collar, teal/gold cloud embroidery
    t=P()
    t.R(43,32,10,12,skin,skinS,0.3,1.5)
    # bare shoulders & arms with pale jade patterns
    t.E(34,44.2,4.5,2.5,skin,skinS,0.32); t.E(62,44.2,4.5,2.5,skin,skinS,0.32)
    t.Poly([(33.5,43),(39,41),(57,41),(62.5,43),(58,58),(50,62),(39,58)],skin,skinS,0.38)
    # white form-fitting bodice
    t.Poly([(35,43.2),(41,41),(48,43.5),(55,41),(61,43.2),(58,54),(55,59),(52,62),(44,62),(41,59),(38,54)],white,INK,0.55)
    t.L([(36.5,44),(33.5,54),(37,60)],whiteD,0.56); t.L([(59.5,44),(62,54),(58,60)],whiteD,0.55)
    t.Arc(44,47,4.5,4.9,85,260,whiteS,0.6); t.Arc(55,48,3.9,5,280,100,whiteS,0.62)
    t.L([(45,44),(46,56)],C("D5E8F5"),0.45); t.L([(51.5,44),(52,58)],C("D5E8F5"),0.45)
    # navy/gold high collar overlapping bust, cloud curls
    t.Poly([(37.5,41.5),(42.5,39.8),(48,43),(53.5,39.8),(58.5,41.5),(55.3,46.3),(48,48.6),(40.7,46.3)],navy,INK,0.5)
    t.L([(38.6,42.1),(43.4,40.6),(48,43.5)],gold,0.55); t.L([(48,43.5),(52.6,40.6),(57.4,42.1)],gold,0.55)
    t.Poly([(45.8,43.1),(48,40.9),(50.2,43.1),(48,47.0)],gold,goldS,0.32); t.E(48,43.4,1.15,1.55,teal,tealD,0.38); t.E(47.7,43,.45,.6,tealH)
    t.Arc(42.4,46.1,3.6,3.3,15,175,gold,0.58); t.Arc(53.5,46.1,3.7,3.25,5,160,tealH,0.5)
    t.E(38.5,46,1.1,1.1,white,tealD,0.3); t.E(38.5,46,.47,.47,tealH)
    # flowing wave of blue-gold embroidery at waist/hip
    t.Poly([(48,51.2),(50.7,52.1),(52.3,54.6),(55.9,55.3),(57.4,58.1),(55.4,60.5),(53.3,58.2),(50.5,56.9),(49.4,54.3)],C("3A86B4"),C("194B72"),0.35)
    t.L([(48.8,52.8),(50.3,54.6),(51.4,56.2),(54.2,57.1),(55.6,58.8)],gold,0.54)
    t.L([(50.1,53),(52.3,54.6),(54,56.1)],tealH,0.35)
    # teal jade pendant belt at hip
    t.R(40.5,57,17.1,2.0,navy,gold,0.37,0.5)
    t.E(52.1,58,1.8,2.2,gold,goldH,0.35); t.E(52,57.9,1.12,1.5,teal,tealD,0.32); t.E(51.75,57.5,.36,.5,tealH)
    t.L([(52.4,59.9),(53.6,62.2),(51.6,66)],gold,0.48); t.E(51.8,66.6,.66,1.0,teal,tealD,0.27)
    # dark navy embroidered under-dress side panel
    t.Poly([(54.5,57),(58,56),(62,63),(62.2,73),(58.5,68),(55.8,61)],C("2C5878"),C("183A56"),0.42)
    t.L([(58.1,59),(60.3,66),(60.9,71)],tealH,0.44); t.L([(56.7,60),(58.5,67)],gold,0.42)
    # white ruffle skirt / petal layers with pale blue shadows
    s=P()
    s.Poly([(38,58),(46,60),(55,58),(62,64),(66,72),(63,80),(58,76),(55,82),(51,76),(47,82),(43,76),(39,80),(35,75),(29,71),(30,66)],white,INK,0.58)
    for pts in [[(32,66),(37,72),(40,69)],[(39,68),(42,78),(45,72)],[(46,68),(48,81),(51,73)],[(53,68),(56,81),(59,73)],[(59,66),(63,77),(65,70)]]:
        s.Poly(pts,C("E2EFF8"),whiteD,0.3)
    for pts in [[(33,65),(38,77)],[(39,63),(42,81)],[(45,62),(47,82)],[(51,63),(51,81)],[(57,62),(55,82)],[(62,65),(59,81)]]:
        s.L(pts,white,0.54)
    s.L([(30,66),(46,61),(61,65)],teal,0.65); s.L([(31,67.1),(46,62),(60,66)],goldH,0.32)
    s.L([(42,63),(41,68),(44,69)],tealH,0.4); s.L([(55,63),(57,68),(54,71)],gold,0.38)
    s.E(47.7,70.2,1.0,1.16,gold,goldH,0.3); s.E(47.7,70.2,.56,.66,tealH)
    s.Poly([(43,69),(45.3,70),(43.4,72),(42,70.7)],C("B5F3EF"),teal,0.25)
    # long white icy overskirt panel with gold embroidery on viewer right
    s.Poly([(57,67),(64,65),(69,74),(67,79),(61,76),(58,71)],white,INK,0.45)
    s.L([(60,67),(64,72),(66,77)],gold,0.46); s.L([(62,67),(65,70)],teal,0.35)
    # gold flower at right waist
    for k in range(5):
        a=math.radians(k*72+14); s.E(56.8+math.cos(a)*1.25,58.1+math.sin(a)*1.15,.78,.67,C("FFE9D9"),C("C997B1"),0.26)
    s.E(56.8,58.1,.63,.65,tealH)

    # arms: wide translucent sleeves; right hand makes sword seal, left holds sword
    a=P()
    # left arm (viewer-left) down to sword grip at x25,y62
    a.Poly([(34,42),(39,42),(35,51),(29,59),(25,64),(21,62),(25,53),(29,46)],skin,skinS,0.35)
    a.E(32,44,2.8,3.3,skin,skinS,0.32); a.L([(29,48),(26,55)],skinH,0.45)
    a.Poly([(30,43),(24,44),(19,51),(16,60),(19,63),(27,59),(29,51)],C("EAF6FC"),whiteD,0.45)
    a.L([(24,45),(19,53),(17,61)],teal,0.48); a.L([(27,46),(22,55),(20,62)],whiteS,0.43)
    a.E(27,62.7,2.35,1.9,skin,skinS,0.42); a.L([(26.2,62.3),(26,64.4)],skinS,0.33)
    # right arm raised, mudra with two fingers straight (near cheek)
    a.Poly([(61,42),(66,43),(70,48),(67,56),(62,53),(58,48)],skin,skinS,0.38)
    a.Poly([(65,43),(72,45),(76,50),(72,55),(68,50)],C("ECF8FC"),whiteD,0.42)
    a.L([(66,44),(72,50),(72,55)],teal,0.42); a.L([(67,45),(70,49)],whiteS,0.38)
    a.E(61.9,43.7,2.2,3.0,skin,skinS,0.4); a.L([(61,43),(61.1,39.2)],skinS,0.33); a.L([(63,43),(63.6,39.3)],skinS,0.31)
    a.E(61.2,42.7,1.25,1.9,skin,skinS,0.36); a.E(63.6,42.7,1.25,1.9,skin,skinS,0.36)
    a.L([(59.7,44),(60,45.5),(61.6,45.8)],skinS,0.32)
    a.R(57.8,45.2,5.5,1.05,teal,C("B6FAEE"),0.3,0.3); a.L([(62,45.7),(64.3,47.4)],teal,0.52); star_shape(a,64.5,47.6,.92,tealH,0)

    # head: front-facing, ice-blue eyes, serene small mouth, silver horns, bangs
    f=P()
    f.E(37.2,29.9,2.05,2.8,skin,skinS,0.38); f.E(58.8,29.9,2.05,2.8,skin,skinS,0.38)
    f.E(48,29.4,10.8,12.3,skin,skinS,0.56)
    f.Poly([(39.5,32.4),(42,38),(48,41.1),(54,38),(56.6,32.4),(53.5,36),(48,38.8),(42.5,36)],skin)
    f.E(40.5,34.2,3.4,1.35,blush); f.E(55.5,34.2,3.4,1.35,blush)
    eye(f,41.3,29.8,eyeA,eyeB,lash,False,False); eye(f,54.7,29.8,eyeA,eyeB,lash,False,False)
    f.L([(37,26.9),(40.3,25.75),(44,26.8)],mix(hairD,lash,.25),0.42)
    f.L([(52,26.8),(55.9,25.75),(59.1,26.9)],mix(hairD,lash,.25),0.42)
    f.L([(48,31.2),(48.35,32.6)],skinS,0.4)
    f.L([(46.2,35.3),(48,35.65),(49.8,35.3)],C("BF7C8C"),0.48); f.L([(47.2,36.0),(48.9,36.0)],C("F1BFC6"),0.24)
    # tiny ice-teal forehead mark
    f.Poly([(48,22.0),(46.7,24.05),(48,26.1),(49.3,24.05)],teal,C("94E7E5"),0.22); f.E(48,24.2,.38,.68,tealH)
    # hair cap + elegantly parted bangs / side locks
    f.E(48,19.1,13.6,10.3,hair)
    f.Poly([(35.4,20.8),(31.2,29.5),(31.4,40.3),(35.2,47.2),(38.4,43.4),(36.2,36),(38.1,27)],hair,INK,0.5)
    f.Poly([(60.6,20.8),(64.8,29.5),(64.6,40.4),(60.8,47.2),(57.6,43.4),(59.8,36),(57.9,27)],hair,INK,0.5)
    f.Poly([(37,16.3),(38.5,22.7),(44.5,28.3),(46.5,22),(42.6,15.2)],hair,INK,0.48)
    f.Poly([(43.1,15.2),(45,23.4),(48,30.0),(48.2,22.3),(47.3,15.1)],hair,INK,0.48)
    f.Poly([(48.2,15.1),(48.7,23.5),(51.7,29.7),(53.5,21.5),(52.6,15.3)],hair,INK,0.48)
    f.Poly([(52.5,15.1),(57.1,16.0),(59.2,23.9),(55.7,27.2),(53.1,21.7)],hair,INK,0.48)
    f.L([(37,17),(39.5,23),(44.2,26.3)],hairS,0.69); f.L([(45.5,17),(46,23),(47.4,27.3)],hairH,0.7)
    f.L([(50.2,17),(52,23),(53.8,25.8)],hairS,0.68); f.L([(55.4,17),(58,22.5)],hairH,0.62)
    f.L([(35.4,23),(32.8,33.5),(34.2,43.7)],hairS,0.62); f.L([(63.1,23),(63.4,35),(61.7,43)],hairS,0.62)
    f.L([(40.5,16.5),(41.3,20.3),(44.1,24)],hairH,0.74); f.L([(55.8,17.3),(57.4,20.6)],hairS,0.48)
    # long jade-green hair ribbons & tassels at temples
    for x,sg in [(33.4,-1),(62.7,1)]:
        f.E(x,25.4,2.25,2.0,gold,goldS,0.33); f.E(x,25.3,1.25,1.1,teal,tealD,0.3); f.E(x-.25,25.0,.45,.4,tealH)
        f.L([(x,27.2),(x+sg*.65,35.2)],teal,0.52); f.L([(x+sg*.25,27.5),(x+sg*.85,33)],tealH,0.27)
        f.E(x+sg*.65,35.8,1.16,1.55,teal,tealD,0.3); f.E(x+sg*.65,35.5,.42,.55,tealH)
        f.L([(x,26),(x-sg*1.3,31)],gold,0.33); f.E(x-sg*1.3,31.5,.48,.5,goldH)
    # curled cloud horns (white glassy, cyan shadow) emerging above bangs
    # viewer-left horn
    hornL=[(35.8,22.7),(34,19.6),(33.1,16.9),(30.6,15.3),(28.4,14.9),(26.7,13.6),(28.3,12.4),(30.4,12.8)]
    f.L(hornL,silver,1.55); f.L([(35.4,22),(33.3,18),(32.5,16),(29.2,14.8),(27.6,13.7)],white,0.82)
    f.L([(34.8,21.6),(31.8,18.7),(29.5,16.3),(27.8,14.1)],tealH,0.35)
    f.E(29.8,13.6,1.32,1.05,white,teal,0.34); f.E(30,13.6,.56,.4,teal)
    f.Arc(33.4,17.6,1.25,.75,10,180,teal,0.4)
    # viewer-right horn
    hornR=[(60.2,22.7),(62,19.6),(62.9,16.9),(65.4,15.3),(67.6,14.9),(69.3,13.6),(67.7,12.4),(65.6,12.8)]
    f.L(hornR,silver,1.55); f.L([(60.6,22),(62.7,18),(63.5,16),(66.8,14.8),(68.4,13.7)],white,0.82)
    f.L([(61.2,21.6),(64.2,18.7),(66.5,16.3),(68.2,14.1)],tealH,0.35)
    f.E(66.2,13.6,1.32,1.05,white,teal,0.34); f.E(66,13.6,.56,.4,teal)
    f.Arc(62.6,17.6,1.25,.75,0,170,teal,0.4)
    return [b,l,t,s,a,f]


def qing_sword_layer():
    """Glint of Clouds / 云琅 — white-cyan long sword with jade cloud guard."""
    g=P()
    teal=C("59DDD4"); tealH=C("BDFFF4"); tealD=C("287787")
    gold=C("E6C57D"); goldH=C("FFF1BE"); goldS=C("9D7944"); navy=C("17364F")
    # blade runs from hilt (24,67) up-left to tip (10,113), drawn slightly in front of hand
    a0=(23.5,66.5); a1=(9.6,113.5)
    # outer silver edge, inner pale blue and white core
    g.L([a0,a1],C("A9DCEF"),1.0)
    g.L([a0,(9.9,113.0)],C("F6FEFF"),0.68)
    g.L([(22.4,67.6),(10.1,111.8)],C("B6F0F5"),0.36)
    for t in (.14,.29,.44,.60,.72,.85):
        x=a0[0]+(a1[0]-a0[0])*t; y=a0[1]+(a1[1]-a0[1])*t
        g.E(x+.16,y,.38,.55,C("FFFFFF")); g.E(x-.22,y+.5,.22,.32,tealH)
    # cloud-shaped guard: silver/jade whorls
    for dx,dy,r in [(0,0,2.0),(-1.8,.5,1.3),(2,.7,1.35),(-.6,1.8,1.05),(1.1,1.55,.8)]:
        g.E(24.4+dx,64.4+dy,r,r*.9,C("D7F8F8"),tealD,0.36)
    g.Arc(24.3,64.4,1.5,1.25,25,275,teal,0.53); g.Arc(25.6,64.2,1.22,1.05,170,410,tealH,0.4)
    g.E(23.1,63.8,.58,.55,teal,tealD,0.26); g.E(25.8,65.1,.42,.42,gold)
    # wrapped navy-teal hilt down-right and gold pommel with tassel
    g.L([(24.3,65),(29.1,71.6),(31.3,76.6)],navy,1.42, joint="curve")
    for t in range(5):
        x=24.8+t*1.11; y=66.2+t*1.67
        g.L([(x-.72,y+.2),(x+.7,y-.23)],gold if t%2 else C("50BFC2"),0.36)
    g.E(31.6,77.3,1.3,1.15,gold,goldS,0.32); g.E(31.4,77.1,.56,.5,goldH)
    g.L([(32.1,78.3),(35.4,82.7),(32.5,87.2),(35.7,91.5)],teal,0.59)
    g.E(35.7,92.2,.65,.78,tealH,teal,0.3); g.E(35.6,92.0,.24,.3,(255,255,255,220))
    g.L([(28.6,70.1),(33.4,75.2)],C("7DE3E2"),0.35)
    return g


def base_parts(kind, with_weapon=True):
    if kind == "linna":
        arr = linna_body()
        return arr + ([linna_gun_layer()] if with_weapon else [])
    if kind == "fox":
        arr = fox_body()
        return arr + ([fox_ring_layer()] if with_weapon else [])
    arr = qing_body()
    return arr + ([qing_sword_layer()] if with_weapon else [])


# ============================================================================
# Animation / four-frame signature: transforms of the original 2D artwork
# plus newly drawn vector effects (no external bitmap is ever loaded).
# ============================================================================
def rgba_mul(im, color, k):
    """Color tint while keeping soft drawn alpha."""
    r,g,b,a = im.split()
    import PIL.ImageChops as IC
    out = Image.merge("RGBA", (r.point(lambda v: int(v*(1-k)+color[0]*k)),
                               g.point(lambda v: int(v*(1-k)+color[1]*k)),
                               b.point(lambda v: int(v*(1-k)+color[2]*k)), a))
    return out


def transform_art(base, angle=0, bh=218, bw=0, dx=0, bottom=237, cx=96, opacity=1):
    bb = base.getchannel("A").point(lambda v: 255 if v > 12 else 0).getbbox()
    crop = base.crop(bb)
    h = max(1, int(round(bh))); w = max(1, int(round(crop.width * bh / crop.height))) if not bw else max(1,int(bw))
    im = crop.resize((w,h), Image.Resampling.LANCZOS)
    if abs(angle) > .001:
        im = im.rotate(angle, Image.Resampling.BICUBIC, expand=True)
        bb2 = im.getchannel("A").point(lambda v: 255 if v > 16 else 0).getbbox()
        if bb2: im = im.crop(bb2)
    if opacity < .999: im = alpha_mul(im, opacity)
    if im.width > FW:
        ratio = FW / im.width; im = im.resize((FW, max(1,int(im.height*ratio))), Image.Resampling.LANCZOS)
    if im.height > FH:
        ratio = FH / im.height; im = im.resize((max(1,int(im.width*ratio)), FH), Image.Resampling.LANCZOS)
    out = Image.new("RGBA", (FW,FH), (0,0,0,0))
    x = int(round(cx + dx - im.width/2)); y = int(round(bottom - im.height))
    out.alpha_composite(im, (max(0,x), max(0,y)))
    return out


def fx_layer():
    return Image.new("RGBA", (FW,FH), (0,0,0,0))


def dashed_arc(layer, cx, cy, rx, ry, a0, a1, col, width=3, dash=None, gap=8):
    d=ImageDraw.Draw(layer)
    a0r,a1r=math.radians(a0),math.radians(a1)
    n=240
    for i in range(n):
        if dash and (i*dash//max(1,n))%2: pass
    # continuous arc as short chords (handles ellipses / transparent strokes nicely)
    for i in range(n):
        if dash and ((i*abs(a1-a0)/n) % (dash+gap)) > dash: continue
        t0=a0r+(a1r-a0r)*i/n; t1=a0r+(a1r-a0r)*(i+1.3)/n
        x0=cx+math.cos(t0)*rx; y0=cy+math.sin(t0)*ry; x1=cx+math.cos(t1)*rx; y1=cy+math.sin(t1)*ry
        d.line([(x0,y0),(x1,y1)], fill=col, width=width)


def glow_layer(layer, radius=4, gain=1.0):
    gl=layer.filter(ImageFilter.GaussianBlur(radius))
    if gain != 1: gl=alpha_mul(gl,gain)
    out=fx_layer(); out.alpha_composite(gl); out.alpha_composite(layer); return out


def stamp_star(layer, x, y, r, col, rot=0, thin=.28):
    d=ImageDraw.Draw(layer); pts=[]
    for dx,dy in [(0,-r),(thin*r,0),(0,r),(-thin*r,0)]:
        a=math.radians(rot); pts.append((x+dx*math.cos(a)-dy*math.sin(a),y+dx*math.sin(a)+dy*math.cos(a)))
    d.polygon(pts,fill=col)
    pts=[]
    for dx,dy in [(-r*.64,0),(0,-thin*r*.8),(r*.64,0),(0,thin*r*.8)]:
        a=math.radians(rot); pts.append((x+dx*math.cos(a)-dy*math.sin(a),y+dx*math.sin(a)+dy*math.cos(a)))
    d.polygon(pts,fill=(255,255,255,min(255,col[3] if len(col)>3 else 255)))


def signature_fx(kind, f):
    """Hand-authored graphic bursts accompanying (not copied from) each character's move."""
    l=fx_layer(); d=ImageDraw.Draw(l)
    if kind=="linna":
        pal=[(86,238,231,235),(115,193,255,235),(184,151,255,235),(255,139,205,235),(255,213,124,235)]
        if f==0:
            for i,(rx,ry,a0,a1) in enumerate([(86,80,202,338),(77,71,207,333),(68,62,212,328)]):
                dashed_arc(l,100,106,rx,ry,a0,a1,pal[i],3)
            for x,y,r,c in [(34,72,8,pal[0]),(158,51,6,pal[3]),(174,122,7,pal[2]),(44,137,5,pal[4])]: stamp_star(l,x,y,r,c,12)
        elif f==1:
            for j,(w,c) in enumerate([(12,pal[0]),(8,pal[1]),(5,pal[3]),(3,pal[4])]):
                pts=[]
                for k in range(41):
                    t=k/40; x=-18+(208+20)*t; y=152-112*t+math.sin(t*3.0)*10
                    pts.append((x,y))
                for a,b in zip(pts,pts[1:]): d.line([a,b],fill=(c[0],c[1],c[2],155+j*20),width=w-j*2)
            for x,y,r,c in [(33,123,7,pal[3]),(162,57,6,pal[4]),(139,72,5,pal[0])]: stamp_star(l,x,y,r,c,8)
        elif f==2:
            for i,(rx,col) in enumerate([(88,pal[2]),(81,pal[0]),(74,pal[3]),(67,pal[4])]):
                dashed_arc(l,96,116,rx,rx,0,359,col,3 if i<2 else 2)
            for k in range(10):
                a=math.radians(k*36+8); stamp_star(l,96+math.cos(a)*87,116+math.sin(a)*87,5.0,pal[k%5],12)
        else:
            for k in range(12):
                a=math.radians(-110+k*15)
                x2=164+math.cos(a)*(45+(k%3)*16); y2=118+math.sin(a)*(45+(k%3)*16)
                d.line([(164,118),(x2,y2)],fill=pal[k%5][:3]+(210,),width=3 if k%2 else 2)
            for rx,c in [(22,pal[0]),(16,pal[4]),(10,pal[3])]: d.ellipse([164-rx,118-rx,164+rx,118+rx],outline=c,width=3)
            for x,y,r,c in [(169,100,8,pal[0]),(153,86,5,pal[3]),(190,131,5,pal[4])]: stamp_star(l,x,y,r,c,0)
    elif kind=="fox":
        gold=[(255,225,144,230),(255,183,97,230),(231,108,105,230)]
        red=[(239,79,98,230),(177,40,67,230),(255,177,146,225)]
        if f==0:
            for rx,ry,a0,a1,c in [(86,84,202,344,gold[0]),(78,76,208,338,gold[1]),(69,68,214,332,red[1])]:
                dashed_arc(l,116,111,rx,ry,a0,a1,c,3)
            for k in range(7):
                a=math.radians(k*51+9); stamp_star(l,116+math.cos(a)*78,111+math.sin(a)*75,4.2 if k%2 else 5.8,gold[k%2],10)
        elif f==1:
            pts=[(-12,128),(25,88),(84,62),(156,45),(209,29)]
            # quadratic-like ribbon
            path=[]
            for i in range(81):
                t=i/80; u=1-t
                x=u**3*pts[0][0]+3*u*u*t*pts[1][0]+3*u*t*t*pts[2][0]+t**3*pts[4][0]
                y=u**3*pts[0][1]+3*u*u*t*pts[1][1]+3*u*t*t*pts[2][1]+t**3*pts[4][1]
                path.append((x,y))
            for i,(a,b) in enumerate(zip(path,path[1:])):
                c=gold[i//20%2] if i<40 else red[(i//18)%2]
                d.line([a,b],fill=(c[0],c[1],c[2],165),width=7-i//20)
            for x,y,r,c in [(35,112,5,gold[0]),(167,52,7,red[0]),(142,65,4,gold[1]),(181,72,4,gold[0])]: stamp_star(l,x,y,r,c,14)
        elif f==2:
            for i,(rx,c) in enumerate([(90,gold[1]),(81,red[0]),(72,gold[0]),(63,red[1])]):
                dashed_arc(l,108,112,rx,rx,0,359,c,3 if i<2 else 2)
            for k in range(9):
                a=math.radians(k*40+10); x=108+math.cos(a)*86; y=112+math.sin(a)*86
                stamp_star(l,x,y,4.0 if k%2 else 5.8,red[0] if k%2 else gold[0],10)
        else:
            for dx,c,a in [(-56,gold[0],195),(57,red[0],185),(-82,red[1],160)]:
                pts=[(102+dx,238),(101+dx*.74,187),(107+dx*.78,160),(96+dx*.6,125),(108+dx*.55,93),(101+dx*.4,55),(111+dx*.32,9)]
                d.line(pts,fill=(c[0],c[1],c[2],a),width=3,joint="curve")
            for rx,c in [(24,gold[0]),(17,red[0])]: d.ellipse([107-rx,111-rx,107+rx,111+rx],outline=c,width=2)
            for x,y,r,c in [(76,72,4,gold[0]),(149,90,4,red[0]),(56,153,3,gold[1]),(160,144,3,gold[0])]: stamp_star(l,x,y,r,c,0)
    else:
        icy=[(180,255,247,230),(108,228,244,230),(129,196,255,230),(230,250,255,230)]
        if f==0:
            for rx,ry,a0,a1,c in [(87,87,154,302,icy[0]),(78,78,160,297,icy[1]),(69,69,167,293,icy[2])]:
                dashed_arc(l,96,117,rx,ry,a0,a1,c,3)
            for x,y,r,c in [(44,70,6,icy[0]),(156,54,5,icy[1]),(164,128,4,icy[3])]: stamp_star(l,x,y,r,c,8)
        elif f==1:
            for rx,ry,a0,a1,c in [(88,82,26,168,icy[0]),(78,73,32,161,icy[1]),(68,64,38,155,icy[2])]:
                dashed_arc(l,97,116,rx,ry,a0,a1,c,3)
            pts=[(-14,115),(42,68),(112,67),(180,41),(211,45)]
            path=[]
            for i in range(61):
                t=i/60; u=1-t; x=u*u*pts[0][0]+2*u*t*pts[2][0]+t*t*pts[4][0]; y=u*u*pts[0][1]+2*u*t*pts[2][1]+t*t*pts[4][1]; path.append((x,y))
            for i,(a,b) in enumerate(zip(path,path[1:])): d.line([a,b],fill=icy[(i//15)%4][:3]+(185,),width=5-i//18)
            for x,y,r,c in [(178,46,4,icy[0]),(62,75,4,icy[1]),(147,60,3,icy[3])]: stamp_star(l,x,y,r,c,10)
        elif f==2:
            for i,(rx,c) in enumerate([(89,icy[2]),(78,icy[0]),(67,icy[1]),(56,icy[3])]):
                dashed_arc(l,96,116,rx,rx,0,359,c,3 if i<2 else 2)
            for k in range(8):
                a=math.radians(k*45+7); x=96+math.cos(a)*82; y=116+math.sin(a)*82
                # miniature flying swords pointing outward
                dx,dy=math.cos(a),math.sin(a); px,py=-dy,dx
                d.polygon([(x+dx*8,y+dy*8),(x+px*1.8,y+py*1.8),(x-dx*5,y-dy*5),(x-px*1.8,y-py*1.8)],fill=icy[3])
                d.line([(x-dx*5,y-dy*5),(x-dx*8+px*2,y-dy*8+py*2)],fill=icy[1],width=2)
        else:
            d.line([(96,4),(96,78),(94,129),(96,192),(96,238)],fill=icy[0],width=5)
            d.line([(96,4),(96,78),(94,129),(96,192),(96,238)],fill=icy[3],width=2)
            for k in range(4):
                sx=96+(-1 if k%2==0 else 1)*(18+k*8)
                pts=[(sx,235),(96+(sx-96)*.35,200),(96+(sx-96)*1.1,178),(96+(sx-96)*.65,143),(96+(sx-96)*.9,109)]
                d.line(pts,fill=(icy[k%2][0],icy[k%2][1],icy[k%2][2],185),width=3, joint="curve")
            for x,y,r,c in [(73,73,4,icy[0]),(130,112,4,icy[1]),(61,146,3,icy[2]),(133,172,3,icy[3])]: stamp_star(l,x,y,r,c,10)
    return glow_layer(l, 3, .42)


def signature(kind, f, base):
    angles=[-6.0,7.5,-8.0,5.0]; bhs=[218,211,217,214]; dxs=[-1,4,-3,2]; bottoms=[237,232,237,233]
    body=transform_art(base, angles[f], bhs[f], dx=dxs[f], bottom=bottoms[f])
    fx=signature_fx(kind,f)
    # glow is behind artwork, hard sparkle core in front
    out=fx_layer(); out.alpha_composite(fx); out.alpha_composite(body)
    front=fx_layer()
    # re-stamp small core stars in front for a luminous 2D promo look
    palettes={"linna":[(86,238,231,250),(255,139,205,250),(255,220,143,250)],
              "fox":[(255,225,144,250),(239,79,98,250)],
              "qing":[(180,255,247,250),(129,196,255,250)]}
    xs={"linna":[(34,72),(158,51),(174,122)],"fox":[(39,78),(156,57),(158,128)],"qing":[(44,70),(156,54),(164,128)]}
    for k,(x,y) in enumerate(xs[kind]):
        layer=fx_layer(); stamp_star(layer,x+(f*3)%5,y+(f*4)%7,3.3 if k else 4.6,palettes[kind][k%len(palettes[kind])],10+k*7+8*f)
        out.alpha_composite(layer)
    return out


def bake(out, preview):
    out.mkdir(parents=True,exist_ok=True); preview.mkdir(parents=True,exist_ok=True)
    mapping={"linna":"xingrong","fox":"luxi","qing":"feiye"}
    for kind,cid in mapping.items():
        base=composite(base_parts(kind))
        frames={}
        frames["idle_0"]=transform_art(base, bh=228)
        frames["idle_1"]=transform_art(base, bh=229, bottom=238)
        run_args=[(-4.5,220,0,237,-5),(-2.8,219,1,235,-4),(-.8,218,2,234,-3),(-4.5,220,1,236,-5),(-2.8,219,-1,235,-4),(-.8,218,-1,234,-3)]
        for i,(a,bh,dx,bt,sk) in enumerate(run_args):
            frames[f"run_{i}"]=transform_art(base,a,bh,dx=dx,bottom=bt)
        frames["jump"]=transform_art(base,4.0,213,bottom=229)
        frames["fall"]=transform_art(base,-4.0,214,bottom=224)
        frames["wall"]=transform_art(base,6.0,214,dx=-1,bottom=231)
        frames["dash"]=transform_art(base,-9.5,209,bottom=230)
        frames["hurt"]=rgba_mul(transform_art(base,-5,216,bottom=232), (255,75,105), .43)
        frames["dead"]=alpha_mul(rgba_mul(transform_art(base,-13,214,bottom=224), (119,148,209), .55), .76)
        frames["crouch_0"]=transform_art(base,0,164,bw=184,bottom=238)
        frames["crouch_1"]=transform_art(base,-1.2,160,bw=188,bottom=238)
        seq=[(-1.2,164,186,-1),(-.2,161,183,0),(1.2,164,186,1),(.2,166,180,0)]
        for i,(a,bh,bw,dx) in enumerate(seq): frames[f"crouchwalk_{i}"]=transform_art(base,a,bh,bw=bw,dx=dx,bottom=238)
        frames["slide_0"]=transform_art(base,-6.5,119,bw=203,bottom=237)
        frames["slide_1"]=transform_art(base,-3.5,115,bw=207,bottom=237)
        frames["landing_0"]=transform_art(base,0,198,bw=173,bottom=238)
        frames["landing_1"]=transform_art(base,-1.0,190,bw=174,bottom=238)
        for f in range(4): frames[f"signature_{f}"]=signature(kind,f,base)
        for n,im in frames.items(): im.save(out/f"hero_{cid}_{n}.png")
        # contact sheets
        poses=["idle_0","run_0","run_2","run_4","jump","fall","dash","crouch_0","crouchwalk_1","slide_0","landing_0","idle_1"]
        sh=Image.new("RGB",(FW*len(poses),FH),(25,23,38))
        for i,n in enumerate(poses):
            bg=Image.new("RGBA",(FW,FH),(25,23,38,255)); bg.alpha_composite(frames[n]); sh.paste(bg.convert("RGB"),(i*FW,0))
        sh.save(preview/f"{cid}_poses.jpg",quality=94)
        sh=Image.new("RGB",(FW*4,FH),(25,23,38))
        for f in range(4):
            bg=Image.new("RGBA",(FW,FH),(25,23,38,255)); bg.alpha_composite(frames[f"signature_{f}"]); sh.paste(bg.convert("RGB"),(f*FW,0))
            bg.convert("RGB").save(preview/f"{cid}_signature_{f}_on_dark.png")
        sh.save(preview/f"{cid}_signature_sheet.jpg",quality=94)
        print(cid,len(frames),"frames",(FW,FH))


if __name__ == "__main__":
    here=Path(__file__).resolve().parent
    out=here.parent/"Assets"/"LumenTrail"/"Resources"/"LumenTrail"
    prev=here/"WuwaOriginal2DPreview"
    if "--bake" in sys.argv:
        bake(out,prev)
    else:
        prev.mkdir(exist_ok=True)
        sheet=Image.new("RGB",(FW*3,FH),(25,23,38))
        for i,kind in enumerate(("linna","fox","qing")):
            im=composite(base_parts(kind)); im.save(prev/f"{kind}_test.png")
            bg=Image.new("RGBA",(FW,FH),(25,23,38,255)); bg.alpha_composite(im); sheet.paste(bg.convert("RGB"),(i*FW,0))
        sheet.save(prev/"three_test.jpg",quality=95); print("wip",FW,FH)
