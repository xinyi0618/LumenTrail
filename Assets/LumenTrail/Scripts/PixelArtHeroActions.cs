using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 四名可玩角色的新增动作像素画：每个角色各自拥有
    /// Crouch(2帧) / CrouchWalk(4帧) / Slide(2帧) / Landing(2帧) / Signature(4帧)。
    /// 全部沿用 32×40 角色画布和角色自身配色，不额外引入外部素材。
    /// </summary>
    public static partial class PixelArt
    {
        const int HAW = 32;
        const int HAH = 40;
        static readonly Color32 HABoot = new Color32(0x4A, 0x32, 0x1E, 0xFF);
        static readonly Color32 HABootLight = new Color32(0x78, 0x56, 0x32, 0xFF);

        static Color32 HADark(Color32 c, float k)
        {
            return new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), 255);
        }

        static Color32 HALight(Color32 c, float k)
        {
            return new Color32((byte)Mathf.Min(255, c.r + (255 - c.r) * k), (byte)Mathf.Min(255, c.g + (255 - c.g) * k),
                (byte)Mathf.Min(255, c.b + (255 - c.b) * k), 255);
        }

        /// <summary>取 HeroBase 的上半身（从 cutY 起），整体向下平移 drop 像素；下半身留空给新动作重画。</summary>
        static Color32[] HAUpperShifted(CharacterDef d, int drop, int cutY = 12)
        {
            var src = HeroBase(d);
            var px = Fill(HAW, HAH, new Color32(0, 0, 0, 0));
            for (var y = cutY; y < HAH; y++)
            {
                var dy = y - drop;
                if (dy < 0 || dy >= HAH) continue;
                for (var x = 0; x < HAW; x++)
                {
                    var c = src[y * HAW + x];
                    if (c.a != 0) px[dy * HAW + x] = c;
                }
            }
            return px;
        }

        static void HAEmptyRegion(Color32[] px, int x0, int y0, int w, int h)
        {
            for (var y = y0; y < y0 + h; y++)
            {
                if (y < 0 || y >= HAH) continue;
                for (var x = x0; x < x0 + w; x++)
                {
                    if (x < 0 || x >= HAW) continue;
                    px[y * HAW + x] = new Color32(0, 0, 0, 0);
                }
            }
        }

        /// <summary>只对透明像素铺光环，避免把角色身体染成半透明洞。</summary>
        static void HAGlowBehind(Color32[] px, int cx, int cy, int r, Color c)
        {
            for (var y = cy - r; y <= cy + r; y++)
            {
                if (y < 0 || y >= HAH) continue;
                for (var x = cx - r; x <= cx + r; x++)
                {
                    if (x < 0 || x >= HAW) continue;
                    var dx = x - cx;
                    var dy = y - cy;
                    if (dx * dx + dy * dy > r * r) continue;
                    if (px[y * HAW + x].a == 0) px[y * HAW + x] = c;
                }
            }
        }

        static void HAShearUpper(Color32[] px, int startY, int endY, int topShift)
        {
            var copy = (Color32[])px.Clone();
            for (var y = startY; y <= endY && y < HAH; y++)
            {
                if (y < 0) continue;
                var t = Mathf.InverseLerp(startY, endY, y);
                var sh = Mathf.RoundToInt(topShift * t);
                for (var x = 0; x < HAW; x++)
                {
                    var sx = x - sh;
                    px[y * HAW + x] = (sx >= 0 && sx < HAW) ? copy[y * HAW + sx] : new Color32(0, 0, 0, 0);
                }
            }
        }

        static void HABentLegs(Color32[] px, CharacterDef d, int leftDx, int rightDx, int legTop, int legH)
        {
            var pantsD = HADark(d.pants, 0.78f);
            // 左腿
            Rect(px, HAW, HAH, 9 + leftDx, legTop, 7, legH, d.pants);
            Rect(px, HAW, HAH, 9 + leftDx, legTop, 2, legH, pantsD);
            Rect(px, HAW, HAH, 7 + leftDx, 1, 9, 3, HABoot);
            Rect(px, HAW, HAH, 8 + leftDx, 3, 5, 1, HABootLight);
            // 右腿
            Rect(px, HAW, HAH, 17 + rightDx, legTop, 7, legH, d.pants);
            Rect(px, HAW, HAH, 17 + rightDx, legTop, 2, legH, pantsD);
            Rect(px, HAW, HAH, 18 + rightDx, 1, 9, 3, HABoot);
            Rect(px, HAW, HAH, 19 + rightDx, 3, 5, 1, HABootLight);
        }

        /// <summary>
        /// 折腿：髋→膝→脚两段折线，膝盖朝角色面向（默认朝右），脚掌踩地。
        /// 旧版蹲姿只是把腿画成两块短矩形，看不出屈膝；这里给出真正的膝盖转折。
        /// </summary>
        static void HAKneeLeg(Color32[] px, CharacterDef d, float hx, float hy, float kx, float ky, float fx, float fy)
        {
            var pantsD = HADark(d.pants, 0.78f);
            var ihx = Mathf.RoundToInt(hx); var ihy = Mathf.RoundToInt(hy);
            var ikx = Mathf.RoundToInt(kx); var iky = Mathf.RoundToInt(ky);
            var ifx = Mathf.RoundToInt(fx); var ify = Mathf.RoundToInt(fy);
            BStroke(px, HAW, HAH, ihx, ihy, ikx, iky, 4, d.pants);            // 大腿
            BStroke(px, HAW, HAH, ikx, iky, ifx, ify + 2, 4, d.pants);        // 小腿
            BStroke(px, HAW, HAH, ihx - 1, ihy, ikx - 1, iky, 1, pantsD);     // 背光边
            BStroke(px, HAW, HAH, ikx - 1, iky, ifx - 1, ify + 2, 1, pantsD);
            Rect(px, HAW, HAH, ikx, iky, 2, 1, HALight(d.pants, 0.25f));      // 膝盖受光
            Rect(px, HAW, HAH, ifx - 2, ify - 1, 5, 3, HABoot);               // 靴
            Rect(px, HAW, HAH, ifx - 1, ify + 1, 3, 1, HABootLight);
        }

        /// <summary>过渡帧与两个通用动作：蹲入 / 起身 / 空中抱膝 / 急停转身。</summary>
        static Color32[] HeroExtraPose(CharacterDef d, string pose, int frame)
        {
            switch (pose)
            {
                case "crouchin":
                    {
                        var px = HAUpperShifted(d, 3);
                        HAKneeLeg(px, d, 13f, 11f, 15.5f, 8.5f, 12.5f, 3f);
                        HAKneeLeg(px, d, 16.5f, 11f, 19.5f, 8.5f, 19f, 3f);
                        Outline(px, HAW, HAH, Ink);
                        return px;
                    }
                case "standup":
                    {
                        var px = HAUpperShifted(d, 2);
                        HAKneeLeg(px, d, 13f, 12f, 14f, 8f, 12.5f, 3f);
                        HAKneeLeg(px, d, 17f, 12f, 19.5f, 8.5f, 19.5f, 3f);
                        Outline(px, HAW, HAH, Ink);
                        return px;
                    }
                case "airtuck":
                    {
                        var f = frame & 1;
                        var px = HAUpperShifted(d, 2 + f);
                        // 双膝提到胸腹前，小腿收起：空中抱膝
                        HAKneeLeg(px, d, 12.5f, 12f, 16f, 14f + f, 14f, 9f);
                        HAKneeLeg(px, d, 16.5f, 12f, 21f, 14.5f + f, 19.5f, 9.5f);
                        Outline(px, HAW, HAH, Ink);
                        return px;
                    }
                case "skid":
                    {
                        var f = ((frame % 3) + 3) % 3;
                        var px = HAUpperShifted(d, 1);
                        HAShearUpper(px, 14, 39, f == 0 ? -3 : (f == 1 ? -2 : -1));
                        // 前脚撑地刹车，后脚拖在身后
                        HAKneeLeg(px, d, 13f, 12f, 12f, 8f, 10f, 3f);
                        HAKneeLeg(px, d, 17f, 12f, 22f, 9f, 25.5f, 3f);
                        var dust = HADark(d.accent, 0.75f);
                        Rect(px, HAW, HAH, 28, 2, 2, 1, dust); Rect(px, HAW, HAH, 29 + f, 4, 1, 1, dust);
                        Outline(px, HAW, HAH, Ink);
                        return px;
                    }
                default:
                    return HeroCrouchPose(d, 0);
            }
        }

        // ------------------------------------------------------------ 蹲伏 2 帧
        static Color32[] HeroCrouchPose(CharacterDef d, int frame)
        {
            var bodyDrop = frame == 0 ? 5 : 6;
            var px = HAUpperShifted(d, bodyDrop);
            // 蹲姿：双膝朝前屈起，脚掌稳稳放平（不再是两块短矩形）
            var hy = 14 - bodyDrop;
            HAKneeLeg(px, d, 12.5f, hy, 15.5f, hy - 1.5f, 12.5f, 3f);
            HAKneeLeg(px, d, 15.5f, hy, 20.5f, hy - 1f, 19f, 3f);
            Outline(px, HAW, HAH, Ink);
            return px;
        }

        // ------------------------------------------------------------ 蹲行 4 帧（左右摆步小碎步）
        static Color32[] HeroCrouchWalkPose(CharacterDef d, int phase)
        {
            var p = ((phase % 4) + 4) % 4;
            var bodyDrop = p % 2 == 0 ? 5 : 6;
            var px = HAUpperShifted(d, bodyDrop);
            var hy = 14 - bodyDrop;
            var lf = new[] { 11f, 12.5f, 14f, 12.5f }[p];
            var rf = new[] { 20f, 19f, 17.5f, 19f }[p];
            HAKneeLeg(px, d, 12.5f, hy, lf + 3f, hy - 1.5f - (p == 1 ? 1f : 0f), lf, 3f + (p == 1 ? 1f : 0f));
            HAKneeLeg(px, d, 15.5f, hy, rf + 2f, hy - 1f - (p == 3 ? 1f : 0f), rf, 3f + (p == 3 ? 1f : 0f));
            // 斗篷下摆随蹲行轻摆（用角色自己的斗篷暗色）
            var sway = new[] { -1, 0, 1, 0 }[p];
            Rect(px, HAW, HAH, 10 + sway, 9 - (p % 2), 4, 2, d.cloakShade);
            Rect(px, HAW, HAH, 18 + sway, 9 - (p % 2), 3, 2, d.cloakShade);
            Outline(px, HAW, HAH, Ink);
            return px;
        }

        // ------------------------------------------------------------ 滑铲 2 帧
        static Color32[] HeroSlidePose(CharacterDef d, int frame)
        {
            var px = HAUpperShifted(d, frame == 0 ? 8 : 9);
            // 上身前倾后仰之间的惯性摆动（角色默认朝右）
            HAShearUpper(px, 14, 39, frame == 0 ? -1 : -2);

            // 后腿屈膝收在身下，前腿向前伸直（膝盖有明确转折，脚尖朝前）
            var hy = 14 - (frame == 0 ? 8 : 9);
            HAKneeLeg(px, d, 12f, hy, 16.5f, hy + 1.5f, 13.5f, 3f);
            HAKneeLeg(px, d, 15f, hy, 21f, hy - 1f, 27f, 3f);
            // 身后被气流掀起的斗篷角
            Rect(px, HAW, HAH, 2, 10, 6, 2, d.cloak);
            Rect(px, HAW, HAH, 2, 10, 3, 2, HADark(d.cloak, 0.8f));
            // 身前擦地的小尘星（角色配色）
            var spark = HALight(d.accent, 0.4f);
            Rect(px, HAW, HAH, 29, 1, 1, 1, spark);
            Rect(px, HAW, HAH, 28, 3, 1, 1, spark);
            Rect(px, HAW, HAH, 2, 4, 1, 1, spark);

            Outline(px, HAW, HAH, Ink);
            return px;
        }

        // ------------------------------------------------------------ 落地缓冲 2 帧
        static Color32[] HeroLandingPose(CharacterDef d, int frame)
        {
            var px = HAUpperShifted(d, frame == 0 ? 4 : 3);
            var pantsD = HADark(d.pants, 0.78f);
            if (frame == 0)
            {
                // 深屈膝、宽落脚
                Rect(px, HAW, HAH, 7, 3, 8, 7, d.pants);
                Rect(px, HAW, HAH, 7, 3, 2, 7, pantsD);
                Rect(px, HAW, HAH, 17, 3, 8, 7, d.pants);
                Rect(px, HAW, HAH, 17, 3, 2, 7, pantsD);
                Rect(px, HAW, HAH, 4, 1, 11, 3, HABoot);
                Rect(px, HAW, HAH, 17, 1, 11, 3, HABoot);
                Rect(px, HAW, HAH, 6, 3, 6, 1, HABootLight);
                Rect(px, HAW, HAH, 19, 3, 6, 1, HABootLight);
            }
            else
            {
                Rect(px, HAW, HAH, 9, 3, 7, 7, d.pants);
                Rect(px, HAW, HAH, 9, 3, 2, 7, pantsD);
                Rect(px, HAW, HAH, 17, 3, 7, 7, d.pants);
                Rect(px, HAW, HAH, 17, 3, 2, 7, pantsD);
                Rect(px, HAW, HAH, 7, 1, 9, 3, HABoot);
                Rect(px, HAW, HAH, 18, 1, 9, 3, HABoot);
                Rect(px, HAW, HAH, 8, 3, 5, 1, HABootLight);
                Rect(px, HAW, HAH, 20, 3, 5, 1, HABootLight);
            }
            // 脚下扬尘（极小，用角色强调色）
            var dust = HADark(d.accent, 0.75f);
            Circle(px, HAW, HAH, 3, 3, 1, dust);
            Circle(px, HAW, HAH, 28, 2, 1, dust);
            Circle(px, HAW, HAH, 30, 5, 1, dust);
            Outline(px, HAW, HAH, Ink);
            return px;
        }

        // ------------------------------------------------------------ 招牌动作 4 帧（每角色不同）
        static Color32[] HeroSignaturePose(CharacterDef d, int frame)
        {
            switch (d.id)
            {
                case "ashan": return HASignatureAshan(d, frame);
                case "axiang": return HASignatureAxiang(d, frame);
                case "aying": return HASignatureAying(d, frame);
                default: return HASignatureAyue(d, frame);
            }
        }

        static void HADrawRaisedLamp(Color32[] px, CharacterDef d, int x, int y, int frame)
        {
            var light = d.lampLight;
            var bright = HALight(light, 0.72f);
            var white = HALight(light, 0.92f);
            var rim = new Color32(0x9A, 0x70, 0x2A, 0xFF);
            var rimHi = new Color32(0xD8, 0xB2, 0x58, 0xFF);
            HAGlowBehind(px, x + 3, y + 4, 8 + (frame % 2) * 2, new Color(light.r / 255f, light.g / 255f, light.b / 255f, 0.32f));
            // 顶部提环 + 灯帽 + 玻璃灯芯（明显举到头部旁边的提灯）
            Rect(px, HAW, HAH, x + 2, y + 8, 2, 2, rim);
            Rect(px, HAW, HAH, x + 1, y + 9, 4, 1, rimHi);
            Rect(px, HAW, HAH, x, y + 6, 6, 2, rim);
            Rect(px, HAW, HAH, x + 1, y + 5, 4, 2, rimHi);
            Rect(px, HAW, HAH, x, y + 1, 6, 5, rim);
            Rect(px, HAW, HAH, x + 1, y + 2, 4, 3, light);
            Rect(px, HAW, HAH, x + 2, y + 2, 2, 2, white);
            Rect(px, HAW, HAH, x, y, 6, 2, rimHi);
            Rect(px, HAW, HAH, x + 2, y + 5, 2, 1, bright);
        }

        // 阿跃「提灯问好」：右手把提灯高高举到头侧，左手挥舞；四帧有明确的抬手/摆灯/挥手分解。
        static Color32[] HASignatureAyue(CharacterDef d, int frame)
        {
            var f = ((frame % 4) + 4) % 4;
            int[] drop = { 0, 0, 1, 0 };
            int[] lx = { 24, 26, 25, 24 };
            int[] ly = { 27, 28, 29, 28 };
            int[] wx = { 3, 2, 4, 3 };
            int[] wy = { 27, 30, 29, 26 };
            var px = HAUpperShifted(d, drop[f], 12);
            HeroLegs(px, 0, d);

            // 抹掉默认垂在腰侧的右臂/灯，以及贴身的左臂，给新的大幅动作腾出空间
            HAEmptyRegion(px, 22, 8, 10, 19);
            HAEmptyRegion(px, 7, 13, 3, 12);

            // 右手：从肩斜向上举到灯环
            var handX = lx[f] + 2;
            var handY = ly[f] + 4;
            BStroke(px, HAW, HAH, 21, 23, handX, handY, 4, d.skin);
            BStroke(px, HAW, HAH, 21, 23, 23, 25, 4, d.cloak);
            Rect(px, HAW, HAH, 20, 22, 4, 3, d.cloakShade);
            Rect(px, HAW, HAH, handX - 1, handY - 1, 3, 3, HALight(d.skin, 0.18f));
            // 左手：抬到头肩旁左右挥动（每帧位置不同）
            var wHandY = wy[f];
            BStroke(px, HAW, HAH, 9, 23, wx[f] + 1, wHandY + 1, 3, d.skin);
            BStroke(px, HAW, HAH, 9, 23, wx[f] + 2, wHandY, 2, d.cloakShade);
            Circle(px, HAW, HAH, wx[f] + 1, wHandY + 1, 2, d.skin);
            Rect(px, HAW, HAH, wx[f] - 1, wHandY + 3, 4, 1, d.skinShade);

            HADrawRaisedLamp(px, d, lx[f], ly[f], f);
            // 灯旁四角星芒随挥手一明一暗
            var star = HALight(d.lampLight, 0.8f);
            if (f == 0 || f == 2)
            {
                Rect(px, HAW, HAH, 30, ly[f] + 2, 1, 3, star);
                Rect(px, HAW, HAH, 29, ly[f] + 3, 3, 1, star);
            }
            else
            {
                Rect(px, HAW, HAH, 30, ly[f] + 5, 1, 2, star);
                Rect(px, HAW, HAH, 5, wx[f] > 20 ? 34 : 33, 1, 2, star);
            }
            Outline(px, HAW, HAH, Ink);
            return px;
        }

        // 阿闪「追风旋身」：金鸡后踢/旋风踢的四个分解姿势，红围巾向后甩
        static Color32[] HASignatureAshan(CharacterDef d, int frame)
        {
            var f = ((frame % 4) + 4) % 4;
            int[] drop = { 1, 1, 2, 1 };
            int[] kickY = { 8, 11, 9, 6 };
            var px = HAUpperShifted(d, drop[f]);
            HAShearUpper(px, 14, 39, f == 1 ? 2 : (f == 3 ? -1 : 0));

            var pantsD = HADark(d.pants, 0.78f);
            // 支撑腿
            Rect(px, HAW, HAH, 10, 3, 6, 9, d.pants);
            Rect(px, HAW, HAH, 10, 3, 2, 9, pantsD);
            Rect(px, HAW, HAH, 8, 1, 9, 3, HABoot);
            Rect(px, HAW, HAH, 9, 3, 5, 1, HABootLight);
            // 踢出的腿随帧抬高/放低；第 3 帧收回成半蹲
            if (f == 3)
            {
                Rect(px, HAW, HAH, 17, 3, 7, 7, d.pants);
                Rect(px, HAW, HAH, 17, 3, 2, 7, pantsD);
                Rect(px, HAW, HAH, 18, 1, 8, 3, HABoot);
            }
            else
            {
                var ky = kickY[f];
                var kx = f == 1 ? 17 : 16;
                Rect(px, HAW, HAH, kx, ky, 10, 4, d.pants);
                Rect(px, HAW, HAH, kx, ky, 10, 2, d.pants);
                Rect(px, HAW, HAH, kx, ky, 10, 1, pantsD);
                Rect(px, HAW, HAH, kx + 8, ky - 1, 6, 6, HABoot);
                Rect(px, HAW, HAH, kx + 10, ky + 2, 3, 1, HABootLight);
            }
            // 追风围巾：从颈后向左拖出 4 段，按帧波浪摆动
            var wave = new[] { 0, 1, 0, -1 }[f];
            var c1 = d.accent;
            var c2 = HALight(d.cloak, 0.25f);
            for (var i = 0; i < 4; i++)
            {
                var sx = 9 - i * 2;
                var sy = 24 - drop[f] + (i % 2 == 0 ? wave : -wave) + i / 2;
                Rect(px, HAW, HAH, sx, sy, 3, 2, i % 2 == 0 ? c1 : c2);
            }
            Outline(px, HAW, HAH, Ink);
            return px;
        }

        // 阿翔「云端礼步」：单脚踮起/抬膝的云上舞步，脚下三团薄荷云托举
        static Color32[] HASignatureAxiang(CharacterDef d, int frame)
        {
            var f = ((frame % 4) + 4) % 4;
            int[] bob = { 2, 0, 2, 0 };
            int[] kneeY = { 6, 9, 12, 8 };
            int[] liftX = { 20, 22, 19, 21 };
            var px = HAUpperShifted(d, bob[f]);
            // 身体略向后仰，舞步更舒展
            HAShearUpper(px, 14, 39, f % 2 == 0 ? -1 : 1);

            var pantsD = HADark(d.pants, 0.78f);
            // 支撑腿：伸直、脚尖点地
            Rect(px, HAW, HAH, 11, 2, 5, 10, d.pants);
            Rect(px, HAW, HAH, 11, 2, 2, 10, pantsD);
            Rect(px, HAW, HAH, 9, 1, 6, 3, HABoot);
            Rect(px, HAW, HAH, 8, 1, 3, 2, HABootLight);
            // 抬起的另一条腿：在不同高度屈膝/伸出
            var ky = kneeY[f];
            var lx = liftX[f];
            Rect(px, HAW, HAH, 17, ky, 7, 6, d.pants);
            Rect(px, HAW, HAH, 17, ky, 2, 6, pantsD);
            Rect(px, HAW, HAH, lx + 3, ky - 2, 6, 4, HABoot);
            Rect(px, HAW, HAH, lx + 5, ky, 3, 1, HABootLight);
            Outline(px, HAW, HAH, Ink);

            // 云团画在轮廓之后，避免被墨线勾成石头；用薄荷/云白半透明像素
            var cA = new Color32(0xD2, 0xFA, 0xEA, 0xE8);
            var cB = new Color32(0xA8, 0xEA, 0xD2, 0xD8);
            var cw = new Color32(0xF0, 0xFF, 0xF8, 0xE8);
            var cy = 2 + (f % 2);
            Circle(px, HAW, HAH, 5, cy + 2, 3, cB);
            Circle(px, HAW, HAH, 9, cy + 1, 3, cA);
            Circle(px, HAW, HAH, 14, cy, 3, cw);
            Circle(px, HAW, HAH, 25, cy + 1, 3, cA);
            Circle(px, HAW, HAH, 29, cy + 2, 2, cB);
            // 飘在空中的星屑
            Rect(px, HAW, HAH, 4, 26 - (f % 3) * 2, 2, 2, cw);
            Rect(px, HAW, HAH, 28, 24 - ((f + 1) % 3) * 2, 2, 2, cA);
            return px;
        }

        // 阿萤「萤火守夜」：把提灯拢到胸前，双掌护火；暖金萤火绕圈
        static Color32[] HASignatureAying(CharacterDef d, int frame)
        {
            var f = ((frame % 4) + 4) % 4;
            var px = HeroBase(d);
            var light = d.lampLight;
            var warm = new Color32(light.r, light.g, light.b, 255);
            var white = HALight(light, 0.65f);
            var gold = new Color32(0xD8, 0xA0, 0x3A, 255);

            // 拿掉原右侧垂下的提灯与光晕，改画抱在胸前的一盏灯
            HAEmptyRegion(px, 23, 8, 9, 18);
            // 双手向胸前合拢：保留上臂，前臂用肤色和斗篷袖口
            HAEmptyRegion(px, 7, 14, 4, 9);
            Rect(px, HAW, HAH, 8, 20, 4, 4, d.skinShade);
            Rect(px, HAW, HAH, 21, 20, 4, 4, d.skinShade);
            Rect(px, HAW, HAH, 11, 19, 5, 3, d.cloakShade);
            Rect(px, HAW, HAH, 18, 19, 5, 3, d.cloakShade);
            Rect(px, HAW, HAH, 14, 19, 6, 2, d.skin);
            Rect(px, HAW, HAH, 19, 18, 3, 3, d.skin);
            Rect(px, HAW, HAH, 10, 18, 3, 3, d.skinShade);

            // 怀中的提灯（尺寸随蓄火呼吸略变）
            var r = 6 + (f == 2 ? 1 : 0);
            HAGlowBehind(px, 16, 16, r, new Color(light.r / 255f, light.g / 255f, light.b / 255f, 0.26f));
            Rect(px, HAW, HAH, 12, 14, 9, 8, gold);
            Rect(px, HAW, HAH, 13, 15, 7, 6, warm);
            Rect(px, HAW, HAH, 15, 17, 3, 3, white);
            Rect(px, HAW, HAH, 15, 22, 3, 2, gold);
            Rect(px, HAW, HAH, 13, 13, 7, 2, HADark(gold, 0.7f));
            Rect(px, HAW, HAH, 15, 19, 3, 1, HALight(light, 0.5f));
            Outline(px, HAW, HAH, Ink);

            // 八只小萤火绕圈飞行（每帧角度不同），与 Boss 特效区分：像素萤火跟随角色
            for (var i = 0; i < 8; i++)
            {
                var a = (i * 45f + f * 22.5f) * Mathf.Deg2Rad;
                var fx = Mathf.RoundToInt(16 + Mathf.Cos(a) * (8 + i % 2));
                var fy = Mathf.RoundToInt(18 + Mathf.Sin(a) * (7 + i % 3));
                var col = i % 3 == 0 ? white : (i % 3 == 1 ? warm : HALight(gold, 0.4f));
                if (fx >= 0 && fx < HAW && fy >= 0 && fy < HAH) px[fy * HAW + fx] = col;
                if (i % 2 == 0 && fx + 1 < HAW && fy < HAH) px[fy * HAW + fx + 1] = HALight(col, 0.35f);
            }
            return px;
        }
    }
}
