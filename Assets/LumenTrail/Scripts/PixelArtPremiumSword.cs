using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 「霜绯 · 雪巫剑姬」授权参照重绘 · 96×120 / PPU96 高精度像素立绘。
    /// 用户声明已取得库洛游戏正版授权，要求尽量贴近《鸣潮》绯雪的公开造型；本实现据此重绘：
    /// · 银白高马尾/顶髻、齐刘海与垂胸鬓发；红瞳、上挑眼线、眼下泪痣；
    /// · 白色露肩小袖、白色花结胸饰、黑色斜肩带、黑金华丽的腰封/机械扣具/腰带挂坠；
    /// · 白色大振袖，绯红内衬；绯红高开衩长裙与白/银滚边，露出浅肤色长腿、黑色腿环与短靴；
    /// · 右手持「霜月太刀」：刀身明确为深绯→玫红→粉白→纯白渐变（不是蓝色刀身），
    ///   白金刀柄、金边黑芯雪轮刀镡；招牌「霜华祓舞」配绯白剑气与五瓣花雪。
    /// 96×120 是原 48×60 的 4 倍像素量，物理尺寸仍约 1.0×1.25 格，适配原碰撞/物理/镜头。
    /// </summary>
    public static partial class PixelArt
    {
        const int SW = 96;
        const int SH = 120;

        static void SPoint(Color32[] p, int x, int y, Color32 c)
        {
            if (x < 0 || x >= SW || y < 0 || y >= SH) return;
            p[y * SW + x] = c;
        }

        static void SRect(Color32[] p, int x, int y, int w, int h, Color32 c) { Rect(p, SW, SH, x, y, w, h, c); }
        static void SCircle(Color32[] p, int x, int y, int r, Color32 c) { Circle(p, SW, SH, x, y, r, c); }
        static void SRound(Color32[] p, int x, int y, int w, int h, int r, Color32 c) { PRoundOn(p, SW, SH, x, y, w, h, r, c); }
        static void SOutline(Color32[] p) { Outline(p, SW, SH, Ink); }

        static void SLine(Color32[] p, int x0, int y0, int x1, int y1, int width, Color32 c)
        {
            var n = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (n == 0) { SPoint(p, x0, y0, c); if (width > 2) SCircle(p, x0, y0, width / 2, c); return; }
            for (var i = 0; i <= n; i++)
            {
                var x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, i / (float)n));
                var y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, i / (float)n));
                if (width <= 1) SPoint(p, x, y, c);
                else if ((width & 1) == 0)
                {
                    var half = width / 2 - 1;
                    if (half <= 0) { SPoint(p, x, y, c); SPoint(p, x + 1, y, c); }
                    else SRect(p, x - half, y - half, width, width, c);
                }
                else SCircle(p, x, y, width / 2, c);
            }
        }

        static void SEllipse(Color32[] p, float cx, float cy, float rx, float ry, Color32 c, bool onlyOpaque = false)
        {
            if (rx <= 0f || ry <= 0f) return;
            var x0 = Mathf.FloorToInt(cx - rx); var x1 = Mathf.CeilToInt(cx + rx);
            var y0 = Mathf.FloorToInt(cy - ry); var y1 = Mathf.CeilToInt(cy + ry);
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= SW || y < 0 || y >= SH) continue;
                    var dx = (x - cx) / rx; var dy = (y - cy) / ry;
                    if (dx * dx + dy * dy > 1f) continue;
                    var i = y * SW + x;
                    if (onlyOpaque && p[i].a == 0) continue;
                    p[i] = c;
                }
            }
        }

        static Color32 SBlend(Color32 a, Color32 b, float t) { return PMix(a, b, t); }

        static void SFlower(Color32[] p, int cx, int cy, int r, Color32 petal, Color32 center, bool rim)
        {
            if (rim)
            {
                SCircle(p, cx, cy, Mathf.Max(2, r), Ink);
                for (var i = 0; i < 5; i++)
                {
                    var a = (i * 72f + 90f) * Mathf.Deg2Rad;
                    SCircle(p, cx + Mathf.RoundToInt(Mathf.Cos(a) * r), cy + Mathf.RoundToInt(Mathf.Sin(a) * r), Mathf.Max(2, r / 2 + 1), Ink);
                }
            }
            for (var i = 0; i < 5; i++)
            {
                var a = (i * 72f + 90f) * Mathf.Deg2Rad;
                var fx = cx + Mathf.RoundToInt(Mathf.Cos(a) * r);
                var fy = cy + Mathf.RoundToInt(Mathf.Sin(a) * r);
                SCircle(p, fx, fy, Mathf.Max(1, r / 2), petal);
                if (r >= 4) SPoint(p, fx - 1, fy, PMix(petal, Color.white, 0.55f));
            }
            SCircle(p, cx, cy, Mathf.Max(1, r / 3), center);
            if (r >= 4) SPoint(p, cx, cy, PMix(center, Color.white, 0.4f));
        }

        static void SPetalBurst(Color32[] p, int cx, int cy, int r, Color32 pill, Color32 edge)
        {
            // 五瓣绯白花雪：外瓣偏绯/粉，瓣心留白，和蓝色旧版彻底区分。
            for (var i = 0; i < 5; i++)
            {
                var a = (i * 72f + 18f) * Mathf.Deg2Rad;
                var fx = cx + Mathf.RoundToInt(Mathf.Cos(a) * r);
                var fy = cy + Mathf.RoundToInt(Mathf.Sin(a) * r * 0.86f);
                SCircle(p, fx, fy, Mathf.Max(1, r / 2), edge);
                SCircle(p, fx, fy, Mathf.Max(0, r / 2 - 1), pill);
                if (r >= 5) SPoint(p, fx, fy + 1, Color.white);
            }
            SCircle(p, cx, cy, 1, PMix(pill, Color.white, 0.65f));
        }

        static void SGradArc(Color32[] p, float cx, float cy, float radius, float a0, float a1, float width)
        {
            var crimson = new Color32(0xD9, 0x27, 0x4B, 255);
            var rose = new Color32(0xFF, 0x78, 0x91, 255);
            var pale = new Color32(0xFF, 0xDF, 0xE4, 255);
            var steps = Mathf.Max(16, Mathf.RoundToInt(Mathf.Abs(a1 - a0) * 1.5f));
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                var a = Mathf.Lerp(a0, a1, t) * Mathf.Deg2Rad;
                var x = Mathf.RoundToInt(cx + Mathf.Cos(a) * radius);
                var y = Mathf.RoundToInt(cy + Mathf.Sin(a) * radius);
                var col = t < 0.55f ? PMix(crimson, rose, t / 0.55f) : PMix(rose, Color.white, (t - 0.55f) / 0.45f);
                SCircle(p, x, y, Mathf.Max(1, Mathf.RoundToInt(width * 0.5f)), col);
                if (i % 3 == 0) SPoint(p, x + Mathf.RoundToInt(Mathf.Cos(a) * 1.1f), y + Mathf.RoundToInt(Mathf.Sin(a) * 1.1f), pale);
            }
        }

        static Color32[] SWSquash(Color32[] src, float factor, int footLift)
        {
            var px = Fill(SW, SH, new Color32(0, 0, 0, 0));
            var nh = Mathf.RoundToInt(SH * factor);
            for (var y = 0; y < nh; y++)
            {
                var sy = Mathf.Clamp(Mathf.RoundToInt(y / factor), 0, SH - 1);
                for (var x = 0; x < SW; x++) px[(y + footLift) * SW + x] = src[sy * SW + x];
            }
            SOutline(px);
            return px;
        }

        static Color32[] SWTint(Color32[] src, bool dead)
        {
            var px = new Color32[src.Length];
            for (var i = 0; i < src.Length; i++)
            {
                var c = src[i];
                if (c.a == 0) { px[i] = c; continue; }
                px[i] = dead ? new Color32(0x68, 0x5C, 0x6D, 255) : new Color32(255, 128, 142, 255);
            }
            if (dead)
            {
                // 死亡帧：红瞳角色同样画两个清晰的 X 眼。
                SLine(px, 38, 86, 45, 92, 2, Ink); SLine(px, 45, 86, 38, 92, 2, Ink);
                SLine(px, 52, 86, 59, 92, 2, Ink); SLine(px, 59, 86, 52, 92, 2, Ink);
            }
            return px;
        }

        static Color32[] PSwordHeroPixels(CharacterDef d, string pose, int frame)
        {
            var f = ((frame % 6) + 6) % 6;
            switch (pose)
            {
                case "run": return SWBuild(d, f, 0, false, -1);
                case "jump": return SWBuild(d, -1, 1, false, -1);
                case "fall": return SWBuild(d, -1, 2, false, -1);
                case "wall": return SWBuild(d, -1, 3, false, -1);
                case "dash": return SWBuild(d, -1, 4, false, -1);
                case "idle":
                    {
                        var p = SWBuild(d, -1, 0, false, -1);
                        if ((frame & 1) == 1) ShiftBody(p, SW, SH, 1);
                        return p;
                    }
                case "crouch": return SWSquash(SWBuild(d, -1, 0, false, -1), 0.78f, 3);
                case "crouchwalk": return SWSquash(SWBuild(d, Mathf.Clamp(frame, 0, 5), 0, false, -1), 0.78f, 3);
                case "slide": return SWSquash(SWBuild(d, -1, 0, false, -1), 0.62f, 2);
                case "landing": return SWSquash(SWBuild(d, -1, 0, false, -1), 0.88f, 1);
                case "signature": return PSwordSignature(d, frame);
                case "hurt": return SWTint(SWBuild(d, -1, 2, false, -1), false);
                case "dead": return SWTint(SWBuild(d, -1, 2, false, -1), true);
                default: return SWBuild(d, -1, 0, false, -1);
            }
        }

        static Color32[] SWBuild(CharacterDef d, int walk, int air, bool wink, int sig)
        {
            var px = SWBuildCore(d, walk, air, wink, sig);
            SOutline(px);
            return px;
        }

        static Color32[] PSwordSignature(CharacterDef d, int frame)
        {
            var f = ((frame % 4) + 4) % 4;
            var px = SWBuildCore(d, -1, 0, f == 2, f);
            SOutline(px);
            if (px.Length != SW * SH) return px;
            // 四帧大幅剑舞：整身随招式倾斜/上挑/回旋并抬离地面，避免只在原站姿上叠一层小光效。
            if (f == 0) px = PTransformCanvas(px, SW, SH, 48f, 4f, -4f, 0.93f, 0.95f, 0, 1, false);
            else if (f == 1) px = PTransformCanvas(px, SW, SH, 48f, 4f, 6f, 0.92f, 1.01f, 1, 3, false);
            else if (f == 2) px = PTransformCanvas(px, SW, SH, 48f, 4f, -7f, 0.93f, 1.01f, -1, 2, false);
            else px = PTransformCanvas(px, SW, SH, 48f, 4f, 5f, 0.93f, 0.93f, 1, 0, false);
            var rose = new Color32(0xF2, 0x4B, 0x6C, 255);
            var pink = new Color32(0xFF, 0x8F, 0xA4, 255);
            var pale = new Color32(0xFF, 0xE1, 0xE6, 255);
            if (f == 0)
            {
                // 立刀起手：刀尖红白渐变初亮，左右各有绯白花雪聚拢。
                SPetalBurst(px, 8, 93, 4, pink, rose);
                SPetalBurst(px, 16, 104, 3, pale, pink);
                SPetalBurst(px, 36, 112, 3, pink, rose);
                SPoint(px, 10, 86, Color.white); SPoint(px, 22, 111, Color.white);
                SPoint(px, 18, 102, rose); SPoint(px, 9, 100, pale);
            }
            else if (f == 1)
            {
                // 霜月一文字：高扬太刀，左上斩出绯→白渐变巨弧。
                SGradArc(px, 48, 70, 42, 132, 212, 3);
                SGradArc(px, 47, 69, 36, 146, 204, 2);
                SPetalBurst(px, 7, 82, 4, pink, rose);
                SPetalBurst(px, 23, 109, 4, pale, pink);
                SPetalBurst(px, 14, 63, 3, pale, rose);
                SPetalBurst(px, 42, 112, 3, pink, rose);
                SPoint(px, 5, 92, rose); SPoint(px, 33, 116, Color.white); SPoint(px, 6, 72, pink);
            }
            else if (f == 2)
            {
                // 旋身扬刀：单眼轻眨，八枚五瓣花雪绕裙摆成环，绯白双弧交错（不遮脸）。
                for (var i = 0; i < 10; i++)
                {
                    var a = (i * 36f + 18f) * Mathf.Deg2Rad;
                    var sx = Mathf.Clamp(Mathf.RoundToInt(48 + Mathf.Cos(a) * 38f), 4, 92);
                    var sy = Mathf.Clamp(Mathf.RoundToInt(43 + Mathf.Sin(a) * 31f), 5, 116);
                    if (sy > 70 && sx > 30 && sx < 66) continue;
                    if (i % 2 == 0) SPetalBurst(px, sx, sy, (i % 4 == 0) ? 4 : 3, pale, pink);
                    else SPetalBurst(px, sx, sy, 3, pink, rose);
                }
                SGradArc(px, 48, 43, 33, 12, 164, 2);
                SGradArc(px, 48, 43, 35, 198, 346, 2);
                SPoint(px, 9, 34, Color.white); SPoint(px, 86, 56, Color.white);
                SPoint(px, 18, 69, rose); SPoint(px, 80, 21, pale);
            }
            else
            {
                // 落刀定雪：刀身斜落左下，红白弧光与花雪从刃尖沉降。
                SGradArc(px, 39, 51, 36, 168, 257, 3);
                SPetalBurst(px, 11, 24, 5, pink, rose);
                SPetalBurst(px, 24, 11, 4, pale, pink);
                SPetalBurst(px, 9, 45, 4, pale, rose);
                SPetalBurst(px, 48, 17, 3, pink, pale);
                SPetalBurst(px, 30, 37, 3, pale, pink);
                SPoint(px, 7, 12, Color.white); SPoint(px, 19, 34, rose); SPoint(px, 15, 7, pink);
            }
            return px;
        }

        static Color32[] SWBuildCore(CharacterDef d, int walk, int air, bool wink, int sig)
        {
            var px = Fill(SW, SH, new Color32(0, 0, 0, 0));

            // ---------- 调色板（高精度 96×120；红白黑金 + 冰霜白，不使用蓝色刀身） ----------
            var skin = new Color32(0xFB, 0xE7, 0xE1, 255);
            var skinHi = new Color32(0xFF, 0xF4, 0xEF, 255);
            var skinSh = new Color32(0xDF, 0xBD, 0xBB, 255);
            var skinDeep = new Color32(0xBE, 0x96, 0x9D, 255);
            var blush = new Color32(0xF3, 0xB7, 0xBC, 255);
            var hair = d.hair; var hairHi = new Color32(0xFF, 0xFF, 0xFF, 255);
            var hairSh = new Color32(0xAB, 0xBA, 0xD0, 255); var hairDeep = new Color32(0x7D, 0x90, 0xAD, 255);
            var hairRose = new Color32(0xE8, 0xD3, 0xDF, 255);
            var ivory = new Color32(0xF7, 0xF3, 0xEF, 255); var white = new Color32(255, 255, 255, 255);
            var clothSh = new Color32(0xC2, 0xCB, 0xDA, 255); var clothDeep = new Color32(0x90, 0xA0, 0xB9, 255);
            var silver = new Color32(0xCF, 0xD7, 0xE2, 255); var silverHi = new Color32(0xF4, 0xF7, 0xFB, 255);
            var crimson = new Color32(0xB2, 0x1E, 0x3B, 255); var crimsonHi = new Color32(0xE6, 0x45, 0x5F, 255);
            var crimsonLight = new Color32(0xFF, 0x87, 0x99, 255); var crimsonSh = new Color32(0x71, 0x12, 0x2C, 255);
            var crimsonDeep = new Color32(0x45, 0x0B, 0x1D, 255);
            var black = new Color32(0x22, 0x1A, 0x25, 255); var blackHi = new Color32(0x47, 0x3E, 0x4C, 255);
            var blackSh = new Color32(0x12, 0x0E, 0x17, 255);
            var gold = new Color32(0xE7, 0xBD, 0x6E, 255); var goldHi = new Color32(0xFF, 0xEC, 0xB3, 255);
            var goldSh = new Color32(0x9B, 0x70, 0x35, 255);
            int dxL, dxR, dyL, dyR; PMotion(walk, air, out dxL, out dxR, out dyL, out dyR);

            // 太刀姿态：0立刀低举（常态）/1高扬一文字/2旋身斜扬/3落刀指地。刀尖和刀镡均不越界。
            int gx, gy, tx, ty, hx, hy, handX, handY; float bend;
            if (sig == 1) { gx = 25; gy = 69; tx = 3; ty = 112; hx = 34; hy = 60; handX = 29; handY = 65; bend = -2.2f; }
            else if (sig == 2) { gx = 22; gy = 56; tx = 2; ty = 95; hx = 31; hy = 48; handX = 26; handY = 52; bend = -3.0f; }
            else if (sig == 3) { gx = 23; gy = 47; tx = 7; ty = 8; hx = 32; hy = 39; handX = 27; handY = 43; bend = -4.0f; }
            else { gx = 23; gy = 51; tx = 4; ty = 88; hx = 32; hy = 42; handX = 27; handY = 47; bend = -3.0f; }

            // ============================================================
            // 1) 后发：高马尾从顶髻后方甩向画面右侧，再垂落回腰后；左侧鬓后发亦长垂。
            // ============================================================
            SEllipse(px, 48, 93, 16.5f, 14.5f, hair);
            int[] tailX = { 53, 58, 64, 70, 76, 81, 85, 88, 88, 86, 82, 77, 71, 65, 60, 56 };
            int[] tailY = { 108, 108, 105, 101, 96, 90, 83, 75, 67, 59, 52, 46, 41, 37, 33, 30 };
            int[] tailR = { 6, 7, 8, 8, 8, 8, 7, 7, 6, 6, 5, 5, 4, 4, 3, 2 };
            for (var i = 0; i < tailX.Length; i++) SCircle(px, tailX[i], tailY[i], tailR[i], i > 10 ? PMix(hair, hairSh, 0.42f) : hair);
            for (var i = 0; i < tailX.Length; i++) if (tailR[i] > 3) SCircle(px, tailX[i] - 1, tailY[i] + 2, tailR[i] - 2, hairHi);
            for (var i = 2; i < 11; i++) SCircle(px, tailX[i] + 2, tailY[i] - 2, Mathf.Max(1, tailR[i] - 2), hairSh);
            SLine(px, 55, 108, 68, 98, 2, hairHi); SLine(px, 68, 98, 81, 82, 2, hairHi);
            SLine(px, 61, 108, 75, 92, 1, hairSh); SLine(px, 79, 84, 86, 65, 2, hairSh);
            // 左侧后发（会被宽袖部分遮挡，但耳侧至肩、腰可见）
            int[] lbX = { 34, 31, 28, 26, 25, 24, 22, 21, 20, 19 };
            int[] lbY = { 95, 91, 86, 80, 74, 68, 62, 56, 50, 43 };
            int[] lbR = { 6, 7, 6, 6, 5, 5, 4, 4, 3, 2 };
            for (var i = 0; i < lbX.Length; i++) SCircle(px, lbX[i], lbY[i], lbR[i], i > 6 ? PMix(hair, hairSh, 0.32f) : hair);
            for (var i = 1; i < lbX.Length - 1; i++) if (lbR[i] > 3) SCircle(px, lbX[i] - 1, lbY[i] + 1, lbR[i] - 2, hairHi);
            SLine(px, 31, 92, 22, 62, 1, hairSh);
            // 右侧后发：绕过肩后垂落，与高马尾分束。
            int[] rbX = { 62, 65, 68, 71, 74, 78, 80 };
            int[] rbY = { 96, 92, 87, 81, 74, 67, 59 };
            int[] rbR = { 5, 6, 5, 5, 4, 4, 3 };
            for (var i = 0; i < rbX.Length; i++) SCircle(px, rbX[i], rbY[i], rbR[i], i > 4 ? hairSh : hair);
            for (var i = 1; i < rbX.Length - 1; i++) if (rbR[i] > 3) SCircle(px, rbX[i] - 1, rbY[i] + 1, rbR[i] - 2, hairHi);

            // ============================================================
            // 2) 黑色内裙/裙衬（露腿缝隙处可见暗红衬里，不露透明底）
            // ============================================================
            for (var y = 5; y <= 58; y++)
            {
                var t = Mathf.Clamp01((59 - y) / 54f);
                var l = Mathf.RoundToInt(36f - 7f * t); var r = Mathf.RoundToInt(62f + 11f * t);
                for (var x = l; x <= r; x++)
                {
                    var col = (x + y) % 7 == 0 ? crimsonSh : crimsonDeep;
                    if (y < 12) col = blackSh;
                    SPoint(px, x, y, col);
                }
            }

            // ============================================================
            // 3) 双腿：高开衩露出的浅肤色右腿 + 黑色腿环；后腿/短靴在裙后。
            // ============================================================
            // 后腿短靴（画面右，先画）
            SRound(px, 54 + dxR, 3, 10, 19, 3, black);
            SRect(px, 55 + dxR, 20, 8, 2, gold); SRect(px, 55 + dxR, 22, 8, 1, goldSh);
            SRect(px, 55 + dxR, 3, 10, 2, crimsonSh); SPoint(px, 56 + dxR, 16, blackHi);
            SPoint(px, 58 + dxR, 7, silverHi); SCircle(px, 57 + dxR, 4, 1, goldSh);
            // 前腿（画面左）：从裙内腰胯一直露到脚踝
            for (var y = 9; y <= 57; y++)
            {
                var t = Mathf.Clamp01((y - 9) / 48f);
                var cx = 41.5f + dxL * t + 1.5f * t;
                var half = 2.35f + 2.25f * t + 0.45f * Mathf.Sin(t * Mathf.PI);
                var l = Mathf.RoundToInt(cx - half); var r = Mathf.RoundToInt(cx + half);
                for (var x = l; x <= r; x++)
                {
                    var c = skin;
                    if (x <= l + 1) c = skinSh;
                    if (x >= r - 1) c = PMix(skin, skinHi, 0.6f);
                    if (y <= 13) c = PMix(skinSh, skin, 0.4f);
                    SPoint(px, x, y, c);
                }
                if (y % 6 == 0) SPoint(px, l + 2, y, PMix(skinSh, skin, 0.55f));
            }
            // 大腿黑色腿环、金扣与垂饰
            for (var y = 43; y <= 46; y++)
            {
                var cx = 41.5f + dxL * 0.71f + 1.5f * 0.71f;
                var l = Mathf.RoundToInt(cx - 4); var r = Mathf.RoundToInt(cx + 4);
                for (var x = l; x <= r; x++) SPoint(px, x, y, y == 43 ? blackHi : black);
            }
            SRect(px, 40 + dxL, 43, 4, 4, gold); SRect(px, 41 + dxL, 44, 2, 2, black); SPoint(px, 41 + dxL, 45, crimsonLight);
            SLine(px, 43 + dxL, 43, 42 + dxL, 38, 1, goldSh);
            // 前脚短靴（与后脚同款黑金红底，脚尖朝前）
            SRound(px, 38 + dxL, 3, 11, 21, 3, black);
            for (var y = 5; y <= 18; y++) SPoint(px, 45 + dxL, y, blackHi);
            SPoint(px, 40 + dxL, 15, blackHi); SPoint(px, 39 + dxL, 8, goldSh);
            SRect(px, 39 + dxL, 20, 9, 2, gold); SRect(px, 39 + dxL, 22, 9, 1, goldSh);
            SRect(px, 38 + dxL, 3, 11, 2, crimsonSh);
            SLine(px, 40 + dxL, 5, 45 + dxL, 5, 1, blackHi); SCircle(px, 44 + dxL, 4, 1, gold);
            SPoint(px, 41 + dxL, 19, crimson);

            // ============================================================
            // 4) 绯红高开衩巫女长裙：腰收、下摆大幅流散；大褶线、深红暗部、白/银滚边与雪花刺绣。
            // ============================================================
            for (var y = 5; y <= 59; y++)
            {
                var t = Mathf.Clamp01((59 - y) / 54f);
                var lf = 36f - 23f * Mathf.Pow(t, 1.10f);
                var rf = 61f + 30f * Mathf.Pow(t, 1.08f);
                var l = Mathf.RoundToInt(lf); var r = Mathf.RoundToInt(rf);
                var gapC = 41.3f - 2.0f * t;
                var gapHalf = 1.4f + 3.5f * t;
                for (var x = l; x <= r; x++)
                {
                    if (x >= gapC - gapHalf && x <= gapC + gapHalf) continue;
                    var rel = (x - l) / Mathf.Max(1f, r - l);
                    var col = crimson;
                    var wave = Mathf.Sin((x - l) * 0.31f + y * 0.11f);
                    if (wave > 0.60f) col = PMix(crimson, crimsonHi, 0.46f);
                    else if (wave < -0.52f) col = PMix(crimson, crimsonSh, 0.54f);
                    if (x <= l + 2) col = crimsonSh;
                    if (x <= l) col = crimsonDeep;
                    if (x >= r - 1) col = PMix(crimson, crimsonLight, 0.34f);
                    if (y <= 7) col = crimsonSh;
                    if (y == 8) col = PMix(crimsonSh, crimsonHi, 0.35f);
                    // 层叠长裙的斜向压褶：右下底层更暗，像第二层布料。
                    if (x > 57 && y < 34 - (x - 57) * 0.4f) col = PMix(col, crimsonDeep, 0.42f);
                    SPoint(px, x, y, col);
                }
            }
            // 开衩两缘：一侧黑红暗边、一侧白/银滚边（高精度分片关键）。
            for (var y = 12; y <= 57; y++)
            {
                var t = Mathf.Clamp01((59 - y) / 54f);
                var gc = 41.3f - 2.0f * t; var gh = 1.4f + 3.5f * t;
                var le = Mathf.CeilToInt(gc + gh) + 1; var re = Mathf.CeilToInt(gc - gh) - 1;
                if (le + 2 < 90)
                {
                    SPoint(px, le, y, silverHi); SPoint(px, le + 1, y, PMix(silver, crimson, 0.25f));
                    if (y % 8 == 0) SPoint(px, le + 2, y, crimsonLight);
                }
                if (re > 0) { SPoint(px, re, y, crimsonDeep); SPoint(px, re - 1, y, crimsonSh); }
            }
            // 裙摆白/银花雪刺绣（在描边之前绘制，颜色保持清晰）
            SFlower(px, 24, 23, 6, PMix(silverHi, crimson, 0.15f), gold, true);
            SFlower(px, 20, 15, 5, silverHi, crimsonLight, false);
            SFlower(px, 68, 22, 6, PMix(silverHi, crimson, 0.20f), gold, true);
            SFlower(px, 76, 31, 5, PMix(silverHi, crimson, 0.30f), crimsonLight, false);
            SFlower(px, 59, 13, 5, PMix(silverHi, crimson, 0.30f), gold, false);
            SLine(px, 27, 9, 31, 33, 1, crimsonLight); SLine(px, 71, 9, 78, 29, 1, crimsonHi);
            SLine(px, 79, 27, 85, 12, 1, PMix(silver, crimson, 0.5f));
            // 腰侧垂下的黑色/红绳流苏（在裙与腿前）
            SLine(px, 34, 52, 31, 39, 2, black); SLine(px, 35, 52, 33, 39, 1, blackHi);
            SCircle(px, 31, 38, 2, gold); SLine(px, 30, 36, 29, 30, 1, crimson); SLine(px, 32, 36, 33, 29, 1, crimsonSh);
            SLine(px, 61, 52, 67, 41, 2, crimson); SLine(px, 62, 52, 68, 41, 1, crimsonHi);
            SCircle(px, 67, 40, 2, gold); SLine(px, 67, 38, 69, 31, 1, crimsonSh);

            // ============================================================
            // 5) 白色大振袖（两片大垂袖）+ 绯红内衬开口 + 冷灰褶线。
            // ============================================================
            // 左袖（持刀手臂，画面左）
            for (var y = 34; y <= 77; y++)
            {
                var t = Mathf.Clamp01((77 - y) / 43f);
                var l = Mathf.RoundToInt(Mathf.Lerp(30f, 3f, Mathf.Pow(t, 1.12f)));
                var r = Mathf.RoundToInt(Mathf.Lerp(43f, 35f, Mathf.Pow(t, 0.88f)));
                for (var x = l; x <= r; x++)
                {
                    var rel = (x - l) / Mathf.Max(1f, r - l);
                    var col = ivory;
                    var fold = Mathf.Sin(rel * 9.2f + y * 0.12f);
                    if (fold > 0.55f) col = PMix(ivory, clothSh, 0.44f);
                    else if (fold < -0.52f) col = PMix(ivory, white, 0.4f);
                    if (x == l || x == l + 1) col = clothSh;
                    if (x == r) col = clothDeep;
                    if (y == 34 || y == 35) col = PMix(clothSh, ivory, 0.35f);
                    SPoint(px, x, y, col);
                }
            }
            SLine(px, 32, 74, 21, 55, 1, clothSh); SLine(px, 36, 72, 28, 50, 1, clothSh);
            SLine(px, 39, 70, 33, 52, 1, white); SLine(px, 28, 73, 11, 48, 1, white);
            SEllipse(px, 19.5f, 44f, 12.0f, 6.7f, black, true);
            SEllipse(px, 19.5f, 44.5f, 10.6f, 5.5f, crimsonSh, true);
            SEllipse(px, 20.5f, 45.3f, 7.6f, 3.6f, crimsonDeep, true);
            SEllipse(px, 22f, 46.4f, 4.6f, 1.8f, crimson, true);
            SPoint(px, 11, 45, crimsonHi); SPoint(px, 14, 48, crimsonHi);
            // 右袖（垂袖，画面右）
            for (var y = 30; y <= 77; y++)
            {
                var t = Mathf.Clamp01((77 - y) / 47f);
                var l = Mathf.RoundToInt(Mathf.Lerp(54f, 58f, t));
                var r = Mathf.Min(94, Mathf.RoundToInt(Mathf.Lerp(66f, 97f, Mathf.Pow(t, 0.90f))));
                for (var x = l; x <= r; x++)
                {
                    var rel = (x - l) / Mathf.Max(1f, r - l);
                    var col = ivory;
                    var fold = Mathf.Sin(rel * 8.4f + y * 0.14f);
                    if (fold > 0.55f) col = PMix(ivory, clothSh, 0.42f);
                    else if (fold < -0.50f) col = PMix(ivory, white, 0.45f);
                    if (x == l) col = clothDeep;
                    if (x == r) col = PMix(clothSh, ivory, 0.25f);
                    if (y == 30 || y == 31) col = clothSh;
                    SPoint(px, x, y, col);
                }
            }
            SLine(px, 57, 73, 66, 51, 1, clothSh); SLine(px, 61, 70, 77, 44, 1, clothSh);
            SLine(px, 65, 71, 86, 48, 1, white); SLine(px, 68, 66, 92, 45, 1, white);
            SEllipse(px, 77f, 45.2f, 13.2f, 6.8f, black, true);
            SEllipse(px, 77f, 45.7f, 11.7f, 5.6f, crimsonSh, true);
            SEllipse(px, 76f, 46.4f, 8.3f, 3.7f, crimsonDeep, true);
            SEllipse(px, 74f, 47.3f, 4.6f, 1.8f, crimson, true);
            SPoint(px, 85, 44, crimsonHi); SPoint(px, 82, 48, crimsonHi);
            // 袖口金环、上臂金扣装饰
            SLine(px, 34, 72, 38, 74, 3, black); SCircle(px, 34, 71, 2, gold); SPoint(px, 34, 71, goldHi);
            SLine(px, 62, 72, 66, 70, 3, black); SCircle(px, 65, 70, 2, gold); SPoint(px, 65, 70, goldHi);

            // ============================================================
            // 6) 颈肩、露肩上衣：白色束胸式小袖 + 胸口露肤/金链 + 黑斜带 + 白花黑飘带胸饰。
            // ============================================================
            // 颈部
            SRound(px, 43, 77, 11, 12, 3, skin); SRect(px, 43, 79, 2, 9, skinSh); SRect(px, 52, 79, 1, 9, skinSh);
            // 裸肩/上胸皮肤
            SRound(px, 36, 61, 25, 19, 7, skin);
            SRect(px, 36, 66, 2, 11, skinSh); SRect(px, 59, 65, 1, 12, PMix(skin, skinHi, 0.5f));
            SLine(px, 41, 78, 48, 74, 1, PMix(skin, skinSh, 0.55f)); SLine(px, 55, 78, 48, 74, 1, PMix(skin, skinSh, 0.55f));
            // 锁骨高光与颈窝
            SLine(px, 38, 76, 43, 75, 1, skinHi); SLine(px, 56, 76, 52, 75, 1, skinHi);
            SPoint(px, 46, 77, skinSh); SPoint(px, 50, 77, skinSh);
            // 细金项链 + 菱形坠
            SLine(px, 42, 80, 48, 74, 1, gold); SLine(px, 54, 80, 48, 74, 1, gold);
            SPoint(px, 44, 78, goldHi); SPoint(px, 52, 78, goldHi);
            SCircle(px, 48, 73, 2, gold); SPoint(px, 48, 74, white); SPoint(px, 48, 73, crimsonLight);
            // 白色露肩上衣（胸下收束）
            SRound(px, 35, 60, 26, 14, 5, ivory);
            for (var y = 60; y <= 73; y++)
            {
                for (var x = 35; x <= 60; x++)
                {
                    if (px[y * SW + x].a == 0) continue;
                    var t = (x - 35) / 25f;
                    var col = ivory;
                    if (t < 0.12f || t > 0.89f) col = clothSh;
                    else if (t > 0.74f && t < 0.86f) col = white;
                    else if (Mathf.Abs(Mathf.Sin((x - 48) * 0.55f + y * 0.17f)) > 0.86f) col = PMix(ivory, clothSh, 0.42f);
                    SPoint(px, x, y, col);
                }
            }
            // 心形/弧形露肤领口（只在已有白色上衣上雕出，再补绯红压边）
            SEllipse(px, 48, 80.3f, 7.1f, 7.6f, skin, true);
            SEllipse(px, 46, 78.5f, 3.4f, 3.9f, skinHi, true);
            for (var x = 41; x <= 55; x++)
            {
                var dxn = (x - 48) / 7.1f; if (Mathf.Abs(dxn) >= 1f) continue;
                var dy = 7.6f * Mathf.Sqrt(Mathf.Max(0f, 1f - dxn * dxn));
                var yy = Mathf.RoundToInt(80.3f - dy) - 1;
                SPoint(px, x, yy, crimsonSh); SPoint(px, x, yy - 1, PMix(ivory, clothSh, 0.35f));
            }
            // 黑色斜肩带 + 金扣
            SLine(px, 58, 75, 39, 62, 3, black);
            SLine(px, 57, 74, 41, 63, 1, blackHi);
            SRound(px, 47, 67, 5, 4, 1, gold); SRect(px, 48, 68, 3, 2, black); SPoint(px, 49, 68, goldHi);
            // 左胸白色花结（黑飘带尾），官方立绘的标志性胸饰。
            SLine(px, 35, 69, 32, 58, 3, black); SLine(px, 36, 68, 37, 58, 2, blackHi);
            SLine(px, 37, 69, 41, 61, 2, ivory); SLine(px, 38, 70, 42, 63, 1, clothSh);
            SFlower(px, 36, 72, 6, ivory, gold, true);
            SPoint(px, 36, 73, crimson); SPoint(px, 35, 72, white); SPoint(px, 37, 71, white);
            SLine(px, 36, 68, 36, 65, 2, goldSh);

            // ============================================================
            // 7) 黑金华丽的腰封：黑色束腰、银白侧腰甲、金色雪轮盘/金扣、皮带/挂链。
            // ============================================================
            SRound(px, 34, 53, 28, 11, 4, black);
            for (var x = 36; x <= 59; x += 4) { SLine(px, x, 55, x + 1, 62, 1, blackHi); }
            SRect(px, 36, 62, 24, 1, crimson); SRect(px, 38, 63, 20, 1, goldSh);
            // 两侧黑色胯部甲片/绑带
            SRound(px, 27, 44, 13, 15, 4, black);
            SRound(px, 58, 44, 12, 15, 4, black);
            SLine(px, 28, 47, 30, 56, 1, blackHi); SLine(px, 66, 46, 67, 55, 1, blackHi);
            SLine(px, 29, 45, 31, 58, 1, crimsonSh); SLine(px, 68, 45, 67, 57, 1, crimsonSh);
            SRect(px, 29, 49, 5, 1, goldSh); SRect(px, 62, 49, 5, 1, goldSh);
            // 银白侧腰甲片
            SRound(px, 30, 57, 14, 10, 3, black);
            SRound(px, 31, 58, 12, 8, 2, silver);
            SLine(px, 33, 60, 37, 64, 1, white); SLine(px, 41, 59, 41, 64, 1, clothSh);
            SRound(px, 53, 57, 14, 10, 3, black);
            SRound(px, 54, 58, 12, 8, 2, silver);
            SLine(px, 55, 60, 64, 60, 1, silverHi); SLine(px, 59, 59, 59, 64, 1, clothSh);
            SPoint(px, 36, 63, gold); SPoint(px, 59, 63, gold);
            // 中央金环/雪轮（黑芯 + 红宝石）
            SCircle(px, 48, 60, 6, black); SCircle(px, 48, 60, 5, gold);
            SCircle(px, 47, 61, 2, goldHi); SCircle(px, 48, 60, 3, blackSh);
            SCircle(px, 48, 60, 2, crimson); SPoint(px, 48, 61, crimsonLight); SPoint(px, 47, 61, white);
            SPoint(px, 43, 61, gold); SPoint(px, 53, 59, gold); SPoint(px, 48, 66, goldSh);
            // 斜跨皮带与金扣（中间层）
            SLine(px, 34, 57, 61, 52, 3, black);
            SLine(px, 36, 56, 59, 51, 1, blackHi);
            SRound(px, 42, 52, 6, 5, 1, gold); SRect(px, 43, 53, 4, 3, black); SPoint(px, 44, 54, goldHi);
            SRound(px, 57, 50, 5, 4, 1, gold); SRect(px, 58, 51, 3, 2, black);
            // 腰间红绳、金珠、流苏
            SLine(px, 36, 56, 35, 48, 2, crimson); SLine(px, 36, 56, 38, 46, 1, crimsonHi);
            SCircle(px, 35, 55, 2, gold); SPoint(px, 34, 54, goldHi); SLine(px, 35, 47, 34, 42, 2, crimsonHi);
            SLine(px, 59, 55, 62, 48, 2, crimsonSh); SCircle(px, 61, 48, 2, gold); SLine(px, 62, 46, 65, 40, 2, crimson);
            // 链坠
            SLine(px, 40, 55, 38, 50, 1, goldSh); SLine(px, 56, 55, 58, 51, 1, goldSh);
            SPetalBurst(px, 38, 49, 3, goldHi, goldSh); SPetalBurst(px, 58, 50, 3, goldHi, goldSh);

            // ============================================================
            // 8) 脸：鹅蛋小脸、冷白肤色、下颌阴影；耳朵金坠。
            // ============================================================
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
            // 腮红（淡绯）
            for (var x = 36; x <= 40; x++) { SPoint(px, x, 84, PMix(skin, blush, 0.40f)); if (x >= 37 && x <= 39) SPoint(px, x, 85, PMix(skin, blush, 0.28f)); }
            for (var x = 56; x <= 60; x++) { SPoint(px, x, 84, PMix(skin, blush, 0.35f)); if (x >= 57 && x <= 59) SPoint(px, x, 85, PMix(skin, blush, 0.25f)); }

            // 侧鬓长发（先画，不遮眼睛）：银白直发贴脸垂下，发梢冰白带一点粉反光。
            SLine(px, 33, 101, 30, 86, 3, hair); SLine(px, 30, 86, 32, 75, 3, hair);
            SLine(px, 32, 100, 30, 88, 1, hairHi); SLine(px, 30, 85, 31, 79, 1, hairHi);
            SLine(px, 29, 87, 30, 79, 1, hairSh); SPoint(px, 33, 75, hairHi); SPoint(px, 32, 74, hairSh);
            SLine(px, 63, 101, 65, 86, 3, hair); SLine(px, 65, 86, 64, 75, 3, hair);
            SLine(px, 64, 100, 65, 89, 1, hairHi); SLine(px, 65, 86, 64, 80, 1, hairSh);
            SPoint(px, 63, 75, hairHi); SPoint(px, 64, 74, hairSh);
            // 垂在胸前的长鬓发（画面左，压在白衣上）
            SLine(px, 34, 82, 37, 75, 3, hair); SLine(px, 37, 75, 38, 67, 2, hair);
            SLine(px, 35, 81, 37, 72, 1, hairHi); SPoint(px, 38, 66, hairHi); SPoint(px, 39, 68, hairSh);
            // 右侧金耳坠：金环 + 红坠
            SLine(px, 62, 86, 62, 83, 1, gold); SCircle(px, 62, 82, 1, goldHi); SPoint(px, 62, 80, crimson);

            // 头顶/后发底色（高马尾的顶髻和刘海冠）
            SEllipse(px, 48, 100.5f, 17.5f, 9.2f, hair);
            SEllipse(px, 49, 110.5f, 6.5f, 5.3f, hair);     // 高束顶髻
            SEllipse(px, 48.5f, 111.5f, 4.1f, 2.9f, hairHi);
            SLine(px, 44, 110, 48, 114, 1, white); SLine(px, 50, 108, 54, 111, 1, hairSh);
            SEllipse(px, 50, 107.5f, 4.5f, 2.4f, crimson);   // 红发带束口
            SRect(px, 47, 107, 6, 2, crimsonHi); SPoint(px, 46, 107, gold); SPoint(px, 54, 107, gold);

            // 齐刘海：左右分片 + 中间长缕（垂到鼻梁），发片下缘在眉上。
            SRound(px, 35, 98, 12, 7, 2, hair);
            SRound(px, 51, 98, 12, 7, 2, hair);
            SLine(px, 39, 99, 40, 95, 2, hair); SLine(px, 44, 99, 45, 96, 2, hair);
            SLine(px, 52, 99, 52, 96, 2, hair); SLine(px, 57, 99, 56, 95, 2, hair);
            SLine(px, 44, 103, 47, 99, 2, hair); SLine(px, 52, 103, 50, 99, 2, hair);
            // 中间长缕：精确落在双目之间，不遮红瞳
            SLine(px, 48, 102, 48, 83, 2, hair); SPoint(px, 48, 82, hair); SPoint(px, 49, 83, hairSh);
            SLine(px, 47, 99, 47, 88, 1, hairHi); SPoint(px, 48, 85, hairHi); SPoint(px, 49, 97, hairSh);
            // 刘海表面明暗：亮白高光、冷灰发束与一点绯反光
            SLine(px, 37, 102, 47, 106, 1, white); SLine(px, 48, 106, 60, 101, 1, white);
            SLine(px, 41, 101, 46, 104, 1, hairHi); SLine(px, 52, 103, 58, 101, 1, hairHi);
            SLine(px, 38, 100, 42, 102, 1, hairSh); SLine(px, 55, 102, 61, 99, 1, hairSh);
            SLine(px, 44, 105, 49, 106, 1, hairRose); SPoint(px, 36, 100, hairSh);
            SPoint(px, 47, 95, hairHi); SPoint(px, 48, 96, white); SPoint(px, 49, 98, hairSh);

            // 红发带（顶髻右侧）：红蝴蝶结双瓣 + 长飘带回腰侧
            SLine(px, 54, 108, 65, 104, 4, crimson); SLine(px, 55, 109, 66, 101, 3, crimsonHi);
            SLine(px, 54, 108, 64, 103, 1, crimsonHi); SLine(px, 56, 109, 65, 102, 1, crimsonLight);
            SCircle(px, 54, 108, 2, gold); SPoint(px, 54, 109, goldHi); SPoint(px, 54, 107, goldSh);
            SLine(px, 58, 105, 69, 97, 3, crimson); SLine(px, 69, 97, 72, 81, 3, crimsonSh);
            SLine(px, 59, 105, 67, 99, 1, crimsonHi); SLine(px, 70, 95, 72, 84, 1, crimson);
            SLine(px, 60, 106, 72, 99, 2, crimsonHi); SPoint(px, 72, 80, crimsonSh); SPoint(px, 71, 82, gold);
            // 左侧银白花梳 + 红细簪/流苏
            SFlower(px, 34, 103, 5, silverHi, gold, true);
            SPoint(px, 33, 104, crimsonLight); SPoint(px, 35, 102, white);
            SLine(px, 33, 100, 31, 88, 2, crimson); SLine(px, 32, 92, 32, 88, 1, crimsonHi);
            SCircle(px, 32, 95, 2, gold); SPoint(px, 32, 95, goldHi); SPoint(px, 31, 86, crimsonSh);

            // 红瞳人类眼：眼白+深红虹膜+黑瞳+双高光+上挑粗眼线+红眼影+下睫毛；右眼可眨。
            SDrawSwordEyes(px, wink, gold);

            // 眉形（银灰细挑眉，在刘海下但完整露出）
            var brow = new Color32(0x78, 0x69, 0x7A, 255);
            SPoint(px, 37, 97, brow); SPoint(px, 38, 97, brow); SPoint(px, 39, 96, brow); SPoint(px, 40, 96, brow);
            SPoint(px, 41, 96, brow); SPoint(px, 42, 96, brow); SPoint(px, 43, 97, brow); SPoint(px, 44, 97, brow);
            SPoint(px, 59, 97, brow); SPoint(px, 58, 97, brow); SPoint(px, 57, 96, brow); SPoint(px, 56, 96, brow);
            SPoint(px, 55, 96, brow); SPoint(px, 54, 96, brow); SPoint(px, 53, 97, brow); SPoint(px, 52, 97, brow);
            // 眼角泪痣：画面右眼外下方，深绯褐色小痣（官方辨识点）
            SPoint(px, 59, 84, new Color32(0x70, 0x28, 0x3A, 255)); SPoint(px, 60, 84, new Color32(0x46, 0x1C, 0x2A, 255));
            // 鼻梁/鼻尖微阴影
            SLine(px, 48, 87, 48, 83, 1, PMix(skin, skinSh, 0.62f)); SPoint(px, 49, 83, skinHi); SPoint(px, 47, 82, skinSh);
            // 唇形：上唇薄而清晰，下唇带粉白柔光，嘴角微翘；不再堆成厚方块。
            SRect(px, 45, 82, 7, 1, new Color32(0xB5, 0x5E, 0x6E, 255));
            SPoint(px, 45, 81, new Color32(0x87, 0x3D, 0x4E, 255)); SPoint(px, 51, 81, new Color32(0x87, 0x3D, 0x4E, 255));
            SRect(px, 46, 81, 5, 1, new Color32(0xE8, 0x9E, 0xA8, 255));
            SPoint(px, 47, 81, new Color32(0xF7, 0xC3, 0xC8, 255)); SPoint(px, 48, 81, new Color32(0xF7, 0xC3, 0xC8, 255)); SPoint(px, 49, 81, new Color32(0xF7, 0xC3, 0xC8, 255));
            SPoint(px, 47, 82, new Color32(0x91, 0x45, 0x56, 255)); SPoint(px, 48, 82, new Color32(0x78, 0x30, 0x42, 255)); SPoint(px, 49, 82, new Color32(0x91, 0x45, 0x56, 255));
            SPoint(px, 47, 80, new Color32(0xDA, 0x94, 0x9E, 255)); SPoint(px, 48, 80, new Color32(0xDA, 0x94, 0x9E, 255)); SPoint(px, 49, 80, new Color32(0xDA, 0x94, 0x9E, 255));

            // ============================================================
            // 9) 左手（叉腰/招式中抬起）、右手与霜月太刀（红白渐变刀身！）
            // ============================================================
            int lhx, lhy;
            if (sig == 1) { lhx = 62; lhy = 84; }
            else if (sig == 2) { lhx = 66; lhy = 93; }
            else if (sig == 3) { lhx = 58; lhy = 52; }
            else { lhx = 44; lhy = 57; }
            if (sig == 1 || sig == 2)
            {
                SLine(px, 60, 73, lhx - 1, lhy - 2, 4, skinSh); SLine(px, 60, 73, lhx - 1, lhy - 2, 2, skin);
            }
            SCircle(px, lhx, lhy, 4, skin); SCircle(px, lhx - 1, lhy + 1, 2, skinHi);
            SPoint(px, lhx - 3, lhy - 2, crimsonLight); SPoint(px, lhx - 1, lhy - 4, crimsonLight); SPoint(px, lhx + 2, lhy - 3, crimsonLight);
            SPoint(px, lhx - 2, lhy - 1, crimsonSh); SPoint(px, lhx, lhy - 2, crimsonSh);
            if (sig == 1 || sig == 2) { SRect(px, 59, 72, 5, 3, gold); SRect(px, 60, 72, 3, 1, goldHi); }

            // 右手袖内前臂（伸向刀柄）——只用少量皮肤从白袖口露出
            SLine(px, 31, 55, handX, handY + 2, 4, skinSh); SLine(px, 31, 55, handX, handY + 2, 2, skin);
            // 刀柄：墨黑柄身、象牙白柄卷、绯红菱纹与金柄头
            SLine(px, hx, hy, gx - 2, gy - 2, 5, black);
            SLine(px, hx, hy, gx - 2, gy - 2, 3, ivory);
            for (var i = 1; i <= 4; i++)
            {
                var t = i / 5f; var wx = Mathf.RoundToInt(Mathf.Lerp(hx, gx, t)); var wy = Mathf.RoundToInt(Mathf.Lerp(hy, gy, t));
                SCircle(px, wx, wy, 1, i % 2 == 0 ? gold : crimson);
                SPoint(px, wx - 1, wy, i % 2 == 0 ? goldHi : crimsonHi);
            }
            SCircle(px, hx, hy, 2, gold); SPoint(px, hx - 1, hy, goldHi); SPoint(px, hx + 1, hy - 1, crimson);

            // 刀身：沿微弯曲线逐像素取 5 段渐变（深绯→朱红→玫粉→浅粉→纯白）。
            var red = new Color32(0xB7, 0x0E, 0x2F, 255); var brightRed = new Color32(0xEF, 0x2F, 0x56, 255);
            var rose = new Color32(0xFF, 0x77, 0x8C, 255); var pinkWhite = new Color32(0xFF, 0xD6, 0xDC, 255);
            var bladeSteps = 62;
            for (var i = 0; i <= bladeSteps; i++)
            {
                var t = i / (float)bladeSteps;
                var bx = Mathf.Lerp(gx, tx, t) + bend * Mathf.Sin(t * Mathf.PI) * 0.62f;
                var by = Mathf.Lerp(gy, ty, t);
                Color32 bc;
                if (t < 0.24f) bc = PMix(red, brightRed, t / 0.24f);
                else if (t < 0.50f) bc = PMix(brightRed, rose, (t - 0.24f) / 0.26f);
                else if (t < 0.77f) bc = PMix(rose, pinkWhite, (t - 0.50f) / 0.27f);
                else bc = PMix(pinkWhite, white, (t - 0.77f) / 0.23f);
                var r = t < 0.16f ? 2 : 1;
                SCircle(px, Mathf.RoundToInt(bx), Mathf.RoundToInt(by), r, bc);
                if (t > 0.10f && t < 0.97f)
                {
                    var hi = t < 0.35f ? PMix(brightRed, white, 0.55f) : (t < 0.68f ? PMix(rose, white, 0.62f) : white);
                    SPoint(px, Mathf.RoundToInt(bx) + 1, Mathf.RoundToInt(by), hi);
                    var dark = t < 0.35f ? PMix(red, crimsonDeep, 0.46f) : PMix(rose, crimsonSh, 0.46f);
                    SPoint(px, Mathf.RoundToInt(bx) - 1, Mathf.RoundToInt(by), dark);
                }
                if (i % 9 == 3 && t > 0.18f && t < 0.98f) SPoint(px, Mathf.RoundToInt(bx) + 1, Mathf.RoundToInt(by) + 1, white);
            }
            // 刀镡：黑金雪轮，中央红宝石（在刀身根部之上）
            SCircle(px, gx, gy, 5, black); SCircle(px, gx, gy, 4, gold);
            SCircle(px, gx - 1, gy + 1, 2, goldHi); SCircle(px, gx, gy, 2, blackSh);
            SCircle(px, gx, gy, 1, crimsonLight); SPoint(px, gx, gy, white);
            SPoint(px, gx - 4, gy, goldHi); SPoint(px, gx + 4, gy, goldHi);
            SPoint(px, gx, gy + 4, goldHi); SPoint(px, gx, gy - 4, goldSh);
            // 握刀的手覆在柄上：肤色手指、黑护腕、绯红指甲高光
            SCircle(px, handX, handY, 4, skin); SCircle(px, handX - 1, handY + 1, 2, skinHi);
            SPoint(px, handX - 3, handY + 1, crimsonLight); SPoint(px, handX - 2, handY - 3, crimsonLight);
            SPoint(px, handX - 1, handY - 1, crimsonSh); SPoint(px, handX + 1, handY, crimsonSh);
            SLine(px, handX + 2, handY - 4, handX + 3, handY + 3, 3, black);
            SPoint(px, handX + 3, handY - 2, gold); SPoint(px, handX + 3, handY + 2, goldSh);
            // 刀尖一点亮白（描边前留亮）
            SCircle(px, tx, ty, 1, white);

            SOutline(px);

            // 描边后的极细高光：白刃亮芯、金饰反光、泪痣与花瓣不糊线。
            if (tx > 0 && tx < SW && ty > 0 && ty < SH) { SPoint(px, tx + 1, ty - 1, white); SPoint(px, tx, ty + 1, pinkWhite); }
            SPoint(px, gx - 2, gy + 2, goldHi); SPoint(px, 48, 60, Color.white);
            SPoint(px, 59, 84, new Color32(0x52, 0x1F, 0x2D, 255));
            return px;
        }

        static void SDrawSwordEyes(Color32[] p, bool wink, Color32 gold)
        {
            var eyeWhite = new Color32(0xFF, 0xF8, 0xF5, 255);
            var lash = new Color32(0x20, 0x13, 0x1D, 255);
            var lower = new Color32(0x9A, 0x4A, 0x5D, 255);
            var shadow = new Color32(0x9C, 0x2B, 0x45, 255);
            var irisRim = new Color32(0x55, 0x0A, 0x1E, 255);
            var irisDeep = new Color32(0x8F, 0x10, 0x2F, 255);
            var iris = new Color32(0xD4, 0x22, 0x45, 255);
            var irisLight = new Color32(0xFF, 0x7B, 0x8D, 255);
            var pupil = new Color32(0x28, 0x06, 0x13, 255);

            // 左眼：11×7 眼白，6×7 深红渐变虹膜、黑瞳、双高光；注意像素坐标 y 向上：
            // y92 是虹膜上缘暗环，y86 是虹膜下缘透光，亮白高光落在靠下的瞳面。
            SRound(p, 36, 86, 11, 7, 2, eyeWhite);
            SRect(p, 39, 92, 5, 1, irisRim);
            SRect(p, 38, 88, 6, 4, iris);
            SRect(p, 38, 87, 6, 1, irisDeep);
            SRect(p, 39, 86, 4, 1, irisLight);
            SRect(p, 39, 91, 4, 1, irisDeep);
            SRect(p, 41, 88, 2, 3, pupil);
            SRect(p, 39, 88, 1, 2, Color.white); SPoint(p, 42, 90, eyeWhite);
            SPoint(p, 43, 88, irisRim); SPoint(p, 38, 90, irisRim);
            SRect(p, 36, 93, 12, 1, lash); SPoint(p, 35, 94, lash); SPoint(p, 34, 95, lash);
            SPoint(p, 34, 93, lash); SPoint(p, 33, 94, lash); SPoint(p, 46, 93, lash); SPoint(p, 47, 94, lash);
            SRect(p, 39, 85, 3, 1, lower); SPoint(p, 42, 85, shadow); SPoint(p, 37, 86, lash);
            SPoint(p, 36, 87, eyeWhite); SPoint(p, 44, 88, eyeWhite); SPoint(p, 44, 91, eyeWhite);

            if (wink)
            {
                // 右眼闭合成上挑弧线：外眼角更长，保留狡黠的剑士气质。
                SLine(p, 51, 88, 54, 90, 2, lash); SLine(p, 54, 90, 59, 90, 2, lash);
                SLine(p, 59, 90, 63, 88, 2, lash); SPoint(p, 64, 89, lash); SPoint(p, 65, 90, lash);
                SPoint(p, 52, 91, lash); SPoint(p, 50, 89, lash);
                SPoint(p, 55, 87, lower); SPoint(p, 57, 87, lower); SPoint(p, 59, 87, shadow);
                SPoint(p, 53, 87, eyeWhite); SPoint(p, 61, 91, eyeWhite);
            }
            else
            {
                // 右眼：与左眼对称的 11×7 人类眼，红瞳渐变方向略作镜像。
                SRound(p, 51, 86, 11, 7, 2, eyeWhite);
                SRect(p, 54, 92, 5, 1, irisRim);
                SRect(p, 53, 88, 6, 4, iris);
                SRect(p, 53, 87, 6, 1, irisDeep);
                SRect(p, 54, 86, 4, 1, irisLight);
                SRect(p, 54, 91, 4, 1, irisDeep);
                SRect(p, 55, 88, 2, 3, pupil);
                SRect(p, 54, 88, 1, 2, Color.white); SPoint(p, 57, 90, eyeWhite);
                SPoint(p, 58, 88, irisRim); SPoint(p, 53, 90, irisRim);
                SRect(p, 50, 93, 12, 1, lash); SPoint(p, 62, 94, lash); SPoint(p, 63, 95, lash);
                SPoint(p, 62, 93, lash); SPoint(p, 64, 94, lash); SPoint(p, 49, 93, lash); SPoint(p, 48, 94, lash);
                SRect(p, 54, 85, 3, 1, lower); SPoint(p, 53, 85, shadow); SPoint(p, 61, 86, lash);
                SPoint(p, 52, 88, eyeWhite); SPoint(p, 60, 90, eyeWhite); SPoint(p, 60, 92, eyeWhite);
            }
            // 眼尾极淡的金色反光（呼应金饰，不改变红瞳）
            SPoint(p, 34, 96, gold); SPoint(p, 64, 96, gold);
        }
    }
}
