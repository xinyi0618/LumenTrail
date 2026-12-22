using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 五关守塔首领的程序化像素画（与普通精灵同样烘焙进 Resources，场景引用真实 Sprite）。
    /// 64×56、PPU 32：宽 2 格、高 1.75 格；底部不透明像素落在脚底。
    /// 造型只用于识别地图主题，不属于任何外来美术素材。
    /// </summary>
    public static partial class PixelArt
    {
        static void BEllipse(Color32[] px, int w, int h, int cx, int cy, int rx, int ry, Color32 c)
        {
            if (rx <= 0 || ry <= 0) return;
            for (var y = cy - ry; y <= cy + ry; y++)
            {
                if (y < 0 || y >= h) continue;
                for (var x = cx - rx; x <= cx + rx; x++)
                {
                    if (x < 0 || x >= w) continue;
                    var dx = (float)(x - cx) / rx;
                    var dy = (float)(y - cy) / ry;
                    if (dx * dx + dy * dy <= 1f) px[y * w + x] = c;
                }
            }
        }

        static void BDiamond(Color32[] px, int w, int h, int cx, int cy, int rx, int ry, Color32 c)
        {
            for (var y = cy - ry; y <= cy + ry; y++)
            {
                if (y < 0 || y >= h) continue;
                for (var x = cx - rx; x <= cx + rx; x++)
                {
                    if (x < 0 || x >= w) continue;
                    if ((Mathf.Abs(x - cx) * ry + Mathf.Abs(y - cy) * rx) <= rx * ry) px[y * w + x] = c;
                }
            }
        }

        static void BStroke(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, int thick, Color32 c)
        {
            var steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps <= 0) { Rect(px, w, h, x0, y0, thick, thick, c); return; }
            var half = thick / 2;
            for (var i = 0; i <= steps; i++)
            {
                var t = (float)i / steps;
                var x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t));
                var y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                Rect(px, w, h, x - half, y - half, thick, thick, c);
            }
        }

        public static bool TryBossPixels(string key, out int w, out int h, out Color32[] px)
        {
            w = 64; h = 56; px = null;
            switch (key)
            {
                case "boss_moss":  px = BossMoss();  return true;
                case "boss_wind":  px = BossWind();  return true;
                case "boss_star":  px = BossStar();  return true;
                case "boss_rift":  px = BossRift();  return true;
                case "boss_magma": px = BossMagma(); return true;
                case "bossfx_spore":   w = 20; h = 20; px = BossFxSpore();   return true;
                case "bossfx_wind":    w = 36; h = 16; px = BossFxWind();    return true;
                case "bossfx_star":    w = 16; h = 28; px = BossFxStar();    return true;
                case "bossfx_crystal": w = 16; h = 28; px = BossFxCrystal(); return true;
                case "bossfx_magma":   w = 22; h = 22; px = BossFxMagma();   return true;
                default: return false;
            }
        }

        // ==================================================== 第一关 · 苔冠王虫
        static Color32[] BossMoss()
        {
            const int w = 64, h = 56;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var dark = new Color32(0x1E, 0x3B, 0x2D, 0xFF);
            var mid = new Color32(0x3F, 0x7F, 0x4B, 0xFF);
            var leaf = new Color32(0x68, 0xB7, 0x62, 0xFF);
            var hi = new Color32(0xB8, 0xE6, 0x7C, 0xFF);
            var amber = new Color32(0xFF, 0xD7, 0x62, 0xFF);
            var amberD = new Color32(0x9A, 0x55, 0x24, 0xFF);
            var white = new Color32(0xFF, 0xF6, 0xD0, 0xFF);

            // 四足（宽厚，稳站地面）
            BEllipse(px, w, h, 16, 8, 12, 8, dark);
            BEllipse(px, w, h, 48, 8, 12, 8, dark);
            BEllipse(px, w, h, 16, 5, 8, 3, mid);
            BEllipse(px, w, h, 48, 5, 8, 3, mid);

            // 背冠：层叠苔叶 + 一朵萤光花
            BEllipse(px, w, h, 15, 42, 9, 8, dark);
            BEllipse(px, w, h, 49, 42, 9, 8, dark);
            BEllipse(px, w, h, 18, 44, 7, 6, mid);
            BEllipse(px, w, h, 46, 44, 7, 6, mid);
            BEllipse(px, w, h, 24, 47, 5, 6, leaf);
            BEllipse(px, w, h, 40, 47, 5, 6, leaf);
            BEllipse(px, w, h, 32, 48, 7, 6, mid);
            BEllipse(px, w, h, 32, 51, 4, 4, amber);
            BEllipse(px, w, h, 32, 52, 2, 2, white);

            // 圆滚滚的苔石身躯
            BEllipse(px, w, h, 32, 24, 25, 21, dark);
            BEllipse(px, w, h, 32, 24, 22, 18, mid);
            // 苔藓明暗斑块（左上受光）
            BEllipse(px, w, h, 24, 34, 11, 7, leaf);
            BEllipse(px, w, h, 19, 37, 6, 4, hi);
            BEllipse(px, w, h, 42, 37, 7, 4, leaf);
            Circle(px, w, h, 44, 33, 2, hi);
            Circle(px, w, h, 36, 39, 2, hi);
            BEllipse(px, w, h, 32, 13, 14, 9, dark);
            BEllipse(px, w, h, 32, 13, 10, 6, new Color32(0x2B, 0x59, 0x3C, 0xFF));
            Circle(px, w, h, 27, 13, 2, leaf);
            Circle(px, w, h, 37, 14, 2, leaf);
            Circle(px, w, h, 32, 10, 2, hi);

            // 眼睛：琥珀色发光，带叶眉
            BEllipse(px, w, h, 23, 29, 5, 5, dark);
            BEllipse(px, w, h, 41, 29, 5, 5, dark);
            BEllipse(px, w, h, 23, 29, 4, 4, amber);
            BEllipse(px, w, h, 41, 29, 4, 4, amber);
            Rect(px, w, h, 22, 28, 2, 4, amberD);
            Rect(px, w, h, 40, 28, 2, 4, amberD);
            Circle(px, w, h, 24, 31, 1, white);
            Circle(px, w, h, 42, 31, 1, white);
            BStroke(px, w, h, 17, 34, 28, 32, 2, dark);
            BStroke(px, w, h, 47, 34, 36, 32, 2, dark);

            // 嘴：宽下颌 + 两颗小苔牙
            Rect(px, w, h, 26, 20, 12, 4, dark);
            Rect(px, w, h, 28, 20, 2, 3, hi);
            Rect(px, w, h, 34, 20, 2, 3, hi);
            Rect(px, w, h, 29, 22, 6, 1, new Color32(0x24, 0x46, 0x33, 0xFF));

            Outline(px, w, h, new Color32(0x0D, 0x13, 0x12, 0xFF));
            return px;
        }

        // ==================================================== 第二关 · 逐风枭王
        static Color32[] BossWind()
        {
            const int w = 64, h = 56;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var plumD = new Color32(0x2B, 0x16, 0x3E, 0xFF);
            var plum = new Color32(0x5C, 0x2B, 0x68, 0xFF);
            var coral = new Color32(0xD9, 0x56, 0x4E, 0xFF);
            var orange = new Color32(0xFF, 0x9E, 0x6B, 0xFF);
            var cream = new Color32(0xFF, 0xE4, 0xBF, 0xFF);
            var gold = new Color32(0xFF, 0xDC, 0x63, 0xFF);
            var teal = new Color32(0x7C, 0xF5, 0xEC, 0xFF);
            var white = new Color32(0xFF, 0xFC, 0xED, 0xFF);

            // 双翼：被长风吹起的披风状羽翼
            BEllipse(px, w, h, 12, 31, 12, 13, plumD);
            BEllipse(px, w, h, 52, 31, 12, 13, plumD);
            BEllipse(px, w, h, 13, 33, 10, 10, coral);
            BEllipse(px, w, h, 51, 33, 10, 10, coral);
            BEllipse(px, w, h, 9, 27, 7, 7, plum);
            BEllipse(px, w, h, 55, 27, 7, 7, plum);
            BEllipse(px, w, h, 15, 40, 7, 4, orange);
            BEllipse(px, w, h, 49, 40, 7, 4, orange);
            // 飞羽分叉
            HighlightFeather(px, w, h, 5, 22, plumD);
            HighlightFeather(px, w, h, 58, 22, plumD);
            BStroke(px, w, h, 16, 42, 8, 46, 2, cream);
            BStroke(px, w, h, 48, 42, 55, 46, 2, cream);
            // 翼上的风纹
            BStroke(px, w, h, 8, 31, 18, 34, 2, orange);
            BStroke(px, w, h, 55, 31, 45, 34, 2, orange);

            // 身体与浅色羽胸
            BEllipse(px, w, h, 32, 17, 14, 16, plum);
            BEllipse(px, w, h, 32, 15, 11, 12, cream);
            BStroke(px, w, h, 26, 21, 26, 15, 2, orange);
            BStroke(px, w, h, 32, 22, 32, 13, 2, orange);
            BStroke(px, w, h, 38, 21, 38, 15, 2, orange);
            // 爪
            Rect(px, w, h, 23, 1, 3, 5, plumD);
            Rect(px, w, h, 38, 1, 3, 5, plumD);
            Rect(px, w, h, 22, 1, 2, 2, gold);
            Rect(px, w, h, 38, 1, 2, 2, gold);

            // 耳羽与头冠
            BEllipse(px, w, h, 21, 44, 5, 8, plumD);
            BEllipse(px, w, h, 43, 44, 5, 8, plumD);
            BEllipse(px, w, h, 21, 43, 3, 5, coral);
            BEllipse(px, w, h, 43, 43, 3, 5, coral);
            BEllipse(px, w, h, 32, 49, 4, 6, orange);
            BEllipse(px, w, h, 29, 47, 3, 5, gold);
            BEllipse(px, w, h, 35, 47, 3, 5, coral);

            // 枭首
            BEllipse(px, w, h, 32, 35, 16, 13, plumD);
            BEllipse(px, w, h, 32, 35, 14, 11, coral);
            BEllipse(px, w, h, 32, 32, 11, 8, cream);
            // 大眼
            BEllipse(px, w, h, 25, 35, 5, 5, plumD);
            BEllipse(px, w, h, 39, 35, 5, 5, plumD);
            BEllipse(px, w, h, 25, 35, 4, 4, teal);
            BEllipse(px, w, h, 39, 35, 4, 4, teal);
            Rect(px, w, h, 24, 34, 2, 4, plumD);
            Rect(px, w, h, 38, 34, 2, 4, plumD);
            Circle(px, w, h, 26, 37, 1, white);
            Circle(px, w, h, 40, 37, 1, white);
            // 怒眉
            BStroke(px, w, h, 19, 40, 30, 37, 2, plumD);
            BStroke(px, w, h, 45, 40, 34, 37, 2, plumD);
            // 喙
            BDiamond(px, w, h, 32, 29, 4, 4, gold);
            Rect(px, w, h, 31, 27, 2, 2, orange);

            Outline(px, w, h, new Color32(0x12, 0x0B, 0x1B, 0xFF));
            return px;
        }

        static void HighlightFeather(Color32[] px, int w, int h, int x, int y, Color32 c)
        {
            Rect(px, w, h, x, y, 3, 8, c);
        }

        // ==================================================== 第三关 · 星辉石像
        static Color32[] BossStar()
        {
            const int w = 64, h = 56;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var navy = new Color32(0x1A, 0x1C, 0x50, 0xFF);
            var indigo = new Color32(0x3A, 0x42, 0xA8, 0xFF);
            var violet = new Color32(0x66, 0x73, 0xDA, 0xFF);
            var lavender = new Color32(0xB8, 0xC7, 0xFF, 0xFF);
            var ice = new Color32(0xEE, 0xF4, 0xFF, 0xFF);
            var gold = new Color32(0xFF, 0xDD, 0x66, 0xFF);
            var goldD = new Color32(0xB7, 0x7A, 0x2E, 0xFF);

            // 双脚与岩腿
            Rect(px, w, h, 11, 5, 16, 14, navy);
            Rect(px, w, h, 37, 5, 16, 14, navy);
            Rect(px, w, h, 12, 4, 14, 4, indigo);
            Rect(px, w, h, 38, 4, 14, 4, indigo);
            Rect(px, w, h, 12, 16, 14, 2, violet);
            Rect(px, w, h, 38, 16, 14, 2, violet);

            // 双臂与石拳
            Rect(px, w, h, 4, 16, 11, 23, navy);
            Rect(px, w, h, 49, 16, 11, 23, navy);
            Rect(px, w, h, 5, 18, 9, 17, indigo);
            Rect(px, w, h, 50, 18, 9, 17, indigo);
            BEllipse(px, w, h, 9, 13, 9, 8, violet);
            BEllipse(px, w, h, 55, 13, 9, 8, violet);
            BEllipse(px, w, h, 9, 13, 6, 5, indigo);
            BEllipse(px, w, h, 55, 13, 6, 5, indigo);
            // 拳面星光刻纹
            BStroke(px, w, h, 6, 12, 11, 12, 2, lavender);
            BStroke(px, w, h, 53, 12, 58, 12, 2, lavender);

            // 肩甲大岩块
            BEllipse(px, w, h, 11, 35, 11, 10, navy);
            BEllipse(px, w, h, 53, 35, 11, 10, navy);
            BEllipse(px, w, h, 12, 36, 9, 8, violet);
            BEllipse(px, w, h, 52, 36, 9, 8, violet);
            BEllipse(px, w, h, 10, 39, 5, 3, lavender);
            BEllipse(px, w, h, 54, 39, 5, 3, lavender);

            // 石像躯干
            BEllipse(px, w, h, 32, 26, 22, 20, navy);
            BEllipse(px, w, h, 32, 26, 19, 17, indigo);
            // 星辉胸核
            BEllipse(px, w, h, 32, 24, 7, 7, navy);
            BEllipse(px, w, h, 32, 24, 5, 5, gold);
            BEllipse(px, w, h, 32, 24, 3, 3, ice);
            BDiamond(px, w, h, 32, 24, 2, 6, ice);
            BDiamond(px, w, h, 32, 24, 6, 2, ice);
            // 胸口光路到双肩
            BStroke(px, w, h, 23, 30, 15, 35, 2, lavender);
            BStroke(px, w, h, 41, 30, 49, 35, 2, lavender);
            BStroke(px, w, h, 25, 18, 14, 16, 2, violet);
            BStroke(px, w, h, 39, 18, 50, 16, 2, violet);

            // 石像头（方正的古老守卫脸）
            Rect(px, w, h, 21, 35, 22, 13, navy);
            Rect(px, w, h, 23, 35, 18, 10, indigo);
            Rect(px, w, h, 23, 42, 18, 3, violet);
            // 眼睛：冷白星芒
            Rect(px, w, h, 25, 39, 5, 3, lavender);
            Rect(px, w, h, 34, 39, 5, 3, lavender);
            Rect(px, w, h, 26, 39, 2, 3, ice);
            Rect(px, w, h, 36, 39, 2, 3, ice);
            Rect(px, w, h, 29, 36, 6, 1, lavender);
            // 额心大星晶
            BDiamond(px, w, h, 32, 48, 6, 7, navy);
            BDiamond(px, w, h, 32, 48, 4, 5, gold);
            BDiamond(px, w, h, 32, 48, 2, 3, ice);
            // 星点刻痕
            Circle(px, w, h, 18, 36, 1, lavender);
            Circle(px, w, h, 46, 36, 1, lavender);
            Circle(px, w, h, 44, 19, 1, goldD);

            Outline(px, w, h, new Color32(0x0B, 0x0B, 0x2A, 0xFF));
            return px;
        }

        // ==================================================== 第四关 · 裂晶蛛后
        static Color32[] BossRift()
        {
            const int w = 64, h = 56;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var deep = new Color32(0x08, 0x2E, 0x38, 0xFF);
            var teal = new Color32(0x0F, 0x70, 0x78, 0xFF);
            var cyan = new Color32(0x1C, 0xBA, 0xB8, 0xFF);
            var mint = new Color32(0x69, 0xF4, 0xDB, 0xFF);
            var ice = new Color32(0xDC, 0xFF, 0xFA, 0xFF);
            var gold = new Color32(0xFF, 0xE4, 0x5C, 0xFF);
            var darkP = new Color32(0x16, 0x1A, 0x32, 0xFF);

            // 八条晶棱长腿（两节折线；左右镜像）
            for (var s = 0; s < 2; s++)
            {
                int X(int x) { return s == 0 ? x : w - 1 - x; }
                BStroke(px, w, h, X(25), 18, X(13), 25, 3, teal);
                BStroke(px, w, h, X(13), 25, X(4), 19, 2, cyan);
                BStroke(px, w, h, X(25), 15, X(11), 14, 3, teal);
                BStroke(px, w, h, X(11), 14, X(3), 6, 2, cyan);
                BStroke(px, w, h, X(26), 12, X(14), 8, 3, deep);
                BStroke(px, w, h, X(14), 8, X(8), 2, 2, cyan);
                BStroke(px, w, h, X(27), 10, X(19), 4, 3, teal);
                BStroke(px, w, h, X(19), 4, X(15), 1, 2, cyan);
                // 关节晶亮
                BDiamond(px, w, h, X(13), 25, 2, 2, mint);
                BDiamond(px, w, h, X(11), 14, 2, 2, ice);
            }

            // 后腹大晶囊
            BEllipse(px, w, h, 32, 20, 18, 16, deep);
            BEllipse(px, w, h, 32, 20, 15, 13, teal);
            BDiamond(px, w, h, 32, 20, 14, 13, cyan);
            BDiamond(px, w, h, 32, 23, 8, 10, mint);
            BDiamond(px, w, h, 30, 26, 4, 6, ice);
            // 晶囊切面纹
            BStroke(px, w, h, 32, 8, 32, 32, 1, deep);
            BStroke(px, w, h, 20, 20, 44, 20, 1, teal);

            // 头顶与两侧的晶刺王冠
            BDiamond(px, w, h, 32, 44, 8, 11, deep);
            BDiamond(px, w, h, 32, 44, 6, 9, cyan);
            BDiamond(px, w, h, 32, 45, 3, 7, ice);
            BDiamond(px, w, h, 21, 39, 4, 7, deep);
            BDiamond(px, w, h, 43, 39, 4, 7, deep);
            BDiamond(px, w, h, 21, 39, 3, 5, mint);
            BDiamond(px, w, h, 43, 39, 3, 5, mint);
            BDiamond(px, w, h, 17, 30, 3, 5, cyan);
            BDiamond(px, w, h, 47, 30, 3, 5, cyan);
            // 头胸甲
            BEllipse(px, w, h, 32, 28, 12, 9, deep);
            BEllipse(px, w, h, 32, 28, 9, 6, teal);
            // 六只晶眼（金）
            BDiamond(px, w, h, 26, 29, 2, 2, gold);
            BDiamond(px, w, h, 38, 29, 2, 2, gold);
            BDiamond(px, w, h, 22, 26, 2, 2, gold);
            BDiamond(px, w, h, 42, 26, 2, 2, gold);
            BDiamond(px, w, h, 28, 24, 1, 2, gold);
            BDiamond(px, w, h, 36, 24, 1, 2, gold);
            // 螯牙
            Rect(px, w, h, 25, 13, 3, 5, ice);
            Rect(px, w, h, 36, 13, 3, 5, ice);
            Rect(px, w, h, 27, 12, 2, 3, darkP);
            Rect(px, w, h, 35, 12, 2, 3, darkP);

            Outline(px, w, h, new Color32(0x04, 0x14, 0x1A, 0xFF));
            return px;
        }

        // ==================================================== 第五关 · 岩浆怪王
        static Color32[] BossMagma()
        {
            const int w = 64, h = 56;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var basalt = new Color32(0x2A, 0x12, 0x13, 0xFF);
            var basaltHi = new Color32(0x4A, 0x24, 0x1E, 0xFF);
            var redDeep = new Color32(0x6E, 0x1B, 0x12, 0xFF);
            var lava = new Color32(0xEA, 0x45, 0x1D, 0xFF);
            var orange = new Color32(0xFF, 0x8A, 0x2E, 0xFF);
            var yellow = new Color32(0xFF, 0xD2, 0x4F, 0xFF);
            var hot = new Color32(0xFF, 0xF4, 0xB0, 0xFF);
            var smoke = new Color32(0x1B, 0x0B, 0x0C, 0xFF);

            // 火焰鬃冠（在身体后方）
            BEllipse(px, w, h, 19, 45, 7, 8, redDeep);
            BEllipse(px, w, h, 45, 45, 7, 8, redDeep);
            BEllipse(px, w, h, 19, 46, 5, 6, lava);
            BEllipse(px, w, h, 45, 46, 5, 6, lava);
            BEllipse(px, w, h, 32, 48, 9, 7, redDeep);
            BEllipse(px, w, h, 32, 48, 7, 6, lava);
            BEllipse(px, w, h, 32, 49, 4, 4, orange);
            BEllipse(px, w, h, 32, 50, 2, 2, hot);
            BEllipse(px, w, h, 19, 47, 2, 3, orange);
            BEllipse(px, w, h, 45, 47, 2, 3, orange);

            // 熔岩巨臂与拳头
            BEllipse(px, w, h, 10, 14, 10, 11, basalt);
            BEllipse(px, w, h, 54, 14, 10, 11, basalt);
            BEllipse(px, w, h, 10, 15, 7, 8, basaltHi);
            BEllipse(px, w, h, 54, 15, 7, 8, basaltHi);
            BStroke(px, w, h, 5, 14, 12, 18, 2, orange);
            BStroke(px, w, h, 59, 14, 52, 18, 2, orange);
            Circle(px, w, h, 10, 15, 2, yellow);
            Circle(px, w, h, 54, 15, 2, yellow);

            // 圆滚的玄武岩身躯
            BEllipse(px, w, h, 32, 24, 25, 21, basalt);
            BEllipse(px, w, h, 32, 25, 23, 19, basaltHi);
            // 腹部熔融裂口
            BEllipse(px, w, h, 32, 17, 18, 12, basalt);
            BEllipse(px, w, h, 32, 17, 15, 10, redDeep);
            BEllipse(px, w, h, 32, 16, 12, 8, lava);
            BEllipse(px, w, h, 32, 15, 8, 5, orange);
            BEllipse(px, w, h, 32, 14, 4, 3, yellow);
            // 岩浆气泡
            Circle(px, w, h, 26, 18, 2, yellow);
            Circle(px, w, h, 39, 19, 2, orange);
            // 沿躯干向上蔓延的亮裂纹
            BStroke(px, w, h, 30, 24, 26, 28, 2, orange);
            BStroke(px, w, h, 26, 28, 29, 32, 1, yellow);
            BStroke(px, w, h, 36, 24, 40, 29, 2, orange);
            BStroke(px, w, h, 40, 29, 37, 33, 1, yellow);
            BStroke(px, w, h, 17, 27, 21, 31, 2, lava);
            BStroke(px, w, h, 49, 27, 45, 32, 2, lava);
            Circle(px, w, h, 17, 36, 2, orange);
            Circle(px, w, h, 47, 36, 2, orange);

            // 灼热双眼
            BEllipse(px, w, h, 23, 34, 6, 4, basalt);
            BEllipse(px, w, h, 41, 34, 6, 4, basalt);
            BEllipse(px, w, h, 23, 34, 4, 3, yellow);
            BEllipse(px, w, h, 41, 34, 4, 3, yellow);
            Rect(px, w, h, 22, 33, 2, 4, basalt);
            Rect(px, w, h, 40, 33, 2, 4, basalt);
            Circle(px, w, h, 24, 35, 1, hot);
            Circle(px, w, h, 42, 35, 1, hot);
            // 岩石怒眉
            BStroke(px, w, h, 16, 39, 28, 37, 3, basalt);
            BStroke(px, w, h, 48, 39, 36, 37, 3, basalt);

            // 裂开的巨口：熔岩齿列
            BEllipse(px, w, h, 32, 26, 12, 4, basalt);
            Rect(px, w, h, 23, 25, 18, 3, smoke);
            for (var i = 0; i < 5; i++)
            {
                var tx = 24 + i * 4;
                Rect(px, w, h, tx, 26, 2, i % 2 == 0 ? 2 : 3, i % 2 == 0 ? yellow : orange);
                Rect(px, w, h, tx + 1, 24, 2, 1, i % 2 == 0 ? orange : yellow);
            }
            // 顶侧飞溅的火星
            Circle(px, w, h, 8, 42, 1, yellow);
            Circle(px, w, h, 55, 39, 1, orange);
            Circle(px, w, h, 12, 48, 1, orange);

            Outline(px, w, h, new Color32(0x11, 0x05, 0x06, 0xFF));
            return px;
        }

        // ==================================================== 首领专属攻击特效

        // 苔径：苔藓孢子球（毛茸茸的绿球 + 金色孢子核）
        static Color32[] BossFxSpore()
        {
            const int w = 20, h = 20;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var rim = new Color32(0x38, 0x7A, 0x44, 0xFF);
            var body = new Color32(0x74, 0xC8, 0x63, 0xFF);
            var hi = new Color32(0xC8, 0xF0, 0x8A, 0xFF);
            var core = new Color32(0xFF, 0xE2, 0x6A, 0xFF);
            BEllipse(px, w, h, 10, 10, 9, 9, rim);
            BEllipse(px, w, h, 10, 10, 7, 7, body);
            BEllipse(px, w, h, 8, 13, 4, 3, hi);
            BEllipse(px, w, h, 10, 10, 3, 3, core);
            Circle(px, w, h, 6, 9, 1, core);
            Circle(px, w, h, 15, 7, 1, core);
            Circle(px, w, h, 13, 15, 1, hi);
            // 周围飞散的细小孢子
            px[2 * w + 2] = hi; px[17 * w + 3] = hi; px[4 * w + 17] = core; px[15 * w + 17] = body;
            return px;
        }

        // 风廊：横向风刃（细长的新月弧，珊瑚橙刃 + 冰青高光）
        static Color32[] BossFxWind()
        {
            const int w = 36, h = 16;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var outer = new Color32(0xFF, 0x7A, 0x55, 0xFF);
            var mid = new Color32(0xFF, 0xB5, 0x78, 0xFF);
            var ice = new Color32(0xA8, 0xFF, 0xF4, 0xFF);
            var white = new Color32(0xFF, 0xFC, 0xE8, 0xFF);

            // 外弧（大月牙，左端薄右端尖）
            for (var x = 1; x < w - 1; x++)
            {
                var u = (x - 1f) / (w - 3f);
                var bend = Mathf.Sin(u * Mathf.PI);
                var thick = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.25f) * 10.5f;
                var cy = 8f + (0.5f - u) * 2.4f;
                for (var y = Mathf.RoundToInt(cy - thick * 0.5f); y <= Mathf.RoundToInt(cy + thick * 0.5f); y++)
                {
                    if (y < 0 || y >= h) continue;
                    var edge = Mathf.Abs(y - cy) / Mathf.Max(0.5f, thick * 0.5f);
                    px[y * w + x] = edge > 0.72f ? outer : (edge > 0.38f ? mid : ice);
                }
                if (bend > 0.3f)
                {
                    var hy = Mathf.RoundToInt(cy - thick * 0.18f);
                    if (hy >= 0 && hy < h) px[hy * w + x] = white;
                }
            }
            // 尾端风丝
            for (var i = 0; i < 4; i++) Rect(px, w, h, 2 + i * 3, 11 - i, 2, 1, i % 2 == 0 ? ice : mid);
            return px;
        }

        // 高塔：坠落的星辉箭（金色四角星头 + 冷紫拖尾）
        static Color32[] BossFxStar()
        {
            const int w = 16, h = 28;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var tailD = new Color32(0x6A, 0x6F, 0xE8, 0x88);
            var tailL = new Color32(0xB8, 0xC7, 0xFF, 0xCC);
            var gold = new Color32(0xFF, 0xDD, 0x66, 0xFF);
            var white = new Color32(0xFF, 0xFA, 0xE0, 0xFF);
            // 拖尾（上细下略粗）
            for (var y = 8; y < h; y++)
            {
                var t = (float)(y - 8) / (h - 1 - 8);
                var half = t < 0.25f ? 1 : 2;
                var c = t < 0.35f ? tailD : tailL;
                for (var x = 8 - half; x <= 8 + half - 1; x++)
                    if (x >= 0 && x < w) px[y * w + x] = c;
            }
            // 星头
            BDiamond(px, w, h, 8, 8, 7, 9, gold);
            BDiamond(px, w, h, 8, 8, 3, 4, white);
            Rect(px, w, h, 8, 1, 1, 15, gold);
            Rect(px, w, h, 1, 8, 15, 1, gold);
            Circle(px, w, h, 8, 8, 2, white);
            return px;
        }

        // 裂缝：从地底刺出的晶簇（苔青→薄荷→冰白渐变棱柱）
        static Color32[] BossFxCrystal()
        {
            const int w = 16, h = 28;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var deep = new Color32(0x0E, 0x5F, 0x70, 0xFF);
            var teal = new Color32(0x1E, 0xB8, 0xB8, 0xFF);
            var mint = new Color32(0x72, 0xF5, 0xE0, 0xFF);
            var ice = new Color32(0xE0, 0xFF, 0xFA, 0xFF);
            for (var y = 0; y < h - 1; y++)
            {
                var t = (float)y / (h - 2);
                // 尖端略偏右，像斜长出来的水晶；边缘有小锯齿
                var jag = (y % 5 == 0) ? 1 : 0;
                var halfL = Mathf.RoundToInt(Mathf.Lerp(5.0f, 0.3f, t) + (y % 3 == 0 ? 1 : 0));
                var halfR = Mathf.RoundToInt(Mathf.Lerp(4.0f, 0.2f, t));
                var cx = 8 + Mathf.RoundToInt(t * 1.6f);
                if (halfL < 1) halfL = 1;
                for (var x = cx - halfL; x <= cx + halfR; x++)
                {
                    if (x < 0 || x >= w) continue;
                    var lit = (x - (cx - halfL)) / (float)Mathf.Max(1, halfL + halfR);
                    px[y * w + x] = lit < 0.32f ? teal : (lit < 0.55f ? mint : (lit > 0.82f ? ice : mint));
                }
                if (y < 5 || jag > 0) px[y * w + Mathf.Clamp(cx - halfL, 0, w - 1)] = deep;
            }
            // 底部碎裂基座
            Rect(px, w, h, 2, 0, 12, 2, deep);
            Rect(px, w, h, 3, 1, 4, 1, teal);
            Rect(px, w, h, 9, 1, 4, 1, mint);
            return px;
        }

        // 熔心：岩浆弹（暗岩外壳 + 熔橙流心 + 亮黄内核）
        static Color32[] BossFxMagma()
        {
            const int w = 22, h = 22;
            var px = Fill(w, h, new Color32(0, 0, 0, 0));
            var rock = new Color32(0x2B, 0x12, 0x13, 0xFF);
            var rockHi = new Color32(0x59, 0x27, 0x1D, 0xFF);
            var red = new Color32(0xC9, 0x33, 0x16, 0xFF);
            var orange = new Color32(0xFF, 0x85, 0x2B, 0xFF);
            var yellow = new Color32(0xFF, 0xDC, 0x66, 0xFF);
            var white = new Color32(0xFF, 0xF6, 0xC8, 0xFF);
            BEllipse(px, w, h, 11, 11, 10, 10, rock);
            BEllipse(px, w, h, 11, 11, 8, 8, red);
            BEllipse(px, w, h, 11, 11, 6, 6, orange);
            BEllipse(px, w, h, 10, 11, 3, 3, yellow);
            Circle(px, w, h, 10, 12, 1, white);
            // 暗岩碎壳
            BEllipse(px, w, h, 5, 6, 3, 2, rockHi);
            BEllipse(px, w, h, 17, 15, 3, 2, rockHi);
            Circle(px, w, h, 15, 5, 1, rock);
            Circle(px, w, h, 6, 17, 1, rock);
            // 向外溅出的火星
            px[1 * w + 13] = orange; px[20 * w + 8] = yellow; px[16 * w + 21] = orange; px[3 * w + 1] = red;
            return px;
        }
    }
}
