using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 合作机关的新外观「协作星印」：发光的双环星徽浮印 + 脚下星盘 + 光柱。
    /// 用来替换原来像一块普通细木板 platform_thin_m 的机关提示。纯视觉，触发面积仍由 CoopSwitchPad 原碰撞体决定。
    /// </summary>
    public static partial class PixelArt
    {
        static void CoopRing(Color32[] p, int w, int h, float cx, float cy, float r, float thickness, Color32 c)
        {
            int x0 = Mathf.FloorToInt(cx - r - 1f), x1 = Mathf.CeilToInt(cx + r + 1f), y0 = Mathf.FloorToInt(cy - r - 1f), y1 = Mathf.CeilToInt(cy + r + 1f);
            for (var y = y0; y <= y1; y++) for (var x = x0; x <= x1; x++)
            {
                float dx = x - cx, dy = y - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > r - thickness && d <= r) SkyPut(p, w, h, x, y, c);
            }
        }

        static Color32[] CoopSigilPad()
        {
            const int w = 64, h = 32; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            // 底座厚度（深靛蓝），先画在下方
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float u = (x - 31.5f) / 28.5f, v = (y - 22.5f) / 8.5f; float q = u * u + v * v;
                if (q <= 1f) SkyPut(p, w, h, x, y, q > .78f ? new Color32(15, 24, 64, 252) : new Color32(20, 31, 80, 250));
            }
            // 上层星盘：中心藏蓝、边缘金青双色发光；斜视角呈椭圆，远看也知道“这是可踩的机关”
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float dx = (x - 31.5f) / 28.5f, dy = (y - 18.5f) / 8.7f; float q = dx * dx + dy * dy;
                if (q > 1f) continue;
                Color32 c;
                if (q > .82f) c = (x + y) % 11 < 4 ? new Color32(255, 214, 118, 255) : new Color32(103, 226, 255, 255);
                else if (q > .67f) c = new Color32(43, 78, 146, 255);
                else if (q > .52f) c = new Color32(80, 170, 220, 235);
                else c = new Color32(24, 44, 104, 252);
                if (q <= .67f && q > .60f) c = new Color32(255, 214, 118, 230);
                SkyPut(p, w, h, x, y, c);
            }
            // 向下的四芒星/箭头徽记，指向可站立位置
            for (var y = 7; y < 31; y++) for (var x = 8; x < 56; x++)
            {
                float ax = Mathf.Abs(x - 31.5f), ay = Mathf.Abs(y - 17.3f);
                float star = Mathf.Sqrt(ax) + Mathf.Sqrt(ay);
                if (star < 3.15f) SkyPut(p, w, h, x, y, new Color32(255, 229, 151, 255));
                else if (star < 3.75f) SkyPut(p, w, h, x, y, new Color32(255, 184, 73, 250));
                if (ax < 2.6f && ay < 3.0f) SkyPut(p, w, h, x, y, new Color32(255, 255, 240, 255));
            }
            // 四角嵌着的青色小菱形，像星图刻度
            int[] xs = { 10, 53, 17, 46 };
            for (var i = 0; i < xs.Length; i++) for (var dy = -3; dy <= 3; dy++) for (var dx = -2; dx <= 2; dx++)
            {
                if (Mathf.Abs(dx) + Mathf.Abs(dy) <= (i < 2 ? 3 : 2)) SkyPut(p, w, h, xs[i] + dx, 20 + (i >= 2 ? 8 : -3) + dy, i % 2 == 0 ? new Color32(150, 245, 255, 250) : new Color32(255, 223, 140, 250));
            }
            return p;
        }

        static Color32[] CoopSigilCrest()
        {
            const int w = 64, h = 72; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            // 深靛圆形底衬：让金徽在苔绿、橙红等五关天空下都能跳出来
            SkyCircle(p, w, h, 32, 35, 23f, new Color32(12, 24, 67, 188));
            SkyCircle(p, w, h, 32, 35, 21f, new Color32(18, 36, 91, 205));
            // 相交的双环：左青（队友A）右金（队友B），象征两人同心同亮
            CoopRing(p, w, h, 26f, 35f, 16.5f, 2.4f, new Color32(92, 225, 255, 250));
            CoopRing(p, w, h, 38f, 35f, 16.5f, 2.4f, new Color32(255, 202, 96, 250));
            CoopRing(p, w, h, 26f, 35f, 12.8f, 1.1f, new Color32(51, 151, 193, 235));
            CoopRing(p, w, h, 38f, 35f, 12.8f, 1.1f, new Color32(204, 139, 55, 235));
            // 两翼星羽
            SkyLine(p, w, h, 13f, 31f, 2f, 22f, 1.5f, new Color32(116, 234, 255, 250));
            SkyLine(p, w, h, 12f, 35f, 1f, 33f, 1.5f, new Color32(83, 203, 242, 245));
            SkyLine(p, w, h, 13f, 39f, 2f, 44f, 1.5f, new Color32(116, 234, 255, 245));
            SkyLine(p, w, h, 51f, 31f, 62f, 22f, 1.5f, new Color32(255, 225, 142, 250));
            SkyLine(p, w, h, 52f, 35f, 63f, 33f, 1.5f, new Color32(255, 206, 112, 245));
            SkyLine(p, w, h, 51f, 39f, 62f, 44f, 1.5f, new Color32(255, 225, 142, 245));
            SkyCircle(p, w, h, 2, 22, 1.5f, new Color32(210, 251, 255, 255)); SkyCircle(p, w, h, 62, 22, 1.5f, new Color32(255, 248, 211, 255));
            SkyCircle(p, w, h, 2, 44, 1.4f, new Color32(180, 243, 255, 240)); SkyCircle(p, w, h, 62, 44, 1.4f, new Color32(255, 236, 175, 240));
            // 中央四芒星（双色星芯）
            for (var y = 14; y < 58; y++) for (var x = 15; x < 50; x++)
            {
                float ax = Mathf.Abs(x - 32f), ay = Mathf.Abs(y - 35f);
                float star = Mathf.Sqrt(ax) + Mathf.Sqrt(ay);
                if (star < 3.9f) SkyPut(p, w, h, x, y, new Color32(255, 186, 75, 255));
                if (star < 3.25f) SkyPut(p, w, h, x, y, new Color32(255, 235, 156, 255));
                if (star < 2.05f) SkyPut(p, w, h, x, y, new Color32(255, 255, 244, 255));
                if (ax < 2.2f && ay > 4f && ay < 8f) SkyPut(p, w, h, x, y, new Color32(135, 240, 255, 250)); // 斜向青芒
                if (ay < 2.2f && ax > 4f && ax < 8f) SkyPut(p, w, h, x, y, new Color32(255, 232, 150, 250));
            }
            // 顶部三颗引导小星 + 底部指向脚下的菱形坠
            SkyCircle(p, w, h, 32, 5, 2f, new Color32(255, 233, 150, 255)); SkyCircle(p, w, h, 25, 10, 1.2f, new Color32(133, 235, 255, 250)); SkyCircle(p, w, h, 39, 10, 1.2f, new Color32(255, 214, 131, 250));
            for (var dy = -6; dy <= 8; dy++) for (var dx = -6; dx <= 6; dx++)
            {
                int adx = Mathf.Abs(dx), ady = Mathf.Abs(dy);
                if (adx + ady <= 6) SkyPut(p, w, h, 32 + dx, 60 + dy, (adx + ady) <= 3 ? new Color32(255, 250, 222, 255) : new Color32(255, 199, 97, 252));
                if (adx + ady <= 6 && adx + ady >= 5) SkyPut(p, w, h, 32 + dx, 60 + dy, new Color32(112, 228, 255, 250));
            }
            SkyCircle(p, w, h, 20, 56, 1f, new Color32(143, 238, 255, 240)); SkyCircle(p, w, h, 44, 56, 1f, new Color32(255, 232, 162, 240));
            return p;
        }

        static Color32[] CoopLightPillar()
        {
            const int w = 16, h = 64; var p = Fill(w, h, new Color32(0, 0, 0, 0));
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
            {
                float u = (x - 7.5f) / 7.8f; float fade = Mathf.Pow(1f - y / 63f, 1.25f); float edge = Mathf.Pow(Mathf.Max(0f, 1f - u * u), 1.8f);
                float core = Mathf.Exp(-u * u * 7f) * .55f; float a = Mathf.Clamp01((edge * .48f + core) * fade); if (a < .012f) continue;
                SkyPut(p, w, h, x, y, new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 190f)));
            }
            return p;
        }
    }
}
