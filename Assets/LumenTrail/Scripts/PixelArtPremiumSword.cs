using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 原创角色「霜绯 · 雪巫剑姬」的独立像素美术。
    /// 设计只采用泛化的“白发 / 红白巫女服 / 手持太刀”题材：
    /// · 冷银白长直发向左如雪风般流过肩背，冰蓝双眸、霜花发饰与绯红发带；
    /// · 白色小袖上衣（宽垂袖、交叠襟、蓝灰褶纹）+ 绯红绯袴（裤裙褶皱、足袋草履）；
    /// · 右手握原创「霜月太刀」：银刃冰脊、金色雪纹刀镡、绯红柄卷；
    /// · 招牌「霜华祓舞」四帧：持刀起手 → 霜月一文字 → 旋身扬刀眨眼 → 落刀定雪。
    /// 不使用任何第三方角色的名称、标志、武器纹章、发型组合或特定服饰结构。
    /// </summary>
    public static partial class PixelArt
    {
        static Color32[] PSBuild(CharacterDef d, int walk, int air, bool wink)
        {
            return PSBuildCore(d, walk, air, wink, -1);
        }

        static Color32[] PSSignature(CharacterDef d, int frame)
        {
            var f = ((frame % 4) + 4) % 4;
            var px = PSBuildCore(d, -1, 0, f == 2, f);
            var ice = new Color32(0x8F, 0xE6, 0xFF, 255);
            var pale = new Color32(0xD8, 0xF8, 0xFF, 255);
            var white = new Color32(255, 255, 255, 255);
            var gold = new Color32(0xFF, 0xDA, 0x82, 255);
            if (f == 0)
            {
                // 起手：立刀当胸，刃尖先凝出霜花。
                PSnowflake(px, 43, 55, 3, ice, white);
                PSnowflake(px, 8, 48, 2, pale, white);
                PSpark(px, 38, 52, gold);
                PCircle(px, 11, 35, 1, ice);
            }
            else if (f == 1)
            {
                // 一文字：向右前方的冰蓝弧光，细雪沿刃风散开。
                PBladeArc(px, 33.5f, 37.5f, 14.2f, -54f, 38f, ice, white);
                PBladeArc(px, 34.5f, 38.5f, 11.2f, -46f, 26f, pale, white);
                PSnowflake(px, 43, 44, 2, ice, white);
                PSnowflake(px, 7, 25, 2, pale, white);
                PCircle(px, 46, 27, 1, ice); PCircle(px, 39, 46, 1, white);
                PSpark(px, 10, 49, gold);
            }
            else if (f == 2)
            {
                // 回旋：扬刀、单眼俏皮眨一下，雪结界如六瓣霜花绽开。
                for (var i = 0; i < 8; i++)
                {
                    var a = (i * 45 + 22.5f) * Mathf.Deg2Rad;
                    var sx = Mathf.Clamp(Mathf.RoundToInt(24 + Mathf.Cos(a) * 17f), 3, 44);
                    var sy = Mathf.Clamp(Mathf.RoundToInt(32 + Mathf.Sin(a) * 19f), 4, 56);
                    PSnowflake(px, sx, sy, (i % 2 == 0) ? 3 : 2, ice, pale);
                }
                PSnowflake(px, 7, 43, 2, pale, white);
                PSnowflake(px, 41, 52, 2, white, ice);
                PSpark(px, 10, 27, gold); PSpark(px, 43, 20, gold);
                PCircle(px, 34, 57, 1, gold); PCircle(px, 14, 18, 1, ice);
            }
            else
            {
                // 落刀：太刀斜指地面，雪华与铃星在足边沉积。
                PSnowflake(px, 42, 7, 3, ice, white);
                PSnowflake(px, 11, 18, 2, pale, white);
                PSnowflake(px, 9, 31, 2, ice, white);
                PSnowflake(px, 33, 52, 2, pale, white);
                PCircle(px, 36, 11, 1, white); PCircle(px, 6, 23, 1, gold);
                PSpark(px, 28, 56, gold);
            }
            return px;
        }

        static Color32[] PSBuildCore(CharacterDef d, int walk, int air, bool wink, int sig)
        {
            var px = Fill(PW, PH, new Color32(0, 0, 0, 0));
            var skin = d.skin; var skinSh = d.skinShade; var hair = d.hair; var hairHi = d.hairLight;
            var hairSh = new Color32(0xAD, 0xC9, 0xE1, 255); var hairTip = new Color32(0x9F, 0xDF, 0xF7, 255);
            var cloth = new Color32(0xFF, 0xF9, 0xEE, 255); var clothSh = new Color32(0xC9, 0xD6, 0xE5, 255);
            var clothDeep = new Color32(0x9C, 0xB2, 0xC8, 255);
            var crimson = new Color32(0xA8, 0x24, 0x47, 255); var crimsonHi = new Color32(0xDE, 0x50, 0x6D, 255);
            var crimsonSh = new Color32(0x68, 0x16, 0x32, 255); var deepRose = new Color32(0x7C, 0x1A, 0x3A, 255);
            var gold = d.accent; var goldSh = new Color32(0xB9, 0x84, 0x35, 255); var ink = Ink; var white = new Color32(255, 255, 255, 255);
            var ice = new Color32(0x8F, 0xE6, 0xFF, 255); var iceDeep = new Color32(0x4A, 0x8F, 0xC8, 255);
            int dxL, dxR, dyL, dyR; PMotion(walk, air, out dxL, out dxR, out dyL, out dyR);

            // ---- 向后向左流泻的雪白银发（低层后发）；整体轮廓与三位旧角色都不同。
            PCircle(px, 24, 45, 12, hair);
            int[,] backHair = { { 21, 42, 9 }, { 18, 38, 8 }, { 15, 34, 8 }, { 13, 29, 7 }, { 11, 24, 6 }, { 9, 19, 6 }, { 7, 15, 5 }, { 5, 11, 3 }, { 4, 8, 2 } };
            for (var i = 0; i < backHair.GetLength(0); i++)
                PCircle(px, backHair[i, 0], backHair[i, 1], backHair[i, 2], i >= 5 ? hairSh : hair);
            PCircle(px, 4, 8, 2, hairTip); PCircle(px, 7, 12, 2, hairTip); PCircle(px, 10, 17, 2, hairTip);
            // 右侧后发稍短，给持刀手臂和刀身留出清晰剪影。
            PCircle(px, 31, 42, 6, hair); PCircle(px, 33, 37, 5, hairSh); PCircle(px, 34, 31, 4, hair); PCircle(px, 35, 26, 3, hairTip);
            PLine(px, 20, 39, 8, 15, 2, hairSh); PLine(px, 23, 39, 10, 20, 2, white);
            // 左侧大蝴蝶结发带：绯红结瓣 + 金铃 + 飘带（画在袖子之后更醒目，先放后飘带）。
            PLine(px, 10, 44, 5, 34, 2, crimsonSh); PLine(px, 11, 44, 9, 27, 2, crimsonHi);
            // ---- 足袋与绯红鼻绪草履（在袴脚之下，走路时轻微迈步）。
            for (var side = 0; side < 2; side++)
            {
                var fx = side == 0 ? 19 + dxL : 26 + dxR;
                var fy = 3 + (side == 0 ? dyL : dyR);
                PRect(px, fx, fy + 3, 4, 5, cloth); PRect(px, fx, fy + 3, 4, 1, crimson);
                PRound(px, fx - 1, fy, 6, 4, 2, crimsonSh); PRect(px, fx, fy + 3, 4, 1, gold);
                PRect(px, fx + (side == 0 ? 0 : 2), fy + 5, 1, 2, crimson);
                PCircle(px, fx + 2, fy + 1, 1, ink);
            }

            // ---- 绯红绯袴：下宽上束的巫女裤裙，双裤脚开衩、冷色褶线、霜银下摆。
            for (var y = 8; y <= 27; y++)
            {
                var t = (28 - y) / 20f;
                var half = 5f + t * 8.4f;
                var l = 24 - Mathf.RoundToInt(half); var r = 24 + Mathf.RoundToInt(half);
                for (var x = l; x <= r; x++)
                {
                    if (y <= 15 && x >= 23 && x <= 25) continue;
                    var c = crimson;
                    if (y <= 9) c = crimsonSh;
                    if (x == l || x == l + 1) c = crimsonSh;
                    if (x == r) c = crimsonHi;
                    // 袴褶：每4列一条暗红折痕，腰下不改线。
                    var band = ((x - l) % 4);
                    if (band == 2 && x < r - 1) c = crimsonSh;
                    px[y * PW + x] = c;
                }
            }
            // 袴下缘金线/白雪细绣
            for (var x = 16; x <= 21; x += 2) PRect(px, x, 9, 1, 1, gold);
            for (var x = 27; x <= 32; x += 2) PRect(px, x, 9, 1, 1, gold);
            PRect(px, 24, 16, 1, 11, crimsonSh);

            // ---- 白色小袖的宽垂袖（两片像雪翼的袖裾），绯红裏袖与蓝灰波纹。
            PRound(px, 4, 17, 16, 22, 5, cloth);
            PRect(px, 5, 18, 14, 3, crimson); PRect(px, 5, 21, 14, 2, clothSh); PRect(px, 7, 23, 10, 1, clothDeep);
            PRect(px, 6, 27, 5, 1, clothSh); PRect(px, 5, 28, 7, 1, clothSh);
            PRound(px, 28, 22, 14, 18, 5, cloth);
            PRect(px, 29, 23, 12, 3, crimson); PRect(px, 29, 26, 12, 2, clothSh);
            PRect(px, 35, 30, 5, 1, clothSh);

            // ---- 白色上衣：交叠襟、绯红内领、胸前绯结与金铃、蓝灰阴影。
            PRound(px, 18, 28, 13, 12, 4, cloth);
            PRect(px, 18, 28, 3, 12, clothSh); PRect(px, 29, 28, 2, 12, clothSh);
            // V 领处露出的颈部与交领
            PRect(px, 23, 36, 3, 4, skinSh);
            PLine(px, 20, 39, 24, 34, 3, cloth); PLine(px, 28, 39, 24, 34, 3, white);
            PLine(px, 21, 39, 24, 35, 1, crimson); PLine(px, 27, 39, 25, 35, 1, crimson);
            PRect(px, 18, 28, 13, 2, crimson); PRect(px, 18, 29, 13, 1, gold);
            // 胸口绯红小蝴蝶结与金铃
            PCircle(px, 21, 35, 2, crimson); PCircle(px, 27, 35, 2, crimson);
            PRect(px, 22, 33, 4, 3, crimsonHi); PRect(px, 21, 32, 2, 3, crimsonSh); PRect(px, 26, 32, 2, 3, crimsonSh);
            PCircle(px, 24, 35, 2, gold); PCircle(px, 24, 35, 1, deepRose);
            PRect(px, 24, 36, 1, 1, white);
            // 左袖口露出的手（发招时抬起）
            if (sig == 2)
            {
                PLine(px, 17, 35, 11, 38, 3, skin); PLine(px, 11, 38, 7, 43, 3, skinSh); PCircle(px, 6, 44, 2, skin);
                PRect(px, 7, 42, 3, 2, gold);
            }
            else
            {
                PCircle(px, 11, 25, 2, skin); PRect(px, 10, 26, 3, 1, crimsonHi);
            }
            // 发带后蝴蝶结在左后肩上方：两片大结瓣、金铃与两条垂带。
            PRound(px, 5, 43, 8, 5, 2, crimson); PRound(px, 11, 42, 8, 5, 2, crimsonHi);
            PRect(px, 10, 43, 4, 4, deepRose); PCircle(px, 11, 45, 2, gold); PCircle(px, 11, 45, 1, crimsonSh);
            PRect(px, 6, 46, 5, 1, crimsonHi); PRect(px, 13, 46, 5, 1, white);

            // ---- 头脸与齐刘海：白/冰蓝长发、冰蓝醒目人类眼睛、霜花发饰。
            PRect(px, 22, 37, 4, 4, skinSh);
            PRound(px, 17, 40, 15, 13, 5, skin);
            PRect(px, 17, 40, 2, 10, PMix(skin, skinSh, 0.3f));
            // 两侧超长直鬓发（垂过胸口），银白上段 + 冰蓝发梢。
            PRect(px, 15, 25, 4, 27, hair); PRect(px, 31, 25, 4, 27, hair);
            PRect(px, 15, 25, 1, 26, hairSh); PRect(px, 33, 25, 1, 27, hairSh);
            PRect(px, 15, 25, 4, 2, hairTip); PRect(px, 31, 25, 4, 2, hairTip);
            PRect(px, 16, 44, 1, 7, hairSh); PRect(px, 32, 44, 1, 7, hairSh);
            // 齐刘海：齐整的姬发式银白，向左右斜挑出两缕
            PCircle(px, 20, 51, 4, hair); PCircle(px, 25, 52, 4, hair); PCircle(px, 30, 51, 4, hair);
            PRect(px, 17, 49, 15, 3, hair);
            PRect(px, 19, 53, 4, 2, white); PRect(px, 27, 54, 4, 1, white);
            PRect(px, 21, 50, 1, 1, hairSh); PRect(px, 26, 50, 1, 1, hairSh);
            PRect(px, 18, 52, 1, 2, hairSh); PRect(px, 31, 52, 1, 2, hairSh);
            // 眉毛：淡银蓝
            var browS = new Color32(0x6E, 0x8B, 0xAD, 255);
            PRect(px, 19, 50, 4, 1, browS); PRect(px, 27, 50, 4, 1, browS);
            // 冰蓝人类大眼（同样的清晰像素结构）
            var iris = new Color32(0x4D, 0x9A, 0xFF, 255); var irisDark = new Color32(0x1E, 0x49, 0x9B, 255);
            var irisGlint = new Color32(0xD8, 0xFA, 0xFF, 255); var lowerLash = new Color32(0x7A, 0x9C, 0xC0, 255);
            PRect(px, 19, 43, 5, 5, white);
            PRect(px, 20, 43, 3, 4, iris); PRect(px, 21, 47, 2, 1, iris);
            PRect(px, 20, 43, 3, 1, irisDark); PRect(px, 21, 44, 2, 3, ink);
            PRect(px, 20, 46, 1, 2, white); PRect(px, 22, 44, 1, 1, irisGlint);
            PRect(px, 18, 48, 7, 1, ink); PRect(px, 17, 49, 2, 1, ink);
            PRect(px, 19, 42, 5, 1, lowerLash);
            if (wink)
            {
                PRect(px, 26, 47, 7, 1, ink); PRect(px, 25, 46, 2, 1, ink); PRect(px, 32, 46, 1, 1, ink);
                PRect(px, 27, 48, 2, 1, ink);
            }
            else
            {
                PRect(px, 27, 43, 5, 5, white);
                PRect(px, 28, 43, 3, 4, iris); PRect(px, 29, 47, 2, 1, iris);
                PRect(px, 28, 43, 3, 1, irisDark); PRect(px, 29, 44, 2, 3, ink);
                PRect(px, 28, 46, 1, 2, white); PRect(px, 30, 44, 1, 1, irisGlint);
                PRect(px, 26, 48, 7, 1, ink); PRect(px, 32, 49, 2, 1, ink);
                PRect(px, 27, 42, 5, 1, lowerLash);
            }
            // 雪腮、鼻梁、轻扬绯唇、霜花小妆
            PRect(px, 17, 41, 2, 1, new Color32(0xFF, 0xA9, 0xBC, 255)); PRect(px, 30, 41, 2, 1, new Color32(0xFF, 0xA9, 0xBC, 255));
            PRect(px, 24, 44, 2, 1, PMix(skin, skinSh, 0.52f));
            PRect(px, 24, 41, 3, 1, deepRose); PRect(px, 25, 40, 2, 1, crimsonHi);
            PRect(px, 23, 42, 1, 1, deepRose); PRect(px, 27, 42, 1, 1, deepRose);
            // 右侧鬓边霜蓝雪花簪（后补亮芯）
            PRect(px, 15, 52, 1, 3, ice); PRect(px, 14, 53, 3, 1, ice); PRect(px, 15, 53, 1, 1, white);

            // ---- 右臂动作与手持霜月太刀。sig: -1常驻/0起手 /1一文字 /2旋身扬刀 /3落刀定雪
            float hx, hy, gx, gy, tx, ty, handX, handY; int bend10;
            if (sig == 1) { hx = 29; hy = 33; gx = 36; gy = 35; tx = 46; ty = 43; handX = 33; handY = 34; bend10 = 16; }
            else if (sig == 2) { hx = 30; hy = 31; gx = 36; gy = 37; tx = 43; ty = 58; handX = 33; handY = 35; bend10 = -10; }
            else if (sig == 3) { hx = 28; hy = 27; gx = 35; gy = 23; tx = 44; ty = 4; handX = 32; handY = 25; bend10 = 14; }
            else { hx = 29; hy = 24; gx = 35; gy = 29; tx = 43; ty = 56; handX = 32; handY = 26; bend10 = 12; }

            // 右臂从宽袖中伸出（在刀柄之前，手最后压住柄）
            PLine(px, 32, 36, 34, 31, 3, skinSh); PLine(px, 34, 31, Mathf.RoundToInt(handX), Mathf.RoundToInt(handY + 1), 3, skin);
            if (sig == 3) { PLine(px, 32, 35, 32, 29, 3, skin); }
            PRect(px, 30, 33, 4, 1, gold); // 袖口金环
            // 刀柄：墨紫柄身、绯红菱形柄卷、金色柄头
            PLine(px, Mathf.RoundToInt(hx), Mathf.RoundToInt(hy), Mathf.RoundToInt(gx - 1), Mathf.RoundToInt(gy - 1), 4, new Color32(0x26, 0x20, 0x36, 255));
            for (var i = 1; i <= 3; i++)
            {
                var t = i / 4f;
                var wx = Mathf.RoundToInt(Mathf.Lerp(hx, gx, t)); var wy = Mathf.RoundToInt(Mathf.Lerp(hy, gy, t));
                PCircle(px, wx, wy, 1, i % 2 == 0 ? gold : crimsonHi);
            }
            PCircle(px, Mathf.RoundToInt(hx), Mathf.RoundToInt(hy), 2, goldSh);
            // 刀镡：金色雪轮环，中间深蓝，四向小齿
            PCircle(px, Mathf.RoundToInt(gx), Mathf.RoundToInt(gy), 3, gold);
            PCircle(px, Mathf.RoundToInt(gx), Mathf.RoundToInt(gy), 2, goldSh);
            PCircle(px, Mathf.RoundToInt(gx), Mathf.RoundToInt(gy), 1, iceDeep);
            // 刀身：从刀镡伸出的细长弧刃（银白刃体、冷蓝刃脊、冰亮刃线）
            var bladeSteel = new Color32(0xCE, 0xDF, 0xED, 255); var bladeSh = new Color32(0x8E, 0xAB, 0xC5, 255);
            var bladeBright = new Color32(0xF7, 0xFD, 0xFF, 255); var bladeIce = new Color32(0x74, 0xD8, 0xFF, 255);
            var steps = 27;
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                var x = Mathf.Lerp(gx, tx, t) + bend10 * 0.1f * 4f * t * (1f - t);
                var y = Mathf.Lerp(gy, ty, t);
                var xi = Mathf.RoundToInt(x); var yi = Mathf.RoundToInt(y);
                if (t < 0.17f) PCircle(px, xi, yi, 2, bladeSh);
                else PCircle(px, xi, yi, 1, bladeSh);
                PRect(px, xi - 1, yi, 1, 1, bladeSteel);
                if (i % 2 == 0 && t > 0.12f && t < 0.95f) PRect(px, xi - 1, yi, 1, 1, bladeBright);
                if (i % 7 == 3) PRect(px, xi - 1, yi, 1, 1, bladeIce);
            }
            // 刃尖冷光
            PCircle(px, Mathf.RoundToInt(tx), Mathf.RoundToInt(ty), 1, bladeBright);
            // 右手覆在刀柄上
            PCircle(px, Mathf.RoundToInt(handX), Mathf.RoundToInt(handY), 2, skin);
            PRect(px, Mathf.RoundToInt(handX), Mathf.RoundToInt(handY) - 2, 2, 1, skinSh);

            Outline(px, PW, PH, ink);

            // 衣料/刀镡上的细雪亮点（在描边后，不与黑线黏连）
            PSnowflake(px, 10, 31, 2, ice, white);
            PSpark(px, 38, 31, gold);
            PSpark(px, 34, 27, gold);
            PCircle(px, 15, 53, 1, white); PCircle(px, 11, 45, 1, white);
            PRect(px, 20, 9, 1, 1, ice); PRect(px, 30, 9, 1, 1, ice);
            return px;
        }

        static void PSnowflake(Color32[] px, int cx, int cy, int r, Color32 arm, Color32 core)
        {
            if (r <= 0) { PCircle(px, cx, cy, 1, core); return; }
            for (var i = 1; i <= r; i++)
            {
                PRect(px, cx - i, cy, 1, 1, arm); PRect(px, cx + i, cy, 1, 1, arm);
                PRect(px, cx, cy - i, 1, 1, arm); PRect(px, cx, cy + i, 1, 1, arm);
                if (i <= Mathf.Max(1, r - 1))
                {
                    PRect(px, cx - i, cy - i, 1, 1, arm); PRect(px, cx + i, cy + i, 1, 1, arm);
                    PRect(px, cx - i, cy + i, 1, 1, arm); PRect(px, cx + i, cy - i, 1, 1, arm);
                }
            }
            PRect(px, cx, cy, 1, 1, core); PCircle(px, cx, cy, 0, core);
        }

        static void PBladeArc(Color32[] px, float cx, float cy, float r, float a0, float a1, Color32 outer, Color32 inner)
        {
            var steps = Mathf.Max(8, Mathf.RoundToInt((a1 - a0) * 0.8f));
            for (var i = 0; i <= steps; i++)
            {
                var a = Mathf.Lerp(a0, a1, i / (float)steps) * Mathf.Deg2Rad;
                var x = Mathf.RoundToInt(cx + Mathf.Cos(a) * r); var y = Mathf.RoundToInt(cy + Mathf.Sin(a) * r);
                PCircle(px, x, y, 1, outer);
                if (i % 2 == 0)
                {
                    var x2 = Mathf.RoundToInt(cx + Mathf.Cos(a) * (r + 1f)); var y2 = Mathf.RoundToInt(cy + Mathf.Sin(a) * (r + 1f));
                    PRect(px, x2, y2, 1, 1, inner);
                }
            }
        }
    }
}
