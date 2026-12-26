using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 五关各自专属的天空/远景像素素材：苔径的树冠雾带、风廊的落日风筝风迹、高塔的月牙星座塔群、
    /// 裂缝的极光冰晶雪、熔心的火山灰云岩浆余烬。全部程序化手绘像素，Point 过滤；只作背景视觉。
    /// </summary>
    public static partial class PixelArt
    {
        static void SkyPut(Color32[] px, int w, int h, int x, int yFromTop, Color32 c)
        {
            if (x < 0 || x >= w || yFromTop < 0 || yFromTop >= h) return;
            if (c.a == 0) return;
            px[(h - 1 - yFromTop) * w + x] = c;
        }

        static void SkyCircle(Color32[] px, int w, int h, int cx, int cy, float r, Color32 c)
        {
            int x0 = Mathf.FloorToInt(cx - r), x1 = Mathf.CeilToInt(cx + r), y0 = Mathf.FloorToInt(cy - r), y1 = Mathf.CeilToInt(cy + r);
            for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++)
            {
                float dx = x - cx, dy = y - cy; if (dx * dx + dy * dy <= r * r + r * 0.35f) SkyPut(px, w, h, x, y, c);
            }
        }

        static void SkyRect(Color32[] px, int w, int h, int x, int y, int rw, int rh, Color32 c)
        {
            for (var yy = y; yy < y + rh; yy++) for (var xx = x; xx < x + rw; xx++) SkyPut(px, w, h, xx, yy, c);
        }

        static void SkyLine(Color32[] px, int w, int h, float x0, float y0, float x1, float y1, float thickness, Color32 c)
        {
            float dx = x1 - x0, dy = y1 - y0, len = Mathf.Sqrt(dx * dx + dy * dy); int n = Mathf.Max(1, Mathf.CeilToInt(len * 1.8f));
            for (var i = 0; i <= n; i++)
            {
                float t = i / (float)n; float x = x0 + dx * t, y = y0 + dy * t; int rr = Mathf.Max(0, Mathf.FloorToInt(thickness));
                for (var oy = -rr; oy <= rr; oy++) for (var ox = -rr; ox <= rr; ox++) { if (ox * ox + oy * oy > thickness * thickness + thickness * 0.45f) continue; var cc = c; SkyPut(px, w, h, Mathf.RoundToInt(x) + ox, Mathf.RoundToInt(y) + oy, cc); }
            }
        }

        static Color32 SkyMix(Color32 a, Color32 b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color32((byte)(a.r + (b.r - a.r) * t), (byte)(a.g + (b.g - a.g) * t), (byte)(a.b + (b.b - a.b) * t), (byte)(a.a + (b.a - a.a) * t));
        }

        // ---------------------------------------------------------------- L1 苔径：雾带+树冠
        static Color32[] SkyMistBand()
        {
            const int w = 96, h = 20; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float env = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * x / (w - 1f))), 1.25f);
                float cy = 10f + Mathf.Sin(x * 0.105f) * 2.1f + Mathf.Sin(x * 0.21f + 1.4f) * 1.1f;
                float ty = (y - cy) / 3.7f; float a = env * Mathf.Exp(-0.5f * ty * ty) * 155f;
                if (a < 3f) continue; p[(h - 1 - y) * w + x] = new Color32(221, 255, 241, (byte)a);
            }
            return p;
        }

        static Color32[] SkyCanopy(int variant)
        {
            const int w = 192, h = 64; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            int[] xs = variant == 0 ? new[] { 2, 26, 48, 76, 104, 132, 154, 178 } : new[] { 10, 40, 72, 96, 122, 148, 174, 190 };
            int[] rs = variant == 0 ? new[] { 16, 22, 17, 24, 18, 23, 15, 19 } : new[] { 18, 15, 24, 19, 22, 16, 23, 17 };
            for (var i = 0; i < xs.Length; i++) SkyCircle(p, w, h, xs[i], 1 + (i % 3) * 2, rs[i], new Color32(9, 39, 40, 255));
            for (var i = 0; i < xs.Length; i++) SkyCircle(p, w, h, xs[i] + 2, -2 + (i % 2) * 2, rs[i] * 0.78f, new Color32(15, 62, 55, 255));
            for (var i = 0; i < xs.Length; i += 2) SkyCircle(p, w, h, xs[i] - 2, -6 + (i % 3), rs[i] * 0.43f, new Color32(27, 95, 78, 255));
            // 叶团边缘的亮叶片与垂落的藤蔓
            int[] vineX = variant == 0 ? new[] { 15, 37, 61, 89, 116, 141, 164, 181 } : new[] { 22, 50, 83, 106, 136, 157, 176 };
            for (var k = 0; k < vineX.Length; k++)
            {
                int x = vineX[k], len = 12 + ((k * 7 + variant * 5) % 21);
                for (var j = 0; j < len; j++)
                {
                    int yy = 18 + j; Color32 cc = (j % 5 == 0) ? new Color32(42, 128, 98, 245) : new Color32(20, 78, 66, 235);
                    SkyPut(p, w, h, x + (int)Mathf.RoundToInt(Mathf.Sin(j * 0.28f + k) * 1.5f), yy, cc);
                    if (j % 4 == 1) { SkyPut(p, w, h, x + 2, yy, new Color32(30, 102, 81, 235)); SkyPut(p, w, h, x - 2, yy + 1, new Color32(24, 92, 76, 235)); }
                    if (j == len - 1 && k % 2 == 0) { SkyPut(p, w, h, x, yy, new Color32(178, 255, 216, 240)); SkyPut(p, w, h, x - 1, yy - 1, new Color32(122, 236, 183, 200)); }
                }
            }
            return p;
        }

        // ---------------------------------------------------------------- L2 风廊：落日、风云、风筝
        static Color32[] SkySunDisc()
        {
            const int w = 64, h = 64; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float dx = x - 31.5f, dy = y - 31.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d >= 31.4f) continue;
                if (d > 20.4f) { float t = 1f - (d - 20.4f) / 11f; p[(h - 1 - y) * w + x] = new Color32(255, 144, 95, (byte)Mathf.Clamp(Mathf.Pow(t, 2.1f) * 104f, 0f, 104f)); continue; }
                if (d > 19.0f) { p[(h - 1 - y) * w + x] = new Color32(206, 98, 79, 230); continue; }
                Color32 c = SkyMix(new Color32(255, 238, 182, 255), new Color32(255, 153, 102, 255), Mathf.Clamp01((d - 4f) / 15f));
                if (((y + 3) % 7) == 0 && d < 18f) c = SkyMix(c, new Color32(255, 125, 92, 255), 0.34f);
                if (((y + 1) % 11) == 0) c = SkyMix(c, new Color32(255, 251, 220, 255), 0.22f);
                p[(h - 1 - y) * w + x] = c;
            }
            return p;
        }

        static Color32[] SkyWindCloud(int variant)
        {
            const int w = 96, h = 24; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float cx = variant == 0 ? 48f : 43f; float nx = (x - cx) / (variant == 0 ? 45f : 40f);
                if (Mathf.Abs(nx) >= 1f) continue;
                float half = Mathf.Pow(1f - Mathf.Pow(Mathf.Abs(nx), 1.55f), 0.82f) * (variant == 0 ? 5.8f : 4.9f);
                float cy = 12f + Mathf.Sin(nx * 3.4f + variant * 1.8f) * 1.5f + nx * (variant == 0 ? 1.4f : -1.8f);
                float dy = Mathf.Abs(y - cy); if (dy > half) continue;
                float t = dy / Mathf.Max(0.7f, half); float a = 120f + (1f - t) * 100f;
                if (((x * 3 + y * 5 + variant * 9) % 29) == 0) a *= 0.58f;
                byte br = (byte)(226 + (1f - t) * 26f); p[(h - 1 - y) * w + x] = new Color32((byte)(br + (variant == 1 ? 8 : 0)), br, 250, (byte)Mathf.Clamp(a, 0f, 232f));
            }
            return p;
        }

        static Color32[] SkyWindStreak()
        {
            const int w = 96, h = 10; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var x = 0; x < w; x++)
            {
                float env = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * x / (w - 1f))), 1.3f);
                for (var j = 0; j < 3; j++)
                {
                    float cy = 2.3f + j * 2.7f + Mathf.Sin(x * 0.075f + j * 1.9f) * 1.15f;
                    for (var y = 0; y < h; y++) if (Mathf.Abs(y - cy) < 0.75f) { float a = env * (135f - j * 22f); if (a > 2f) p[(h - 1 - y) * w + x] = new Color32(255, 247, 241, (byte)a); }
                }
            }
            return p;
        }

        static Color32[] SkyKite()
        {
            const int w = 24, h = 32; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 2; y <= 20; y++) for (var x = 4; x <= 20; x++)
            {
                float dx = x - 12f, dy = y - 11f; if (Mathf.Abs(dx) / 7.2f + Mathf.Abs(dy) / 9f > 1f) continue;
                bool edge = Mathf.Abs(dx) / 7.2f + Mathf.Abs(dy) / 9f > 0.80f;
                Color32 c = edge ? new Color32(65, 33, 56, 255) : (dx < 0 ? (dy < 0 ? new Color32(255, 218, 149, 255) : new Color32(255, 148, 112, 255)) : (dy < 0 ? new Color32(94, 213, 204, 255) : new Color32(255, 189, 94, 255)));
                SkyPut(p, w, h, x, y, c);
            }
            SkyLine(p, w, h, 12, 3, 12, 19, 0.6f, new Color32(110, 59, 52, 240));
            SkyLine(p, w, h, 6, 11, 18, 11, 0.5f, new Color32(158, 97, 55, 230));
            // 发光小尾结
            int[] tx = { 12, 11, 9, 9, 11, 14, 15, 13, 11, 10 }; int[] ty = { 20, 21, 23, 25, 27, 28, 30, 31, 32, 34 };
            for (var i = 0; i < tx.Length && ty[i] < h; i++) { SkyPut(p, w, h, tx[i], ty[i], new Color32(255, 224, 145, 250)); if (i == 3 || i == 7) { SkyPut(p, w, h, tx[i] - 1, ty[i], new Color32(105, 226, 212, 245)); SkyPut(p, w, h, tx[i] + 1, ty[i], new Color32(255, 155, 125, 245)); } }
            return p;
        }

        static Color32[] SkyWindmill()
        {
            const int w = 40, h = 56; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            Color32 dark = new Color32(45, 25, 50, 235), mid = new Color32(73, 42, 63, 232), edge = new Color32(111, 65, 80, 220), glow = new Color32(255, 211, 121, 245);
            // 塔身：上窄下宽
            for (var y = 18; y < h; y++) { int hw = 4 + (y - 18) * 5 / 38; for (var x = 20 - hw; x <= 20 + hw; x++) SkyPut(p, w, h, x, y, x == 20 - hw ? edge : (x < 20 ? mid : dark)); }
            SkyRect(p, w, h, 15, 15, 11, 5, mid); SkyRect(p, w, h, 17, 12, 7, 3, dark); SkyRect(p, w, h, 19, 10, 3, 3, edge);
            // 四叶风车
            for (var k = 0; k < 4; k++)
            {
                float a = (45 + k * 90) * Mathf.Deg2Rad; float ex = 20 + Mathf.Cos(a) * 17f, ey = 19 + Mathf.Sin(a) * 15f;
                SkyLine(p, w, h, 20, 19, ex, ey, 1.25f, dark); SkyLine(p, w, h, 20 + Mathf.Cos(a + 0.48f) * 10, 19 + Mathf.Sin(a + 0.48f) * 9, ex, ey, 1.3f, mid);
            }
            SkyCircle(p, w, h, 20, 19, 2.3f, new Color32(133, 81, 88, 245)); SkyPut(p, w, h, 20, 19, glow);
            SkyRect(p, w, h, 18, 31, 3, 4, glow); SkyRect(p, w, h, 16, 42, 3, 4, new Color32(173, 116, 86, 220));
            return p;
        }

        static Color32[] SkyBird()
        {
            const int w = 16, h = 8; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var k = 0; k < 6; k++) { int yy = 2 + k / 2; SkyPut(p, w, h, 7 - k, 2 + k / 2, new Color32(255, 255, 255, 235)); SkyPut(p, w, h, 8 + k, 2 + k / 2, new Color32(255, 255, 255, 235)); SkyPut(p, w, h, 7, 2 + k, new Color32(255, 255, 255, 220)); }
            return p;
        }

        // ---------------------------------------------------------------- L3 高塔：月牙、星座、钟塔
        static Color32[] SkyMoon()
        {
            const int w = 64, h = 64; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float dx = x - 31.5f, dy = y - 31.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
                bool inside = d <= 17.2f && ((x - 38.5f) * (x - 38.5f) + (y - 28f) * (y - 28f) > 16.5f * 16.5f);
                if (!inside)
                {
                    if (d < 31f && d > 16.5f) { float t = 1f - (d - 16.5f) / 14.5f; p[(h - 1 - y) * w + x] = new Color32(124, 166, 255, (byte)(Mathf.Clamp(t * t * 78f, 0f, 78f))); }
                    continue;
                }
                bool edge = false;
                for (var oy = -1; oy <= 1 && !edge; oy++) for (var ox = -1; ox <= 1; ox++)
                {
                    int nx = x + ox, ny = y + oy; if (nx < 0 || nx >= w || ny < 0 || ny >= h) { edge = true; break; }
                    float ndx = nx - 31.5f, ndy = ny - 31.5f; bool ni = Mathf.Sqrt(ndx * ndx + ndy * ndy) <= 17.2f && ((nx - 38.5f) * (nx - 38.5f) + (ny - 28f) * (ny - 28f) > 16.5f * 16.5f);
                    if (!ni) { edge = true; break; }
                }
                if (edge) { p[(h - 1 - y) * w + x] = new Color32(52, 66, 147, 245); continue; }
                Color32 c = SkyMix(new Color32(235, 245, 255, 255), new Color32(163, 197, 255, 255), Mathf.Clamp01((x - 13f) / 18f));
                if ((x - 21) * (x - 21) + (y - 27) * (y - 27) < 7) c = new Color32(164, 198, 249, 255);
                if ((x - 23) * (x - 23) + (y - 29) * (y - 29) < 3) c = new Color32(140, 179, 240, 255);
                if ((x - 17) * (x - 17) + (y - 36) * (y - 36) < 5) c = new Color32(190, 220, 255, 255);
                p[(h - 1 - y) * w + x] = c;
            }
            // 月牙旁的一颗亮星
            SkyLine(p, w, h, 49, 13, 49, 19, 0.5f, new Color32(230, 244, 255, 245)); SkyLine(p, w, h, 46, 16, 52, 16, 0.5f, new Color32(230, 244, 255, 245)); SkyPut(p, w, h, 49, 16, Color.white);
            return p;
        }

        static Color32[] SkyConstellation(int v)
        {
            int w = v == 0 ? 80 : 64, h = v == 0 ? 48 : 40; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            int[] xs = v == 0 ? new[] { 6, 19, 30, 33, 45, 54, 68, 72 } : new[] { 8, 20, 24, 37, 46, 57 };
            int[] ys = v == 0 ? new[] { 30, 20, 25, 10, 16, 29, 21, 9 } : new[] { 26, 13, 29, 20, 8, 23 };
            for (var i = 0; i + 1 < xs.Length; i++)
            {
                SkyLine(p, w, h, xs[i], ys[i], xs[i + 1], ys[i + 1], 0.32f, new Color32(141, 189, 255, 135));
                if (i + 2 < xs.Length && v == 0 && (i == 1 || i == 4)) SkyLine(p, w, h, xs[i], ys[i], xs[i + 2], ys[i + 2], 0.25f, new Color32(137, 170, 244, 95));
            }
            for (var i = 0; i < xs.Length; i++)
            {
                float r = (i == 0 || i == 4 || i == 6) ? 1.55f : 1.0f;
                SkyCircle(p, w, h, xs[i], ys[i], r + 1.2f, new Color32(137, 188, 255, 72)); SkyCircle(p, w, h, xs[i], ys[i], r + 0.35f, new Color32(227, 243, 255, 245));
                if (r > 1.4f) { SkyLine(p, w, h, xs[i] - 1, ys[i], xs[i] + 1, ys[i], 0.25f, Color.white); SkyLine(p, w, h, xs[i], ys[i] - 1, xs[i], ys[i] + 1, 0.25f, Color.white); }
            }
            return p;
        }

        static Color32[] SkyTower(int v)
        {
            int w = v == 0 ? 32 : 40, h = v == 0 ? 96 : 128; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            Color32 dark = new Color32(21, 25, 67, 244), mid = new Color32(34, 43, 91, 244), rim = new Color32(58, 78, 132, 225), gold = new Color32(255, 221, 128, 250), dimgold = new Color32(211, 159, 89, 230);
            if (v == 0)
            {
                SkyRect(p, w, h, 8, 35, 16, 61, dark); SkyRect(p, w, h, 10, 22, 12, 14, mid); SkyRect(p, w, h, 12, 12, 8, 11, mid);
                for (var i = 0; i < 13; i++) SkyRect(p, w, h, 15 - i / 2, 13 - i, 2 + i, 1, i < 3 ? rim : dark);
                SkyRect(p, w, h, 0, 55, 9, 41, dark); SkyRect(p, w, h, 24, 45, 8, 51, dark); SkyRect(p, w, h, 25, 40, 6, 5, mid); SkyRect(p, w, h, 27, 36, 2, 4, rim);
                SkyRect(p, w, h, 7, 35, 1, 61, rim); SkyRect(p, w, h, 23, 35, 1, 61, new Color32(43, 57, 112, 220));
                foreach (var q in new[] { new[] { 12, 48 }, new[] { 18, 48 }, new[] { 12, 68 }, new[] { 18, 68 }, new[] { 14, 84 }, new[] { 19, 82 }, new[] { 2, 65 }, new[] { 3, 82 }, new[] { 27, 57 }, new[] { 28, 75 } }) SkyRect(p, w, h, q[0], q[1], 2, 3, q[0] < 6 ? dimgold : gold);
                SkyPut(p, w, h, 15, 4, gold); SkyPut(p, w, h, 16, 4, gold); SkyPut(p, w, h, 15, 5, new Color32(255, 182, 100, 245)); SkyPut(p, w, h, 16, 2, gold);
            }
            else
            {
                SkyRect(p, w, h, 10, 47, 20, 81, dark); SkyRect(p, w, h, 13, 27, 14, 21, mid); SkyRect(p, w, h, 15, 16, 10, 12, mid);
                for (var i = 0; i < 15; i++) SkyRect(p, w, h, 17 - i / 2, 17 - i, 5 + i, 1, i < 3 ? rim : dark);
                SkyRect(p, w, h, 3, 65, 8, 63, dark); SkyRect(p, w, h, 29, 56, 8, 72, dark);
                for (var i = 0; i < 12; i++) SkyRect(p, w, h, 6 - i / 2, 65 - i, 2 + i, 1, dark); for (var i = 0; i < 14; i++) SkyRect(p, w, h, 33 - i / 2, 56 - i, 2 + i, 1, dark);
                SkyRect(p, w, h, 9, 47, 1, 81, rim); SkyRect(p, w, h, 30, 47, 1, 81, new Color32(48, 67, 123, 220));
                // 钟楼表盘
                SkyCircle(p, w, h, 20, 38, 6.2f, new Color32(96, 122, 170, 245)); SkyCircle(p, w, h, 20, 38, 5.0f, new Color32(255, 227, 158, 245));
                SkyLine(p, w, h, 20, 38, 20, 34, 0.45f, new Color32(67, 51, 67, 255)); SkyLine(p, w, h, 20, 38, 23, 39, 0.45f, new Color32(67, 51, 67, 255));
                foreach (var q in new[] { new[] { 14, 60 }, new[] { 23, 60 }, new[] { 15, 80 }, new[] { 24, 80 }, new[] { 17, 103 }, new[] { 23, 107 }, new[] { 5, 79 }, new[] { 33, 69 }, new[] { 34, 96 } }) SkyRect(p, w, h, q[0], q[1], 2, 4, q[0] < 8 ? dimgold : gold);
            }
            return p;
        }

        static Color32[] SkyWisp()
        {
            const int w = 80, h = 16; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float env = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * x / (w - 1f))), 1.15f); float cy = 8f + Mathf.Sin(x * 0.09f) * 2.25f;
                float ty = (y - cy) / 2.1f; float a = env * Mathf.Exp(-0.5f * ty * ty) * 130f; if (a > 2f) p[(h - 1 - y) * w + x] = new Color32(236, 236, 255, (byte)a);
            }
            return p;
        }

        static Color32[] SkyShootingStar()
        {
            const int w = 48, h = 12; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var x = 0; x < 44; x++) for (var y = 0; y < h; y++)
            {
                float cy = 2.5f + (44 - x) * 0.155f; float wd = 0.25f + x / 44f * 1.45f; float a = Mathf.Pow(x / 43f, 1.7f) * Mathf.Clamp01(1f - Mathf.Abs(y - cy) / wd) * 220f;
                if (a > 3f) p[(h - 1 - y) * w + x] = new Color32(204, 236, 255, (byte)a);
            }
            SkyCircle(p, w, h, 44, 9, 2.4f, new Color32(159, 218, 255, 100)); SkyCircle(p, w, h, 44, 9, 1.35f, new Color32(255, 255, 246, 250));
            SkyLine(p, w, h, 44, 9, 41, 6, 0.35f, new Color32(229, 247, 255, 230));
            return p;
        }

        // ---------------------------------------------------------------- L4 裂缝：极光、冰晶、雪
        static Color32[] SkyAurora(int v)
        {
            const int w = 160, h = 56; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            Color32 lo = v == 0 ? new Color32(142, 81, 230, 255) : new Color32(229, 104, 218, 255);
            Color32 mid = v == 0 ? new Color32(72, 222, 211, 255) : new Color32(110, 162, 255, 255);
            Color32 hi = v == 0 ? new Color32(122, 255, 174, 255) : new Color32(104, 247, 231, 255);
            for (var band = 0; band < 3; band++)
                for (var x = 0; x < w; x++)
                {
                    float env = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * x / (w - 1f))), 0.72f);
                    float cy = 26f + band * 7f + Mathf.Sin(x * 0.055f + v * 1.7f + band * 1.15f) * (8.5f - band * 1.8f) + Mathf.Sin(x * 0.15f + band) * 2.4f;
                    float thick = 11f - band * 1.8f; for (var y = 0; y < h; y++)
                    {
                        float t = (y - cy) / thick; if (Mathf.Abs(t) >= 1f) continue;
                        float a = Mathf.Pow(1f - Mathf.Abs(t), 1.35f) * env * (172f - band * 24f);
                        int idx = (h - 1 - y) * w + x; if (a <= p[idx].a) continue;
                        Color32 c = t > 0f ? SkyMix(mid, lo, Mathf.Clamp01(t)) : SkyMix(mid, hi, Mathf.Clamp01(-t)); c.a = (byte)a; p[idx] = c;
                    }
                }
            return p;
        }

        static Color32[] SkyCrystal(int v)
        {
            const int w = 24, h = 40; var p = Fill(w, h, new Color32(0, 0, 0, 0)); float shift = v == 0 ? 0f : 1.2f;
            for (var y = 2; y <= 38; y++) for (var x = 3; x <= 20; x++)
            {
                float half; if (y < 13) half = 0.6f + (y - 2) * 0.52f; else if (y <= 23) half = 6.2f; else half = Mathf.Max(0.6f, 6.2f - (y - 23) * 0.42f);
                float dx = x - (11.5f + shift); if (Mathf.Abs(dx) > half) continue;
                bool edge = Mathf.Abs(dx) > half - 1.05f; Color32 c;
                if (edge) c = new Color32(27, 57, 117, 245); else { float t = Mathf.InverseLerp(2, 38, y); c = t < 0.32f ? new Color32(204, 253, 255, 255) : t < 0.65f ? new Color32(111, 224, 242, 255) : new Color32(65, 166, 226, 255); if (dx > 1.2f) c = SkyMix(c, new Color32(69, 103, 196, 255), 0.42f); if (dx < -2f && y < 22) c = SkyMix(c, Color.white, 0.30f); }
                SkyPut(p, w, h, x, y, c);
            }
            SkyLine(p, w, h, 8, 15, 15, 31, 0.3f, new Color32(215, 254, 255, 215));
            return p;
        }

        static Color32[] SkyIcePeak(int v)
        {
            int w = v == 0 ? 160 : 128, h = v == 0 ? 64 : 48; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            int[] cs = v == 0 ? new[] { 17, 48, 83, 115, 144 } : new[] { 16, 49, 80, 109 }; int[] hs = v == 0 ? new[] { 42, 58, 37, 51, 33 } : new[] { 39, 46, 30, 35 }; int[] ws = v == 0 ? new[] { 27, 35, 24, 32, 25 } : new[] { 28, 31, 25, 26 };
            for (var x = 0; x < w; x++)
            {
                float top = 0.35f; float jag = Mathf.Sin(x * 0.61f) * 1.15f + Mathf.Sin(x * 0.29f + 1f) * 0.8f;
                for (var i = 0; i < cs.Length; i++) { float d = Mathf.Abs(x - cs[i]); if (d < ws[i]) top = Mathf.Max(top, (1f - d / ws[i]) * hs[i] + jag); }
                for (var y = h - 1; y >= h - Mathf.CeilToInt(top); y--)
                {
                    float alt = (h - 1 - y) / Mathf.Max(1f, top); Color32 c = alt < 0.16f ? new Color32(186, 240, 249, 225) : alt < 0.47f ? new Color32(61, 148, 178, 210) : new Color32(16, 65, 96, 225);
                    if (((y + x / 5) % 9) == 0) c = SkyMix(c, new Color32(95, 199, 207, 255), 0.24f);
                    SkyPut(p, w, h, x, y, c);
                }
            }
            return p;
        }

        static Color32[] SkyRift()
        {
            const int w = 128, h = 32; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            int[] xs = { 8, 25, 39, 53, 67, 78, 93, 106, 120 }, ys = { 6, 13, 10, 20, 14, 23, 17, 25, 19 };
            for (var i = 0; i + 1 < xs.Length; i++) SkyLine(p, w, h, xs[i], ys[i], xs[i + 1], ys[i + 1], 2.8f, new Color32(77, 224, 255, 55));
            for (var i = 0; i + 1 < xs.Length; i++) SkyLine(p, w, h, xs[i], ys[i], xs[i + 1], ys[i + 1], 1.15f, new Color32(120, 246, 255, 200));
            for (var i = 0; i + 1 < xs.Length; i++) SkyLine(p, w, h, xs[i], ys[i], xs[i + 1], ys[i + 1], 0.35f, new Color32(249, 255, 255, 250));
            SkyLine(p, w, h, 53, 20, 43, 29, 1.2f, new Color32(101, 223, 255, 150)); SkyLine(p, w, h, 78, 23, 89, 30, 1.2f, new Color32(169, 139, 255, 150));
            SkyCircle(p, w, h, 67, 14, 1.3f, Color.white); SkyCircle(p, w, h, 93, 17, 1.1f, new Color32(224, 255, 255, 245));
            return p;
        }

        // ---------------------------------------------------------------- L5 熔心：火山、灰云、余烬
        static Color32[] SkyVolcano()
        {
            const int w = 160, h = 80; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float dx = x - 80f, dy = y - 24f, d = Mathf.Sqrt(dx * dx + dy * dy * 1.3f); if (d < 38f) { float a = Mathf.Pow(1f - d / 38f, 2.1f) * 94f; p[(h - 1 - y) * w + x] = new Color32(255, 94, 50, (byte)a); }
            }
            // 两侧黑曜石山脊：从贴图左右边缘的地平线逐渐隆起，绝不在边缘留下竖直/水平矩形截断。
            for (var x = 0; x < w; x++)
            {
                float edge = Mathf.Clamp01(Mathf.Min(x, w - 1 - x) / 32f);
                float peakL = 13f * Mathf.Exp(-((x - 23f) * (x - 23f)) / 470f), peakR = 15f * Mathf.Exp(-((x - 138f) * (x - 138f)) / 420f);
                float ridge = 81f - edge * (31f + peakL + peakR + Mathf.Sin(x * 0.19f + 0.8f) * 4.5f + Mathf.Sin(x * 0.073f) * 3f);
                for (var y = Mathf.Max(0, Mathf.FloorToInt(ridge)); y < h; y++) { Color32 c = (y < ridge + 5) ? new Color32(54, 30, 44, 245) : new Color32(30, 17, 28, 250); if (((x + y * 2) % 37) == 0) c = new Color32(79, 42, 51, 245); SkyPut(p, w, h, x, y, c); }
            }
            // 主火山锥
            for (var x = 20; x <= 140; x++)
            {
                float top = 22f + Mathf.Abs(x - 80f) * 0.70f + Mathf.Sin(x * 0.31f) * 0.8f;
                for (var y = Mathf.FloorToInt(top); y < h; y++)
                {
                    Color32 c = (y - top) < 3f ? new Color32(62, 36, 46, 248) : (((x / 3 + y / 5) & 1) == 0 ? new Color32(43, 25, 35, 250) : new Color32(34, 20, 31, 250));
                    if (Mathf.Abs(x - 80) < 10 && y < 29) c = (Mathf.Abs(x - 80) < 6 && y > 24) ? new Color32(255, 212, 110, 255) : new Color32(86, 32, 29, 245);
                    SkyPut(p, w, h, x, y, c);
                }
            }
            // 熔岩溪流：宽橙红+细亮黄芯
            float[][] streams = {
                new[] {76f,26f, 67f,45f, 58f,63f, 44f,79f}, new[] {85f,26f, 95f,42f, 107f,55f, 119f,68f, 127f,79f},
                new[] {82f,28f, 82f,41f, 88f,51f, 85f,66f, 92f,79f}, new[] {72f,26f, 60f,36f, 48f,48f, 36f,62f, 28f,72f}
            };
            foreach (var s in streams)
            {
                for (var i = 0; i + 3 < s.Length; i += 2) { SkyLine(p, w, h, s[i], s[i + 1], s[i + 2], s[i + 3], 0.68f, new Color32(235, 94, 43, 238)); SkyLine(p, w, h, s[i], s[i + 1], s[i + 2], s[i + 3], 0.24f, new Color32(255, 188, 100, 248)); }
            }
            // 飞溅的熔岩粒
            foreach (var q in new[] { new[] { 68, 20 }, new[] { 92, 18 }, new[] { 73, 12 }, new[] { 88, 9 }, new[] { 62, 9 }, new[] { 99, 11 } }) { SkyPut(p, w, h, q[0], q[1], new Color32(255, 202, 96, 245)); SkyPut(p, w, h, q[0] + 1, q[1], new Color32(255, 129, 59, 220)); }
            return p;
        }

        static Color32[] SkyAshCloud(int v)
        {
            const int w = 72, h = 32; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            float[][] c0 = { new[] { 14f, 18f, 11f }, new[] { 28f, 13f, 15f }, new[] { 44f, 17f, 13f }, new[] { 58f, 16f, 10f }, new[] { 36f, 21f, 11f }, new[] { 51f, 21f, 9f } };
            float[][] c1 = { new[] { 11f, 19f, 11f }, new[] { 25f, 16f, 13f }, new[] { 39f, 12f, 15f }, new[] { 55f, 15f, 12f }, new[] { 65f, 19f, 9f }, new[] { 46f, 21f, 9f } };
            var cs = v == 0 ? c0 : c1;
            Color32 b = new Color32(33, 23, 38, 232), m = new Color32(59, 36, 48, 224), r = new Color32(92, 53, 59, 190), hot = new Color32(231, 111, 61, 230);
            foreach (var c in cs) SkyCircle(p, w, h, (int)c[0], (int)c[1], c[2], b);
            foreach (var c in cs) SkyCircle(p, w, h, (int)c[0] - 1, (int)c[1] - 3, c[2] * 0.74f, m);
            foreach (var c in cs) SkyCircle(p, w, h, (int)c[0] - 3, (int)c[1] - 5, c[2] * 0.40f, r);
            // 云底被岩浆映亮的余烬边
            for (var x = 5; x < w - 4; x++)
            {
                int yb = 0; for (var y = h - 1; y >= 0; y--) if (p[(h - 1 - y) * w + x].a > 0) { yb = y; break; }
                if (yb > 0 && ((x * 7 + v * 3) % 11) < 5) { SkyPut(p, w, h, x, yb - 1, hot); SkyPut(p, w, h, x, yb, new Color32(255, 168, 86, 215)); }
            }
            return p;
        }

        static Color32[] SkyEmber()
        {
            const int w = 10, h = 10; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float dx = x - 4.5f, dy = y - 4.5f, d = Mathf.Sqrt(dx * dx + dy * dy); if (d < 4.6f) { float a = Mathf.Pow(1f - d / 4.6f, 2f) * 170f; if (a > 2f) p[(h - 1 - y) * w + x] = new Color32(255, 112, 48, (byte)a); }
            }
            SkyPut(p, w, h, 4, 3, new Color32(255, 244, 187, 255)); SkyPut(p, w, h, 5, 3, new Color32(255, 226, 130, 255)); SkyPut(p, w, h, 4, 4, new Color32(255, 250, 215, 255)); SkyPut(p, w, h, 5, 4, new Color32(255, 201, 92, 255)); SkyPut(p, w, h, 5, 5, new Color32(255, 155, 61, 235)); SkyPut(p, w, h, 4, 5, new Color32(255, 191, 88, 235));
            return p;
        }

        static Color32[] SkySnow()
        {
            const int w = 7, h = 7; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            SkyLine(p, w, h, 3, 0, 3, 6, 0.4f, new Color32(220, 249, 255, 225)); SkyLine(p, w, h, 0, 3, 6, 3, 0.4f, new Color32(220, 249, 255, 225));
            SkyPut(p, w, h, 3, 3, new Color32(255, 255, 246, 255)); SkyPut(p, w, h, 2, 2, new Color32(170, 235, 255, 180)); SkyPut(p, w, h, 4, 4, new Color32(170, 235, 255, 180));
            SkyPut(p, w, h, 4, 2, new Color32(170, 235, 255, 150)); SkyPut(p, w, h, 2, 4, new Color32(170, 235, 255, 150)); return p;
        }
    }
}
