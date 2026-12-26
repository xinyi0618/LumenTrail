using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 四位月相角色招牌动作的局内特效精灵（纯白+alpha，运行时由 BossFx 染色）。
    /// 以前四个人都是「光环 + 一圈星屑」，所以局内看起来也一样；这里给每人一套专属形状：
    ///   琳奈 = 水平光束 / 喷漆；心月狐 = 狐影 / 竖直落雷 / 满月；清宵 = 竖立剑光 / 琴弦 / 心剑；霜绯 = 霜蝶 / 地霜 / 六出雪。
    /// </summary>
    public static partial class PixelArt
    {
        static void FXDot(Color32[] p, int w, int h, float fx, float fy, float r, Color32 c)
        {
            int cx = Mathf.RoundToInt(fx), cy = Mathf.RoundToInt(fy), rr = Mathf.Max(0, Mathf.RoundToInt(r));
            for (var y = cy - rr; y <= cy + rr; y++) for (var x = cx - rr; x <= cx + rr; x++)
            {
                if (x < 0 || x >= w || y < 0 || y >= h) continue;
                var dx = x - fx; var dy = y - fy; if (dx * dx + dy * dy <= r * r + r * 0.55f) p[y * w + x] = c;
            }
        }

        static void FXLine(Color32[] p, int w, int h, float x0, float y0, float x1, float y1, float w0, float w1, Color32 c)
        {
            var len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            var n = Mathf.Max(1, Mathf.CeilToInt(len * 1.6f));
            for (var i = 0; i <= n; i++) { var t = i / (float)n; FXDot(p, w, h, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, Mathf.Max(0.4f, Mathf.Lerp(w0, w1, t)), c); }
        }

        static Color32[] SigFxBeam()
        {
            const int w = 48, h = 8; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var x = 0; x < w; x++)
            {
                var t = x / (w - 1f); var half = Mathf.Lerp(3.2f, 0.9f, t);
                for (var y = 0; y < h; y++)
                {
                    var d = Mathf.Abs(y - 3.5f);
                    if (d > half) continue;
                    p[y * w + x] = d < half * 0.45f ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, (byte)Mathf.RoundToInt(200f - 90f * t));
                }
            }
            return p;
        }

        static Color32[] SigFxPaint()
        {
            const int w = 16, h = 16; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            var c = new Color32(255, 255, 255, 235); var hi = new Color32(255, 255, 255, 255);
            FXDot(p, w, h, 8, 9, 3.6f, c); FXDot(p, w, h, 4.6f, 10.6f, 2f, c); FXDot(p, w, h, 11.2f, 10f, 1.8f, c); FXDot(p, w, h, 8.4f, 6.2f, 1.8f, c);
            FXDot(p, w, h, 7f, 9.6f, 1.3f, hi);
            for (var k = 0; k < 3; k++) for (var i = 0; i < 3 + k; i++) { var x = 5 + k * 3; var y = 6 - i; if (x < w && y >= 0) p[y * w + x] = c; }
            return p;
        }

        static Color32[] SigFxFox()
        {
            const int w = 40, h = 28; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            var fur = new Color32(255, 255, 255, 225); var shade = new Color32(255, 255, 255, 165); var light = new Color32(255, 255, 255, 255);
            for (var i = 0; i <= 8; i++) { var t = i / 8f; FXDot(p, w, h, 10f + 16f * t, 11f + Mathf.Sin(t * Mathf.PI) * 1.5f, 3.6f - 1.2f * t, fur); }
            FXDot(p, w, h, 29f, 14f, 4.2f, fur);
            for (var i = 0; i < 4; i++) FXDot(p, w, h, 31.5f + i * 1.5f, 14.2f - i * 0.4f, 2.2f - i * 0.45f, i == 3 ? light : fur);
            for (var i = 0; i < 4; i++) FXDot(p, w, h, 26f + i * 0.6f, 17f + i * 1.7f, 1.6f - i * 0.3f, i == 3 ? light : fur);
            for (var i = 0; i < 4; i++) FXDot(p, w, h, 30f + i * 0.5f, 17f + i * 1.6f, 1.5f - i * 0.3f, shade);
            FXDot(p, w, h, 31f, 15f, 0.8f, shade);
            for (var i = 0; i <= 9; i++) { var t = i / 9f; FXDot(p, w, h, 9f - 8f * t, 12f + 9f * t * t, 1.2f + 2.6f * Mathf.Sin(t * Mathf.PI * 0.9f), t > 0.75f ? light : (i % 2 == 0 ? fur : shade)); }
            FXLine(p, w, h, 24f, 9f, 28f, 4f, 1f, 0.8f, fur); FXLine(p, w, h, 20f, 8.5f, 22f, 3.5f, 1f, 0.8f, shade);
            FXLine(p, w, h, 12f, 9f, 7f, 4.5f, 1f, 0.8f, fur); FXLine(p, w, h, 15f, 8.5f, 12f, 3.5f, 1f, 0.8f, shade);
            return p;
        }

        static Color32[] SigFxBolt()
        {
            const int w = 12, h = 48; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            var outer = new Color32(255, 255, 255, 215); var core = new Color32(255, 255, 255, 255);
            float px = 6f, py = 47f;
            for (var i = 1; i <= 6; i++)
            {
                var t = i / 6f; var nx = 6f + (i % 2 == 0 ? 3.5f : -3.5f) * (i == 6 ? 0f : 1f); var ny = Mathf.Lerp(47f, 2f, t);
                FXLine(p, w, h, px, py, nx, ny, 1.7f, 1.5f, outer); FXLine(p, w, h, px, py, nx, ny, 0.7f, 0.6f, core);
                px = nx; py = ny;
            }
            FXDot(p, w, h, px, py, 2.6f, core);
            return p;
        }

        static Color32[] SigFxMoon()
        {
            const int w = 48, h = 48; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                var dx = x - 23.5f; var dy = y - 23.5f; var d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 22.5f) continue;
                p[y * w + x] = new Color32(255, 255, 255, d > 20.5f ? (byte)150 : (byte)205);
            }
            FXDot(p, w, h, 15f, 30f, 3.4f, new Color32(255, 255, 255, 150)); FXDot(p, w, h, 31f, 17f, 4.2f, new Color32(255, 255, 255, 150)); FXDot(p, w, h, 27f, 34f, 2.4f, new Color32(255, 255, 255, 150));
            return p;
        }

        static Color32[] SigFxSword()
        {
            const int w = 8, h = 40; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            var blade = new Color32(255, 255, 255, 235); var edge = new Color32(255, 255, 255, 255);
            for (var y = 6; y < h; y++) { var tip = y >= h - 4; p[y * w + 3] = tip ? edge : blade; if (!tip) { p[y * w + 4] = blade; p[y * w + 3] = edge; } }
            for (var x = 1; x <= 6; x++) p[5 * w + x] = edge;
            p[4 * w + 3] = blade; p[3 * w + 3] = blade; p[2 * w + 3] = edge;
            return p;
        }

        static Color32[] SigFxString()
        {
            const int w = 48, h = 2; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var x = 0; x < w; x++) p[x] = new Color32(255, 255, 255, (byte)(x < 3 || x > w - 4 ? 255 : 190));
            return p;
        }

        static Color32[] SigFxHeart()
        {
            const int w = 18, h = 16; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                var u = (x - 8.5f) / 6.5f; var v = (y - 7.5f) / 6.5f + 0.15f;
                var q = u * u + v * v - 1f;
                if (q * q * q - u * u * v * v * v > 0f) continue;
                p[y * w + x] = new Color32(255, 255, 255, (u < -0.1f && u > -0.75f && v > 0.15f && v < 0.8f) ? (byte)255 : (byte)215);
            }
            return p;
        }

        static Color32[] SigFxButterfly()
        {
            const int w = 22, h = 20; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            var wing = new Color32(255, 255, 255, 220); var hi = new Color32(255, 255, 255, 255); var edge = new Color32(255, 255, 255, 170);
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < 5; i++)
                {
                    FXDot(p, w, h, 11f + side * (1.6f + i * 1.05f), 11f - 2.0f + i * i * 0.27f, Mathf.Max(1.1f, 5.2f - i * 0.65f), i == 4 ? edge : wing);
                    FXDot(p, w, h, 11f + side * (1.3f + i * 0.82f), 9.6f + i * i * 0.24f, Mathf.Max(0.85f, 4.8f - i * 0.55f), i == 4 ? edge : wing);
                }
                FXDot(p, w, h, 11f + side * 2.6f, 11.6f, 2.0f, hi);
                FXLine(p, w, h, 11f + side * 0.8f, 14f, 11f + side * 3.4f, 17.2f, 0.5f, 0.5f, edge);
            }
            for (var y = 5; y <= 14; y++) { p[y * w + 11] = edge; p[y * w + 10] = edge; }
            return p;
        }

        static Color32[] SigFxFrost()
        {
            const int w = 56, h = 12; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                var dx = (x - 27.5f) / 26.5f; var dy = (y - 5.5f) / 5.5f; var q = dx * dx + dy * dy;
                if (q > 1f || q < 0.42f) continue;
                p[y * w + x] = new Color32(255, 255, 255, Mathf.Abs(q - 0.72f) < 0.1f ? (byte)255 : (byte)170);
            }
            for (var k = 0; k < 8; k++) { var a = (k * 45f + 10f) * Mathf.Deg2Rad; FXLine(p, w, h, 27.5f + Mathf.Cos(a) * 14.5f, 5.5f + Mathf.Sin(a) * 3f, 27.5f + Mathf.Cos(a) * 26.5f, 5.5f + Mathf.Sin(a) * 5.5f + 2f, 1.2f, 0.4f, new Color32(255, 255, 255, 255)); }
            return p;
        }

        static Color32[] SigFxSnow()
        {
            const int w = 17, h = 17; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            var c = new Color32(255, 255, 255, 235); var core = new Color32(255, 255, 255, 255);
            for (var k = 0; k < 6; k++)
            {
                var a = (k * 60f + 15f) * Mathf.Deg2Rad; var ex = 8f + Mathf.Cos(a) * 7.5f; var ey = 8f + Mathf.Sin(a) * 7.5f;
                FXLine(p, w, h, 8f, 8f, ex, ey, 0.5f, 0.5f, c);
                var bx = 8f + Mathf.Cos(a) * 4.6f; var by = 8f + Mathf.Sin(a) * 4.6f;
                for (var q = 0; q < 2; q++) { var b = a + (q == 0 ? 42f : -42f) * Mathf.Deg2Rad; FXLine(p, w, h, bx, by, bx + Mathf.Cos(b) * 2.6f, by + Mathf.Sin(b) * 2.6f, 0.5f, 0.5f, c); }
            }
            FXDot(p, w, h, 8f, 8f, 1.2f, core);
            return p;
        }
    }
}
