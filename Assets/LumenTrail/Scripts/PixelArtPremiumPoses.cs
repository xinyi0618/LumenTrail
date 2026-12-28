using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 四名月相角色的「姿态重建」：蹲伏 / 蹲行 / 滑铲 / 落地 / 过渡帧 / 空中抱膝 / 急停转身。
    ///
    /// 旧实现是 SWSquash(整图压扁)，所以看不出屈膝和伸腿。这里改成：
    ///   1) 用一套纵向重映射把「腿后层 / 腿前层」分开取两次（PPremiumPose 期间开启 ppOn）；
    ///      腰线以上整体下移 drop，裙摆段按比例压缩（长裙下摆不会穿到地面以下），滑铲再加后仰切变。
    ///   2) 腿用「髋→膝→踝→脚尖」折线单独重画（真屈膝 / 一条腿前伸），按角色配色分大腿/袜/靴三段。
    ///   3) 叠层顺序按角色原画：琳奈短裙→腿在裙下；心月狐/清宵→腿在裙外、上身之下；霜绯→腿画在外裙之上。
    /// 不改任何站立/奔跑/跳跃/招牌帧，也不改物理与碰撞。
    /// </summary>
    public static partial class PixelArt
    {
        // ---------------- 重映射状态（只在 PPremiumPose 期间开启，结束即复位）
        static bool ppOn;
        static int ppSplit;          // 0 整图（含原腿）；1 只画腿后层；2 只画腿前层
        static bool ppNoOutline;
        static float ppDrop, ppLowDrop, ppLowY, ppWaistY, ppLean, ppLeanBase;

        static void PPReset()
        {
            ppOn = false; ppSplit = 0; ppNoOutline = false;
            ppDrop = 0f; ppLowDrop = 0f; ppLowY = 0f; ppWaistY = 60f; ppLean = 0f; ppLeanBase = 0f;
        }

        /// <summary>逻辑 y → 画布 y：腰线以上整体下移；腰线以下到下摆之间按比例压缩；下摆以下只下移 lowDrop。</summary>
        static float PPYf(float y)
        {
            if (!ppOn) return y;
            if (y >= ppWaistY) return y - ppDrop;
            if (y <= ppLowY) return y - ppLowDrop;
            var t = (y - ppLowY) / Mathf.Max(1f, ppWaistY - ppLowY);
            return Mathf.Lerp(ppLowY - ppLowDrop, ppWaistY - ppDrop, t);
        }

        static int PPY(int y) { return Mathf.RoundToInt(PPYf(y)); }

        /// <summary>逻辑 x → 画布 x。切变不在逐图元里做（各图元取整不同会在相邻行错开 1px，出现点状横纹），
        /// 而是整层画好后按画布行统一平移，见 PPShearLayer。</summary>
        static float PPXf(float x, float y)
        {
            return x;
        }

        static int PPX(int x, int y) { return Mathf.RoundToInt(PPXf(x, y)); }

        static float PPScaleYf(float y) { return (PPYf(y + 1f) - PPYf(y - 1f)) * 0.5f; }

        /// <summary>整层后仰切变：画布行越高向后平移越多（负 lean=向后仰），同一行内所有图元偏移一致。</summary>
        static Color32[] PPShearLayer(Color32[] src, float lean, float baseCanvasY)
        {
            if (Mathf.Abs(lean) < 0.0001f) return src;
            var dst = Fill(SW, SH, new Color32(0, 0, 0, 0));
            for (var y = 0; y < SH; y++)
            {
                var sh = Mathf.RoundToInt(lean * Mathf.Max(0f, y - baseCanvasY));
                for (var x = 0; x < SW; x++)
                {
                    var sx = x - sh;
                    if (sx < 0 || sx >= SW) continue;
                    dst[y * SW + x] = src[y * SW + sx];
                }
            }
            return dst;
        }

        // ---------------- 腿的配色与分段

        class PPLegStyle
        {
            public Color32 up, upSh, upHi;      // 大腿段
            public Color32 lo, loSh, loHi;      // 小腿段（袜）
            public Color32 boot, bootSh, bootHi;// 靴/鞋段
            public Color32 sole, trim;
            public float split = 1f;            // 腿全程比例：小于它用大腿色
            public float bootStart = 1.01f;     // 大于等于它用靴色
            public float bandAt = -1f;          // 腿环/袜口位置（<0 不画）
            public float bandW = 0.03f;
            public float footLen = 8f;          // 踝→脚尖长度
        }

        struct PPBase
        {
            public float hipLX, hipRX, hipY, waistY, lowY, lowK, footLX, footRX;
        }

        static PPBase PPBaseFor(string id)
        {
            var b = new PPBase { waistY = 59f, lowY = 5f, lowK = 0.15f, hipY = 57f };
            switch (id)
            {
                case "shuangfei": b.hipLX = 43f; b.hipRX = 58.5f; b.hipY = 57f; b.lowY = 5f; b.lowK = 0.15f; b.footLX = 43.5f; b.footRX = 59f; break;
                // 琳奈是短裙且腿在裙下：蹲下时裙子必须跟着压缩（lowK=0.7），否则膝盖整块被裙摆盖住看不出屈膝。
                case "xingrong": b.hipLX = 41.5f; b.hipRX = 54.5f; b.hipY = 57f; b.lowY = 44f; b.lowK = 0.7f; b.footLX = 39.5f; b.footRX = 56.5f; break;
                case "luxi": b.hipLX = 43.5f; b.hipRX = 52.5f; b.hipY = 52f; b.lowY = 5f; b.lowK = 0.15f; b.footLX = 42.5f; b.footRX = 54f; break;
                default: b.hipLX = 43f; b.hipRX = 53f; b.hipY = 50f; b.lowY = 5f; b.lowK = 0.15f; b.footLX = 42f; b.footRX = 54.5f; break;
            }
            return b;
        }

        static PPLegStyle PPLegStyleFor(string id)
        {
            var st = new PPLegStyle();
            switch (id)
            {
                case "shuangfei":
                    st.up = new Color32(0xFB, 0xE7, 0xE1, 255); st.upSh = new Color32(0xDF, 0xBD, 0xBB, 255); st.upHi = new Color32(0xFF, 0xF4, 0xEF, 255);
                    st.lo = st.up; st.loSh = st.upSh; st.loHi = st.upHi;
                    st.boot = new Color32(0x22, 0x1A, 0x25, 255); st.bootSh = new Color32(0x12, 0x0E, 0x17, 255); st.bootHi = new Color32(0x47, 0x3E, 0x4C, 255);
                    st.sole = new Color32(0x71, 0x12, 0x2C, 255); st.trim = new Color32(0xE7, 0xBD, 0x6E, 255);
                    st.split = 1f; st.bootStart = 0.70f; st.bandAt = 0.27f; st.bandW = 0.035f; st.footLen = 11f;
                    break;
                case "xingrong":
                    st.up = new Color32(0xFB, 0xE7, 0xE1, 255); st.upSh = new Color32(0xDF, 0xBD, 0xBB, 255); st.upHi = new Color32(0xFF, 0xF4, 0xEF, 255);
                    st.lo = new Color32(0x22, 0x1A, 0x25, 255); st.loSh = new Color32(0x47, 0x3E, 0x4C, 255); st.loHi = new Color32(0x12, 0x0E, 0x17, 255);
                    st.boot = st.lo; st.bootSh = st.loSh; st.bootHi = st.loHi;
                    st.sole = new Color32(0x12, 0x0E, 0x17, 255); st.trim = new Color32(0xE7, 0xBD, 0x6E, 255);
                    st.split = 0.457f; st.bootStart = 0.97f; st.bandAt = -1f; st.footLen = 12f;
                    break;
                case "luxi":
                    st.up = new Color32(0xFB, 0xE9, 0xE1, 255); st.upSh = new Color32(0xE3, 0xC2, 0xB7, 255); st.upHi = new Color32(0xFF, 0xF8, 0xEF, 255);
                    st.lo = PMix(st.up, new Color32(0xFB, 0xFC, 0xFA, 255), 0.55f); st.loSh = new Color32(0xFB, 0xFC, 0xFA, 255);
                    st.loHi = PMix(st.up, new Color32(0xFB, 0xFC, 0xFA, 255), 0.8f);
                    st.boot = new Color32(0xE5, 0xBC, 0x70, 255); st.bootSh = new Color32(0x9B, 0x6E, 0x35, 255); st.bootHi = new Color32(0xFF, 0xF2, 0xBF, 255);
                    st.sole = new Color32(0x9B, 0x6E, 0x35, 255); st.trim = new Color32(0xE5, 0xBC, 0x70, 255);
                    st.split = 0.42f; st.bootStart = 0.97f; st.bandAt = 0.74f; st.bandW = 0.03f; st.footLen = 6f;
                    break;
                default: // feiye
                    st.up = new Color32(0xFA, 0xED, 0xE8, 255); st.upSh = new Color32(0xDD, 0xC4, 0xC7, 255); st.upHi = new Color32(0xFF, 0xFF, 0xF9, 255);
                    st.lo = new Color32(0xF6, 0xFB, 0xFF, 255); st.loSh = new Color32(0xD1, 0xE2, 0xF2, 255); st.loHi = new Color32(0xCE, 0xEB, 0xFF, 255);
                    st.boot = new Color32(0x4A, 0x8F, 0xB2, 255); st.bootSh = new Color32(0x17, 0x36, 0x4F, 255); st.bootHi = new Color32(0xF6, 0xFB, 0xFF, 255);
                    st.sole = new Color32(0x17, 0x36, 0x4F, 255); st.trim = new Color32(0x59, 0xDD, 0xD4, 255);
                    st.split = 0.34f; st.bootStart = 0.97f; st.bandAt = 0.35f; st.bandW = 0.03f; st.footLen = 6f;
                    break;
            }
            return st;
        }

        static void PPLegDot(Color32[] px, PPLegStyle st, float cx, float cy, float w, float s, float nx, float ny)
        {
            var r = w * 0.5f;
            var x0 = Mathf.FloorToInt(cx - r); var x1 = Mathf.CeilToInt(cx + r);
            var y0 = Mathf.FloorToInt(cy - r); var y1 = Mathf.CeilToInt(cy + r);
            Color32 main, sh, hi;
            if (st.bandAt >= 0f && Mathf.Abs(s - st.bandAt) <= st.bandW) { main = st.trim; sh = st.trim; hi = st.trim; }
            else if (s < st.split) { main = st.up; sh = st.upSh; hi = st.upHi; }
            else if (s < st.bootStart) { main = st.lo; sh = st.loSh; hi = st.loHi; }
            else { main = st.boot; sh = st.bootSh; hi = st.bootHi; }
            for (var y = y0; y <= y1; y++)
            {
                if (y < 0 || y >= SH) continue;
                for (var x = x0; x <= x1; x++)
                {
                    if (x < 0 || x >= SW) continue;
                    var dx = x - cx; var dy = y - cy;
                    if (dx * dx + dy * dy > r * r + 0.3f) continue;
                    // 受光侧在画布右/上（与站立原画一致：左暗右亮）。
                    var side = dx * nx + dy * ny;
                    var c = main;
                    if (side <= -(r - 1f)) c = sh;
                    else if (side >= r - 1f) c = hi;
                    px[y * SW + x] = c;
                }
            }
        }

        static void PPLegSeg(Color32[] px, PPLegStyle st, float x0, float y0, float x1, float y1, float w0, float w1, float s0, float s1)
        {
            var dx = x1 - x0; var dy = y1 - y0;
            var len = Mathf.Sqrt(dx * dx + dy * dy);
            if (len < 0.01f) { PPLegDot(px, st, x0, y0, w0, s0, 1f, 0f); return; }
            var ux = dx / len; var uy = dy / len;
            var nx = -uy; var ny = ux;
            var steps = Mathf.Max(1, Mathf.CeilToInt(len / 0.35f));
            for (var i = 0; i <= steps; i++)
            {
                var t = i / (float)steps;
                PPLegDot(px, st, Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), Mathf.Lerp(w0, w1, t), Mathf.Lerp(s0, s1, t), nx, ny);
            }
        }

        /// <summary>髋→膝→踝→脚尖三段折线；s 为全程比例，决定大腿/袜/靴配色。</summary>
        static void PPLegPoly(Color32[] px, PPLegStyle st, float hx, float hy, float kx, float ky, float ax, float ay, float tx, float ty,
            float wHip, float wKnee, float wAnkle, float wFoot)
        {
            var l1 = Mathf.Sqrt((kx - hx) * (kx - hx) + (ky - hy) * (ky - hy));
            var l2 = Mathf.Sqrt((ax - kx) * (ax - kx) + (ay - ky) * (ay - ky));
            var l3 = Mathf.Sqrt((tx - ax) * (tx - ax) + (ty - ay) * (ty - ay));
            var total = Mathf.Max(1f, l1 + l2 + l3);
            PPLegSeg(px, st, hx, hy, kx, ky, wHip, wKnee, 0f, l1 / total);
            PPLegSeg(px, st, kx, ky, ax, ay, wKnee, wAnkle, l1 / total, (l1 + l2) / total);
            PPLegSeg(px, st, ax, ay, tx, ty, wAnkle, wFoot, (l1 + l2) / total, 1f);
        }

        static void PPOverlay(Color32[] dst, Color32[] src)
        {
            for (var i = 0; i < dst.Length; i++) if (src[i].a != 0) dst[i] = src[i];
        }

        // ---------------- 姿态重建

        static Color32[] PPremiumPose(CharacterDef d, string pose, int frame)
        {
            var id = d.id;
            var b = PPBaseFor(id);
            var st = PPLegStyleFor(id);
            const float Floor = 3f;
            float D = id == "shuangfei" ? 19f : (id == "xingrong" ? 20f : 17f);   // 蹲：髋部下沉
            float S = id == "shuangfei" ? 27f : (id == "xingrong" ? 29f : 25f);   // 滑铲：髋部下沉

            float drop = 0f, lean = 0f;
            float ankleY = Floor + st.footLen + 2f;
            float toeY = Floor + 2.5f;
            // 腿目标（画布坐标），L=画面左腿 R=画面右腿（角色朝右时 R 为前伸腿）
            float lkx, lky, lax, lay, ltx, lty, rkx, rky, rax, ray, rtx, rty;
            bool explicitLegs = false;
            bool flatSole = true;
            float outK = 0f, kneeDown = 0f; // 膝相对髋部的外展 / 下沉
            float laxOff = 0f, raxOff = 0f, layLift = 0f, rayLift = 0f;
            float wFoot = 9f;
            float hipLx = 0f, hipRx = 0f, hipY = 0f;
            // 琳奈的腿在短裙下面：膝盖要再低一点才露得出裙摆
            var kneeExtra = id == "xingrong" ? 2f : 0f;

            switch (pose)
            {
                case "crouch":
                    {
                        var f = frame & 1;
                        drop = D + (f == 1 ? 1f : 0f);
                        outK = 9f + (f == 0 ? 1f : 0f); kneeDown = 6f + kneeExtra;
                        break;
                    }
                case "crouchwalk":
                    {
                        var p = ((frame % 4) + 4) % 4;
                        drop = D + (p % 2 == 0 ? 0f : 1f);
                        outK = 9f + (p % 2 == 0 ? 1f : 0f); kneeDown = 6f + kneeExtra + (p % 2 == 1 ? 1f : 0f);
                        laxOff = new[] { -2f, 0f, 2f, 0f }[p];
                        raxOff = new[] { 2f, 0f, -2f, 0f }[p];
                        layLift = p == 1 ? 1.5f : 0f;
                        rayLift = p == 3 ? 1.5f : 0f;
                        break;
                    }
                case "landing":
                    {
                        var f = frame & 1;
                        drop = f == 0 ? D * 0.72f : D * 0.5f;
                        outK = 7f; kneeDown = 10f;
                        break;
                    }
                case "crouchin": drop = D * 0.5f; outK = 5f; kneeDown = 9f; break;
                case "standup": drop = D * 0.3f; outK = 3f; kneeDown = 11f; break;
                case "slide":
                    {
                        var f = frame & 1;
                        drop = S + f; lean = f == 0 ? -0.17f : -0.20f;
                        explicitLegs = true; flatSole = false; wFoot = 7f;
                        break;
                    }
                case "slidein":
                    {
                        drop = S * 0.5f; lean = -0.08f;
                        explicitLegs = true; flatSole = false; wFoot = 8f;
                        break;
                    }
                case "airtuck":
                    {
                        var f = frame & 1;
                        drop = 5f + f;
                        explicitLegs = true; flatSole = false; wFoot = 7.5f;
                        break;
                    }
                case "skid":
                    {
                        var f = ((frame % 3) + 3) % 3;
                        drop = 3f - f * 0.5f; lean = -0.20f + f * 0.05f;
                        explicitLegs = true; wFoot = 9f;
                        break;
                    }
                default:
                    drop = D * 0.5f; outK = 5f; kneeDown = 9f;
                    break;
            }

            // ---- 1) 开启重映射，取髋部画布坐标
            // 下沉量必须是整数：纯平移区如果带 0.5，会因四舍五入每隔一行漏掉一整行（表现为上身横纹）。
            drop = Mathf.Round(drop);
            ppOn = true; ppNoOutline = true;
            ppDrop = drop; ppLowDrop = Mathf.Round(drop * b.lowK); ppLowY = b.lowY; ppWaistY = b.waistY;
            ppLean = lean; ppLeanBase = b.lowY;
            var leanBaseCanvas = PPYf(b.lowY);
            hipY = PPYf(b.hipY);
            var hipShift = Mathf.RoundToInt(lean * Mathf.Max(0f, hipY - leanBaseCanvas));
            hipLx = b.hipLX + hipShift; hipRx = b.hipRX + hipShift;

            // ---- 2) 腿
            if (!explicitLegs)
            {
                lax = b.footLX + laxOff; lay = ankleY + layLift; ltx = lax + 0.5f; lty = toeY + layLift;
                rax = b.footRX + raxOff; ray = ankleY + rayLift; rtx = rax + 0.5f; rty = toeY + rayLift;
                // 膝盖外展并略低于髋：正面蹲姿里大腿因朝向镜头而显得短，膝盖是主要转折点。
                lkx = hipLx - outK; lky = hipY - kneeDown;
                rkx = hipRx + outK; rky = hipY - kneeDown;
            }
            else if (pose == "slide")
            {
                rkx = hipRx + 15f; rky = hipY - 6f; rax = hipRx + 30f; ray = Floor + 7f; rtx = rax + 4f; rty = ray + 5f;
                lkx = hipLx + 4f; lky = hipY + 7f; lax = hipLx + 7f; lay = Floor + 7f; ltx = lax + 2f; lty = lay + 3f;
            }
            else if (pose == "slidein")
            {
                rkx = hipRx + 9f; rky = hipY - 3f; rax = hipRx + 17f; ray = Floor + 9f; rtx = rax + 3f; rty = ray + 4f;
                lax = b.footLX; lay = ankleY; ltx = lax + 0.5f; lty = toeY;
                lkx = hipLx - 5f; lky = hipY - 9f;
            }
            else if (pose == "airtuck")
            {
                var f = frame & 1;
                // 双膝抬到髋线以上并外展，小腿内收：抱膝团身
                lkx = hipLx - 9f; lky = hipY + 2f - f; lax = hipLx - 3f; lay = hipY - 10f; ltx = lax; lty = lay - 4f;
                rkx = hipRx + 9f; rky = hipY + 2f - f; rax = hipRx + 3f; ray = hipY - 10f; rtx = rax; rty = ray - 4f;
            }
            else // skid
            {
                rkx = hipRx + 7f; rky = hipY - 12f; rax = hipRx + 13f; ray = Floor + st.footLen + 1f; rtx = rax + 2f; rty = Floor + 2.5f;
                lkx = hipLx - 2f; lky = hipY - 12f; lax = hipLx - 9f; lay = Floor + st.footLen + 1f; ltx = lax; lty = Floor + 2.5f;
            }

            // ---- 3) 分层取图（腿后层 / 腿前层），腿单独画在画布坐标里
            ppSplit = 1;
            var back = d.id == "shuangfei" ? SWBuildCore(d, -1, 0, false, -1) : WWCore(d, -1, 0, false, -1);
            ppSplit = 2;
            var front = d.id == "shuangfei" ? SWBuildCore(d, -1, 0, false, -1) : WWCore(d, -1, 0, false, -1);
            ppOn = false; ppNoOutline = false; ppSplit = 0;
            back = PPShearLayer(back, lean, leanBaseCanvas);
            front = PPShearLayer(front, lean, leanBaseCanvas);

            var legs = Fill(SW, SH, new Color32(0, 0, 0, 0));
            PPLegPoly(legs, st, hipLx, hipY, lkx, lky, lax, lay, ltx, lty, 9f, 7.5f, 5.2f, wFoot);
            PPLegPoly(legs, st, hipRx, hipY, rkx, rky, rax, ray, rtx, rty, 9f, 7.5f, 5.2f, wFoot);
            if (flatSole)
            {
                Rect(legs, SW, SH, Mathf.RoundToInt(ltx) - 5, Mathf.RoundToInt(Floor), 11, 2, st.sole);
                Rect(legs, SW, SH, Mathf.RoundToInt(rtx) - 5, Mathf.RoundToInt(Floor), 11, 2, st.sole);
            }

            // ---- 4) 叠层
            var px = back;
            if (id == "shuangfei") { PPOverlay(px, front); PPOverlay(px, legs); }
            else { PPOverlay(px, legs); PPOverlay(px, front); }
            SOutline(px);

            // ---- 5) 动势点缀（角色强调色，描边之后画，避免被墨线包成石块）
            var spark = PMix(d.accent, Color.white, 0.4f);
            if (pose == "slide" || pose == "slidein")
            {
                var f = frame & 1;
                for (var i = 0; i < 4; i++)
                {
                    var y = 5 + i * 4 + f;
                    for (var x = 0; x < 8 - i * 1; x++) SPoint(px, 2 + (i % 2) * 3 + x, y, PAlpha(spark, (byte)(170 - i * 30)));
                }
                SPoint(px, Mathf.RoundToInt(rtx) + 2, Mathf.RoundToInt(rty) + 3, spark);
                SPoint(px, Mathf.RoundToInt(rtx) + 4, Mathf.RoundToInt(rty) + 1, spark);
            }
            else if (pose == "skid")
            {
                var f = ((frame % 3) + 3) % 3;
                var fx = Mathf.RoundToInt(rtx) + 3;
                SPoint(px, fx, 4, spark); SPoint(px, fx + 1, 5, spark); SPoint(px, fx + 2, 3, spark);
                SPoint(px, fx + 3 - f, 6, spark); SPoint(px, fx + 4 - f, 4, spark);
            }
            else if (pose == "crouch" || pose == "landing")
            {
                var f = frame & 1;
                SPoint(px, 14, 4 + f, spark); SPoint(px, 80, 4, spark); SPoint(px, 78, 6 - f, spark);
            }

            PPReset();
            return px;
        }
    }
}
