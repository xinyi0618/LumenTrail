using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 月相商城四位角色的招牌动作（4帧×96×120）第二轮重做。
    /// 第一轮仍然让四个人都带一条「左下↔右上/右下↔左上」的大斜刃，所以剪影还是像。
    /// 这一轮按角色人设与常驻特性重排动作，四个人的身体运动方式、特效几何、构图都不同：
    ///   琳奈「折光溢彩」   街头涂鸦·佩枪：滑铲取粉 → 冲刺取青 → 腾空取黄 → 三色平射+棱镜（全是水平/垂直直线与喷漆）
    ///   心月狐「万相照心」 岁主·引导者：身体几乎不动，动作由身后的狐尾扇、跃出的狐影、垂直落雷、身后满月完成
    ///   清宵「天地弦心剑」 清冷剑仙·琴剑双绝：站姿不动，横向琴弦 + 竖立护体剑光 + 心剑一线 + 归鞘
    ///   霜绯「霜华祓舞」   雪巫剑姬·踏雪寻珍：凌空 → 落地跪姿绽地霜 → 霜蝶呈V字飞出寻珍 → 收刃栖蝶
    /// 只重画招牌动作帧；战斗判定、Buff、数值、其余动作均未改。
    /// </summary>
    public static partial class PixelArt
    {
        static Color32 PAC(int rgb, byte a = 255) { return new Color32((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), a); }

        /// <summary>仅供美术校验/导出使用：为 true 时招牌动作帧只输出身体层（不画特效）。运行时恒为 false。</summary>
        public static bool PaidActionBodyOnly;

        // 新编排用连续位移量写姿态，落像素时四舍五入到整格；旧动作的 int 重载保持不变。
        static Color32[] PTransformCanvas(Color32[] src, int w, int h, float pivotX, float pivotY,
            float angleDeg, float scaleX, float scaleY, float dx, float dy, bool flipX)
        {
            return PTransformCanvas(src, w, h, pivotX, pivotY, angleDeg, scaleX, scaleY, Mathf.RoundToInt(dx), Mathf.RoundToInt(dy), flipX);
        }

        // 与 PTransformCanvas（角度恒为 0）一致的坐标换算，用来把核心美术里的锚点（枪口/玉阙/刀尖）映射到新构图。
        static Vector2 PAPt(float x, float y, float sx, float sy, float dx, float dy)
        {
            return new Vector2(48f + (x - 48f) * sx + dx, 3f + (y - 3f) * sy + dy);
        }
        static Vector2 PASqPt(Vector2 v, float factor, float lift) { return new Vector2(v.x, v.y * factor + lift); }

        static void PADot(Color32[] p, float fx, float fy, float r, Color32 c)
        {
            int cx = Mathf.RoundToInt(fx), cy = Mathf.RoundToInt(fy), rr = Mathf.Max(0, Mathf.RoundToInt(r));
            for (var y = cy - rr; y <= cy + rr; y++) for (var x = cx - rr; x <= cx + rr; x++)
            {
                if (x < 0 || x >= SW || y < 0 || y >= SH) continue;
                var dx = x - fx; var dy = y - fy; if (dx * dx + dy * dy <= r * r + r * 0.55f) p[y * SW + x] = c;
            }
        }

        // 直线笔触：起笔粗、收笔细。本轮所有角色的光束/弦/剑都用直线，不再用弧形刀光。
        static void PALine(Color32[] p, float x0, float y0, float x1, float y1, float w0, float w1, Color32 c)
        {
            var len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            var n = Mathf.Max(1, Mathf.CeilToInt(len * 1.6f));
            for (var i = 0; i <= n; i++)
            {
                var t = i / (float)n;
                PADot(p, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, Mathf.Max(0.4f, Mathf.Lerp(w0, w1, t)), c);
            }
        }

        static void PABeam(Color32[] p, float x0, float y0, float x1, float y1, float w, Color32 outer, Color32 inner, Color32 hot)
        {
            PALine(p, x0, y0, x1, y1, w * 1.5f, w * 1.0f, outer);
            PALine(p, x0, y0, x1, y1, w * 0.9f, w * 0.6f, inner);
            PALine(p, x0, y0, x1, y1, w * 0.4f, w * 0.3f, hot);
        }

        // 竖直落雷：自上而下的折线，只有心月狐使用。
        static void PAZigzag(Color32[] p, float x, float yTop, float yBottom, float amp, int segs, float w, Color32 outer, Color32 core)
        {
            float px = x, py = yTop;
            for (var i = 1; i <= segs; i++)
            {
                var t = i / (float)segs;
                var nx = x + (i % 2 == 0 ? amp : -amp) * (i == segs ? 0f : 1f);
                var ny = Mathf.Lerp(yTop, yBottom, t);
                PALine(p, px, py, nx, ny, w, w * 0.9f, outer);
                PALine(p, px, py, nx, ny, w * 0.45f, w * 0.4f, core);
                px = nx; py = ny;
            }
            PADot(p, px, py, w * 1.6f, core);
        }

        // 竖立剑光：细长剑身 + 护手 + 剑柄，只有清宵使用。
        static void PAVertSword(Color32[] p, int x, int yBottom, int height, Color32 blade, Color32 edge, Color32 guard, bool pointUp)
        {
            for (var i = 0; i < height; i++)
            {
                var y = pointUp ? yBottom + i : yBottom - i;
                var tip = i >= height - 4;
                if (tip) { SPoint(p, x, y, edge); continue; }
                SPoint(p, x, y, blade); SPoint(p, x + 1, y, blade); SPoint(p, x, y, edge);
            }
            SRect(p, x - 2, yBottom, 5, 1, guard);
            var g = pointUp ? -1 : 1;
            SPoint(p, x, yBottom + g, guard); SPoint(p, x, yBottom + g * 2, guard); SPoint(p, x, yBottom + g * 3, edge);
        }

        static void PAHeart(Color32[] p, float cx, float cy, float s, Color32 fill, Color32 hi)
        {
            for (var y = Mathf.FloorToInt(cy - s * 1.3f); y <= Mathf.CeilToInt(cy + s * 1.3f); y++)
                for (var x = Mathf.FloorToInt(cx - s * 1.4f); x <= Mathf.CeilToInt(cx + s * 1.4f); x++)
                {
                    if (x < 0 || x >= SW || y < 0 || y >= SH) continue;
                    var u = (x - cx) / s; var v = (y - cy) / s + 0.15f;
                    var q = u * u + v * v - 1f;
                    if (q * q * q - u * u * v * v * v > 0f) continue;
                    p[y * SW + x] = (u < -0.1f && u > -0.75f && v > 0.15f && v < 0.8f) ? hi : fill;
                }
        }

        // 街头喷漆：一团不规则颜料 + 向下滴落，只有琳奈使用。
        static void PAPaintSplat(Color32[] p, float cx, float cy, float r, Color32 c, Color32 hi)
        {
            PADot(p, cx, cy, r, c);
            PADot(p, cx - r * 0.9f, cy + r * 0.5f, r * 0.55f, c);
            PADot(p, cx + r * 0.85f, cy + r * 0.35f, r * 0.5f, c);
            PADot(p, cx + r * 0.1f, cy - r * 0.75f, r * 0.5f, c);
            PADot(p, cx - r * 0.25f, cy + r * 0.2f, r * 0.4f, hi);
            for (var k = -1; k <= 1; k++)
            {
                var dx = Mathf.RoundToInt(cx + k * r * 0.6f);
                var len = Mathf.RoundToInt(r * (1.1f + 0.5f * Mathf.Abs(k)));
                for (var i = 0; i < len; i++) SPoint(p, dx, Mathf.RoundToInt(cy - r * 0.6f) - i, c);
            }
        }

        // 侧身跃狐：身体、头、尖吻、双耳、扫尾、四肢，只有心月狐使用。
        static void PAFoxSpirit(Color32[] p, float cx, float cy, float s, int dir, Color32 fur, Color32 shade, Color32 light)
        {
            var d = dir >= 0 ? 1 : -1;
            for (var i = 0; i <= 8; i++) { var t = i / 8f; PADot(p, cx - d * s * 8f + d * s * 16f * t, cy + Mathf.Sin(t * Mathf.PI) * s * 1.5f, s * (3.6f - 1.2f * t), fur); }
            var hx = cx + d * s * 11f; var hy = cy + s * 3f;
            PADot(p, hx, hy, s * 4.2f, fur);
            WPoly(p, new[] { Mathf.RoundToInt(hx), Mathf.RoundToInt(hx + d * s * 3f), Mathf.RoundToInt(hx + d * s * 7f), Mathf.RoundToInt(hx + d * s * 2f) },
                new[] { Mathf.RoundToInt(hy + s * 2f), Mathf.RoundToInt(hy + s * 2.6f), Mathf.RoundToInt(hy - s * 0.4f), Mathf.RoundToInt(hy - s * 2.6f) }, fur);
            WPoly(p, new[] { Mathf.RoundToInt(hx - d * s * 3f), Mathf.RoundToInt(hx - d * s * 0.5f), Mathf.RoundToInt(hx - d * s * 3.6f) },
                new[] { Mathf.RoundToInt(hy + s * 3f), Mathf.RoundToInt(hy + s * 3.6f), Mathf.RoundToInt(hy + s * 8.5f) }, fur);
            WPoly(p, new[] { Mathf.RoundToInt(hx + d * s * 0.6f), Mathf.RoundToInt(hx + d * s * 3f), Mathf.RoundToInt(hx + d * s * 1.2f) },
                new[] { Mathf.RoundToInt(hy + s * 3.2f), Mathf.RoundToInt(hy + s * 3f), Mathf.RoundToInt(hy + s * 8f) }, shade);
            SPoint(p, Mathf.RoundToInt(hx + d * s * 2.2f), Mathf.RoundToInt(hy + s * 0.8f), light);
            SPoint(p, Mathf.RoundToInt(hx + d * s * 3.2f), Mathf.RoundToInt(hy + s * 0.8f), light);
            for (var i = 0; i <= 9; i++)
            {
                var t = i / 9f;
                PADot(p, cx - d * s * (9f + 9f * t), cy + s * (1f + 9f * t * t), s * (1.2f + 2.6f * Mathf.Sin(t * Mathf.PI * 0.9f)), t > 0.75f ? light : (i % 2 == 0 ? fur : shade));
            }
            SLine(p, Mathf.RoundToInt(cx + d * s * 6f), Mathf.RoundToInt(cy - s * 2f), Mathf.RoundToInt(cx + d * s * 10f), Mathf.RoundToInt(cy - s * 7f), 2, fur);
            SLine(p, Mathf.RoundToInt(cx + d * s * 2f), Mathf.RoundToInt(cy - s * 2.5f), Mathf.RoundToInt(cx + d * s * 4f), Mathf.RoundToInt(cy - s * 7.5f), 2, shade);
            SLine(p, Mathf.RoundToInt(cx - d * s * 6f), Mathf.RoundToInt(cy - s * 2f), Mathf.RoundToInt(cx - d * s * 11f), Mathf.RoundToInt(cy - s * 6.5f), 2, fur);
            SLine(p, Mathf.RoundToInt(cx - d * s * 3f), Mathf.RoundToInt(cy - s * 2.5f), Mathf.RoundToInt(cx - d * s * 6f), Mathf.RoundToInt(cy - s * 7.5f), 2, shade);
        }

        // 身后狐尾扇：从腰后向上向两侧展开的尾焰，只有心月狐使用。
        static void PATailFan(Color32[] p, float cx, float cy, int n, float spreadDeg, float len, float w, Color32 root, Color32 mid, Color32 tip)
        {
            for (var i = 0; i < n; i++)
            {
                var t = n == 1 ? 0.5f : i / (float)(n - 1);
                var ang = (90f + (t - 0.5f) * spreadDeg) * Mathf.Deg2Rad;
                for (var k = 0; k <= 26; k++)
                {
                    var u = k / 26f;
                    var a = ang + Mathf.Sin(u * Mathf.PI * 0.9f) * 0.38f * (t - 0.5f);
                    var r = len * u;
                    var rad = w * (0.45f + 0.85f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 0.92f + 0.04f)));
                    PADot(p, cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r, Mathf.Max(0.8f, rad), u < 0.28f ? root : (u < 0.76f ? mid : tip));
                }
            }
        }

        static void PASnow(Color32[] p, float cx, float cy, float r, Color32 c, Color32 core)
        {
            for (var k = 0; k < 6; k++)
            {
                float a = (k * 60f + 15f) * Mathf.Deg2Rad; float ex = cx + Mathf.Cos(a) * r; float ey = cy + Mathf.Sin(a) * r;
                SLine(p, Mathf.RoundToInt(cx), Mathf.RoundToInt(cy), Mathf.RoundToInt(ex), Mathf.RoundToInt(ey), 1, c);
                float bx = cx + Mathf.Cos(a) * r * 0.62f; float by = cy + Mathf.Sin(a) * r * 0.62f;
                for (var q = 0; q < 2; q++)
                {
                    float b = a + (q == 0 ? 42f : -42f) * Mathf.Deg2Rad;
                    SLine(p, Mathf.RoundToInt(bx), Mathf.RoundToInt(by), Mathf.RoundToInt(bx + Mathf.Cos(b) * r * 0.34f), Mathf.RoundToInt(by + Mathf.Sin(b) * r * 0.34f), 1, c);
                }
            }
            PADot(p, cx, cy, Mathf.Max(1.1f, r * 0.16f), core);
        }

        static void PAButterfly(Color32[] p, int cx, int cy, float s, Color32 wing, Color32 wingHi, Color32 edge, Color32 core)
        {
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < 5; i++)
                {
                    float rx = s * (0.52f - i * 0.065f); float ry = s * (0.48f - i * 0.055f);
                    PADot(p, cx + side * (s * 0.16f + i * s * 0.105f), cy - s * 0.20f + i * i * s * 0.027f, Mathf.Max(1.1f, rx), i == 4 ? edge : wing);
                    PADot(p, cx + side * (s * 0.13f + i * s * 0.082f), cy + s * 0.02f + i * i * s * 0.024f, Mathf.Max(0.85f, ry), i == 4 ? edge : wing);
                }
                PADot(p, cx + side * s * 0.26f, cy - s * 0.14f, s * 0.20f, wingHi);
                SLine(p, cx + Mathf.RoundToInt(side * s * 0.08f), cy - Mathf.RoundToInt(s * 0.30f), cx + Mathf.RoundToInt(side * s * 0.34f), cy - Mathf.RoundToInt(s * 0.62f), 1, edge);
                SLine(p, cx + Mathf.RoundToInt(side * s * 0.12f), cy - Mathf.RoundToInt(s * 0.10f), cx + Mathf.RoundToInt(side * s * 0.55f), cy - Mathf.RoundToInt(s * 0.15f), 1, edge);
            }
            SLine(p, cx, cy - Mathf.RoundToInt(s * 0.42f), cx, cy + Mathf.RoundToInt(s * 0.56f), 2, edge);
            PADot(p, cx, cy - s * 0.12f, s * 0.14f, wingHi); PADot(p, cx, cy + s * 0.16f, s * 0.10f, core);
        }

        // 地面霜环：贴地的扁椭圆冰圈 + 冰棱，只有霜绯使用。
        static void PAFrostRing(Color32[] p, float cx, float cy, float rx, float ry, Color32 c, Color32 hi)
        {
            for (var y = 0; y < SH; y++) for (var x = 0; x < SW; x++)
            {
                var dx = (x - cx) / rx; var dy = (y - cy) / ry; var q = dx * dx + dy * dy;
                if (q > 1f || q < 0.42f) continue;
                p[y * SW + x] = Mathf.Abs(q - 0.72f) < 0.1f ? hi : c;
            }
            for (var k = 0; k < 8; k++)
            {
                var a = (k * 45f + 10f) * Mathf.Deg2Rad;
                PALine(p, cx + Mathf.Cos(a) * rx * 0.55f, cy + Mathf.Sin(a) * ry * 0.55f, cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry + 2f, 1.3f, 0.4f, hi);
            }
        }

        // 蝶的飞行轨迹：一串由近及远的光点。
        static void PATrail(Color32[] p, float x0, float y0, float x1, float y1, float bend, int n, float r, Color32 c)
        {
            for (var i = 1; i <= n; i++)
            {
                var t = i / (float)n; var u = 1f - t;
                var x = u * u * x0 + 2f * u * t * ((x0 + x1) * 0.5f) + t * t * x1;
                var y = u * u * y0 + 2f * u * t * ((y0 + y1) * 0.5f + bend) + t * t * y1;
                PADot(p, x, y, r * (0.5f + 0.5f * t), c);
            }
        }

        static Color32[] PAOverlay(Color32[] back, Color32[] front)
        {
            var px = new Color32[SW * SH];
            for (var i = 0; i < px.Length; i++) px[i] = front[i].a > 0 ? front[i] : back[i];
            return px;
        }

        static Color32[] PAEmpty() { return Fill(SW, SH, new Color32(0, 0, 0, 0)); }

        // ============================================================ 琳奈 · 折光溢彩（枪手：全是直线与喷漆）
        static Color32[] PaidLinSignature(CharacterDef d, int f)
        {
            var y0 = PAC(0xFFD16A); var c0 = PAC(0x58E8E3); var p0 = PAC(0xFF88C8); var mint = PAC(0xB7FFD9); var white = PAC(0xFFFFF4);
            var pinkHi = PAC(0xFFE1F1); var cyanHi = PAC(0xD9FFFF); var deepC = PAC(0x398C9E, 190);
            if (f == 0)
            {
                // 滑铲取粉：整个人压到贴地，枪口朝右下，身后拖一条粉色喷漆。
                var body = WWCore(d, -1, 0, false, 3); SOutline(body);
                body = SWSquash(body, 0.70f, 2);
                body = PTransformCanvas(body, SW, SH, 48f, 3f, 0f, 0.80f, 0.80f, -14f, 0f, false);
                var ms = PASqPt(new Vector2(86f, 52f), 0.70f, 2f); var m = PAPt(ms.x, ms.y, 0.80f, 0.80f, -14f, 0f);
                if (PaidActionBodyOnly) return body;
                PALine(body, 1f, 3f, 60f, 4f, 2.4f, 1.0f, p0);
                PALine(body, 4f, 6f, 40f, 6f, 1.2f, 0.5f, pinkHi);
                PAPaintSplat(body, 18f, 11f, 4f, p0, pinkHi); PAPaintSplat(body, 38f, 15f, 3.2f, p0, pinkHi); PAPaintSplat(body, 54f, 9f, 2.6f, p0, pinkHi);
                PADot(body, m.x, m.y, 2.4f, p0); PADot(body, m.x, m.y, 1.2f, white);
                SLine(body, Mathf.RoundToInt(m.x) - 3, Mathf.RoundToInt(m.y) + 2, Mathf.RoundToInt(m.x) - 10, Mathf.RoundToInt(m.y) + 5, 1, pinkHi);
                SCircle(body, 76, 74, 1, p0); SCircle(body, 84, 92, 1, p0); SCircle(body, 70, 100, 1, pinkHi);
                return body;
            }
            if (f == 1)
            {
                // 冲刺取青：身体压扁前冲，头顶与脚下的青色速度线，枪口平射一束青光。
                var body = WWCore(d, -1, 4, false, 0); SOutline(body);
                body = PTransformCanvas(body, SW, SH, 48f, 3f, 0f, 0.88f, 0.74f, -16f, 4f, false);
                var m = PAPt(89f, 74f, 0.88f, 0.74f, -16f, 4f);
                if (PaidActionBodyOnly) return body;
                SLine(body, 0, 96, 58, 96, 1, deepC); SLine(body, 4, 103, 44, 103, 2, c0); SLine(body, 0, 110, 34, 110, 1, mint);
                SLine(body, 0, 2, 70, 2, 2, c0); SLine(body, 6, 6, 52, 6, 1, deepC);
                PABeam(body, m.x, m.y, 95f, m.y, 1.5f, c0, cyanHi, white);
                WStar(body, Mathf.RoundToInt(m.x), Mathf.RoundToInt(m.y), 3, white);
                return body;
            }
            if (f == 2)
            {
                // 腾空取黄：收腿跃起，枪口朝上打出一束竖直的黄光。
                var body = WWCore(d, -1, 1, false, 1); SOutline(body);
                body = PTransformCanvas(body, SW, SH, 48f, 3f, 0f, 0.80f, 0.80f, -10f, 12f, false);
                var m = PAPt(88f, 88f, 0.80f, 0.80f, -10f, 12f);
                if (PaidActionBodyOnly) return body;
                PABeam(body, m.x, m.y, m.x + 16f, 118f, 1.6f, y0, PAC(0xFFF1B7), white);
                WStar(body, Mathf.RoundToInt(m.x), Mathf.RoundToInt(m.y), 3, y0);
                for (var i = 0; i < 4; i++) SLine(body, 26 + i * 7, 3 + i, 26 + i * 7, 12 + i * 3, 1, i % 2 == 0 ? y0 : PAC(0xFFF1B7));
                SCircle(body, 82, 40, 1, y0); SCircle(body, 16, 60, 1, y0); SCircle(body, 88, 70, 1, white);
                return body;
            }
            // 三色齐发：站定，枪口向右平射黄/青/粉三道平行光，末端一块棱镜。
            var px = WWCore(d, -1, 0, true, 0); SOutline(px);
            px = PTransformCanvas(px, SW, SH, 48f, 3f, 0f, 0.80f, 0.80f, -20f, 0f, false);
            var mm = PAPt(89f, 74f, 0.80f, 0.80f, -20f, 0f);
            if (PaidActionBodyOnly) return px;
            PABeam(px, mm.x, mm.y, 86f, mm.y, 1.3f, c0, cyanHi, white);
            PABeam(px, mm.x, mm.y + 4f, 86f, mm.y + 4f, 1.3f, y0, PAC(0xFFF1B7), white);
            PABeam(px, mm.x, mm.y - 4f, 86f, mm.y - 4f, 1.3f, p0, pinkHi, white);
            WPoly(px, new[] { 86, 94, 86 }, new[] { Mathf.RoundToInt(mm.y) - 9, Mathf.RoundToInt(mm.y), Mathf.RoundToInt(mm.y) + 9 }, PAC(0xD8FFFF, 235));
            SLine(px, 86, Mathf.RoundToInt(mm.y) - 9, 94, Mathf.RoundToInt(mm.y), 1, c0); SLine(px, 94, Mathf.RoundToInt(mm.y), 86, Mathf.RoundToInt(mm.y) + 9, 1, y0); SLine(px, 86, Mathf.RoundToInt(mm.y) + 9, 86, Mathf.RoundToInt(mm.y) - 9, 1, p0);
            WStar(px, Mathf.RoundToInt(mm.x), Mathf.RoundToInt(mm.y), 3, white);
            PAPaintSplat(px, 74f, 12f, 3f, p0, pinkHi); PAPaintSplat(px, 86f, 16f, 2.4f, y0, PAC(0xFFF1B7));
            return px;
        }

        // ============================================================ 心月狐 · 万相照心（身体不动，动的是狐尾/狐影/落雷/满月）
        static Color32[] PaidFoxSignature(CharacterDef d, int f)
        {
            var gold = PAC(0xFFE18C); var pale = PAC(0xFFF5CE); var red = PAC(0xF0475C); var redDeep = PAC(0xA81E2E); var jade = PAC(0x7BEFE4); var white = PAC(0xFFFFF5);
            var sig = (f == 1 || f == 3) ? 1 : 0;
            var body = WWCore(d, -1, 0, f == 2, sig); SOutline(body);
            body = PTransformCanvas(body, SW, SH, 48f, 3f, 0f, 0.86f, 0.86f, 0f, 0f, false);
            var orb = PAPt(sig == 1 ? 76f : 75f, sig == 1 ? 87f : 83f, 0.86f, 0.86f, 0f, 0f);
            if (PaidActionBodyOnly) return body;
            var back = PAEmpty();
            if (f == 0)
            {
                // 开尾：七条狐尾在身后扇开，轮廓从「一个人」变成「人 + 尾屏」。
                PATailFan(back, 48f, 44f, 7, 170f, 64f, 5.5f, gold, PAC(0xFBFCFA), red);
                var px = PAOverlay(back, body);
                PADot(px, orb.x, orb.y, 5f, PAC(0xFFE18C, 120)); PADot(px, orb.x, orb.y, 2.4f, white);
                SCircle(px, 14, 30, 1, jade); SCircle(px, 82, 26, 1, gold); SCircle(px, 8, 62, 1, pale); SCircle(px, 88, 58, 1, red);
                return px;
            }
            if (f == 1)
            {
                // 狐影出：尾屏收成三尾，一只青玉狐影从右肩上方跃出。
                PATailFan(back, 48f, 44f, 3, 70f, 48f, 5f, gold, PAC(0xFBFCFA), red);
                var px = PAOverlay(back, body);
                PAFoxSpirit(px, 80f, 100f, 1.0f, 1, PAC(0x7BEFE4, 185), PAC(0x3BB8C4, 170), PAC(0xE8FFFF, 245));
                PADot(px, 62f, 97f, 1.6f, jade); PADot(px, 55f, 99f, 1.2f, white); PADot(px, 48f, 101f, 0.9f, jade);
                PADot(px, orb.x, orb.y, 4.5f, PAC(0xFFE18C, 120)); PADot(px, orb.x, orb.y, 2.2f, white);
                return px;
            }
            if (f == 2)
            {
                // 分形金雷：左右各一只金狐影，两道竖直落雷自天而降。
                PATailFan(back, 48f, 44f, 5, 120f, 52f, 5f, gold, PAC(0xFBFCFA), red);
                var px = PAOverlay(back, body);
                PAFoxSpirit(px, 16f, 96f, 0.85f, -1, PAC(0xFFD27A, 200), PAC(0xD85768, 185), PAC(0xFFF8DC, 250));
                PAFoxSpirit(px, 80f, 96f, 0.85f, 1, PAC(0xFFD27A, 200), PAC(0xD85768, 185), PAC(0xFFF8DC, 250));
                PAZigzag(px, 9f, 119f, 42f, 4f, 6, 1.5f, gold, white);
                PAZigzag(px, 87f, 119f, 42f, 4f, 6, 1.5f, gold, white);
                WStar(px, 9, 40, 3, pale); WStar(px, 87, 40, 3, pale);
                return px;
            }
            // 照心：身后一轮满月，掌中玉阙亮起。
            PADot(back, 48f, 84f, 37f, PAC(0xFFEFB5, 215)); PADot(back, 48f, 84f, 34f, PAC(0xFFF8DC, 230));
            PADot(back, 36f, 93f, 4.5f, PAC(0xF0D998, 215)); PADot(back, 60f, 76f, 5.5f, PAC(0xF0D998, 215)); PADot(back, 54f, 100f, 3.2f, PAC(0xF0D998, 215));
            var pm = PAOverlay(back, body);
            PADot(pm, orb.x, orb.y, 6f, PAC(0xFFE18C, 125)); PADot(pm, orb.x, orb.y, 3f, white);
            SCircle(pm, 12, 24, 1, gold); SCircle(pm, 84, 20, 1, pale); SCircle(pm, 20, 52, 1, white); SCircle(pm, 78, 48, 1, gold);
            return pm;
        }

        // ============================================================ 清宵 · 天地弦心剑（站姿不动：横弦 + 竖剑 + 心剑）
        static Color32[] PaidQingSignature(CharacterDef d, int f)
        {
            var teal = PAC(0x52DDD6); var cyan = PAC(0xB8FFF4); var white = PAC(0xFFFFFA); var gold = PAC(0xFFE7A1); var dim = PAC(0x3EA7AA, 175); var deep = PAC(0x28767D, 150);
            var sig = f == 0 ? 3 : (f == 1 ? 0 : (f == 2 ? 1 : 3));
            var body = WWCore(d, -1, 0, f == 3, sig); SOutline(body);
            body = PTransformCanvas(body, SW, SH, 48f, 3f, 0f, 0.80f, 0.80f, 0f, 0f, false);
            var chest = PAPt(48f, 66f, 0.80f, 0.80f, 0f, 0f);
            if (PaidActionBodyOnly) return body;
            var back = PAEmpty();
            if (f == 0)
            {
                // 按剑·起弦：五根横向琴弦贯穿画面，剑尖点地。
                for (var i = 0; i < 5; i++) { SLine(back, 0, 30 + i * 8, 95, 30 + i * 8, 1, i % 2 == 0 ? dim : deep); SPoint(back, 2, 30 + i * 8, gold); SPoint(back, 93, 30 + i * 8, gold); }
                var px = PAOverlay(back, body);
                WStar(px, 8, 46, 2, gold); WStar(px, 88, 54, 2, cyan); SCircle(px, 20, 38, 1, white); SCircle(px, 80, 70, 1, teal);
                return px;
            }
            if (f == 1)
            {
                // 凝剑三层：三道竖立剑光在左右升起。
                for (var i = 0; i < 5; i++) SLine(back, 0, 30 + i * 8, 95, 30 + i * 8, 1, deep);
                var px = PAOverlay(back, body);
                PAVertSword(px, 5, 18, 48, cyan, white, gold, true);
                PAVertSword(px, 11, 46, 44, cyan, white, gold, true);
                PAVertSword(px, 90, 24, 50, cyan, white, gold, true);
                WStar(px, 5, 68, 2, white); WStar(px, 11, 92, 2, white); WStar(px, 90, 76, 2, white);
                return px;
            }
            if (f == 2)
            {
                // 心剑归宗：五层剑光在身后竖成一排，胸口凝出心剑并向右一线飞出。
                PAVertSword(back, 4, 30, 50, teal, cyan, gold, true);
                PAVertSword(back, 10, 52, 46, teal, cyan, gold, true);
                PAVertSword(back, 86, 30, 50, teal, cyan, gold, true);
                PAVertSword(back, 92, 52, 46, teal, cyan, gold, true);
                PAVertSword(back, 48, 98, 20, teal, cyan, gold, true);
                var px = PAOverlay(back, body);
                PAHeart(px, chest.x, chest.y, 6.5f, cyan, white);
                PALine(px, chest.x + 8f, chest.y, 86f, chest.y, 1.3f, 0.5f, white);
                PAHeart(px, 89f, chest.y, 3.6f, cyan, white);
                return px;
            }
            // 归鞘：身后只留一道长剑光，弦断两截。
            PAVertSword(back, 86, 20, 88, teal, cyan, gold, true);
            var ps = PAOverlay(back, body);
            SLine(ps, 2, 40, 30, 43, 1, dim); SLine(ps, 40, 38, 72, 41, 1, dim);
            SCircle(ps, 8, 44, 1, gold); SCircle(ps, 30, 45, 1, cyan); SCircle(ps, 70, 43, 1, white);
            return ps;
        }

        // ============================================================ 霜绯 · 霜华祓舞（凌空 → 落地 → 蝶引 → 栖蝶）
        static Color32[] PaidSnowSignature(CharacterDef d, int f)
        {
            var rose = PAC(0xF24B6C); var pink = PAC(0xFF8FA4); var pale = PAC(0xFFE1E6); var white = PAC(0xFFFFFA); var ice = PAC(0xB8F2FF); var frost = PAC(0x76D5EC);
            if (f == 0)
            {
                // 凌空：收腿腾起、刀尖指天，身下只有飘落的六出雪。
                var px = SWBuildCore(d, -1, 1, false, 1); SOutline(px); if (px.Length != SW * SH) return px;
                px = PTransformCanvas(px, SW, SH, 48f, 3f, 0f, 0.80f, 0.80f, 0f, 10f, false);
                if (PaidActionBodyOnly) return px;
                PASnow(px, 20f, 40f, 5f, ice, white); PASnow(px, 72f, 30f, 4f, ice, white); PASnow(px, 42f, 16f, 3.5f, pink, pale);
                SCircle(px, 12, 60, 1, white); SCircle(px, 84, 54, 1, white); SCircle(px, 30, 70, 1, ice); SCircle(px, 60, 64, 1, white); SCircle(px, 90, 80, 1, ice);
                return px;
            }
            if (f == 1)
            {
                // 踏雪：落地跪姿，刀尖触地，脚下一圈地霜，三只霜蝶破土而出。
                var px = SWBuildCore(d, -1, 0, false, 3); SOutline(px); if (px.Length != SW * SH) return px;
                px = SWSquash(px, 0.72f, 2);
                px = PTransformCanvas(px, SW, SH, 48f, 3f, 0f, 0.80f, 0.80f, 0f, 0f, false);
                if (PaidActionBodyOnly) return px;
                PAFrostRing(px, 48f, 5f, 43f, 6.5f, frost, white);
                PAButterfly(px, 15, 32, 4.6f, pink, pale, rose, white);
                PAButterfly(px, 81, 36, 4.6f, ice, white, frost, white);
                PAButterfly(px, 89, 16, 3.4f, pale, white, pink, pink);
                PADot(px, 30f, 12f, 3f, white); PADot(px, 66f, 11f, 2.4f, white);
                return px;
            }
            if (f == 2)
            {
                // 蝶引：站定，三只大霜蝶呈 V 字飞向三个方向，各自拖着光点轨迹，爪下带着寻到的光屑。
                var px = SWBuildCore(d, -1, 0, false, 0); SOutline(px); if (px.Length != SW * SH) return px;
                px = PTransformCanvas(px, SW, SH, 48f, 3f, 0f, 0.80f, 0.80f, 0f, 0f, false);
                if (PaidActionBodyOnly) return px;
                PATrail(px, 40f, 62f, 15f, 96f, 6f, 6, 1.2f, pink);
                PATrail(px, 56f, 62f, 81f, 98f, 6f, 6, 1.2f, ice);
                PATrail(px, 48f, 78f, 48f, 110f, 0f, 4, 1.1f, pale);
                PAButterfly(px, 14, 98, 6.4f, pink, pale, rose, white);
                PAButterfly(px, 82, 100, 6.4f, ice, white, frost, white);
                PAButterfly(px, 48, 113, 4.6f, pale, white, pink, pink);
                WPoly(px, new[] { 22, 26, 22, 18 }, new[] { 84, 88, 92, 88 }, PAC(0xFFD16A)); WPoly(px, new[] { 74, 78, 74, 70 }, new[] { 86, 90, 94, 90 }, PAC(0xFFD16A));
                WPoly(px, new[] { 40, 43, 40, 37 }, new[] { 102, 105, 108, 105 }, PAC(0xFFD16A));
                return px;
            }
            // 收刃·栖蝶：垂刀站定，一只蝶停在刀尖，一只停在肩侧，雪缓缓落下。
            var ps = SWBuildCore(d, -1, 0, true, 3); SOutline(ps); if (ps.Length != SW * SH) return ps;
            ps = PTransformCanvas(ps, SW, SH, 48f, 3f, 0f, 0.80f, 0.80f, 0f, 0f, false);
            if (PaidActionBodyOnly) return ps;
            PAButterfly(ps, 14, 22, 4.2f, pink, pale, rose, white);
            PAButterfly(ps, 74, 86, 3.6f, ice, white, frost, white);
            PASnow(ps, 84f, 104f, 7f, ice, white);
            SCircle(ps, 30, 110, 1, white); SCircle(ps, 62, 106, 1, ice); SCircle(ps, 20, 70, 1, white); SCircle(ps, 88, 60, 1, white); SCircle(ps, 40, 50, 1, ice); SCircle(ps, 70, 40, 1, white);
            SPetalBurst(ps, 26, 40, 2, pale, pink); SPetalBurst(ps, 84, 30, 2, pink, rose);
            return ps;
        }
    }
}
