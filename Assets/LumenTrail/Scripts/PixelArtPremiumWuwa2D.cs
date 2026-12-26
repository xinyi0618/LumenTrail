using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 琳奈 / 心月狐 / 清宵 —— 与霜绯同一套 96×120 / PPU96 手绘像素体系重画（正面、逐像素明暗、墨线描边）。
    /// 脸型、眼睛结构、描边与霜绯共用同一套画法（WWFace / WWEyes），因此三人和霜绯是同一种游戏画风。
    /// 全部为本文件内的原创像素绘制，不读取任何外部图片。
    /// </summary>
    public static partial class PixelArt
    {
        // ------------------------------------------------------------ 通用绘制
        static Color32 WC(int rgb) { return new Color32((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), 255); }

        static void WPoly(Color32[] p, int[] xs, int[] ys, Color32 c)
        {
            var n = Mathf.Min(xs.Length, ys.Length);
            if (n < 3) return;
            var minX = 999; var maxX = -1; var minY = 999; var maxY = -1;
            for (var i = 0; i < n; i++) { minX = Mathf.Min(minX, xs[i]); maxX = Mathf.Max(maxX, xs[i]); minY = Mathf.Min(minY, ys[i]); maxY = Mathf.Max(maxY, ys[i]); }
            for (var y = Mathf.Max(0, minY); y <= Mathf.Min(SH - 1, maxY); y++)
                for (var x = Mathf.Max(0, minX); x <= Mathf.Min(SW - 1, maxX); x++)
                {
                    var inside = false;
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        var xi = xs[i]; var yi = ys[i]; var xj = xs[j]; var yj = ys[j];
                        if (((yi > y) != (yj > y)) && (x < (xj - xi) * (y - yi) / (float)(yj - yi) + xi)) inside = !inside;
                    }
                    if (inside) p[y * SW + x] = c;
                }
        }

        static void WRing(Color32[] p, int cx, int cy, int r, int thick, Color32 c)
        {
            for (var y = cy - r; y <= cy + r; y++)
                for (var x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= SW || y < 0 || y >= SH) continue;
                    var d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    if (d >= r - thick + 0.5f && d <= r + 0.5f) p[y * SW + x] = c;
                }
        }

        static void WArc(Color32[] p, float cx, float cy, float r, float a0, float a1, int thick, Color32 c)
        {
            var steps = Mathf.Max(24, Mathf.RoundToInt(Mathf.Abs(a1 - a0) * 1.4f));
            for (var i = 0; i <= steps; i++)
            {
                var a = Mathf.Lerp(a0, a1, i / (float)steps) * Mathf.Deg2Rad;
                var x = Mathf.RoundToInt(cx + Mathf.Cos(a) * r); var y = Mathf.RoundToInt(cy + Mathf.Sin(a) * r);
                if (thick <= 1) SPoint(p, x, y, c); else SCircle(p, x, y, Mathf.Max(1, thick / 2), c);
            }
        }

        static void WArcGrad(Color32[] p, float cx, float cy, float r, float a0, float a1, int thick, Color32[] cols)
        {
            var steps = Mathf.Max(24, Mathf.RoundToInt(Mathf.Abs(a1 - a0) * 1.4f));
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                var a = Mathf.Lerp(a0, a1, t) * Mathf.Deg2Rad;
                var x = Mathf.RoundToInt(cx + Mathf.Cos(a) * r); var y = Mathf.RoundToInt(cy + Mathf.Sin(a) * r);
                var c = cols[Mathf.Clamp(Mathf.FloorToInt(t * cols.Length), 0, cols.Length - 1)];
                if (thick <= 1) SPoint(p, x, y, c); else SCircle(p, x, y, Mathf.Max(1, thick / 2), c);
                if (i % 3 == 0) SPoint(p, x + Mathf.RoundToInt(Mathf.Cos(a) * 1.1f), y + Mathf.RoundToInt(Mathf.Sin(a) * 1.1f), Color.white);
            }
        }

        static void WStar(Color32[] p, int cx, int cy, int r, Color32 c)
        {
            SRect(p, cx - r, cy, r * 2 + 1, 1, c); SRect(p, cx, cy - r, 1, r * 2 + 1, c);
            for (var i = 1; i <= Mathf.Max(1, r - 2); i++) { SPoint(p, cx - i, cy - i, c); SPoint(p, cx + i, cy - i, c); SPoint(p, cx - i, cy + i, c); SPoint(p, cx + i, cy + i, c); }
            SCircle(p, cx, cy, 1, Color.white);
        }

        /// <summary>与霜绯同款的鹅蛋脸：逐像素明暗、腮红、鼻梁与唇形。</summary>
        static void WWFace(Color32[] px, Color32 skin, Color32 skinHi, Color32 skinSh, Color32 blush)
        {
            for (var y = 79; y <= 102; y++)
            {
                var t = (y - 79) / 23f;
                var half = t < 0.42f ? 5.2f + 7.6f * Mathf.Sin((t / 0.42f) * Mathf.PI * 0.5f) : 12.8f - 0.6f * (t - 0.42f) / 0.58f;
                var l = Mathf.RoundToInt(48 - half); var r = Mathf.RoundToInt(48 + half);
                for (var x = l; x <= r; x++)
                {
                    var c = skin;
                    if (x <= l + 1) c = PMix(skin, skinSh, 0.68f);
                    else if (x == l + 2 && y < 88) c = PMix(skin, skinSh, 0.30f);
                    else if (x >= r - 1) c = PMix(skin, skinHi, 0.45f);
                    if (y <= 81) c = PMix(c, skinSh, 0.22f);
                    SPoint(px, x, y, c);
                }
            }
            for (var x = 36; x <= 40; x++) { SPoint(px, x, 84, PMix(skin, blush, 0.40f)); if (x >= 37 && x <= 39) SPoint(px, x, 85, PMix(skin, blush, 0.28f)); }
            for (var x = 56; x <= 60; x++) { SPoint(px, x, 84, PMix(skin, blush, 0.35f)); if (x >= 57 && x <= 59) SPoint(px, x, 85, PMix(skin, blush, 0.25f)); }
            SLine(px, 48, 87, 48, 83, 1, PMix(skin, skinSh, 0.62f)); SPoint(px, 49, 83, skinHi); SPoint(px, 47, 82, skinSh);
            SRect(px, 45, 82, 7, 1, new Color32(0xB5, 0x5E, 0x6E, 255));
            SPoint(px, 45, 81, new Color32(0x87, 0x3D, 0x4E, 255)); SPoint(px, 51, 81, new Color32(0x87, 0x3D, 0x4E, 255));
            SRect(px, 46, 81, 5, 1, new Color32(0xE8, 0x9E, 0xA8, 255));
            SPoint(px, 47, 81, new Color32(0xF7, 0xC3, 0xC8, 255)); SPoint(px, 48, 81, new Color32(0xF7, 0xC3, 0xC8, 255)); SPoint(px, 49, 81, new Color32(0xF7, 0xC3, 0xC8, 255));
            SPoint(px, 47, 82, new Color32(0x91, 0x45, 0x56, 255)); SPoint(px, 48, 82, new Color32(0x78, 0x30, 0x42, 255)); SPoint(px, 49, 82, new Color32(0x91, 0x45, 0x56, 255));
            SPoint(px, 47, 80, new Color32(0xDA, 0x94, 0x9E, 255)); SPoint(px, 48, 80, new Color32(0xDA, 0x94, 0x9E, 255)); SPoint(px, 49, 80, new Color32(0xDA, 0x94, 0x9E, 255));
        }

        /// <summary>与霜绯同款眼睛：11×7 眼白 + 渐变虹膜 + 瞳 + 双高光 + 上挑粗眼线 + 下睫毛；右眼可眨。</summary>
        static void WWEyes(Color32[] p, bool wink, Color32 irisRim, Color32 irisDeep, Color32 iris, Color32 irisLight, Color32 pupil,
            Color32 lash, Color32 lower, Color32 shadow, bool slit)
        {
            var eyeWhite = new Color32(0xFF, 0xF8, 0xF5, 255);
            // 左眼
            SRound(p, 36, 86, 11, 7, 2, eyeWhite);
            SRect(p, 39, 92, 5, 1, irisRim);
            SRect(p, 38, 88, 6, 4, iris);
            SRect(p, 38, 87, 6, 1, irisDeep);
            SRect(p, 39, 86, 4, 1, irisLight);
            SRect(p, 39, 91, 4, 1, irisDeep);
            if (slit) SRect(p, 41, 87, 1, 6, pupil); else SRect(p, 41, 88, 2, 3, pupil);
            SRect(p, 39, 88, 1, 2, Color.white); SPoint(p, 42, 90, eyeWhite);
            SPoint(p, 43, 88, irisRim); SPoint(p, 38, 90, irisRim);
            SRect(p, 36, 93, 12, 1, lash); SPoint(p, 35, 94, lash); SPoint(p, 34, 95, lash);
            SPoint(p, 34, 93, lash); SPoint(p, 33, 94, lash); SPoint(p, 46, 93, lash); SPoint(p, 47, 94, lash);
            SRect(p, 39, 85, 3, 1, lower); SPoint(p, 42, 85, shadow); SPoint(p, 37, 86, lash);
            SPoint(p, 36, 87, eyeWhite); SPoint(p, 44, 88, eyeWhite); SPoint(p, 44, 91, eyeWhite);

            if (wink)
            {
                SLine(p, 51, 88, 54, 90, 2, lash); SLine(p, 54, 90, 59, 90, 2, lash);
                SLine(p, 59, 90, 63, 88, 2, lash); SPoint(p, 64, 89, lash); SPoint(p, 65, 90, lash);
                SPoint(p, 52, 91, lash); SPoint(p, 50, 89, lash);
                SPoint(p, 55, 87, lower); SPoint(p, 57, 87, lower); SPoint(p, 59, 87, shadow);
                SPoint(p, 53, 87, eyeWhite); SPoint(p, 61, 91, eyeWhite);
            }
            else
            {
                SRound(p, 51, 86, 11, 7, 2, eyeWhite);
                SRect(p, 54, 92, 5, 1, irisRim);
                SRect(p, 53, 88, 6, 4, iris);
                SRect(p, 53, 87, 6, 1, irisDeep);
                SRect(p, 54, 86, 4, 1, irisLight);
                SRect(p, 54, 91, 4, 1, irisDeep);
                if (slit) SRect(p, 55, 87, 1, 6, pupil); else SRect(p, 55, 88, 2, 3, pupil);
                SRect(p, 54, 88, 1, 2, Color.white); SPoint(p, 57, 90, eyeWhite);
                SPoint(p, 58, 88, irisRim); SPoint(p, 53, 90, irisRim);
                SRect(p, 50, 93, 12, 1, lash); SPoint(p, 62, 94, lash); SPoint(p, 63, 95, lash);
                SPoint(p, 62, 93, lash); SPoint(p, 64, 94, lash); SPoint(p, 49, 93, lash); SPoint(p, 48, 94, lash);
                SRect(p, 54, 85, 3, 1, lower); SPoint(p, 53, 85, shadow); SPoint(p, 61, 86, lash);
                SPoint(p, 52, 88, eyeWhite); SPoint(p, 60, 90, eyeWhite); SPoint(p, 60, 92, eyeWhite);
            }
        }

        /// <summary>双腿：逐像素三段明暗（暗边/本体/亮边），带膝与小腿肚起伏；上半截与下半截可分色（肤色大腿 + 袜）。</summary>
        static void WWLeg(Color32[] px, float hipX, float footX, int y0, int y1, int splitY, Color32 upper, Color32 upperSh, Color32 upperHi,
            Color32 lowerC, Color32 lowerSh, Color32 lowerHi, int dx, int lift, float widthBias)
        {
            for (var y = y0; y <= y1; y++)
            {
                var t = Mathf.Clamp01((y - y0) / (float)(y1 - y0));
                var cx = Mathf.Lerp(footX, hipX, t) + dx * (1f - t);
                var half = 2.35f + 2.25f * t + 0.5f * Mathf.Sin(t * Mathf.PI) + widthBias;
                var l = Mathf.RoundToInt(cx - half); var r = Mathf.RoundToInt(cx + half);
                for (var x = l; x <= r; x++)
                {
                    var c = y >= splitY ? upper : lowerC;
                    if (x <= l + 1) c = y >= splitY ? upperSh : lowerSh;
                    else if (x >= r - 1) c = y >= splitY ? upperHi : lowerHi;
                    SPoint(px, x, y + lift, c);
                }
                if (y % 6 == 0) SPoint(px, l + 2, y + lift, PMix(upperSh, upper, 0.55f));
            }
        }

        static void WWChain(Color32[] px, int[] xs, int[] ys, int[] rs, Color32 body, Color32 hi, Color32 sh)
        {
            for (var i = 0; i < xs.Length; i++) SCircle(px, xs[i], ys[i], rs[i], body);
            for (var i = 0; i < xs.Length; i++) if (rs[i] > 3) SCircle(px, xs[i] - 1, ys[i] + 2, rs[i] - 2, hi);
            for (var i = 2; i < xs.Length; i++) if (rs[i] > 3) SCircle(px, xs[i] + 2, ys[i] - 2, Mathf.Max(1, rs[i] - 2), sh);
        }

        // ============================================================ 琳奈 · 折光溢彩
        static Color32[] WWLinCore(int walk, int air, bool wink, int sig)
        {
            var px = Fill(SW, SH, new Color32(0, 0, 0, 0));
            var skin = new Color32(0xFB, 0xE7, 0xE1, 255); var skinHi = new Color32(0xFF, 0xF4, 0xEF, 255);
            var skinSh = new Color32(0xDF, 0xBD, 0xBB, 255); var blush = new Color32(0xF3, 0xB7, 0xBC, 255);
            var hair = new Color32(0xE8, 0xCA, 0xBB, 255); var hairHi = new Color32(0xFF, 0xF3, 0xE6, 255);
            var hairSh = new Color32(0xC1, 0x9A, 0x90, 255); var hairDeep = new Color32(0x8F, 0x6B, 0x65, 255);
            var white = new Color32(0xFC, 0xF9, 0xFC, 255); var clothSh = new Color32(0xCE, 0xD5, 0xE6, 255); var clothDeep = new Color32(0x96, 0xA1, 0xBC, 255);
            var black = new Color32(0x22, 0x1A, 0x25, 255); var blackHi = new Color32(0x47, 0x3E, 0x4C, 255); var blackSh = new Color32(0x12, 0x0E, 0x17, 255);
            var aqua = new Color32(0x55, 0xDE, 0xD4, 255); var aquaHi = new Color32(0xB5, 0xFF, 0xF0, 255); var aquaSh = new Color32(0x26, 0x8E, 0x9E, 255);
            var pink = new Color32(0xFF, 0x8E, 0xC8, 255); var pinkHi = new Color32(0xFF, 0xD3, 0xEA, 255);
            var gold = new Color32(0xE7, 0xBD, 0x6E, 255); var goldHi = new Color32(0xFF, 0xEC, 0xB3, 255); var goldSh = new Color32(0x9B, 0x70, 0x35, 255);
            int dxL, dxR, dyL, dyR; PMotion(walk, air, out dxL, out dxR, out dyL, out dyR);

            // 1) 后发与侧高马尾（画面右）
            SEllipse(px, 48, 93, 16.5f, 14.5f, hair);
            int[] tailX = { 57, 62, 68, 74, 80, 85, 88, 88, 85, 80, 75, 71, 68 };
            int[] tailY = { 106, 108, 107, 104, 99, 93, 86, 78, 71, 65, 60, 56, 53 };
            int[] tailR = { 6, 7, 8, 8, 8, 8, 7, 7, 6, 5, 4, 3, 2 };
            WWChain(px, tailX, tailY, tailR, hair, hairHi, hairSh);
            SLine(px, 60, 108, 74, 104, 2, hairHi); SLine(px, 74, 104, 86, 90, 2, hairHi);
            SLine(px, 66, 108, 82, 96, 1, hairSh); SLine(px, 84, 86, 87, 70, 2, hairSh);
            // 发束黑色飘带 + 青环
            SLine(px, 58, 108, 70, 112, 3, black); SLine(px, 59, 109, 69, 113, 1, blackHi);
            SLine(px, 60, 106, 74, 106, 2, black); SLine(px, 74, 106, 84, 100, 2, blackSh);
            SCircle(px, 59, 107, 3, aqua); SCircle(px, 59, 107, 1, aquaHi); SPoint(px, 60, 108, aquaSh);
            int[] lbX = { 35, 32, 29, 27, 26, 25, 24, 23 };
            int[] lbY = { 95, 90, 85, 79, 73, 67, 61, 55 };
            int[] lbR = { 6, 6, 5, 5, 4, 4, 3, 2 };
            WWChain(px, lbX, lbY, lbR, hair, hairHi, hairSh);
            SLine(px, 33, 100, 24, 68, 1, hairSh); SLine(px, 34, 96, 27, 72, 1, hairHi);
            // 薄荷色内层发丝
            SLine(px, 32, 99, 22, 76, 1, new Color32(0xA8, 0xE5, 0xD5, 255)); SLine(px, 22, 76, 20, 62, 1, new Color32(0xD5, 0xFF, 0xEC, 255));

            // 2) 双腿：肤色大腿 + 黑色过膝袜 + 厚底靴
            WWLeg(px, 41.5f, 39.5f, 22, 57, 41, skin, skinSh, PMix(skin, skinHi, 0.6f), black, blackHi, blackSh, dxL, dyL, 0f);
            WWLeg(px, 54.5f, 56.5f, 22, 57, 41, skin, skinSh, PMix(skin, skinHi, 0.6f), black, blackHi, blackSh, dxR, dyR, 0f);
            for (var side = 0; side < 2; side++)
            {
                var dx = side == 0 ? dxL : dxR; var lift = side == 0 ? dyL : dyR; var fx = side == 0 ? 39 : 56;
                // 袜口蕾丝与腿环
                SRect(px, fx - 4 + dx, 40 + lift, 9, 1, blackSh); SRect(px, fx - 4 + dx, 41 + lift, 9, 1, black);
                SPoint(px, fx - 3 + dx, 42 + lift, blackHi); SPoint(px, fx + dx, 42 + lift, blackHi); SPoint(px, fx + 3 + dx, 42 + lift, blackHi);
                // 厚底靴
                SRound(px, fx - 5 + dx, 3 + lift, 11, 21, 3, black);
                for (var y = 6; y <= 18; y++) SPoint(px, fx + 2 + dx, y + lift, blackHi);
                SRect(px, fx - 4 + dx, 20 + lift, 9, 2, gold); SRect(px, fx - 4 + dx, 22 + lift, 9, 1, goldSh);
                SRect(px, fx - 5 + dx, 3 + lift, 11, 2, blackSh); SLine(px, fx - 4 + dx, 5 + lift, fx + 4 + dx, 5 + lift, 1, blackHi);
                SCircle(px, fx - 1 + dx, 12 + lift, 2, aqua); SCircle(px, fx - 1 + dx, 12 + lift, 1, aquaHi);
                if (side == 0) { SRect(px, 36 + dx, 33 + lift, 9, 2, black); SRect(px, 37 + dx, 34 + lift, 3, 1, gold); }
                else { WStar(px, fx - 2 + dx, 27 + lift, 2, pink); }
            }

            // 3) 黑色百褶短裙
            for (var y = 44; y <= 59; y++)
            {
                var t = Mathf.Clamp01((59 - y) / 15f);
                var l = Mathf.RoundToInt(36f - 13f * Mathf.Pow(t, 1.1f)); var r = Mathf.RoundToInt(61f + 14f * Mathf.Pow(t, 1.05f));
                for (var x = l; x <= r; x++)
                {
                    var col = black;
                    var wave = Mathf.Sin((x - l) * 0.85f + y * 0.12f);
                    if (wave > 0.55f) col = blackHi; else if (wave < -0.55f) col = blackSh;
                    if (x <= l) col = blackSh;
                    if (x >= r) col = PMix(black, blackHi, 0.5f);
                    if (y <= 45) col = blackSh;
                    SPoint(px, x, y, col);
                }
            }
            for (var i = 0; i < 13; i++) SPoint(px, 25 + i * 4, 45, i % 2 == 0 ? clothSh : gold);
            SRect(px, 37, 58, 22, 3, blackSh); SRect(px, 38, 59, 20, 1, blackHi);
            SRect(px, 41, 57, 5, 4, gold); SRect(px, 42, 58, 3, 2, aquaHi); SPoint(px, 43, 59, aqua);
            SLine(px, 34, 57, 30, 50, 2, black); SLine(px, 35, 57, 31, 51, 1, blackHi);

            // 4) 颈部、虹彩针织上衣、白色短夹克
            SRect(px, 44, 75, 9, 6, skin); SRect(px, 44, 75, 2, 6, skinSh); SRect(px, 51, 75, 2, 6, skinHi);
            SRect(px, 43, 77, 11, 2, black); SRect(px, 45, 77, 4, 1, clothSh); SPoint(px, 46, 78, aquaHi);
            for (var y = 60; y <= 76; y++)
                for (var x = 39; x <= 57; x++)
                {
                    var half = Mathf.Lerp(6.2f, 9.6f, (y - 60) / 16f);
                    if (Mathf.Abs(x - 48) > half) continue;
                    var idx = ((x - 39) * 2 + y) % 12;
                    Color32 c;
                    if (idx < 2) c = aquaHi; else if (idx < 4) c = aqua; else if (idx < 6) c = WC(0x79B5F4);
                    else if (idx < 8) c = WC(0xA59AFF); else if (idx < 10) c = pink; else c = WC(0xFFD47D);
                    SPoint(px, x, y, c);
                }
            SEllipse(px, 36, 73, 8.5f, 6.5f, white); SEllipse(px, 60, 73, 8.5f, 6.5f, white);
            for (var y = 62; y <= 78; y++)
            {
                var t = (y - 62) / 16f;
                var ll = Mathf.RoundToInt(Mathf.Lerp(33f, 28f, t)); var lr = Mathf.RoundToInt(Mathf.Lerp(42f, 40f, t));
                for (var x = ll; x <= lr; x++)
                {
                    var c = white;
                    if (x == ll || x == ll + 1) c = clothSh;
                    if (x == lr) c = clothDeep;
                    if (Mathf.Sin(x * 0.9f + y * 0.2f) > 0.6f) c = PMix(white, clothSh, 0.42f);
                    SPoint(px, x, y, c);
                }
                var rl = Mathf.RoundToInt(Mathf.Lerp(54f, 56f, t)); var rr = Mathf.RoundToInt(Mathf.Lerp(63f, 68f, t));
                for (var x = rl; x <= rr; x++)
                {
                    var c = white;
                    if (x == rr || x == rr - 1) c = clothSh;
                    if (x == rl) c = clothDeep;
                    if (Mathf.Sin(x * 0.9f - y * 0.2f) > 0.6f) c = PMix(white, clothSh, 0.42f);
                    SPoint(px, x, y, c);
                }
            }
            SLine(px, 37, 78, 44, 75, 1, clothSh); SLine(px, 59, 78, 52, 75, 1, clothSh);
            // 胸前黑色背带与金属拉链
            SLine(px, 33, 62, 45, 76, 2, black); SLine(px, 34, 63, 44, 75, 1, blackHi);
            SLine(px, 63, 62, 51, 76, 2, black); SLine(px, 62, 63, 52, 75, 1, blackHi);
            for (var i = 0; i < 5; i++) { SRect(px, 47, 62 + i * 3, 3, 1, clothSh); SPoint(px, 48, 62 + i * 3, white); }
            // 腰间青色束带与星扣
            SRect(px, 38, 58, 21, 3, black); SRect(px, 39, 60, 19, 1, blackHi);
            SCircle(px, 43, 59, 2, aqua); SCircle(px, 43, 59, 1, aquaHi);
            SRect(px, 55, 58, 4, 3, clothSh); SRect(px, 56, 59, 2, 1, black);
            // 左侧薄荷色飘带
            SLine(px, 37, 58, 28, 55, 3, WC(0x8EF3C9)); SLine(px, 28, 55, 20, 51, 3, WC(0x8EF3C9));
            SLine(px, 37, 58, 29, 56, 1, WC(0xD5FFE3)); SLine(px, 24, 54, 22, 50, 1, WC(0x339E82));

            // 5) 双臂与「溢彩荧辉」
            int handX, handY, bx0, by0, bx1, by1;
            if (sig == 1) { handX = 74; handY = 72; bx0 = 72; by0 = 74; bx1 = 88; by1 = 88; }
            else if (sig == 2) { handX = 76; handY = 66; bx0 = 74; by0 = 68; bx1 = 90; by1 = 62; }
            else if (sig == 3) { handX = 73; handY = 62; bx0 = 71; by0 = 64; bx1 = 86; by1 = 52; }
            else { handX = 74; handY = 66; bx0 = 72; by0 = 68; bx1 = 89; by1 = 74; }
            // 左臂垂下叉腰
            SLine(px, 32, 73, 27, 62, 6, clothSh); SLine(px, 32, 73, 27, 62, 4, white); SLine(px, 30, 72, 26, 63, 1, clothDeep);
            SCircle(px, 26, 59, 3, skin); SCircle(px, 25, 59, 2, skinHi); SPoint(px, 25, 58, pink);
            SRect(px, 24, 62, 6, 2, gold); SPoint(px, 25, 63, goldHi);
            // 右臂伸向枪
            SLine(px, 64, 73, handX - 1, handY + 1, 6, clothSh); SLine(px, 64, 73, handX - 1, handY + 1, 4, white);
            SLine(px, 65, 74, handX - 1, handY + 2, 1, clothDeep);
            // 枪：握把
            SLine(px, handX, handY, handX - 2, handY - 8, 4, black); SLine(px, handX, handY, handX - 2, handY - 8, 2, blackHi);
            // 枪身（白）+ 青色能量腔 + 深色内条
            SLine(px, bx0, by0, bx1, by1, 7, clothDeep);
            SLine(px, bx0, by0, bx1, by1, 5, white);
            SLine(px, Mathf.RoundToInt(Mathf.Lerp(bx0, bx1, 0.2f)), Mathf.RoundToInt(Mathf.Lerp(by0, by1, 0.2f)), Mathf.RoundToInt(Mathf.Lerp(bx0, bx1, 0.9f)), Mathf.RoundToInt(Mathf.Lerp(by0, by1, 0.9f)), 3, aqua);
            SLine(px, Mathf.RoundToInt(Mathf.Lerp(bx0, bx1, 0.3f)), Mathf.RoundToInt(Mathf.Lerp(by0, by1, 0.3f)), Mathf.RoundToInt(Mathf.Lerp(bx0, bx1, 0.8f)), Mathf.RoundToInt(Mathf.Lerp(by0, by1, 0.8f)), 1, WC(0x1A5B69));
            SLine(px, Mathf.RoundToInt(Mathf.Lerp(bx0, bx1, 0.25f)), Mathf.RoundToInt(Mathf.Lerp(by0, by1, 0.25f)) + 1, Mathf.RoundToInt(Mathf.Lerp(bx0, bx1, 0.75f)), Mathf.RoundToInt(Mathf.Lerp(by0, by1, 0.75f)) + 1, 1, aquaHi);
            // 枪口粉光与侧环
            SCircle(px, bx1, by1, 2, pink); SCircle(px, bx1, by1, 1, pinkHi); SPoint(px, bx1 + 1, by1, Color.white);
            var mx = Mathf.RoundToInt(Mathf.Lerp(bx0, bx1, 0.35f)); var my = Mathf.RoundToInt(Mathf.Lerp(by0, by1, 0.35f));
            SCircle(px, mx, my, 3, gold); SCircle(px, mx, my, 2, aquaHi); SPoint(px, mx, my, Color.white);
            // 枪尾三片白色光翼
            var dxw = bx0 - bx1; var dyw = by0 - by1; var wl = Mathf.Sqrt(dxw * dxw + dyw * dyw);
            if (wl > 0.01f)
            {
                var ux = dxw / wl; var uy = dyw / wl;
                for (var k = -1; k <= 1; k++)
                {
                    var ax = bx0 + ux * 2f - uy * k * 3f; var ay = by0 + uy * 2f + ux * k * 3f;
                    var ex = ax + ux * 9f - uy * k * 4f; var ey = ay + uy * 9f + ux * k * 4f;
                    SLine(px, Mathf.RoundToInt(ax), Mathf.RoundToInt(ay), Mathf.RoundToInt(ex), Mathf.RoundToInt(ey), 2, white);
                    SLine(px, Mathf.RoundToInt(ax), Mathf.RoundToInt(ay), Mathf.RoundToInt(ex), Mathf.RoundToInt(ey), 1, aquaHi);
                }
            }
            SCircle(px, handX, handY, 3, skin); SCircle(px, handX - 1, handY + 1, 2, skinHi); SPoint(px, handX - 2, handY + 1, pink);

            // 6) 脸、刘海、泡泡糖、异色瞳
            WWFace(px, skin, skinHi, skinSh, blush);
            // 侧鬓
            SLine(px, 33, 101, 30, 86, 3, hair); SLine(px, 30, 86, 32, 75, 3, hair);
            SLine(px, 32, 100, 30, 88, 1, hairHi); SLine(px, 29, 87, 30, 79, 1, hairSh);
            SLine(px, 63, 101, 65, 86, 3, hair); SLine(px, 65, 86, 64, 75, 3, hair);
            SLine(px, 64, 100, 65, 89, 1, hairHi); SLine(px, 65, 86, 64, 80, 1, hairSh);
            // 头顶发冠
            SEllipse(px, 48, 100.5f, 17.5f, 9.2f, hair);
            // 斜分刘海（多片尖发，不遮眼）
            SRound(px, 35, 98, 12, 7, 2, hair); SRound(px, 51, 98, 12, 7, 2, hair);
            SLine(px, 38, 99, 41, 95, 2, hair); SLine(px, 42, 99, 45, 96, 2, hair);
            SLine(px, 46, 103, 48, 97, 2, hair); SLine(px, 50, 103, 49, 97, 2, hair);
            SLine(px, 53, 99, 55, 96, 2, hair); SLine(px, 57, 99, 59, 95, 2, hair);
            SLine(px, 36, 102, 46, 106, 1, white); SLine(px, 50, 106, 60, 101, 1, white);
            SLine(px, 40, 101, 45, 104, 1, hairHi); SLine(px, 52, 104, 58, 101, 1, hairHi);
            SLine(px, 37, 100, 42, 102, 1, hairSh); SLine(px, 55, 103, 61, 99, 1, hairSh);
            SLine(px, 39, 103, 43, 105, 1, aqua); SLine(px, 55, 104, 58, 102, 1, pink);
            // 右侧发髻 + 骷髅发夹
            SCircle(px, 63, 106, 5, hair); SCircle(px, 62, 107, 3, hairHi); SCircle(px, 64, 105, 3, hairSh);
            SCircle(px, 54, 103, 2, WC(0xF8EEDD)); SPoint(px, 53, 103, hairDeep); SPoint(px, 55, 103, hairDeep); SPoint(px, 54, 102, hairDeep);
            // 青色星形耳坠
            WStar(px, 32, 84, 2, aqua); SPoint(px, 32, 84, aquaHi);
            // 粉色泡泡糖（左嘴角外侧，不遮眼）
            SCircle(px, 38, 81, 4, pink); SCircle(px, 37, 82, 2, pinkHi); SPoint(px, 36, 83, Color.white);
            SPoint(px, 41, 79, WC(0xD75A9A)); SPoint(px, 35, 80, WC(0xD75A9A)); SPoint(px, 38, 77, WC(0xD75A9A));
            // 眉
            var brow = WC(0x8A6C66);
            for (var i = 0; i < 8; i++) { SPoint(px, 37 + i, i < 2 || i > 5 ? 97 : 96, brow); SPoint(px, 59 - i, i < 2 || i > 5 ? 97 : 96, brow); }
            // 异色瞳：左紫右蓝
            WWEyes(px, wink, WC(0x3B2F7A), WC(0x5A46B8), WC(0x8674E6), WC(0xC9B8FF), WC(0x1E1638), WC(0x2A1E28), WC(0xB9858E), WC(0x8E5A6A), false);
            if (!wink)
            {
                // 右眼单独换成蓝色虹膜（异色瞳）
                SRect(px, 54, 92, 5, 1, WC(0x234B7A)); SRect(px, 53, 88, 6, 4, WC(0x62A0EA)); SRect(px, 53, 87, 6, 1, WC(0x3B73B8));
                SRect(px, 54, 86, 4, 1, WC(0xB8DCFF)); SRect(px, 54, 91, 4, 1, WC(0x3B73B8)); SRect(px, 55, 88, 2, 3, WC(0x12233A));
                SRect(px, 54, 88, 1, 2, Color.white); SPoint(px, 58, 88, WC(0x234B7A)); SPoint(px, 53, 90, WC(0x234B7A));
            }
            return px;
        }

        // ============================================================ 心月狐 · 万相照心
        static Color32[] WWFoxCore(int walk, int air, bool wink, int sig)
        {
            var px = Fill(SW, SH, new Color32(0, 0, 0, 0));
            var skin = new Color32(0xFB, 0xE9, 0xE1, 255); var skinHi = new Color32(0xFF, 0xF8, 0xEF, 255);
            var skinSh = new Color32(0xE3, 0xC2, 0xB7, 255); var blush = new Color32(0xF2, 0xB3, 0xAE, 255);
            var hair = new Color32(0xF6, 0xF1, 0xE9, 255); var hairHi = new Color32(0xFF, 0xFF, 0xFF, 255);
            var hairSh = new Color32(0xC7, 0xD6, 0xE3, 255); var hairDeep = new Color32(0x98, 0xAF, 0xC5, 255);
            var white = new Color32(0xFB, 0xFC, 0xFA, 255); var clothSh = new Color32(0xD3, 0xDF, 0xE5, 255); var clothDeep = new Color32(0xA0, 0xB5, 0xC3, 255);
            var red = new Color32(0xB9, 0x23, 0x3C, 255); var redHi = new Color32(0xF3, 0x54, 0x67, 255); var redSh = new Color32(0x69, 0x15, 0x23, 255);
            var black = new Color32(0x25, 0x1E, 0x28, 255); var blackHi = new Color32(0x51, 0x43, 0x54, 255); var blackSh = new Color32(0x12, 0x0D, 0x16, 255);
            var gold = new Color32(0xE5, 0xBC, 0x70, 255); var goldHi = new Color32(0xFF, 0xF2, 0xBF, 255); var goldSh = new Color32(0x9B, 0x6E, 0x35, 255);
            var jade = new Color32(0x72, 0xE5, 0xD8, 255); var jadeHi = new Color32(0xC8, 0xFF, 0xF8, 255);
            int dxL, dxR, dyL, dyR; PMotion(walk, air, out dxL, out dxR, out dyL, out dyR);

            // 1) 后发：银白长发两侧垂落
            SEllipse(px, 48, 93, 16.5f, 14.5f, hair);
            int[] lx = { 35, 31, 28, 26, 24, 22, 21, 20, 19 };
            int[] ly = { 96, 91, 86, 80, 74, 67, 60, 53, 46 };
            int[] lr = { 6, 7, 6, 6, 5, 5, 4, 4, 3 };
            WWChain(px, lx, ly, lr, hair, hairHi, hairSh);
            int[] rx = { 61, 65, 68, 70, 72, 74, 75, 76, 77 };
            int[] ry = { 96, 91, 86, 80, 74, 67, 60, 53, 46 };
            int[] rr2 = { 6, 7, 6, 6, 5, 5, 4, 4, 3 };
            WWChain(px, rx, ry, rr2, hair, hairHi, hairSh);
            SLine(px, 30, 92, 21, 50, 1, hairSh); SLine(px, 66, 92, 75, 50, 1, hairSh);

            // 2) 狐尾：从腰侧向两边展开的四条大尾（金根→雪白→绯红尾尖），画在长发之后、裙身之前
            int[][] tails = {
                new[] { 36, 56, 6 }, new[] { 29, 59, 6 }, new[] { 22, 63, 5 }, new[] { 16, 68, 4 }, new[] { 11, 74, 3 }, new[] { 8, 79, 2 },
                new[] { 36, 53, 5 }, new[] { 28, 50, 5 }, new[] { 21, 47, 4 }, new[] { 15, 45, 3 }, new[] { 11, 44, 2 },
                new[] { 60, 56, 6 }, new[] { 67, 59, 6 }, new[] { 74, 63, 5 }, new[] { 80, 68, 4 }, new[] { 85, 74, 3 }, new[] { 88, 79, 2 },
                new[] { 60, 53, 5 }, new[] { 68, 50, 5 }, new[] { 75, 47, 4 }, new[] { 81, 45, 3 }, new[] { 85, 44, 2 }
            };
            foreach (var tl in tails)
            {
                var x = tl[0]; var y = tl[1]; var r = tl[2];
                var far = x <= 13 || x >= 83;
                var root = x > 30 && x < 66;
                SCircle(px, x, y, r, far ? redHi : (root ? gold : white));
                SCircle(px, x - 1, y + 1, Mathf.Max(1, r - 2), far ? red : (root ? goldHi : hairHi));
                SCircle(px, x + 1, y - 2, Mathf.Max(1, r - 3), far ? redSh : (root ? goldSh : clothSh));
            }
            SLine(px, 33, 58, 12, 78, 1, hairDeep); SLine(px, 63, 58, 84, 78, 1, hairDeep);
            SLine(px, 33, 51, 13, 43, 1, hairDeep); SLine(px, 63, 51, 83, 43, 1, hairDeep);

            // 3) 长裙：左白右红黑，开衩露双腿
            for (var y = 5; y <= 59; y++)
            {
                var t = Mathf.Clamp01((59 - y) / 54f);
                var l = Mathf.RoundToInt(36f - 24f * Mathf.Pow(t, 1.10f)); var r = Mathf.RoundToInt(61f + 27f * Mathf.Pow(t, 1.08f));
                var gapC = 47.5f; var gapHalf = 5.5f + 5.5f * t;
                for (var x = l; x <= r; x++)
                {
                    if (x >= gapC - gapHalf && x <= gapC + gapHalf && y < 52) continue;
                    var rel = (x - l) / Mathf.Max(1f, r - l);
                    var col = x < 48 ? white : red;
                    var wave = Mathf.Sin((x - l) * 0.31f + y * 0.11f);
                    if (x < 48) { if (wave > 0.60f) col = PMix(white, clothSh, 0.5f); else if (wave < -0.52f) col = PMix(white, hairHi, 0.4f); }
                    else { if (wave > 0.60f) col = PMix(red, redHi, 0.46f); else if (wave < -0.52f) col = PMix(red, redSh, 0.54f); if (y < 16) col = PMix(col, black, 0.6f); }
                    if (x <= l) col = x < 48 ? clothDeep : redSh;
                    if (x >= r) col = x < 48 ? clothSh : redHi;
                    if (y <= 6) col = PMix(col, black, 0.5f);
                    SPoint(px, x, y, col);
                }
            }
            // 开衩金边与裙面纹样
            for (var y = 8; y <= 52; y++)
            {
                var t = Mathf.Clamp01((59 - y) / 54f);
                var gc = 47.5f; var gh = 5.5f + 5.5f * t;
                var le = Mathf.CeilToInt(gc + gh) + 1; var re = Mathf.FloorToInt(gc - gh) - 1;
                if (le < 92) { SPoint(px, le, y, gold); SPoint(px, le + 1, y, goldHi); }
                if (re > 2) { SPoint(px, re, y, gold); SPoint(px, re - 1, y, goldSh); }
            }
            SLine(px, 30, 10, 33, 40, 1, redHi); SLine(px, 70, 9, 77, 38, 1, redHi);
            SFlower(px, 27, 22, 5, white, gold, false); SFlower(px, 73, 24, 5, redHi, gold, false);
            SLine(px, 62, 8, 74, 16, 2, goldSh); SLine(px, 24, 12, 15, 28, 2, gold);

            // 4) 双腿：暖肤色 + 白色薄袜 + 金履
            WWLeg(px, 43.5f, 42.5f, 9, 52, 34, skin, skinSh, PMix(skin, skinHi, 0.6f), PMix(skin, white, 0.55f), white, PMix(skin, white, 0.8f), dxL, dyL, 0f);
            WWLeg(px, 52.5f, 54.0f, 9, 52, 34, skin, skinSh, PMix(skin, skinHi, 0.6f), PMix(skin, white, 0.55f), white, PMix(skin, white, 0.8f), dxR, dyR, 0f);
            for (var side = 0; side < 2; side++)
            {
                var dx = side == 0 ? dxL : dxR; var lift = side == 0 ? dyL : dyR; var fx = side == 0 ? 42 : 54;
                SRect(px, fx - 4 + dx, 20 + lift, 9, 1, gold); SPoint(px, fx - 3 + dx, 21 + lift, jade); SPoint(px, fx + 2 + dx, 21 + lift, redHi);
                SRound(px, fx - 5 + dx, 3 + lift, 11, 9, 2, gold);
                SLine(px, fx - 4 + dx, 10 + lift, fx + 4 + dx, 10 + lift, 1, goldHi);
                SLine(px, fx - 3 + dx, 6 + lift, fx + 3 + dx, 4 + lift, 1, goldSh);
                SPoint(px, fx + dx, 7 + lift, redHi);
                SRect(px, fx - 5 + dx, 3 + lift, 11, 2, goldSh);
            }

            // 5) 上身：黑色束腰、红色腰结与玉扣、露肩
            SRect(px, 44, 75, 9, 6, skin); SRect(px, 44, 75, 2, 6, skinSh); SRect(px, 51, 75, 2, 6, skinHi);
            SEllipse(px, 38, 74, 6, 4, skin); SEllipse(px, 58, 74, 6, 4, skin);
            for (var y = 58; y <= 73; y++)
                for (var x = 36; x <= 60; x++)
                {
                    var half = Mathf.Lerp(9.0f, 11.5f, (y - 58) / 15f);
                    if (Mathf.Abs(x - 48) > half) continue;
                    var c = black;
                    if (Mathf.Sin(x * 0.8f + y * 0.15f) > 0.55f) c = blackHi;
                    if (x <= 37 || x >= 59) c = blackSh;
                    SPoint(px, x, y, c);
                }
            SRect(px, 37, 70, 22, 1, gold); SRect(px, 38, 69, 20, 1, goldHi);
            SRect(px, 38, 58, 20, 2, gold); SRect(px, 39, 59, 18, 1, goldSh);
            // 胸前红结 + 蓝玉
            WPoly(px, new[] { 48, 39, 41, 48, 55, 57 }, new[] { 66, 70, 61, 63, 61, 70 }, red);
            WPoly(px, new[] { 48, 41, 43, 48, 53, 55 }, new[] { 69, 68, 63, 62, 63, 68 }, redHi);
            SCircle(px, 48, 66, 3, gold); SCircle(px, 48, 66, 2, jade); SPoint(px, 47, 67, jadeHi); SPoint(px, 48, 65, Color.white);
            SLine(px, 48, 62, 48, 58, 2, red); SPoint(px, 47, 60, redHi);
            // 颈圈与项坠
            SRect(px, 43, 77, 11, 2, redSh); SRect(px, 44, 78, 9, 1, gold);
            SCircle(px, 48, 76, 1, jade); SPoint(px, 48, 76, jadeHi);

            // 6) 双臂：左手抚胸，右臂托起玉阙
            SLine(px, 36, 73, 41, 65, 5, skinSh); SLine(px, 36, 73, 41, 65, 3, skin);
            SCircle(px, 43, 64, 3, skin); SCircle(px, 42, 65, 2, skinHi);
            SPoint(px, 45, 65, skinSh); SPoint(px, 46, 64, skinSh); SPoint(px, 45, 63, redHi);
            SRect(px, 38, 67, 3, 2, gold);
            var rx0 = 60; var ry0 = 73; var rhx = sig == 1 ? 68 : 67; var rhy = sig == 1 ? 78 : 74;
            SLine(px, rx0, ry0, rhx, rhy, 5, skinSh); SLine(px, rx0, ry0, rhx, rhy, 3, skin);
            SCircle(px, rhx + 1, rhy + 1, 3, skin); SCircle(px, rhx, rhy + 2, 2, skinHi);
            // 左肩红白飘袖
            WPoly(px, new[] { 36, 30, 24, 22, 26, 33 }, new[] { 74, 72, 64, 58, 66, 70 }, white);
            WPoly(px, new[] { 30, 24, 22, 26 }, new[] { 70, 64, 58, 62 }, red);
            SLine(px, 35, 73, 25, 60, 1, gold); SLine(px, 31, 70, 24, 62, 1, redHi);

            // 7) 玉阙玄华：红金莲焰环 + 玉阙
            var cx = rhx + 8; var cy = rhy + 9;
            SEllipse(px, cx, cy, 11, 11, new Color32(0xFF, 0xE7, 0xA0, 60));
            for (var k = 0; k < 12; k++)
            {
                var a = (k * 30f) * Mathf.Deg2Rad;
                var tipx = cx + Mathf.Cos(a) * 12f; var tipy = cy + Mathf.Sin(a) * 12f;
                var lx2 = cx + Mathf.Cos(a - 0.27f) * 7f; var ly2 = cy + Mathf.Sin(a - 0.27f) * 7f;
                var rx3 = cx + Mathf.Cos(a + 0.27f) * 7f; var ry3 = cy + Mathf.Sin(a + 0.27f) * 7f;
                WPoly(px, new[] { Mathf.RoundToInt(lx2), Mathf.RoundToInt(tipx), Mathf.RoundToInt(rx3) },
                    new[] { Mathf.RoundToInt(ly2), Mathf.RoundToInt(tipy), Mathf.RoundToInt(ry3) }, k % 3 == 0 ? redHi : red);
                if (k % 2 == 0) SLine(px, Mathf.RoundToInt(lx2), Mathf.RoundToInt(ly2), Mathf.RoundToInt(tipx), Mathf.RoundToInt(tipy), 1, goldHi);
            }
            SCircle(px, cx, cy, 8, redSh);
            WRing(px, cx, cy, 8, 2, gold); WRing(px, cx, cy, 6, 1, goldHi);
            SRect(px, cx - 3, cy - 2, 7, 5, gold); SRect(px, cx - 1, cy + 1, 3, 3, goldHi);
            SRect(px, cx - 4, cy - 1, 9, 1, redSh); SPoint(px, cx, cy + 4, goldHi);
            SCircle(px, cx, cy - 1, 2, jade); SPoint(px, cx - 1, cy, jadeHi); SPoint(px, cx, cy - 1, Color.white);
            for (var k = 0; k < 4; k++) { var a = (k * 90f + 45f) * Mathf.Deg2Rad; SCircle(px, Mathf.RoundToInt(cx + Mathf.Cos(a) * 5f), Mathf.RoundToInt(cy + Mathf.Sin(a) * 5f), 1, jadeHi); }

            // 8) 脸、银白刘海、狐耳、额印
            WWFace(px, skin, skinHi, skinSh, blush);
            SLine(px, 33, 101, 30, 86, 3, hair); SLine(px, 30, 86, 31, 74, 3, hair);
            SLine(px, 32, 100, 30, 88, 1, hairHi); SLine(px, 29, 87, 30, 79, 1, hairSh);
            SLine(px, 63, 101, 65, 86, 3, hair); SLine(px, 65, 86, 64, 74, 3, hair);
            SLine(px, 64, 100, 65, 89, 1, hairHi); SLine(px, 65, 86, 64, 80, 1, hairSh);
            SEllipse(px, 48, 100.5f, 17.5f, 9.2f, hair);
            // 中分刘海
            SRound(px, 35, 98, 12, 7, 2, hair); SRound(px, 51, 98, 12, 7, 2, hair);
            SLine(px, 38, 99, 40, 95, 2, hair); SLine(px, 43, 99, 45, 96, 2, hair);
            SLine(px, 52, 99, 51, 96, 2, hair); SLine(px, 57, 99, 55, 95, 2, hair);
            SLine(px, 47, 102, 47, 97, 2, hair); SLine(px, 49, 102, 49, 97, 2, hair);
            SLine(px, 36, 102, 46, 106, 1, white); SLine(px, 50, 106, 60, 101, 1, white);
            SLine(px, 40, 101, 45, 104, 1, hairHi); SLine(px, 52, 104, 58, 101, 1, hairHi);
            SLine(px, 37, 100, 42, 102, 1, hairSh); SLine(px, 55, 103, 61, 99, 1, hairSh);
            // 额心赤印
            SLine(px, 48, 99, 48, 96, 2, red); SPoint(px, 47, 97, redHi); SPoint(px, 49, 97, redHi); SPoint(px, 48, 100, goldHi);
            // 狐耳（大三角、黑尖、红内）
            WPoly(px, new[] { 29, 26, 27, 30, 34, 38 }, new[] { 102, 110, 118, 119, 112, 104 }, hair);
            WPoly(px, new[] { 26, 27, 30, 31 }, new[] { 118, 119, 112, 113 }, blackSh);
            WPoly(px, new[] { 31, 30, 33, 36 }, new[] { 104, 110, 114, 106 }, red);
            SLine(px, 27, 116, 29, 108, 1, hairHi); SLine(px, 30, 102, 37, 104, 1, gold);
            WPoly(px, new[] { 67, 70, 69, 66, 62, 58 }, new[] { 102, 110, 118, 119, 112, 104 }, hair);
            WPoly(px, new[] { 70, 69, 66, 65 }, new[] { 118, 119, 112, 113 }, blackSh);
            WPoly(px, new[] { 65, 66, 63, 60 }, new[] { 104, 110, 114, 106 }, red);
            SLine(px, 69, 116, 67, 108, 1, hairHi); SLine(px, 66, 102, 59, 104, 1, gold);
            // 侧髻与金饰、耳坠
            SCircle(px, 33, 104, 4, hair); SCircle(px, 32, 105, 2, hairHi); SCircle(px, 34, 103, 2, hairSh);
            SFlower(px, 37, 104, 3, goldHi, red, false);
            SLine(px, 34, 90, 33, 84, 1, gold); SCircle(px, 33, 83, 1, jade); SPoint(px, 33, 82, redHi);
            SLine(px, 62, 90, 63, 84, 1, gold); SCircle(px, 63, 83, 1, jade); SPoint(px, 63, 82, redHi);
            // 眉（朱红细挑）
            var brow = WC(0xB45A62);
            for (var i = 0; i < 8; i++) { SPoint(px, 37 + i, i < 2 || i > 5 ? 97 : 96, brow); SPoint(px, 59 - i, i < 2 || i > 5 ? 97 : 96, brow); }
            // 红金竖瞳
            WWEyes(px, wink, WC(0x6B0F1C), WC(0xA81E2E), WC(0xE0454F), WC(0xFFC46B), WC(0x2A0810), WC(0x4A2830), WC(0xC9838A), WC(0xA8485A), true);
            return px;
        }

        // ============================================================ 清宵 · 天地弦心剑
        static Color32[] WWQingCore(int walk, int air, bool wink, int sig)
        {
            var px = Fill(SW, SH, new Color32(0, 0, 0, 0));
            var skin = new Color32(0xFA, 0xED, 0xE8, 255); var skinHi = new Color32(0xFF, 0xFF, 0xF9, 255);
            var skinSh = new Color32(0xDD, 0xC4, 0xC7, 255); var blush = new Color32(0xED, 0xBC, 0xC0, 255);
            var hair = new Color32(0x87, 0xB2, 0xE9, 255); var hairHi = new Color32(0xCE, 0xEB, 0xFF, 255);
            var hairSh = new Color32(0x52, 0x79, 0xBF, 255); var hairDeep = new Color32(0x35, 0x51, 0x8E, 255);
            var white = new Color32(0xF6, 0xFB, 0xFF, 255); var clothSh = new Color32(0xD1, 0xE2, 0xF2, 255); var clothDeep = new Color32(0x9D, 0xB6, 0xD3, 255);
            var navy = new Color32(0x17, 0x36, 0x4F, 255); var navyHi = new Color32(0x2D, 0x62, 0x79, 255);
            var teal = new Color32(0x59, 0xDD, 0xD4, 255); var tealHi = new Color32(0xBD, 0xFF, 0xF4, 255); var tealSh = new Color32(0x28, 0x77, 0x87, 255);
            var gold = new Color32(0xE6, 0xC5, 0x7D, 255); var goldHi = new Color32(0xFF, 0xF1, 0xBE, 255); var goldSh = new Color32(0x9D, 0x79, 0x44, 255);
            int dxL, dxR, dyL, dyR; PMotion(walk, air, out dxL, out dxR, out dyL, out dyR);

            // 1) 后发：蔚蓝长发两侧铺开 + 飘带
            SEllipse(px, 48, 93, 16.5f, 14.5f, hair);
            int[] lx = { 34, 30, 26, 22, 18, 15, 12, 10, 9 };
            int[] ly = { 96, 92, 87, 81, 74, 67, 60, 53, 46 };
            int[] lr = { 7, 7, 6, 6, 6, 5, 5, 4, 3 };
            WWChain(px, lx, ly, lr, hair, hairHi, hairSh);
            int[] rx = { 62, 66, 70, 74, 78, 81, 84, 86, 87 };
            int[] ry = { 96, 92, 87, 81, 74, 67, 60, 53, 46 };
            int[] rr2 = { 7, 7, 6, 6, 6, 5, 5, 4, 3 };
            WWChain(px, rx, ry, rr2, hair, hairHi, hairSh);
            SLine(px, 28, 94, 10, 50, 1, hairSh); SLine(px, 68, 94, 86, 50, 1, hairSh);

            // 2) 白色仙裙：层叠花瓣下摆 + 右侧青蓝衬裙
            for (var y = 5; y <= 59; y++)
            {
                var t = Mathf.Clamp01((59 - y) / 54f);
                var l = Mathf.RoundToInt(36f - 22f * Mathf.Pow(t, 1.12f)); var r = Mathf.RoundToInt(61f + 24f * Mathf.Pow(t, 1.08f));
                var gapC = 46.5f; var gapHalf = 4.5f + 5.0f * t;
                for (var x = l; x <= r; x++)
                {
                    if (x >= gapC - gapHalf && x <= gapC + gapHalf && y < 50) continue;
                    var col = white;
                    var wave = Mathf.Sin((x - l) * 0.42f + y * 0.16f);
                    if (wave > 0.60f) col = PMix(white, clothSh, 0.5f);
                    else if (wave < -0.58f) col = PMix(white, hairHi, 0.4f);
                    if (x > 60 && y < 40 - (x - 60) * 0.5f) col = PMix(col, navyHi, 0.55f);
                    if (x <= l) col = clothDeep;
                    if (x >= r) col = clothSh;
                    if (y <= 6) col = PMix(col, tealSh, 0.45f);
                    SPoint(px, x, y, col);
                }
            }
            for (var y = 8; y <= 50; y++)
            {
                var t = Mathf.Clamp01((59 - y) / 54f);
                var gc = 46.5f; var gh = 4.5f + 5.0f * t;
                var le = Mathf.CeilToInt(gc + gh) + 1; var re = Mathf.FloorToInt(gc - gh) - 1;
                if (le < 92) { SPoint(px, le, y, teal); SPoint(px, le + 1, y, tealHi); }
                if (re > 2) { SPoint(px, re, y, navy); SPoint(px, re - 1, y, navyHi); }
            }
            SLine(px, 30, 9, 34, 40, 1, teal); SLine(px, 70, 9, 76, 38, 1, gold);
            SFlower(px, 26, 22, 5, white, teal, false); SFlower(px, 73, 24, 5, white, gold, false);
            SLine(px, 62, 8, 74, 16, 2, navyHi); SLine(px, 24, 12, 15, 28, 2, tealSh);

            // 3) 双腿：白长袜 + 蓝金履
            WWLeg(px, 43.0f, 42.0f, 9, 50, 36, skin, skinSh, PMix(skin, skinHi, 0.6f), white, clothSh, hairHi, dxL, dyL, 0f);
            WWLeg(px, 53.0f, 54.5f, 9, 50, 36, skin, skinSh, PMix(skin, skinHi, 0.6f), white, clothSh, hairHi, dxR, dyR, 0f);
            for (var side = 0; side < 2; side++)
            {
                var dx = side == 0 ? dxL : dxR; var lift = side == 0 ? dyL : dyR; var fx = side == 0 ? 42 : 54;
                SRect(px, fx - 4 + dx, 36 + lift, 9, 1, teal); SRect(px, fx - 4 + dx, 35 + lift, 9, 1, clothSh);
                WArc(px, fx, 28 + lift, 2, 20, 250, 1, teal); SLine(px, fx - 2 + dx, 24 + lift, fx + 1 + dx, 22 + lift, 1, tealHi);
                SRound(px, fx - 5 + dx, 3 + lift, 11, 9, 2, WC(0x4A8FB2));
                SRect(px, fx - 3 + dx, 5 + lift, 7, 4, white); SCircle(px, fx + dx, 7 + lift, 1, teal); SPoint(px, fx, 7 + lift, tealHi);
                SRect(px, fx - 5 + dx, 3 + lift, 11, 2, navy); SRect(px, fx - 4 + dx, 10 + lift, 9, 1, gold);
            }

            // 4) 上身：白色旗袍式上衣 + 藏青高领 + 青金云纹
            SRect(px, 44, 75, 9, 6, skin); SRect(px, 44, 75, 2, 6, skinSh); SRect(px, 51, 75, 2, 6, skinHi);
            SEllipse(px, 38, 74, 6, 4, skin); SEllipse(px, 58, 74, 6, 4, skin);
            for (var y = 58; y <= 74; y++)
                for (var x = 36; x <= 60; x++)
                {
                    var half = Mathf.Lerp(8.5f, 11.5f, (y - 58) / 16f);
                    if (Mathf.Abs(x - 48) > half) continue;
                    var c = white;
                    var wave = Mathf.Sin(x * 0.7f + y * 0.18f);
                    if (wave > 0.6f) c = PMix(white, clothSh, 0.45f);
                    if (x <= 37) c = clothSh;
                    if (x >= 59) c = clothDeep;
                    if (y >= 71) c = navy;
                    if (Mathf.Abs(x - 48) <= 1 && y > 62 && y < 71) c = navyHi;
                    SPoint(px, x, y, c);
                }
            SRect(px, 37, 70, 22, 1, gold); SRect(px, 38, 71, 20, 1, goldHi);
            SCircle(px, 48, 72, 2, teal); SPoint(px, 47, 73, tealHi); SPoint(px, 48, 72, Color.white);
            WArc(px, 43, 66, 3, 10, 180, 1, teal); WArc(px, 53, 66, 3, 0, 170, 1, gold);
            SRect(px, 38, 58, 20, 3, navy); SRect(px, 38, 60, 20, 1, navyHi); SRect(px, 39, 58, 18, 1, gold);
            SCircle(px, 52, 59, 2, gold); SCircle(px, 52, 59, 1, teal); SPoint(px, 51, 60, tealHi);
            SLine(px, 52, 57, 53, 52, 1, teal); SCircle(px, 53, 51, 1, tealHi);
            // 颈饰
            SRect(px, 43, 77, 11, 3, navy); SRect(px, 44, 79, 9, 1, gold); SCircle(px, 48, 78, 1, teal); SPoint(px, 48, 78, tealHi);

            // 5) 水袖 + 剑指 + 云琅
            int gx, gy, tx, ty, handX, handY;
            if (sig == 1) { gx = 26; gy = 70; tx = 4; ty = 100; handX = 30; handY = 66; }
            else if (sig == 2) { gx = 28; gy = 60; tx = 3; ty = 80; handX = 31; handY = 56; }
            else if (sig == 3) { gx = 26; gy = 48; tx = 8; ty = 10; handX = 29; handY = 53; }
            else { gx = 24; gy = 56; tx = 5; ty = 22; handX = 28; handY = 60; }
            // 左水袖（持剑手臂）
            for (var y = 40; y <= 76; y++)
            {
                var t = Mathf.Clamp01((76 - y) / 36f);
                var l = Mathf.RoundToInt(Mathf.Lerp(31f, 8f, Mathf.Pow(t, 1.1f)));
                var r = Mathf.RoundToInt(Mathf.Lerp(42f, 34f, Mathf.Pow(t, 0.9f)));
                for (var x = l; x <= r; x++)
                {
                    var col = white;
                    var fold = Mathf.Sin((x - l) * 0.9f + y * 0.13f);
                    if (fold > 0.55f) col = PMix(white, clothSh, 0.45f);
                    else if (fold < -0.52f) col = PMix(white, hairHi, 0.4f);
                    if (x == l || x == l + 1) col = clothSh;
                    if (x == r) col = clothDeep;
                    if (y <= 41 || y == 42) col = teal;
                    SPoint(px, x, y, col);
                }
            }
            SLine(px, 33, 73, 22, 52, 1, clothSh); SLine(px, 37, 70, 30, 50, 1, tealHi);
            // 右水袖
            for (var y = 44; y <= 76; y++)
            {
                var t = Mathf.Clamp01((76 - y) / 32f);
                var l = Mathf.RoundToInt(Mathf.Lerp(55f, 62f, Mathf.Pow(t, 0.9f)));
                var r = Mathf.RoundToInt(Mathf.Lerp(65f, 84f, Mathf.Pow(t, 1.1f)));
                for (var x = l; x <= r; x++)
                {
                    var col = white;
                    var fold = Mathf.Sin((x - l) * 0.9f - y * 0.13f);
                    if (fold > 0.55f) col = PMix(white, clothSh, 0.45f);
                    else if (fold < -0.52f) col = PMix(white, hairHi, 0.4f);
                    if (x == r || x == r - 1) col = clothSh;
                    if (x == l) col = clothDeep;
                    if (y <= 45 || y == 46) col = teal;
                    SPoint(px, x, y, col);
                }
            }
            SLine(px, 62, 73, 72, 54, 1, clothSh); SLine(px, 59, 70, 66, 52, 1, tealHi);
            // 右手剑指（举在脸侧）
            SCircle(px, 66, 78, 3, skin); SCircle(px, 65, 79, 2, skinHi);
            SLine(px, 65, 79, 64, 84, 2, skin); SLine(px, 67, 79, 67, 84, 2, skin);
            SPoint(px, 64, 85, skinSh); SPoint(px, 67, 85, skinSh); SLine(px, 64, 77, 68, 77, 1, teal);
            // 剑柄与缠绳
            SLine(px, handX, handY + 2, gx - 1, gy - 1, 4, navy);
            for (var i = 1; i <= 4; i++)
            {
                var t = i / 5f; var wx = Mathf.RoundToInt(Mathf.Lerp(handX, gx, t)); var wy = Mathf.RoundToInt(Mathf.Lerp(handY, gy, t));
                SCircle(px, wx, wy, 1, i % 2 == 0 ? gold : teal);
            }
            // 云纹护手
            SCircle(px, gx, gy, 4, tealSh); SCircle(px, gx, gy, 3, white); SCircle(px, gx - 1, gy + 1, 2, tealHi);
            SCircle(px, gx - 4, gy + 1, 2, teal); SCircle(px, gx + 4, gy - 1, 2, teal); SPoint(px, gx, gy, Color.white);
            // 剑身：银青→白→青渐变（3 像素宽刃 + 白芯）
            SLine(px, gx, gy, tx, ty, 3, WC(0xA9DCEF));
            SLine(px, gx, gy, tx, ty, 1, Color.white);
            var bladeSteps = 70;
            for (var i = 0; i <= bladeSteps; i++)
            {
                var t = i / (float)bladeSteps;
                var bx = Mathf.Lerp(gx, tx, t); var by = Mathf.Lerp(gy, ty, t);
                Color32 bc;
                if (t < 0.3f) bc = PMix(white, WC(0xB6F0F5), t / 0.3f);
                else if (t < 0.7f) bc = PMix(WC(0xB6F0F5), teal, (t - 0.3f) / 0.4f);
                else bc = PMix(teal, tealHi, (t - 0.7f) / 0.3f);
                SCircle(px, Mathf.RoundToInt(bx), Mathf.RoundToInt(by), 1, bc);
                if (t > 0.08f && t < 0.97f)
                {
                    SPoint(px, Mathf.RoundToInt(bx) + 1, Mathf.RoundToInt(by), Color.white);
                    SPoint(px, Mathf.RoundToInt(bx) - 1, Mathf.RoundToInt(by), tealSh);
                }
                if (i % 10 == 4) SPoint(px, Mathf.RoundToInt(bx) + 1, Mathf.RoundToInt(by) + 1, Color.white);
            }
            SCircle(px, tx, ty, 1, Color.white);
            SCircle(px, handX, handY, 3, skin); SCircle(px, handX - 1, handY + 1, 2, skinHi);

            // 6) 脸、蓝发刘海、龙角、青玉耳坠
            WWFace(px, skin, skinHi, skinSh, blush);
            SLine(px, 33, 101, 30, 86, 3, hair); SLine(px, 30, 86, 31, 74, 3, hair);
            SLine(px, 32, 100, 30, 88, 1, hairHi); SLine(px, 29, 87, 30, 79, 1, hairSh);
            SLine(px, 63, 101, 65, 86, 3, hair); SLine(px, 65, 86, 64, 74, 3, hair);
            SLine(px, 64, 100, 65, 89, 1, hairHi); SLine(px, 65, 86, 64, 80, 1, hairSh);
            SEllipse(px, 48, 100.5f, 17.5f, 9.2f, hair);
            SRound(px, 35, 98, 12, 7, 2, hair); SRound(px, 51, 98, 12, 7, 2, hair);
            SLine(px, 38, 99, 40, 95, 2, hair); SLine(px, 43, 99, 45, 96, 2, hair);
            SLine(px, 47, 102, 47, 96, 2, hair); SLine(px, 49, 102, 49, 96, 2, hair);
            SLine(px, 53, 99, 55, 96, 2, hair); SLine(px, 57, 99, 59, 95, 2, hair);
            SLine(px, 36, 102, 46, 106, 1, hairHi); SLine(px, 50, 106, 60, 101, 1, hairHi);
            SLine(px, 40, 101, 45, 104, 1, hairHi); SLine(px, 52, 104, 58, 101, 1, hairHi);
            SLine(px, 37, 100, 42, 102, 1, hairSh); SLine(px, 55, 103, 61, 99, 1, hairSh);
            SPoint(px, 48, 99, teal); SPoint(px, 48, 98, tealHi); SPoint(px, 47, 99, tealSh);
            // 云纹龙角（粗白角 + 青纹 + 卷云尖）
            SLine(px, 37, 104, 33, 111, 5, clothSh); SLine(px, 37, 104, 33, 111, 3, white);
            SLine(px, 33, 111, 29, 116, 4, clothSh); SLine(px, 33, 111, 29, 116, 2, white);
            SCircle(px, 28, 117, 3, white); SCircle(px, 27, 117, 1, teal); SLine(px, 25, 116, 23, 113, 2, clothSh);
            SLine(px, 35, 106, 32, 112, 1, tealHi); SPoint(px, 30, 115, teal);
            SLine(px, 59, 104, 63, 111, 5, clothSh); SLine(px, 59, 104, 63, 111, 3, white);
            SLine(px, 63, 111, 67, 116, 4, clothSh); SLine(px, 63, 111, 67, 116, 2, white);
            SCircle(px, 68, 117, 3, white); SCircle(px, 69, 117, 1, teal); SLine(px, 71, 116, 73, 113, 2, clothSh);
            SLine(px, 61, 106, 64, 112, 1, tealHi); SPoint(px, 66, 115, teal);
            // 青玉耳坠
            SLine(px, 33, 90, 32, 84, 1, teal); SCircle(px, 32, 83, 1, teal); SPoint(px, 32, 82, tealHi);
            SLine(px, 63, 90, 64, 84, 1, teal); SCircle(px, 64, 83, 1, teal); SPoint(px, 64, 82, tealHi);
            var brow = WC(0x4F6FA8);
            for (var i = 0; i < 8; i++) { SPoint(px, 37 + i, i < 2 || i > 5 ? 97 : 96, brow); SPoint(px, 59 - i, i < 2 || i > 5 ? 97 : 96, brow); }
            // 冰蓝瞳
            WWEyes(px, wink, WC(0x1E4A6B), WC(0x387FAF), WC(0x6FC8EB), WC(0xD6F6FF), WC(0x10283A), WC(0x2B405E), WC(0x8FA9C4), WC(0x5E7FA3), false);
            return px;
        }

        static Color32[] WWCore(CharacterDef d, int walk, int air, bool wink, int sig)
        {
            if (d.id == "luxi") return WWFoxCore(walk, air, wink, sig);
            if (d.id == "feiye") return WWQingCore(walk, air, wink, sig);
            return WWLinCore(walk, air, wink, sig);
        }

        static Color32[] WWBuild(CharacterDef d, int walk, int air, bool wink, int sig)
        {
            var px = WWCore(d, walk, air, wink, sig);
            SOutline(px);
            return px;
        }

        static Color32[] WWHeroPixels(CharacterDef d, string pose, int frame)
        {
            var f = ((frame % 6) + 6) % 6;
            switch (pose)
            {
                case "run": return WWBuild(d, f, 0, false, -1);
                case "jump": return WWBuild(d, -1, 1, false, -1);
                case "fall": return WWBuild(d, -1, 2, false, -1);
                case "wall": return WWBuild(d, -1, 3, false, -1);
                case "dash": return WWBuild(d, -1, 4, false, -1);
                case "idle":
                    {
                        var p = WWBuild(d, -1, 0, false, -1);
                        if ((frame & 1) == 1) ShiftBody(p, SW, SH, 1);
                        return p;
                    }
                case "crouch": return SWSquash(WWBuild(d, -1, 0, false, -1), 0.78f, 3);
                case "crouchwalk": return SWSquash(WWBuild(d, Mathf.Clamp(frame, 0, 5), 0, false, -1), 0.78f, 3);
                case "slide": return SWSquash(WWBuild(d, -1, 0, false, -1), 0.62f, 2);
                case "landing": return SWSquash(WWBuild(d, -1, 0, false, -1), 0.88f, 1);
                case "signature": return WWSignature(d, frame);
                case "hurt": return SWTint(WWBuild(d, -1, 2, false, -1), false);
                case "dead": return SWTint(WWBuild(d, -1, 2, false, -1), true);
                default: return WWBuild(d, -1, 0, false, -1);
            }
        }

        static Color32[] WWSignature(CharacterDef d, int frame)
        {
            var f = ((frame % 4) + 4) % 4;
            var px = WWCore(d, -1, 0, f == 2, f);
            SOutline(px);
            if (px.Length != SW * SH) return px;
            if (f == 0) px = PTransformCanvas(px, SW, SH, 48f, 4f, -4f, 0.93f, 0.95f, 0, 1, false);
            else if (f == 1) px = PTransformCanvas(px, SW, SH, 48f, 4f, 6f, 0.92f, 1.01f, 1, 3, false);
            else if (f == 2) px = PTransformCanvas(px, SW, SH, 48f, 4f, -7f, 0.93f, 1.01f, -1, 2, false);
            else px = PTransformCanvas(px, SW, SH, 48f, 4f, 5f, 0.93f, 0.93f, 1, 0, false);

            if (d.id == "luxi")
            {
                var goldC = WC(0xFFE18C); var goldD = WC(0xF0B95A); var redC = WC(0xF0475C); var redD = WC(0xA81E2E); var jadeC = WC(0x7BEFE4);
                if (f == 0)
                {
                    WArc(px, 48, 60, 40, 198, 342, 3, goldC); WArc(px, 48, 60, 44, 205, 335, 1, goldD);
                    WArc(px, 48, 60, 36, 208, 332, 2, redC);
                    for (var i = 0; i < 7; i++) { var a = (i * 51f + 20f) * Mathf.Deg2Rad; WStar(px, Mathf.Clamp(Mathf.RoundToInt(48 + Mathf.Cos(a) * 36f), 4, 91), Mathf.Clamp(Mathf.RoundToInt(60 + Mathf.Sin(a) * 32f), 5, 116), i % 2 == 0 ? 3 : 2, i % 2 == 0 ? goldC : redC); }
                }
                else if (f == 1)
                {
                    WArc(px, 46, 63, 41, 30, 155, 3, goldC); WArc(px, 46, 63, 36, 25, 146, 2, redC);
                    WArcGrad(px, 48, 66, 30, 40, 150, 2, new[] { goldC, goldD, redC, redD });
                    for (var i = 0; i < 9; i++) { var a = (i * 40f + 12f) * Mathf.Deg2Rad; WStar(px, Mathf.Clamp(Mathf.RoundToInt(48 + Mathf.Cos(a) * 37f), 4, 91), Mathf.Clamp(Mathf.RoundToInt(62 + Mathf.Sin(a) * 34f), 5, 116), i % 3 == 0 ? 3 : 2, i % 2 == 0 ? goldC : redC); }
                }
                else if (f == 2)
                {
                    WRing(px, 48, 58, 43, 2, goldC); WRing(px, 48, 58, 37, 2, redC); WRing(px, 48, 58, 31, 1, goldD);
                    for (var i = 0; i < 9; i++)
                    {
                        var a = (i * 40f + 10f) * Mathf.Deg2Rad; var r = 31 + (i % 3) * 5;
                        var x = Mathf.RoundToInt(48 + Mathf.Cos(a) * r); var y = Mathf.RoundToInt(58 + Mathf.Sin(a) * r);
                        SCircle(px, x, y, 2, i % 2 == 0 ? goldC : redC);
                        SLine(px, x, y, x + Mathf.RoundToInt(Mathf.Cos(a) * 5f), y + Mathf.RoundToInt(Mathf.Sin(a) * 5f), 1, goldD);
                    }
                }
                else
                {
                    WArc(px, 48, 61, 41, 240, 360, 3, goldC); WArc(px, 48, 61, 36, 232, 350, 2, redC);
                    SLine(px, 48, 118, 48, 88, 2, goldC); SLine(px, 44, 113, 52, 113, 1, goldD);
                    SLine(px, 44, 104, 52, 100, 1, goldD); SLine(px, 44, 96, 52, 92, 1, goldD);
                    for (var i = 0; i < 5; i++) WStar(px, 18 + i * 15, 98 - (i % 2) * 7, 2, i % 2 == 0 ? jadeC : goldC);
                }
                return px;
            }
            if (d.id == "feiye")
            {
                var cyan = WC(0xB8FFF4); var tealC = WC(0x52DDD6); var white = WC(0xFFFFFF); var goldC = WC(0xFFE7A1);
                if (f == 0)
                {
                    WArc(px, 48, 62, 40, 150, 302, 3, cyan); WArc(px, 48, 62, 44, 158, 294, 1, tealC);
                    for (var i = 0; i < 4; i++)
                    {
                        var a = (i * 78f + 30f) * Mathf.Deg2Rad;
                        var x = Mathf.RoundToInt(48 + Mathf.Cos(a) * 37f); var y = Mathf.RoundToInt(62 + Mathf.Sin(a) * 33f);
                        SLine(px, x, y, x + Mathf.RoundToInt(Mathf.Cos(a) * 7f), y + Mathf.RoundToInt(Mathf.Sin(a) * 7f), 2, white);
                        SCircle(px, x + Mathf.RoundToInt(Mathf.Cos(a) * 7f), y + Mathf.RoundToInt(Mathf.Sin(a) * 7f), 1, tealC);
                    }
                }
                else if (f == 1)
                {
                    WArc(px, 47, 65, 41, 35, 170, 3, tealC); WArc(px, 47, 65, 36, 40, 164, 2, white);
                    WArcGrad(px, 48, 66, 30, 40, 160, 2, new[] { white, cyan, tealC, cyan });
                    for (var i = 0; i < 8; i++) { var a = (i * 45f) * Mathf.Deg2Rad; WStar(px, Mathf.Clamp(Mathf.RoundToInt(48 + Mathf.Cos(a) * 36f), 4, 91), Mathf.Clamp(Mathf.RoundToInt(64 + Mathf.Sin(a) * 33f), 5, 116), i % 2 == 0 ? 2 : 3, i % 2 == 0 ? cyan : goldC); }
                }
                else if (f == 2)
                {
                    WRing(px, 48, 62, 42, 2, tealC); WRing(px, 48, 62, 35, 1, cyan); WRing(px, 48, 62, 28, 1, white);
                    for (var i = 0; i < 8; i++)
                    {
                        var a = (i * 45f + 22f) * Mathf.Deg2Rad;
                        var x0 = Mathf.RoundToInt(48 + Mathf.Cos(a) * 20f); var y0 = Mathf.RoundToInt(62 + Mathf.Sin(a) * 20f);
                        var x1 = Mathf.RoundToInt(48 + Mathf.Cos(a) * 40f); var y1 = Mathf.RoundToInt(62 + Mathf.Sin(a) * 40f);
                        SLine(px, x0, y0, x1, y1, 2, i % 2 == 0 ? white : cyan);
                        SCircle(px, x1, y1, 1, tealC);
                    }
                }
                else
                {
                    SLine(px, 48, 117, 48, 84, 3, white); SLine(px, 48, 117, 48, 84, 1, cyan);
                    SLine(px, 44, 110, 52, 110, 2, tealC); SLine(px, 45, 100, 51, 100, 1, tealC);
                    for (var i = -2; i <= 2; i++) { SLine(px, 48 + i * 7, 86 - Mathf.Abs(i) * 3, 48 + i * 13, 30, 1, cyan); WStar(px, 48 + i * 13, 30, 2, white); }
                    WArc(px, 48, 60, 42, 20, 160, 2, tealC);
                }
                return px;
            }
            // 琳奈：虹彩光谱
            var cols = new[] { WC(0x58E8E3), WC(0x8CCDFF), WC(0xD793FF), WC(0xFF88C8), WC(0xFFD16A), WC(0xB7FFD9) };
            if (f == 0)
            {
                WArcGrad(px, 62, 80, 24, 20, 165, 3, cols);
                WArcGrad(px, 62, 80, 30, 30, 155, 1, cols);
                for (var i = 0; i < 7; i++) { var a = (i * 52f + 12f) * Mathf.Deg2Rad; WStar(px, Mathf.Clamp(Mathf.RoundToInt(48 + Mathf.Cos(a) * 38f), 4, 91), Mathf.Clamp(Mathf.RoundToInt(60 + Mathf.Sin(a) * 38f), 5, 116), i % 2 == 0 ? 3 : 2, cols[i % cols.Length]); }
            }
            else if (f == 1)
            {
                WArcGrad(px, 48, 64, 42, 122, 228, 4, cols);
                WArcGrad(px, 48, 64, 35, 130, 215, 2, cols);
                for (var i = 0; i < 9; i++) { var a = (i * 38f + 10f) * Mathf.Deg2Rad; WStar(px, Mathf.Clamp(Mathf.RoundToInt(48 + Mathf.Cos(a) * 38f), 4, 91), Mathf.Clamp(Mathf.RoundToInt(62 + Mathf.Sin(a) * 34f), 5, 116), i % 3 == 0 ? 3 : 2, cols[i % cols.Length]); }
            }
            else if (f == 2)
            {
                WRing(px, 48, 59, 44, 2, cols[0]); WRing(px, 48, 59, 40, 2, cols[3]); WRing(px, 48, 59, 36, 2, cols[4]);
                WArcGrad(px, 48, 59, 47, 20, 342, 1, cols);
                for (var i = 0; i < 10; i++) { var a = (i * 36f) * Mathf.Deg2Rad; WStar(px, Mathf.RoundToInt(48 + Mathf.Cos(a) * 30f), Mathf.RoundToInt(59 + Mathf.Sin(a) * 30f), 2, cols[i % cols.Length]); }
            }
            else
            {
                WArcGrad(px, 56, 74, 30, 28, 175, 3, cols);
                for (var k = 0; k < 10; k++)
                {
                    var a = (-100f + k * 16f) * Mathf.Deg2Rad;
                    var x1 = 78 + Mathf.RoundToInt(Mathf.Cos(a) * (26 + (k % 3) * 9)); var y1 = 72 + Mathf.RoundToInt(Mathf.Sin(a) * (26 + (k % 3) * 9));
                    SLine(px, 78, 72, x1, y1, k % 2 == 0 ? 2 : 1, cols[k % cols.Length]);
                }
                WRing(px, 78, 72, 6, 1, cols[0]); WRing(px, 78, 72, 3, 1, cols[4]);
                for (var i = 0; i < 6; i++) WStar(px, 66 + i * 4, 96 + (i % 2) * 7, 2, cols[i % cols.Length]);
            }
            return px;
        }
    }
}
