using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 月相商城四位角色的招牌动作重做（4帧×96×120）。
    /// 旧版四个人都调用同一个「整张贴图绕脚底左右旋转/缩放」公式，再叠各自光环，所以看起来都是转了一圈。
    /// 现在四套是完全不同的动作叙事与剪影路线，不再给全身做通用旋转：
    ///   琳奈「折光溢彩」   = 压枪蓄色 → 侧滑折光连射 → 腾空展开三棱镜 → 落地溅彩
    ///   心月狐「万相照心」 = 敛息聚狐火 → 踏月飞狐跃 → 分形双狐影 → 落月定心
    ///   清宵「天地弦心剑」 = 按剑听弦 → 拔剑升龙斩 → 一线横断 → 归鞘余响
    ///   霜绯「霜华祓舞」   = 踏雪点刃 → 迎风上挑 → 垂霜下劈 → 收刃蝶起
    /// 只重画招牌动作帧与专属动作表现；实际战斗判定、Buff、数值、待机/跑步/技能逻辑均未改。
    /// </summary>
    public static partial class PixelArt
    {
        static Color32 PAC(int rgb, byte a = 255) { return new Color32((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), a); }
        // 新编排用连续位移量写姿态，落像素时四舍五入到整格；旧动作的 int 重载保持不变。
        static Color32[] PTransformCanvas(Color32[] src, int w, int h, float pivotX, float pivotY,
            float angleDeg, float scaleX, float scaleY, float dx, float dy, bool flipX)
        {
            return PTransformCanvas(src, w, h, pivotX, pivotY, angleDeg, scaleX, scaleY, Mathf.RoundToInt(dx), Mathf.RoundToInt(dy), flipX);
        }

        static void PADot(Color32[] p, float fx, float fy, float r, Color32 c)
        {
            int cx = Mathf.RoundToInt(fx), cy = Mathf.RoundToInt(fy), rr = Mathf.Max(0, Mathf.RoundToInt(r));
            for (var y = cy - rr; y <= cy + rr; y++) for (var x = cx - rr; x <= cx + rr; x++)
            {
                if (x < 0 || x >= SW || y < 0 || y >= SH) continue;
                var dx = x - fx; var dy = y - fy; if (dx * dx + dy * dy <= r * r + r * 0.55f) p[y * SW + x] = c;
            }
        }

        // 二次贝塞尔刀光：起笔粗、收笔尖；先画外焰/色边，再压不透明亮芯与最亮高光。
        static void PASlash(Color32[] p, float x0, float y0, float xc, float yc, float x1, float y1,
            float width, Color32 outer, Color32 inner, Color32 hot, bool reverse = false)
        {
            for (var pass = 0; pass < 3; pass++)
            {
                var steps = 110;
                for (var i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps; if (reverse) t = 1f - t;
                    float u = 1f - t;
                    float x = u * u * x0 + 2f * u * t * xc + t * t * x1;
                    float y = u * u * y0 + 2f * u * t * yc + t * t * y1;
                    float taper = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 0.88f + 0.07f)), 0.62f);
                    float r = width * taper * (pass == 0 ? 1.75f : pass == 1 ? 1.05f : 0.44f);
                    PADot(p, x, y, Mathf.Max(0.45f, r), pass == 0 ? outer : pass == 1 ? inner : hot);
                }
            }
            // 几粒沿刃尖甩出的同色光屑
            PADot(p, x1, y1, width * 0.95f, hot); PADot(p, x1 + (x1 - xc) * 0.04f, y1 + (y1 - yc) * 0.04f, width * 0.48f, inner);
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
            // 四片蝶翼：上翼大、下翼小，中央细身与两条触须；比花瓣更明确是一位“蝶”形收势。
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

        static void PAFoxMark(Color32[] p, int cx, int cy, float s, Color32 fur, Color32 shade, Color32 light)
        {
            // 一只由三角耳、尖吻、狐火尾组成的幽灵狐火印记。用 alpha 做“分形幻影”，不与实体角色争抢轮廓。
            WPoly(p, new[] { cx - Mathf.RoundToInt(15 * s), cx - Mathf.RoundToInt(11 * s), cx - Mathf.RoundToInt(3 * s) }, new[] { cy - Mathf.RoundToInt(3 * s), cy - Mathf.RoundToInt(20 * s), cy - Mathf.RoundToInt(8 * s) }, fur);
            WPoly(p, new[] { cx + Mathf.RoundToInt(3 * s), cx + Mathf.RoundToInt(11 * s), cx + Mathf.RoundToInt(15 * s) }, new[] { cy - Mathf.RoundToInt(8 * s), cy - Mathf.RoundToInt(20 * s), cy - Mathf.RoundToInt(3 * s) }, fur);
            WPoly(p, new[] { cx - Mathf.RoundToInt(12 * s), cx, cx + Mathf.RoundToInt(12 * s), cx + Mathf.RoundToInt(5 * s), cx + Mathf.RoundToInt(14 * s), cx, cx - Mathf.RoundToInt(13 * s), cx - Mathf.RoundToInt(7 * s) },
                new[] { cy - Mathf.RoundToInt(5 * s), cy - Mathf.RoundToInt(11 * s), cy - Mathf.RoundToInt(5 * s), cy + Mathf.RoundToInt(5 * s), cy + Mathf.RoundToInt(11 * s), cy + Mathf.RoundToInt(4 * s), cy + Mathf.RoundToInt(9 * s), cy + Mathf.RoundToInt(3 * s) }, fur);
            WPoly(p, new[] { cx - Mathf.RoundToInt(10 * s), cx - Mathf.RoundToInt(4 * s), cx - Mathf.RoundToInt(2 * s) }, new[] { cy - Mathf.RoundToInt(5 * s), cy - Mathf.RoundToInt(15 * s), cy - Mathf.RoundToInt(7 * s) }, shade);
            WPoly(p, new[] { cx + Mathf.RoundToInt(2 * s), cx + Mathf.RoundToInt(4 * s), cx + Mathf.RoundToInt(10 * s) }, new[] { cy - Mathf.RoundToInt(7 * s), cy - Mathf.RoundToInt(15 * s), cy - Mathf.RoundToInt(5 * s) }, shade);
            SLine(p, cx - Mathf.RoundToInt(8 * s), cy - Mathf.RoundToInt(2 * s), cx - Mathf.RoundToInt(2 * s), cy, 1, light);
            SLine(p, cx + Mathf.RoundToInt(2 * s), cy, cx + Mathf.RoundToInt(8 * s), cy - Mathf.RoundToInt(2 * s), 1, light);
            SLine(p, cx, cy + Mathf.RoundToInt(5 * s), cx - Mathf.RoundToInt(3 * s), cy + Mathf.RoundToInt(8 * s), 1, shade);
            // 两条向上飘的狐火尾（曲线短笔）
            SLine(p, cx - Mathf.RoundToInt(4 * s), cy + Mathf.RoundToInt(8 * s), cx - Mathf.RoundToInt(16 * s), cy + Mathf.RoundToInt(17 * s), 2, fur);
            SLine(p, cx - Mathf.RoundToInt(16 * s), cy + Mathf.RoundToInt(17 * s), cx - Mathf.RoundToInt(11 * s), cy + Mathf.RoundToInt(22 * s), 1, light);
            SLine(p, cx + Mathf.RoundToInt(4 * s), cy + Mathf.RoundToInt(8 * s), cx + Mathf.RoundToInt(15 * s), cy + Mathf.RoundToInt(16 * s), 2, fur);
            SLine(p, cx + Mathf.RoundToInt(15 * s), cy + Mathf.RoundToInt(16 * s), cx + Mathf.RoundToInt(9 * s), cy + Mathf.RoundToInt(23 * s), 1, light);
        }

        // ============================================================ 琳奈 · 折光溢彩
        static Color32[] PaidLinSignature(CharacterDef d, int f)
        {
            var px = WWCore(d, -1, 0, f == 2, f); SOutline(px);
            var y0 = PAC(0xFFD16A); var c0 = PAC(0x58E8E3); var p0 = PAC(0xFF88C8); var mint = PAC(0xB7FFD9); var white = PAC(0xFFFFF4); var violet = PAC(0xD793FF);
            if (f == 0)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 4f, 0.975f, 0.915f, -1f, 5f, false);
                // 压枪蓄色：三枚色晶悬在枪口右下，呈折角站位，而不是一圈轨道。
                WPoly(px, new[] { 76, 82, 88, 82 }, new[] { 72, 66, 72, 78 }, y0); WPoly(px, new[] { 64, 69, 74, 69 }, new[] { 87, 82, 87, 92 }, c0);
                WPoly(px, new[] { 84, 90, 95, 90 }, new[] { 90, 85, 90, 95 }, p0);
                WPoly(px, new[] { 77, 82, 87, 82 }, new[] { 72, 69, 72, 75 }, white); WPoly(px, new[] { 65, 69, 73, 69 }, new[] { 87, 84, 87, 90 }, PAC(0xD9FFFF)); WPoly(px, new[] { 85, 90, 94, 90 }, new[] { 90, 87, 90, 93 }, PAC(0xFFE1F1));
                SLine(px, 71, 72, 77, 75, 1, mint); SLine(px, 69, 82, 73, 84, 1, mint); SLine(px, 88, 87, 85, 88, 1, mint);
                WStar(px, 89, 56, 3, y0); WStar(px, 58, 105, 2, c0); WStar(px, 91, 101, 2, p0);
            }
            else if (f == 1)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 12f, 1.018f, 0.92f, 5f, 4f, false);
                // 侧滑折光连射：身体前倾压低，后方三道青色速度线，枪口向右射出三棱细束。
                SLine(px, 1, 58, 25, 57, 1, c0); SLine(px, 0, 68, 31, 65, 2, c0); SLine(px, 3, 78, 21, 75, 1, mint);
                SLine(px, 4, 49, 18, 49, 1, PAC(0x398C9E)); SLine(px, 8, 86, 28, 82, 1, PAC(0x398C9E));
                PASlash(px, 76, 75, 83, 70, 94, 66, 1.1f, y0, white, y0); PASlash(px, 77, 77, 86, 78, 95, 80, 1.0f, c0, white, c0);
                PASlash(px, 74, 73, 83, 60, 94, 54, 0.9f, p0, PAC(0xFFE1F1), p0);
                WStar(px, 90, 62, 4, white); WStar(px, 84, 84, 2, y0); WStar(px, 11, 36, 2, mint);
                SLine(px, 13, 97, 27, 94, 1, p0); SLine(px, 7, 103, 23, 100, 2, p0);
            }
            else if (f == 2)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, -6f, 0.96f, 1.028f, 3f, -8f, false);
                // 腾空三棱镜：只在右侧展开一次，三条光谱线朝上/右/下分路，不绕身画圆。
                WPoly(px, new[] { 75, 88, 79 }, new[] { 44, 69, 73 }, PAC(0xD8FFFF, 235));
                WPoly(px, new[] { 78, 86, 80 }, new[] { 47, 67, 70 }, white);
                SLine(px, 76, 46, 87, 67, 1, c0); SLine(px, 87, 67, 80, 71, 1, y0); SLine(px, 80, 71, 76, 46, 1, p0);
                SLine(px, 82, 54, 94, 21, 2, y0); SLine(px, 88, 57, 95, 50, 2, c0); SLine(px, 84, 66, 95, 88, 2, p0);
                WStar(px, 93, 20, 3, white); WStar(px, 94, 51, 2, c0); WStar(px, 92, 90, 3, p0);
                WStar(px, 65, 27, 2, mint); WStar(px, 20, 47, 2, y0); WStar(px, 24, 94, 1, violet);
                SLine(px, 14, 96, 25, 101, 1, mint); SLine(px, 10, 89, 24, 94, 1, c0);
            }
            else
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, -4f, 1.026f, 0.925f, 1f, 4f, false);
                // 落地溅彩：三道颜色从脚下向右前方铺开成扇面短绸，形如泼彩，不形成圆环。
                PASlash(px, 58, 105, 75, 100, 95, 70, 1.6f, y0, PAC(0xFFF1B7), white);
                PASlash(px, 62, 109, 82, 105, 94, 95, 1.35f, p0, PAC(0xFFD0EB), white);
                PASlash(px, 67, 110, 81, 112, 94, 109, 1.25f, c0, PAC(0xCFFFFF), white);
                WStar(px, 94, 69, 2, y0); WStar(px, 94, 96, 2, p0); WStar(px, 94, 110, 2, c0); WStar(px, 21, 104, 2, mint);
                SCircle(px, 89, 67, 1, white); SCircle(px, 90, 92, 1, white); SCircle(px, 84, 111, 1, white);
            }
            return px;
        }

        // ============================================================ 心月狐 · 万相照心
        static Color32[] PaidFoxSignature(CharacterDef d, int f)
        {
            var px = WWCore(d, -1, 0, f == 2, f); SOutline(px);
            var gold = PAC(0xFFE18C); var pale = PAC(0xFFF5CE); var red = PAC(0xF0475C); var redDeep = PAC(0xA81E2E); var jade = PAC(0x7BEFE4); var white = PAC(0xFFFFF5);
            if (f == 0)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 3f, 0.968f, 0.935f, 0f, 4f, false);
                // 敛息聚狐火：三簇小火从左右下方向掌心收束，短线是尾迹，不是闭环。
                PASlash(px, 22, 96, 28, 72, 43, 64, 1.25f, jade, PAC(0xCFFFFF), white);
                PASlash(px, 77, 34, 66, 46, 56, 60, 1.25f, red, PAC(0xFFC2BC), pale);
                PASlash(px, 83, 89, 70, 83, 56, 72, 1.1f, gold, pale, white);
                WStar(px, 22, 96, 3, jade); WStar(px, 77, 34, 2, red); WStar(px, 83, 89, 3, gold);
                SCircle(px, 15, 83, 1, jade); SCircle(px, 88, 25, 1, pale); SCircle(px, 70, 96, 1, white); SCircle(px, 86, 76, 1, jade);
                SLine(px, 25, 22, 32, 10, 1, gold); WStar(px, 33, 9, 2, pale);
            }
            else if (f == 1)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, -9f, 0.95f, 1.04f, 3f, -7f, false);
                // 踏月·飞狐跃：一笔红金弧刃由左下甩至右上，刃尖星芒；下方狐火尾拉长，表现离地上升。
                PASlash(px, 4, 108, 22, 51, 91, 9, 2.2f, redDeep, red, gold);
                PASlash(px, 10, 108, 30, 64, 86, 19, 0.95f, gold, pale, white);
                PASlash(px, 13, 104, 17, 84, 27, 67, 1.0f, red, PAC(0xFFB7AE), white);
                WStar(px, 90, 9, 4, pale); WStar(px, 75, 40, 2, gold); WStar(px, 33, 75, 2, white); WStar(px, 10, 108, 2, red);
                SCircle(px, 84, 28, 1, white); SCircle(px, 56, 22, 1, gold); SCircle(px, 20, 113, 1, pale); SCircle(px, 12, 94, 1, jade);
            }
            else if (f == 2)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 7f, 0.985f, 1.01f, 0f, 0f, false);
                // 分形·双狐影：左青右绯两只狐火幻影从两旁升起，主体仍在中央持玉。半透明是刻意的“幻影”，不是四个圈。
                PAFoxMark(px, 9, 46, 0.72f, PAC(0x7BEFE4, 150), PAC(0x3BB8C4, 140), PAC(0xE8FFFF, 240));
                PAFoxMark(px, 85, 36, 0.62f, PAC(0xFFB56E, 155), PAC(0xD85768, 145), PAC(0xFFF3C9, 245));
                WStar(px, 14, 26, 2, jade); WStar(px, 88, 17, 2, gold); WStar(px, 92, 94, 2, red); WStar(px, 8, 88, 2, white);
                SLine(px, 4, 67, 18, 63, 1, jade); SLine(px, 79, 80, 93, 73, 1, red); SLine(px, 84, 86, 94, 81, 1, gold);
                SCircle(px, 19, 73, 1, white); SCircle(px, 85, 63, 1, pale);
            }
            else
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, -2f, 0.988f, 0.94f, 0f, 3f, false);
                // 落月定心：右上只留一弯金月牙（开放弧，不是整圈），脚下三道狐尾火收束成印。
                WArc(px, 80, 31, 17, 196, 320, 4, gold); WArc(px, 80, 31, 14, 207, 311, 2, pale); WArc(px, 80, 31, 22, 214, 302, 1, red);
                WStar(px, 65, 20, 2, white); WStar(px, 92, 42, 2, gold); WStar(px, 78, 75, 3, jade);
                PASlash(px, 13, 107, 24, 91, 42, 81, 1.25f, red, redDeep, gold); PASlash(px, 34, 113, 39, 99, 46, 86, 1.0f, gold, pale, white);
                PASlash(px, 65, 113, 58, 100, 52, 86, 1.05f, jade, PAC(0xD9FFFF), white);
                SCircle(px, 22, 82, 1, pale); SCircle(px, 72, 88, 1, pale); SCircle(px, 46, 70, 1, white); SCircle(px, 87, 52, 1, red);
            }
            return px;
        }

        // ============================================================ 清宵 · 天地弦心剑
        static Color32[] PaidQingSignature(CharacterDef d, int f)
        {
            var px = WWCore(d, -1, 0, f == 2, f); SOutline(px);
            var teal = PAC(0x52DDD6); var cyan = PAC(0xB8FFF4); var white = PAC(0xFFFFFA); var gold = PAC(0xFFE7A1); var dim = PAC(0x3EA7AA, 185);
            if (f == 0)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 4f, 0.972f, 0.94f, 0f, 3f, false);
                // 按剑听弦：三根斜弦在身后轻震，只做细线+节点，不旋转。
                SLine(px, 3, 101, 91, 24, 1, dim); SLine(px, 7, 108, 94, 33, 1, teal); SLine(px, 2, 87, 85, 13, 1, PAC(0x28767D));
                WStar(px, 21, 91, 2, gold); WStar(px, 59, 49, 2, cyan); WStar(px, 89, 27, 3, white);
                SLine(px, 12, 89, 17, 93, 1, gold); SLine(px, 31, 71, 37, 76, 1, cyan); SLine(px, 69, 39, 75, 44, 1, gold);
                SCircle(px, 80, 35, 1, white); SCircle(px, 46, 63, 1, teal); SCircle(px, 10, 107, 1, cyan); WStar(px, 87, 103, 2, teal);
            }
            else if (f == 1)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, -8f, 0.96f, 1.04f, 2f, -4f, false);
                // 拔剑·升龙斩：一道从下方向右上方蹬出的长斜刃，不画整圈。
                PASlash(px, 4, 104, 27, 68, 90, 11, 2.2f, teal, cyan, white);
                PASlash(px, 12, 106, 35, 74, 85, 22, 0.9f, gold, PAC(0xF7FFE0), white);
                SLine(px, 15, 94, 34, 66, 1, teal); SLine(px, 28, 101, 50, 76, 1, cyan);
                WStar(px, 90, 10, 4, white); WStar(px, 71, 45, 2, cyan); WStar(px, 42, 77, 2, gold); WStar(px, 11, 108, 2, teal);
                SCircle(px, 82, 28, 1, gold); SCircle(px, 56, 30, 1, cyan); SCircle(px, 23, 114, 1, white); SCircle(px, 87, 94, 1, teal);
            }
            else if (f == 2)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 8f, 1.022f, 0.97f, 4f, 1f, false);
                // 回身一线横断：水平长刀光贯穿画面，三道平行余波；身体前冲，而不再整身旋转。
                PASlash(px, 1, 58, 45, 50, 94, 62, 2.1f, teal, cyan, white);
                SLine(px, 3, 68, 64, 62, 1, cyan); SLine(px, 24, 74, 88, 73, 1, teal); SLine(px, 48, 43, 91, 49, 1, PAC(0xCBFFF5));
                WStar(px, 93, 62, 4, white); WStar(px, 75, 46, 2, gold); WStar(px, 8, 59, 2, cyan); WStar(px, 60, 80, 2, teal);
                SCircle(px, 86, 52, 1, cyan); SCircle(px, 45, 55, 1, white); SCircle(px, 20, 63, 1, gold); WStar(px, 87, 22, 2, cyan);
            }
            else
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 2f, 0.983f, 0.968f, 0f, 2f, false);
                // 归鞘余响：三口“弦钉”依次悬停，长横线收细为一线，零落光点慢慢收束。
                SLine(px, 76, 14, 76, 87, 1, teal); SLine(px, 70, 15, 82, 15, 2, gold); SLine(px, 73, 16, 79, 16, 1, white); SLine(px, 70, 24, 82, 24, 1, teal);
                WPoly(px, new[] { 76, 82, 76, 70 }, new[] { 44, 51, 58, 51 }, cyan); WPoly(px, new[] { 76, 80, 76, 72 }, new[] { 47, 51, 55, 51 }, white);
                WStar(px, 76, 10, 3, gold); WStar(px, 68, 68, 2, teal); WStar(px, 85, 70, 2, cyan); WStar(px, 15, 82, 2, gold);
                SLine(px, 3, 81, 61, 81, 1, dim); SLine(px, 12, 89, 55, 89, 1, PAC(0x3EA7AA, 150));
                SCircle(px, 28, 82, 1, cyan); SCircle(px, 43, 80, 1, gold); SCircle(px, 58, 76, 1, white); SCircle(px, 90, 39, 1, teal); SCircle(px, 66, 34, 1, cyan);
            }
            return px;
        }

        // ============================================================ 霜绯 · 霜华祓舞
        static Color32[] PaidSnowSignature(CharacterDef d, int f)
        {
            var px = SWBuildCore(d, -1, 0, f == 2, f); SOutline(px); if (px.Length != SW * SH) return px;
            var rose = PAC(0xF24B6C); var pink = PAC(0xFF8FA4); var pale = PAC(0xFFE1E6); var white = PAC(0xFFFFFA); var ice = PAC(0xB8F2FF); var frost = PAC(0x76D5EC);
            if (f == 0)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 5f, 0.966f, 0.935f, -1f, 4f, false);
                // 踏雪点刃：脚下只绽一朵六出冰晶，刀刃右下擦出短绯线，花雪聚拢但不绕成圈。
                PASnow(px, 58, 111, 8f, ice, white); PASnow(px, 21, 105, 4f, pink, pale);
                PASlash(px, 72, 76, 82, 69, 93, 62, 1.15f, rose, pink, white);
                SPetalBurst(px, 85, 52, 3, pale, pink); SPetalBurst(px, 74, 36, 2, pink, rose); SPetalBurst(px, 38, 34, 2, pale, white);
                WStar(px, 93, 62, 2, white); WStar(px, 61, 26, 2, ice); SCircle(px, 42, 95, 1, pale); SCircle(px, 70, 108, 1, white); SCircle(px, 14, 58, 1, pink);
            }
            else if (f == 1)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, -7f, 0.95f, 1.035f, 2f, -5f, false);
                // 迎风上挑：自左下向右上挑起的绯白长刃，花雪沿刀尖甩出；身体轻跃，不旋转。
                PASlash(px, 6, 106, 29, 58, 88, 10, 2.25f, rose, pink, white);
                PASlash(px, 12, 106, 35, 69, 84, 21, 0.9f, pale, white, white);
                SPetalBurst(px, 86, 13, 4, pale, pink); SPetalBurst(px, 67, 42, 3, pink, rose); SPetalBurst(px, 43, 77, 3, pale, pink);
                SPetalBurst(px, 21, 99, 2, pink, rose); SPetalBurst(px, 92, 86, 2, pale, pink);
                WStar(px, 90, 9, 3, white); WStar(px, 79, 32, 2, ice); WStar(px, 12, 108, 2, pink); SCircle(px, 58, 23, 1, white); SCircle(px, 28, 62, 1, ice);
            }
            else if (f == 2)
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, 9f, 1.012f, 0.952f, 2f, 2f, false);
                // 垂霜下劈：由右上斜劈到左下，没有一圈圆弧；落点是一朵较大的霜花与向两侧迸开的冰屑。
                PASlash(px, 90, 9, 78, 58, 36, 108, 2.35f, rose, pink, white);
                PASlash(px, 84, 20, 68, 62, 30, 104, 0.95f, ice, white, white);
                PASnow(px, 36, 108, 10f, ice, white); PASnow(px, 75, 101, 4f, pink, pale); PASnow(px, 17, 68, 3f, ice, white);
                SPetalBurst(px, 25, 108, 3, pale, pink); SPetalBurst(px, 89, 78, 3, pink, rose); SPetalBurst(px, 90, 47, 2, pale, pink);
                WStar(px, 91, 9, 3, white); WStar(px, 48, 51, 2, pink); SCircle(px, 16, 99, 1, ice); SCircle(px, 80, 112, 1, white);
            }
            else
            {
                px = PTransformCanvas(px, SW, SH, 48f, 4f, -3f, 0.982f, 0.972f, 0f, 1f, false);
                // 收刃蝶起：雪蝶从右侧与右下振翅，零散花瓣向上，不再用整圈红环收尾。
                PAButterfly(px, 78, 34, 6.2f, pink, pale, rose, white);
                PAButterfly(px, 88, 73, 4.4f, ice, white, frost, PAC(0xF5FFFF));
                PAButterfly(px, 26, 26, 3.3f, pale, white, pink, pink);
                SPetalBurst(px, 63, 53, 2, pale, pink); SPetalBurst(px, 80, 99, 2, pink, rose); SPetalBurst(px, 57, 107, 2, pale, white); SPetalBurst(px, 33, 73, 2, pink, rose);
                WStar(px, 88, 17, 2, white); WStar(px, 19, 48, 2, ice); WStar(px, 91, 92, 2, pink); SCircle(px, 48, 90, 1, white); SCircle(px, 72, 62, 1, pale); SCircle(px, 38, 52, 1, pink);
            }
            return px;
        }
    }
}
