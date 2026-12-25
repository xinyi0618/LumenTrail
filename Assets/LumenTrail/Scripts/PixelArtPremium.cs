using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 月相商城角色高精度像素美术（48×60，PPU48，保持 1.0×1.25 世界格大小）。
    /// 星绒＝月兔绒偶；露汐＝珍珠海螺八音盒；夜祈＝梦貘星偶（内部兼容 id：feiye）。
    /// 三位都不再提灯：挥手/抱偶/旋舞/祝眠等招牌动作均为专属四帧。
    /// </summary>
    public static partial class PixelArt
    {
        public const float PremiumPPU = 48f;
        public const float SwordPPU = 96f;
        const int PW = 48, PH = 60;

        public static float PPUForKey(string key)
        {
            CharacterDef c; string pose; int f;
            if (TryParseHero(key, out c, out pose, out f) && c.premium) return c.id == "shuangfei" ? SwordPPU : PremiumPPU;
            return PPU;
        }

        static Color32 PMix(Color32 a, Color32 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color32((byte)Mathf.RoundToInt(a.r + (b.r - a.r) * t),
                (byte)Mathf.RoundToInt(a.g + (b.g - a.g) * t),
                (byte)Mathf.RoundToInt(a.b + (b.b - a.b) * t), 255);
        }
        static Color32 PAlpha(Color32 c, byte a) { return new Color32(c.r, c.g, c.b, a); }
        static void PRect(Color32[] p, int x, int y, int w, int h, Color32 c) { Rect(p, PW, PH, x, y, w, h, c); }
        static void PCircle(Color32[] p, int x, int y, int r, Color32 c) { Circle(p, PW, PH, x, y, r, c); }
        static void PRound(Color32[] p, int x, int y, int w, int h, int r, Color32 c)
        {
            PRoundOn(p, PW, PH, x, y, w, h, r, c);
        }
        static void PRoundOn(Color32[] p, int cw, int ch, int x, int y, int w, int h, int r, Color32 c)
        {
            for (var yy = 0; yy < h; yy++)
                for (var xx = 0; xx < w; xx++)
                {
                    var dx = xx < r ? r - 1 - xx : (xx >= w - r ? xx - (w - r) : 0);
                    var dy = yy < r ? r - 1 - yy : (yy >= h - r ? yy - (h - r) : 0);
                    if (dx * dx + dy * dy > r * r) continue;
                    var ix = x + xx; var iy = y + yy;
                    if (ix < 0 || ix >= cw || iy < 0 || iy >= ch) continue;
                    p[iy * cw + ix] = c;
                }
        }
        static void PLine(Color32[] p, int x0, int y0, int x1, int y1, int width, Color32 c)
        {
            var n = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (n == 0) { PRect(p, x0, y0, width, width, c); return; }
            for (var i = 0; i <= n; i++)
            {
                var x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, i / (float)n));
                var y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, i / (float)n));
                PCircle(p, x, y, Mathf.Max(1, width / 2), c);
            }
        }

        static Color32[] PremiumHeroPixels(CharacterDef d, string pose, int frame)
        {
            if (d.id == "shuangfei") return PSwordHeroPixels(d, pose, frame);
            var f = ((frame % 6) + 6) % 6;
            switch (pose)
            {
                case "run": return PBuild(d, f, 0, false);
                case "jump": return PBuild(d, -1, 1, false);
                case "fall": return PBuild(d, -1, 2, false);
                case "wall": return PBuild(d, -1, 3, false);
                case "dash": return PBuild(d, -1, 4, false);
                case "idle": return PIdle(d, frame % 2 == 1, false);
                case "crouch": return PSquash(PBuild(d, -1, 0, false), 0.76f, 2);
                case "crouchwalk": return PSquash(PBuild(d, Mathf.Clamp(frame, 0, 5), 0, false), 0.76f, 2);
                case "slide": return PSlide(d, frame);
                case "landing": return PSquash(PBuild(d, -1, 0, false), 0.88f, 1);
                case "signature": return PSignature(d, frame);
                case "hurt": return PTint(PBuild(d, -1, 2, false), false);
                case "dead": return PTint(PBuild(d, -1, 2, false), true);
                default: return PBuild(d, -1, 0, false);
            }
        }

        static Color32[] PIdle(CharacterDef d, bool breathe, bool wink)
        {
            var px = PBuild(d, -1, 0, wink);
            if (breathe) ShiftBody(px, PW, PH, 1);
            return px;
        }

        static Color32[] PSquash(Color32[] src, float factor, int footLift)
        {
            var px = Fill(PW, PH, new Color32(0, 0, 0, 0));
            var nh = Mathf.RoundToInt(PH * factor);
            for (var y = 0; y < nh; y++)
            {
                var sy = Mathf.Clamp(Mathf.RoundToInt(y / factor), 0, PH - 1);
                for (var x = 0; x < PW; x++) px[(y + footLift) * PW + x] = src[sy * PW + x];
            }
            Outline(px, PW, PH, Ink);
            return px;
        }

        static Color32[] PSlide(CharacterDef d, int frame)
        {
            var px = PSquash(PBuild(d, -1, 0, false), 0.62f, 1);
            // 滑行时向右飘出的裙摆/绒星，颜色用角色强调色，无伤害特效。
            for (var i = 0; i < 4; i++)
            {
                var y = 4 + i * 3 + (frame % 2);
                PRect(px, 1 + (i % 2) * 3, y, 7 - i, 1, PAlpha(d.accent, (byte)(150 - i * 25)));
            }
            return px;
        }

        static Color32[] PTint(Color32[] src, bool dead)
        {
            var px = new Color32[src.Length];
            for (var i = 0; i < src.Length; i++)
            {
                var c = src[i];
                if (c.a == 0) { px[i] = c; continue; }
                px[i] = dead ? new Color32(0x60, 0x58, 0x70, 255) : new Color32(255, 118, 132, 255);
            }
            if (dead)
            {
                PRect(px, 20, 44, 2, 1, Ink); PRect(px, 22, 45, 2, 1, Ink); PRect(px, 20, 45, 2, 1, Ink);
                PRect(px, 28, 44, 2, 1, Ink); PRect(px, 28, 45, 2, 1, Ink); PRect(px, 30, 45, 1, 1, Ink);
            }
            return px;
        }

        static Color32[] PBuildLegacy(CharacterDef d, int walk, int air, bool wink)
        {
            var px = Fill(PW, PH, new Color32(0, 0, 0, 0));
            var hair = d.hair; var hairHi = d.hairLight; var skin = d.skin; var skinSh = d.skinShade;
            var dress = d.cloak; var dressSh = d.cloakShade; var accent = d.accent;
            var cream = new Color32(255, 248, 235, 255);
            var white = new Color32(255, 255, 255, 255);
            var ink = Ink;
            var blush = new Color32(255, 151, 169, 255);

            // ---- 背后长发的体积
            PCircle(px, 24, 46, 15, hair);
            PRound(px, 12, 27, 24, 24, 9, hair);
            if (d.id == "xingrong")
            {
                // 两只软绵绵的紫色长双马尾，发尾卷起
                for (var i = 0; i <= 13; i++)
                {
                    var y = 48 - i * 2;
                    var xl = 12 - i / 4 + (i % 3 == 0 ? 1 : 0);
                    var xr = 36 + i / 4 - (i % 3 == 0 ? 1 : 0);
                    PCircle(px, xl, y, i < 3 ? 5 : (i < 10 ? 4 : 3), hair);
                    PCircle(px, xr, y, i < 3 ? 5 : (i < 10 ? 4 : 3), hair);
                    if (i % 2 == 0) { PRect(px, xl - 2, y, 2, 2, hairHi); PRect(px, xr, y, 2, 2, hairHi); }
                }
                PCircle(px, 8, 21, 4, hair); PCircle(px, 40, 21, 4, hair);
            }
            else if (d.id == "luxi")
            {
                // 右侧海潮般的长马尾
                for (var i = 0; i <= 15; i++)
                {
                    var y = 51 - i * 2;
                    var x = 37 + Mathf.RoundToInt(Mathf.Sin(i * 0.7f) * 3f) + i / 5;
                    PCircle(px, x, y, i < 3 ? 5 : (i < 11 ? 4 : 3), hair);
                    if (i % 3 == 0) PCircle(px, x - 1, y + 1, 2, hairHi);
                }
                PCircle(px, 46, 20, 4, hairHi);
                // 左侧细辫
                for (var i = 0; i < 6; i++) PCircle(px, 11 - (i % 2), 40 - i * 3, 3, hair);
            }
            else
            {
                // 夜祈：高束长马尾，尾部星环
                for (var i = 0; i <= 16; i++)
                {
                    var y = 54 - i * 2;
                    var x = 37 + i - Mathf.RoundToInt(Mathf.Sin(i * 0.5f) * 2f);
                    PCircle(px, Mathf.Min(45, x), y, i < 4 ? 5 : (i < 12 ? 4 : 3), hair);
                    if (i % 3 == 1) PCircle(px, Mathf.Min(44, x - 1), y + 1, 2, hairHi);
                }
                PCircle(px, 42, 23, 4, hair);
                for (var i = 0; i < 5; i++) PCircle(px, 12, 40 - i * 4, 3, hair);
            }

            // ---- 腿 / 长袜 / 蝴蝶结小靴（不同步态）
            var stocking = d.id == "feiye" ? new Color32(0x35, 0x26, 0x42, 255)
                : new Color32(0xFF, 0xF8, 0xEF, 255);
            var boot = d.id == "luxi" ? new Color32(0x27, 0x4B, 0x72, 255)
                : d.id == "xingrong" ? new Color32(0x66, 0x4F, 0x91, 255) : new Color32(0x44, 0x27, 0x4B, 255);
            var dxL = 0; var dxR = 0; var dyL = 0; var dyR = 0;
            if (walk >= 0)
            {
                var dxs = new[] { 0, 1, 2, 1, -1, -2 };
                dxL = dxs[walk]; dxR = -dxs[walk];
                dyL = walk == 1 || walk == 4 ? 1 : 0; dyR = walk == 2 || walk == 5 ? 1 : 0;
            }
            if (air == 1) { dxL = -1; dyL = 3; dxR = 2; dyR = 1; }
            else if (air == 2) { dxL = -1; dyL = 1; dxR = 2; dyR = 0; }
            else if (air == 3) { dxL = -2; dyL = 3; dxR = 1; dyR = 0; }
            else if (air == 4) { dxL = -2; dyL = 2; dxR = 2; dyR = 2; }
            PLeg(px, 19 + dxL, 4 + dyL, stocking, boot, accent, d.id == "feiye");
            PLeg(px, 25 + dxR, 4 + dyR, stocking, boot, accent, d.id == "feiye");

            // ---- 层叠连衣裙（腰线高，裙摆蓬松，带奶油色蕾丝与金扣）
            for (var y = 14; y <= 29; y++)
            {
                var k = (y - 14) / 15f;
                var half = Mathf.RoundToInt(Mathf.Lerp(13f, 6.5f, k));
                PRect(px, 24 - half, y, half * 2 + 1, 1, dress);
                PRect(px, 24 - half, y, 2, 1, dressSh);
                PRect(px, 24 + half - 1, y, 2, 1, PMix(dress, white, 0.15f));
            }
            // 裙褶与主题刺绣
            PRect(px, 19, 15, 2, 13, dressSh); PRect(px, 28, 15, 2, 13, dressSh);
            PRect(px, 24, 16, 1, 12, PMix(dress, accent, 0.35f));
            for (var x = 12; x <= 35; x += 4) PCircle(px, x, 15, 2, cream);
            for (var x = 14; x <= 34; x += 5) PRect(px, x, 16, 2, 1, accent);
            if (d.id == "luxi")
            {
                // 海浪层叠裙边与珍珠
                for (var x = 11; x <= 36; x += 3) PCircle(px, x, 17, 1, new Color32(0xC9, 0xFF, 0xF3, 255));
                for (var i = 0; i < 5; i++) PCircle(px, 17 + i * 3, 22, 1, white);
            }
            else if (d.id == "feiye")
            {
                // 绯红月纹与星点
                for (var i = 0; i < 4; i++) PRect(px, 15 + i * 5, 18 + (i % 2) * 3, 2, 2, accent);
                PCircle(px, 31, 20, 2, accent);
            }
            else
            {
                // 星绒：粉紫蝴蝶结与星星围裙
                PRound(px, 18, 16, 12, 8, 3, cream);
                PCircle(px, 24, 20, 2, accent);
                PRect(px, 24, 21, 1, 3, accent);
            }

            // ---- 躯干 / 泡泡袖 / 领口蝴蝶结
            PRound(px, 18, 28, 12, 11, 4, dress);
            PRect(px, 18, 28, 3, 10, dressSh);
            PRect(px, 21, 30, 6, 1, accent);
            PCircle(px, 18, 36, 4, dress); PCircle(px, 30, 36, 4, dress);
            PCircle(px, 16, 35, 3, PMix(dress, white, 0.18f)); PCircle(px, 32, 35, 3, PMix(dress, white, 0.18f));
            PCircle(px, 21, 37, 2, cream); PCircle(px, 27, 37, 2, cream);
            // 领结
            var bow = d.id == "feiye" ? accent : new Color32(255, 130, 178, 255);
            PRect(px, 23, 34, 2, 2, bow); PRect(px, 20, 34, 3, 2, bow); PRect(px, 25, 34, 3, 2, bow);
            PRect(px, 22, 32, 1, 2, bow); PRect(px, 25, 32, 1, 2, bow);
            PRect(px, 24, 24, 1, 4, accent); PCircle(px, 24, 25, 1, cream);
            PRect(px, 17, 27, 14, 1, accent); // 腰带

            // ---- 专属手持物与手臂（完全不画提灯）
            if (d.id == "xingrong")
            {
                // 左臂自然垂下，右臂抱住月兔绒偶
                PLine(px, 16, 34, 13, 29, 3, skin);
                PCircle(px, 13, 28, 2, skinSh);
                PLine(px, 33, 34, 36, 31, 4, dress);
                PLine(px, 35, 31, 36, 28, 3, skin);
                DrawBunnyPlush(px, 39, 25, accent, cream, white, blush);
                PCircle(px, 36, 28, 2, skin);
            }
            else if (d.id == "luxi")
            {
                PLine(px, 16, 34, 15, 30, 3, skin); PCircle(px, 15, 29, 2, skinSh);
                PLine(px, 33, 34, 35, 29, 4, dress); PLine(px, 35, 29, 37, 26, 3, skin);
                DrawShellMusicBox(px, 39, 23, accent, cream, white, dressSh);
                PCircle(px, 37, 26, 2, skin);
            }
            else
            {
                // 夜祈双手怀抱梦貘星偶
                PLine(px, 16, 34, 13, 29, 4, dress); PLine(px, 13, 29, 13, 26, 3, skin);
                PLine(px, 33, 34, 32, 31, 3, skin);
                DrawTapirPlush(px, 12, 24, accent, dressSh, new Color32(0x40, 0x32, 0x5D, 255), cream);
                PCircle(px, 14, 26, 2, skin); PCircle(px, 32, 31, 2, skin);
            }

            // ---- 头：圆润脸、腮红、大眼睛、小嘴；发型各不相同
            PRound(px, 21, 38, 6, 4, 2, skinSh); // 颈部
            PRound(px, 17, 39, 14, 13, 4, skin);
            PRect(px, 17, 39, 2, 10, PMix(skin, skinSh, 0.35f));
            // 大眼睛（白—深瞳—高光），wink 时右眼弯弯闭上
            PRect(px, 20, 44, 4, 5, white); PRect(px, 20, 48, 4, 1, ink);
            PCircle(px, 22, 46, 1, d.id == "luxi" ? new Color32(0x1F, 0x68, 0x82, 255) : (d.id == "feiye" ? new Color32(0x7D, 0x32, 0x5A, 255) : new Color32(0x6B, 0x44, 0x99, 255)));
            PRect(px, 21, 47, 1, 1, white);
            PRect(px, 28, 44, 4, 5, white);
            if (wink)
            {
                PRect(px, 28, 46, 4, 1, ink); PRect(px, 27, 47, 2, 1, ink); PRect(px, 32, 47, 1, 1, ink);
            }
            else
            {
                PRect(px, 28, 48, 4, 1, ink);
                PCircle(px, 30, 46, 1, d.id == "luxi" ? new Color32(0x1F, 0x68, 0x82, 255) : (d.id == "feiye" ? new Color32(0x7D, 0x32, 0x5A, 255) : new Color32(0x6B, 0x44, 0x99, 255)));
                PRect(px, 29, 47, 1, 1, white);
            }
            PRect(px, 18, 42, 2, 1, blush); PRect(px, 31, 42, 2, 1, blush);
            PRect(px, 24, 41, 2, 1, new Color32(190, 87, 109, 255));
            PRect(px, 23, 42, 1, 1, new Color32(190, 87, 109, 255)); PRect(px, 26, 42, 1, 1, new Color32(190, 87, 109, 255));

            // 刘海与侧发
            PRound(px, 15, 47, 18, 9, 4, hair);
            PRect(px, 14, 38, 4, 13, hair); PRect(px, 30, 38, 4, 13, hair);
            if (d.id == "xingrong")
            {
                PCircle(px, 19, 48, 3, hair); PCircle(px, 24, 49, 3, hair); PCircle(px, 29, 48, 3, hair);
                PRect(px, 17, 52, 4, 2, hairHi); PRect(px, 25, 53, 4, 2, hairHi);
                // 粉色蝴蝶结发饰
                var pink = new Color32(255, 137, 183, 255);
                PCircle(px, 12, 49, 3, pink); PRect(px, 14, 49, 2, 2, accent); PCircle(px, 9, 48, 2, pink);
                PCircle(px, 36, 50, 3, pink); PRect(px, 33, 50, 3, 2, accent); PCircle(px, 40, 49, 2, pink);
            }
            else if (d.id == "luxi")
            {
                // 斜刘海，贝壳珍珠发夹
                PCircle(px, 20, 49, 4, hair); PCircle(px, 27, 48, 4, hair);
                PRect(px, 19, 52, 6, 2, hairHi); PRect(px, 28, 50, 3, 2, hairHi);
                PCircle(px, 35, 50, 3, new Color32(0xE8, 0xFF, 0xFA, 255));
                PCircle(px, 35, 50, 1, accent);
                PCircle(px, 35, 45, 1, white); PCircle(px, 35, 43, 1, new Color32(0xE8, 0xFF, 0xFA, 255));
                PCircle(px, 12, 44, 2, accent); PRect(px, 11, 42, 2, 4, accent);
            }
            else
            {
                // 中分刘海、金月发饰
                PCircle(px, 20, 49, 4, hair); PCircle(px, 28, 50, 4, hair);
                PRect(px, 23, 50, 2, 6, skin);
                PRect(px, 17, 53, 5, 2, hairHi); PRect(px, 27, 54, 5, 2, hairHi);
                // 金色弯月发簪
                PCircle(px, 36, 51, 3, accent); PCircle(px, 38, 52, 2, new Color32(0, 0, 0, 0));
                PCircle(px, 36, 51, 1, new Color32(0x6B, 0x2B, 0x55, 255));
                PCircle(px, 13, 47, 1, accent); PCircle(px, 14, 44, 1, accent);
            }

            Outline(px, PW, PH, ink);
            return px;
        }

        static void PLeg(Color32[] px, int x, int y, Color32 stocking, Color32 boot, Color32 trim, bool dark)
        {
            PRect(px, x, y + 5, 4, 9, stocking);
            if (dark) { PRect(px, x, y + 7, 4, 1, PMix(stocking, trim, 0.6f)); PRect(px, x + 2, y + 5, 2, 2, trim); }
            PRect(px, x + 1, y + 3, 4, 5, boot);
            PRound(px, x - 1, y + 1, 6, 4, 2, boot);
            PRect(px, x + 1, y + 4, 2, 1, PMix(boot, Color.white, 0.35f));
            PCircle(px, x + 2, y + 5, 1, trim);
        }

        static void DrawBunnyPlush(Color32[] px, int cx, int cy, Color32 ribbon, Color32 cream, Color32 white, Color32 blush)
        {
            // 月兔绒偶：奶油色身体，粉紫耳内，琥珀月牙刺绣，坐姿抱月
            PRound(px, cx - 5, cy - 5, 11, 11, 3, cream);
            PCircle(px, cx + 1, cy + 2, 5, PMix(cream, white, 0.55f));
            PRound(px, cx - 5, cy + 5, 4, 12, 2, PMix(cream, white, 0.35f));
            PRound(px, cx + 2, cy + 5, 4, 11, 2, PMix(cream, white, 0.35f));
            PRect(px, cx - 4, cy + 8, 2, 7, blush); PRect(px, cx + 3, cy + 8, 2, 6, blush);
            PCircle(px, cx + 1, cy + 2, 3, white);
            PCircle(px, cx + 1, cy + 2, 1, ribbon);
            PRect(px, cx - 2, cy + 2, 1, 2, Ink); PRect(px, cx + 3, cy + 2, 1, 2, Ink);
            PRect(px, cx - 3, cy, 2, 1, blush); PRect(px, cx + 4, cy, 2, 1, blush);
            PRect(px, cx, cy, 2, 1, new Color32(219, 132, 154, 255));
            // 领口蝴蝶结与小尾巴
            PRect(px, cx - 2, cy - 3, 6, 2, ribbon); PCircle(px, cx + 1, cy - 2, 1, Color.white);
            PCircle(px, cx + 5, cy - 3, 2, white);
            PRect(px, cx - 4, cy - 5, 3, 2, PMix(cream, blush, 0.35f)); PRect(px, cx + 3, cy - 5, 3, 2, PMix(cream, blush, 0.35f));
        }

        static void DrawShellMusicBox(Color32[] px, int cx, int cy, Color32 gold, Color32 cream, Color32 white, Color32 teal)
        {
            // 珍珠海螺八音盒：金边盒子 + 珠光海螺壳 + 珍珠 + 上弦钥匙
            PRound(px, cx - 6, cy - 6, 13, 7, 2, new Color32(0xD9, 0xA9, 0x54, 255));
            PRect(px, cx - 5, cy - 4, 11, 3, gold);
            PRect(px, cx - 2, cy - 6, 2, 2, new Color32(0x8A, 0x73, 0x48, 255));
            // 扇形贝壳
            PCircle(px, cx, cy + 1, 7, cream);
            PCircle(px, cx - 2, cy + 3, 4, PMix(cream, new Color32(255, 213, 224, 255), 0.35f));
            PRect(px, cx - 7, cy + 5, 2, 5, new Color32(0xD9, 0xA9, 0x54, 255));
            PRect(px, cx - 3, cy + 6, 2, 5, new Color32(0xBD, 0xE9, 0xEA, 255));
            PRect(px, cx + 2, cy + 6, 2, 5, new Color32(0xEA, 0xFF, 0xF9, 255));
            PRect(px, cx + 6, cy + 4, 2, 5, new Color32(0xD9, 0xA9, 0x54, 255));
            // 螺线
            PRect(px, cx - 1, cy + 2, 4, 1, gold); PRect(px, cx - 2, cy + 1, 2, 2, gold);
            PCircle(px, cx, cy + 3, 2, white); PCircle(px, cx, cy + 3, 1, new Color32(0xE8, 0xD2, 0xFF, 255));
            PRect(px, cx + 1, cy + 2, 1, 1, white);
            // 上弦钥匙
            PRect(px, cx + 7, cy - 3, 3, 1, gold); PRect(px, cx + 8, cy - 2, 1, 3, gold);
            // 音符和气泡
            PCircle(px, cx - 8, cy + 5, 1, teal); PCircle(px, cx + 1, cy + 12, 1, teal);
        }

        static void DrawTapirPlush(Color32[] px, int cx, int cy, Color32 gold, Color32 navy, Color32 body, Color32 cream)
        {
            // 梦貘星偶：深紫蓝小兽，白色肚皮和鼻口，金月与星梦点，闭眼安睡
            PRound(px, cx - 6, cy - 6, 12, 12, 4, body);
            PRound(px, cx - 7, cy + 3, 12, 10, 4, body);
            PRound(px, cx + 2, cy + 2, 8, 6, 3, cream);
            PCircle(px, cx + 10, cy + 4, 2, new Color32(255, 178, 187, 255));
            PCircle(px, cx - 6, cy + 11, 3, body); PCircle(px, cx + 2, cy + 12, 3, body);
            PRect(px, cx - 7, cy + 11, 2, 3, gold); PRect(px, cx + 1, cy + 12, 2, 3, gold);
            PRect(px, cx - 3, cy + 7, 3, 1, Ink); PRect(px, cx + 1, cy + 8, 3, 1, Ink); // 闭眼
            PRect(px, cx - 5, cy + 5, 2, 1, new Color32(255, 151, 169, 255));
            // 肚皮星纹
            PRound(px, cx - 3, cy - 4, 6, 6, 2, PMix(body, cream, 0.24f));
            PCircle(px, cx, cy - 1, 1, gold); PRect(px, cx, cy - 2, 1, 4, gold); PRect(px, cx - 1, cy - 1, 3, 1, gold);
            // 小短手小脚与萤星
            PCircle(px, cx - 6, cy - 1, 2, body); PCircle(px, cx + 5, cy - 2, 2, body);
            PCircle(px, cx - 8, cy + 5, 1, gold); PCircle(px, cx + 9, cy + 9, 1, new Color32(0xFF, 0xE8, 0xB4, 255));
            PCircle(px, cx + 11, cy - 2, 1, gold);
        }

        // ------------------------------------------------------------ 四帧可爱招牌动作
        static Color32[] PSignature(CharacterDef d, int frame)
        {
            var f = ((frame % 4) + 4) % 4;
            var px = PIdle(d, f == 1 || f == 3, f == 2);
            if (d.id == "xingrong")
            {
                // 「绒兔抱抱」：三颗粉心从兔偶怀里飘起，兔子耳朵旁星光闪动
                var pink = new Color32(255, 132, 180, 255);
                var pale = new Color32(255, 211, 231, 255);
                var pts = new[] { new[] { 39, 39 }, new[] { 33, 48 }, new[] { 43, 52 }, new[] { 29, 54 } };
                for (var i = 0; i < 4; i++)
                {
                    var yy = pts[i][1] + f * 2 + (i % 2 == 0 ? 1 : 0);
                    var xx = pts[i][0] + (f - 1) * (i % 2 == 0 ? 1 : -1);
                    if (yy < PH - 4) PHeart(px, Mathf.Clamp(xx, 4, 43), Mathf.Min(PH - 4, yy), i % 2 == 0 ? pink : pale);
                }
                PSpark(px, 8 + f * 3, 47 + (f % 2) * 3, new Color32(255, 244, 188, 255));
                PSpark(px, 44 - f, 34 + (f % 2) * 4, pale);
            }
            else if (d.id == "luxi")
            {
                // 「潮音旋舞」：海泡与音符绕身旋转，脚尖一圈涟漪
                var aqua = new Color32(165, 246, 239, 255);
                var pale = new Color32(232, 255, 250, 255);
                for (var i = 0; i < 5; i++)
                {
                    var a = (i * 72 + f * 35) * Mathf.Deg2Rad;
                    var bx = Mathf.Clamp(Mathf.RoundToInt(24 + Mathf.Cos(a) * (19 + (i % 2) * 2)), 2, 45);
                    var by = Mathf.Clamp(Mathf.RoundToInt(24 + Mathf.Sin(a) * 20 + 4), 3, 56);
                    PRing(px, bx, by, 2 + (i % 2), i % 2 == 0 ? aqua : pale);
                }
                PNote(px, 8 + f * 2, 39 + (f % 2) * 5, new Color32(255, 230, 160, 255));
                PNote(px, 39 - f, 48 + (f % 2) * 2, pale);
                for (var i = 0; i < 5; i++) PCircle(px, 16 + i * 4, 2 + (f % 2), 1, aqua);
            }
            else
            {
                // 「星愿晚安」：弯月、星愿与 Zzz 睡符缓缓绕着梦貘星偶
                var gold = new Color32(255, 226, 142, 255);
                var pale = new Color32(255, 244, 219, 255);
                var rose = new Color32(255, 192, 214, 255);
                for (var i = 0; i < 4; i++)
                {
                    var yy = 36 + i * 5 + f * 2;
                    if (yy < PH - 3) PSpark(px, 43 - (i % 2) * 3, yy, i % 2 == 0 ? gold : rose);
                }
                PSpark(px, 30, 55 - (f % 2), gold);
                PCircle(px, 9, 50 - (f % 2), 4, gold); PCircle(px, 11, 51 - (f % 2), 3, new Color32(0, 0, 0, 0));
                PZ(px, 39, 43 + f * 2, 5, pale);
                PZ(px, 34, 51 + f, 3, rose);
            }
            return px;
        }

        static void PHeart(Color32[] p, int x, int y, Color32 c)
        {
            PRect(p, x - 1, y + 1, 3, 2, c); PRect(p, x - 2, y + 1, 1, 1, c); PRect(p, x + 2, y + 1, 1, 1, c);
            PRect(p, x - 1, y, 3, 1, c); PRect(p, x, y - 1, 1, 1, c);
        }
        static void PSpark(Color32[] p, int x, int y, Color32 c)
        {
            PRect(p, x, y - 1, 1, 3, c); PRect(p, x - 1, y, 3, 1, c);
        }
        static void PRing(Color32[] p, int x, int y, int r, Color32 c)
        {
            for (var a = 0; a < 360; a += 30)
            {
                var xx = x + Mathf.RoundToInt(Mathf.Cos(a * Mathf.Deg2Rad) * r);
                var yy = y + Mathf.RoundToInt(Mathf.Sin(a * Mathf.Deg2Rad) * r);
                if (xx >= 0 && xx < PW && yy >= 0 && yy < PH) p[yy * PW + xx] = c;
            }
        }
        static void PNote(Color32[] p, int x, int y, Color32 c)
        {
            PCircle(p, x, y, 2, c); PRect(p, x + 2, y, 1, 6, c); PRect(p, x + 1, y + 5, 3, 1, c);
        }
        static void PZ(Color32[] p, int x, int y, int size, Color32 c)
        {
            PRect(p, x, y + size, size, 1, c); PRect(p, x + size / 2, y, 1, size, c); PRect(p, x, y, size + 1, 1, c);
        }

        /// <summary>星屑旅伴·绒月兔：16x16 小挂件，只作跟随装饰。</summary>
        static Color32[] CompanionBunnyPixels()
        {
            var p = Fill(16, 16, new Color32(0, 0, 0, 0));
            var cream = new Color32(0xFF, 0xF4, 0xE6, 255);
            var white = new Color32(255, 255, 255, 255);
            var pink = new Color32(0xFF, 0xA8, 0xC8, 255);
            var purple = new Color32(0x91, 0x75, 0xC9, 255);
            PRoundOn(p, 16, 16, 4, 3, 9, 10, 3, cream);
            PRoundOn(p, 16, 16, 4, 9, 3, 6, 1, white); PRoundOn(p, 16, 16, 10, 9, 3, 6, 1, white);
            Rect(p, 16, 16, 5, 11, 1, 4, pink); Rect(p, 16, 16, 11, 11, 1, 4, pink);
            Circle(p, 16, 16, 7, 8, 1, Ink); Circle(p, 16, 16, 10, 8, 1, Ink);
            Rect(p, 16, 16, 5, 6, 1, 1, pink); Rect(p, 16, 16, 12, 6, 1, 1, pink);
            Rect(p, 16, 16, 8, 6, 1, 1, new Color32(196, 123, 151, 255));
            Circle(p, 16, 16, 8, 4, 2, pink); Rect(p, 16, 16, 7, 4, 1, 1, white);
            Circle(p, 16, 16, 14, 4, 1, purple);
            var core = Ink; Outline(p, 16, 16, core);
            return p;
        }
    }
}
