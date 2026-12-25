using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 三位月相角色的差异化造型。不是同一套身体换配色：
    /// 星绒＝绘本风兔耳兜帽小偶师（短身、圆轮廓、奶油绒偶、灯笼裤）；
    /// 露汐＝海潮歌姬（修长、单肩人鱼礼服、抬起的手臂、长卷发海马尾、螺号八音盒）；
    /// 绯夜＝夜想哥特偶师（尖顶月帽、高领束腰、燕尾披风、抬手指星、梦貘星偶）。
    /// 三者各自拥有不同的脸型、眼型、发型、服装结构、站姿、手持道具与配色。
    /// </summary>
    public static partial class PixelArt
    {
        static void PMotion(int walk, int air, out int dxL, out int dxR, out int dyL, out int dyR)
        {
            dxL = 0; dxR = 0; dyL = 0; dyR = 0;
            if (walk >= 0)
            {
                var dxs = new[] { 0, 1, 2, 1, -1, -2 };
                dxL = dxs[walk]; dxR = -dxs[walk];
                dyL = walk == 1 || walk == 4 ? 1 : 0; dyR = walk == 2 || walk == 5 ? 1 : 0;
            }
            if (air == 1) { dxL = -1; dyL = 3; dxR = 2; dyR = 1; }
            else if (air == 2) { dxL = -1; dyL = 1; dxR = 2; dyR = 0; }
            else if (air == 3) { dxL = -2; dyL = 3; dxR = 1; dyR = 0; }
            else if (air == 4) { dxL = -2; dyL = 2; dxR = 2; dyR = 2; }
        }

        static Color32[] PBuild(CharacterDef d, int walk, int air, bool wink)
        {
            if (d.id == "luxi") return PLBuild(d, walk, air, wink);
            if (d.id == "feiye") return PFBuild(d, walk, air, wink);
            if (d.id == "shuangfei") return PSBuild(d, walk, air, wink);
            return PXBuild(d, walk, air, wink);
        }

        // ============================================================ 星绒：绘本软偶师
        static Color32[] PXBuild(CharacterDef d, int walk, int air, bool wink)
        {
            var px = Fill(PW, PH, new Color32(0, 0, 0, 0));
            var hood = PMix(d.cloak, Color.white, 0.46f);
            var hoodSh = d.cloakShade;
            var hoodDeep = PMix(d.hair, d.cloakShade, 0.3f);
            var cream = new Color32(0xFF, 0xF8, 0xEE, 255);
            var white = new Color32(255, 255, 255, 255);
            var warm = new Color32(0xFF, 0xE8, 0xCB, 255);
            var ink = Ink;
            var pink = new Color32(0xFF, 0x91, 0xBA, 255);
            var pinkSh = new Color32(0xD9, 0x59, 0x8B, 255);
            var violet = new Color32(0x6B, 0x42, 0x9E, 255);
            var gold = d.accent;
            int dxL, dxR, dyL, dyR; PMotion(walk, air, out dxL, out dxR, out dyL, out dyR);

            // 背后：圆滚滚的兔耳兜帽与披肩，整个轮廓横向而短；没有长双马尾。
            PRound(px, 11, 24, 26, 25, 9, hoodSh);
            PCircle(px, 24, 44, 14, hood);
            // 兔耳一立一垂：直立的带粉耳心，垂下的像软缎一样折下去。
            PLine(px, 15, 51, 11, 56, 7, hood);
            PLine(px, 16, 50, 13, 54, 3, pink);
            PLine(px, 33, 51, 41, 47, 7, hood);
            PLine(px, 41, 47, 39, 40, 6, hood);
            PLine(px, 34, 51, 40, 47, 3, pink);
            PLine(px, 40, 46, 39, 42, 2, pink);
            // 兜帽两侧的卷卷边
            PCircle(px, 11, 39, 3, hood); PCircle(px, 37, 39, 3, hood);
            PCircle(px, 11, 39, 1, pink); PCircle(px, 37, 39, 1, pink);

            // 短短的小腿、条纹袜、兔耳绒鞋
            for (var side = 0; side < 2; side++)
            {
                var x = side == 0 ? 18 + dxL : 26 + dxR;
                var y = 3 + (side == 0 ? dyL : dyR);
                PRect(px, x, y + 4, 4, 8, cream);
                PRect(px, x, y + 7, 4, 2, pink);
                PRound(px, x - 1, y, 7, 5, 2, warm);
                PRect(px, x - 1, y + 4, 7, 1, pinkSh);
                PCircle(px, x + 2, y + 2, 1, pink);
                PRect(px, x + 1, y + 5, 1, 2, pink); PRect(px, x + 4, y + 5, 1, 2, pink);
            }
            // 灯笼裤
            PCircle(px, 20 + dxL, 15 + dyL, 5, cream);
            PCircle(px, 28 + dxR, 15 + dyR, 5, cream);
            PRect(px, 20 + dxL, 11 + dyL, 6, 2, PMix(cream, pink, 0.25f));
            PRect(px, 27 + dxR, 11 + dyR, 6, 2, PMix(cream, pink, 0.25f));

            // 短蓬蓬围裙裙：粉紫底 + 中央奶油围裙 + 下摆花边。
            for (var y = 15; y <= 28; y++)
            {
                var k = (y - 15) / 13f;
                var half = Mathf.RoundToInt(Mathf.Lerp(13f, 6.5f, k));
                PRect(px, 24 - half, y, half * 2 + 1, 1, PMix(d.cloak, hood, 0.25f));
                PRect(px, 24 - half, y, 2, 1, hoodSh);
                PRect(px, 24 + half - 2, y, 2, 1, PMix(d.cloak, cream, 0.35f));
            }
            for (var i = 0; i < 7; i++) PCircle(px, 12 + i * 4, 15, 2, i % 2 == 0 ? cream : pink);
            // 奶油小围裙
            for (var y = 16; y <= 27; y++)
            {
                var w = 3 + (y - 16) * 5 / 11;
                PRect(px, 24 - w, y, w * 2 + 1, 1, cream);
                PRect(px, 24 - w, y, 1, 1, PMix(cream, pink, 0.5f));
            }
            // 围裙下摆细蕾丝与月牙小口袋
            for (var x = 17; x <= 31; x += 2) PRect(px, x, 16, 1, 1, gold);
            PCircle(px, 24, 21, 2, warm); PCircle(px, 25, 22, 1, cream);
            PCircle(px, 23, 22, 1, cream);

            // 小圆身与泡泡袖
            PRound(px, 19, 28, 11, 10, 4, d.cloak);
            PCircle(px, 16, 34, 4, hood); PCircle(px, 32, 34, 4, hood);
            PCircle(px, 15, 34, 2, cream); PCircle(px, 33, 34, 2, cream);
            PRound(px, 20, 29, 9, 7, 3, cream);
            PRect(px, 19, 34, 2, 3, cream); PRect(px, 27, 34, 2, 3, cream);
            PCircle(px, 22, 32, 1, gold); PCircle(px, 26, 32, 1, gold);
            PRect(px, 17, 28, 14, 1, pink);
            // 围裙腰侧蝴蝶结
            PCircle(px, 29, 28, 2, pink); PCircle(px, 32, 27, 2, pink); PRect(px, 29, 27, 2, 2, pinkSh);

            // 手臂：左臂垂下，右臂紧紧搂住大号月兔绒偶
            PLine(px, 16, 33, 13, 29, 3, d.skin);
            PCircle(px, 13, 28, 2, d.skinShade);
            PLine(px, 32, 33, 34, 29, 3, d.skin);
            PCircle(px, 34, 28, 2, d.skin);

            // ---- 大号奶油月兔绒偶（绘本布偶质感：外露缝线、粉耳、月牙肚补丁、领结）
            var bx = 38; var by = 24;
            PCircle(px, bx, by + 1, 8, warm);
            PCircle(px, bx - 1, by + 1, 6, cream);
            PCircle(px, bx + 2, by + 9, 6, warm);
            PCircle(px, bx + 1, by + 9, 5, cream);
            // 又长又软的布偶耳
            PRound(px, bx - 5, by + 12, 5, 12, 2, warm);
            PRound(px, bx - 4, by + 12, 3, 10, 1, cream);
            PRect(px, bx - 4, by + 14, 2, 7, pink);
            PRound(px, bx + 3, by + 12, 5, 11, 2, warm);
            PRound(px, bx + 4, by + 12, 3, 10, 1, cream);
            PRect(px, bx + 4, by + 14, 2, 6, pink);
            // 布偶脸
            PRect(px, bx - 2, by + 9, 1, 2, ink); PRect(px, bx + 3, by + 9, 1, 2, ink);
            PRect(px, bx - 1, by + 8, 1, 1, white); PRect(px, bx + 4, by + 8, 1, 1, white);
            PRect(px, bx + 1, by + 7, 1, 1, pinkSh);
            PRect(px, bx - 2, by + 7, 1, 1, pink); PRect(px, bx + 4, by + 7, 1, 1, pink);
            // 肚皮月牙补丁
            PCircle(px, bx, by - 1, 4, violet); PCircle(px, bx + 2, by, 3, cream);
            PRect(px, bx - 1, by - 3, 1, 1, gold); PRect(px, bx + 1, by - 3, 2, 1, gold);
            // 小短手/小短脚
            PCircle(px, bx - 6, by, 2, warm); PCircle(px, bx + 8, by + 2, 2, warm);
            PCircle(px, bx - 4, by - 6, 3, warm); PCircle(px, bx + 3, by - 6, 3, warm);
            // 领口大粉蝶结与金铃
            PCircle(px, bx - 2, by + 4, 2, pink); PCircle(px, bx + 3, by + 4, 2, pink);
            PRect(px, bx, by + 3, 2, 2, pinkSh); PCircle(px, bx + 1, by + 3, 1, gold);
            // 她的小手压在绒偶上
            PCircle(px, bx - 4, by + 2, 2, d.skin); PCircle(px, bx + 5, by + 1, 2, d.skin);

            // 兜帽内更开阔的圆润人脸：完整眼白/虹膜/瞳孔/高光/上下睫毛，先让人一眼认出是人的眼睛。
            PRound(px, 14, 38, 21, 17, 6, hood);
            PRound(px, 16, 39, 17, 13, 5, d.skin); // 脸 x16..32，比原先宽，给两只大眼完整空间
            PRect(px, 16, 39, 2, 9, d.skinShade);
            // 兜帽绒边（退到脸外侧，不再挡眼）
            for (var i = 0; i < 5; i++) { PCircle(px, 14, 42 + i * 2, 1, cream); PCircle(px, 34, 42 + i * 2, 1, cream); }
            // 淡紫粉棉花糖刘海（只留额前，眉眼区域完全露出）
            PCircle(px, 20, 51, 4, d.hair); PCircle(px, 24, 52, 4, d.hair); PCircle(px, 28, 51, 4, d.hair);
            PRect(px, 14, 42, 2, 9, d.hair); PRect(px, 32, 42, 2, 9, d.hair);
            PRect(px, 18, 53, 4, 2, d.hairLight); PRect(px, 26, 53, 4, 2, d.hairLight);
            // 眉毛
            var browPx = new Color32(0x82, 0x54, 0xA0, 255);
            PRect(px, 18, 50, 4, 1, browPx); PRect(px, 27, 50, 4, 1, browPx);
            // 左眼（永远睁开）：眼白5×5 + 紫罗兰虹膜 + 深色瞳孔 + 双高光 + 粗睫毛
            var iris = new Color32(0x7C, 0x4D, 0xD8, 255); var irisDark = new Color32(0x3A, 0x21, 0x85, 255);
            var irisGlint = new Color32(0xE8, 0xD5, 0xFF, 255); var lowerLash = new Color32(0x8D, 0x62, 0x90, 255);
            PRect(px, 18, 43, 5, 5, white);
            PRect(px, 19, 43, 3, 4, iris); PRect(px, 20, 47, 2, 1, iris);
            PRect(px, 19, 43, 3, 1, irisDark);
            PRect(px, 20, 44, 2, 3, ink);
            PRect(px, 19, 46, 1, 2, white); PRect(px, 21, 44, 1, 1, irisGlint);
            PRect(px, 17, 48, 7, 1, ink); PRect(px, 16, 49, 2, 1, ink);
            PRect(px, 18, 42, 5, 1, lowerLash);
            if (wink)
            {
                // 招牌动作里俏皮单眼眨：右眼是闭合的弯弧睫毛，但左眼依然清楚有神。
                PRect(px, 26, 47, 7, 1, ink); PRect(px, 25, 46, 2, 1, ink); PRect(px, 32, 46, 1, 1, ink);
                PRect(px, 26, 48, 2, 1, ink);
            }
            else
            {
                PRect(px, 27, 43, 5, 5, white);
                PRect(px, 28, 43, 3, 4, iris); PRect(px, 29, 47, 2, 1, iris);
                PRect(px, 28, 43, 3, 1, irisDark);
                PRect(px, 29, 44, 2, 3, ink);
                PRect(px, 28, 46, 1, 2, white); PRect(px, 30, 44, 1, 1, irisGlint);
                PRect(px, 26, 48, 7, 1, ink); PRect(px, 32, 49, 2, 1, ink);
                PRect(px, 27, 42, 5, 1, lowerLash);
            }
            // 腮红、鼻梁小阴影、唇形
            PRect(px, 16, 41, 2, 1, pink); PRect(px, 31, 41, 2, 1, pink);
            PRect(px, 24, 43, 2, 1, PMix(d.skin, d.skinShade, 0.55f));
            PRect(px, 24, 40, 2, 1, pinkSh); PRect(px, 23, 41, 1, 1, pinkSh); PRect(px, 26, 41, 1, 1, pinkSh);
            PRect(px, 24, 39, 2, 1, new Color32(0xF0, 0x9A, 0xB0, 255));
            // 帽顶小星星与金色帽绳
            PRect(px, 23, 56, 2, 1, gold); PRect(px, 23, 55, 1, 3, gold);
            PCircle(px, 24, 38, 2, gold); PCircle(px, 24, 38, 1, pinkSh);

            Outline(px, PW, PH, ink);
            return px;
        }

        // ============================================================ 露汐：海潮歌姬 / 单肩人鱼礼服
        static Color32[] PLBuild(CharacterDef d, int walk, int air, bool wink)
        {
            var px = Fill(PW, PH, new Color32(0, 0, 0, 0));
            var hair = d.hair; var hairHi = d.hairLight; var dress = d.cloakShade; var light = d.cloak;
            var deep = PMix(d.cloakShade, d.pants, 0.38f);
            var skin = d.skin; var skinSh = d.skinShade; var gold = d.accent;
            var pearl = new Color32(255, 245, 236, 255); var white = new Color32(255, 255, 255, 255);
            var rose = new Color32(255, 172, 190, 255); var ink = Ink;
            int dxL, dxR, dyL, dyR; PMotion(walk, air, out dxL, out dxR, out dyL, out dyR);

            // 大波浪海马尾：从右后侧一路向上扬起再落下，是露汐独有的 S 形流动轮廓。
            PCircle(px, 24, 45, 12, hair);
            int[,] wave = { { 29, 50, 5 }, { 33, 49, 5 }, { 37, 47, 4 }, { 40, 43, 4 }, { 42, 38, 4 }, { 43, 33, 4 }, { 42, 28, 3 }, { 40, 24, 3 }, { 37, 21, 3 }, { 35, 19, 2 } };
            for (var i = 0; i < wave.GetLength(0); i++)
            {
                PCircle(px, wave[i, 0], wave[i, 1], wave[i, 2], i % 3 == 0 ? hairHi : hair);
                if (i % 2 == 0) PCircle(px, wave[i, 0] - 1, wave[i, 1] + 1, Mathf.Max(1, wave[i, 2] - 2), hairHi);
            }
            // 左侧柔顺长鬓发
            for (var i = 0; i < 8; i++) PCircle(px, 15 - (i % 2), 48 - i * 2, i < 3 ? 4 : 2, hair);
            PCircle(px, 14, 31, 2, hairHi);

            // 身后向右下拖曳的海浪裙裾/飘带
            int[,] train = { { 27, 27, 4 }, { 31, 24, 4 }, { 35, 21, 4 }, { 39, 17, 3 }, { 42, 14, 3 }, { 44, 11, 2 }, { 45, 8, 1 } };
            for (var i = 0; i < train.GetLength(0); i++)
            {
                PCircle(px, train[i, 0], train[i, 1], train[i, 2], i % 2 == 0 ? dress : deep);
                if (i % 2 == 0) PCircle(px, train[i, 0], train[i, 1] + 1, Mathf.Max(1, train[i, 2] - 1), light);
            }
            // 飘带尾端的白浪沫
            PCircle(px, 44, 9, 2, hairHi); PCircle(px, 46, 7, 1, white); PCircle(px, 42, 7, 1, light);

            // 修长的双腿：只在高开衩右侧露出前腿，珍珠长袜与浅金舞鞋。
            for (var side = 0; side < 2; side++)
            {
                var x = side == 0 ? 19 + dxL : 26 + dxR;
                var y = 2 + (side == 0 ? dyL : dyR);
                var stock = side == 0 ? PMix(d.cloakShade, white, 0.55f) : pearl;
                PRect(px, x, y + 4, 3, 16, stock);
                PRect(px, x, y + 4, 1, 16, PMix(stock, light, 0.55f));
                PRect(px, x, y + 16, 3, 2, gold);
                PCircle(px, x + 1, y + 17, 1, white);
                PRound(px, x - 1, y, 6, 5, 2, gold);
                PRect(px, x + 2, y + 1, 2, 1, white);
                PRect(px, x + 4, y + 3, 1, 2, new Color32(0xB8, 0x8A, 0x49, 255));
            }

            // 单肩曳地礼服：右襟高开衩，左下形成层叠海浪般的鱼尾裙摆。
            for (var y = 3; y <= 30; y++)
            {
                var t = (30 - y) / 27f;
                var left = 24 - Mathf.RoundToInt(5f + t * 12f);
                var right = y >= 17 ? 24 + Mathf.RoundToInt(4f + t * 2f) : 24 - (17 - y) / 3;
                PRect(px, left, y, right - left + 1, 1, y < 11 ? deep : dress);
                PRect(px, left, y, 2, 1, light);
                PRect(px, right - 1, y, 2, 1, light);
                if (y % 4 == 0) PRect(px, left + 3, y, 1, 1, hairHi);
            }
            // 裙面斜向水波折线与珍珠
            PLine(px, 20, 28, 15, 15, 3, deep); PLine(px, 23, 29, 17, 12, 2, light);
            PLine(px, 25, 27, 21, 8, 1, hairHi);
            for (var i = 0; i < 6; i++) PCircle(px, 11 + i * 2, 6 + i * 1 + (i % 2), 1, pearl);
            for (var i = 0; i < 5; i++) PCircle(px, 12 + i * 3, 18 - i, 1, hairHi);
            // 左下鱼尾状裙摆荷叶边
            for (var x = 7; x <= 24; x += 3) PCircle(px, x, 4 + ((x / 3) % 2), 2, x % 2 == 0 ? light : hairHi);
            // 腰际珍珠链
            for (var i = 0; i < 8; i++) PCircle(px, 15 + i * 2, 28, 2, i % 2 == 0 ? gold : pearl);
            // 水蓝色腰缎
            PRect(px, 18, 29, 12, 2, deep); PRect(px, 25, 28, 5, 3, gold); PCircle(px, 27, 29, 1, white);
            // 腰后飘带
            PLine(px, 18, 30, 13, 26, 3, light); PLine(px, 13, 26, 13, 22, 2, hairHi);

            // 单肩珊瑚色束身歌姬上衣
            PRound(px, 19, 29, 11, 10, 4, d.cloakShade);
            PRect(px, 19, 29, 3, 9, deep);
            PRect(px, 23, 32, 3, 6, light);
            PLine(px, 22, 31, 28, 37, 1, gold); PLine(px, 28, 31, 22, 37, 1, gold);
            PRect(px, 24, 33, 2, 2, gold);
            // 胸口贝壳抹胸与珍珠
            PCircle(px, 22, 37, 2, pearl); PCircle(px, 26, 37, 2, creamOrWhite(pearl)); PRect(px, 24, 36, 2, 2, gold);
            PCircle(px, 22, 38, 1, rose); PCircle(px, 26, 38, 1, rose);
            // 右肩的贝壳小扇袖（左肩露出，不对称）
            PCircle(px, 31, 36, 4, light); PCircle(px, 33, 38, 3, hairHi);
            PCircle(px, 33, 34, 2, pearl); PCircle(px, 31, 39, 1, white);
            // 左肩露肤与抬起的长手套手臂
            PCircle(px, 17, 37, 2, skin);
            PLine(px, 17, 37, 12, 43, 3, skin); PLine(px, 12, 43, 10, 48, 3, skinSh);
            PCircle(px, 10, 49, 2, skin);
            // 长手套的珍珠臂环
            PRect(px, 11, 43, 4, 2, gold); PRect(px, 11, 44, 4, 1, pearl);
            // 抬起的指尖点点水光
            PCircle(px, 8, 51, 1, hairHi); PCircle(px, 7, 49, 1, pearl); PSpark(px, 9, 53, hairHi);

            // 右臂向下伸，轻托珍珠海螺八音盒
            PLine(px, 32, 36, 35, 32, 3, skin); PLine(px, 35, 32, 37, 29, 3, skinSh);
            DrawConchMusicBoxNew(px, 39, 23, gold, pearl, hairHi, light, deep, rose);
            PCircle(px, 37, 29, 2, skin);

            // 颈、脸：比星绒更修长的鹅蛋脸；眼白/青蓝虹膜/瞳孔/长睫完整，温柔但有神。
            PRound(px, 22, 37, 4, 4, 2, skinSh);
            PRound(px, 17, 40, 15, 13, 5, skin);
            PRect(px, 17, 40, 2, 9, PMix(skin, skinSh, 0.22f));
            // 斜扫过额头的浪花刘海
            PCircle(px, 20, 51, 4, hair); PCircle(px, 26, 52, 4, hair); PCircle(px, 31, 51, 4, hair);
            PRect(px, 14, 41, 3, 10, hair); PRect(px, 32, 41, 3, 12, hair);
            PCircle(px, 15, 35, 3, hair); PCircle(px, 35, 36, 2, hairHi);
            PRect(px, 18, 53, 4, 2, hairHi); PRect(px, 26, 54, 4, 2, hairHi);
            PLine(px, 16, 51, 19, 54, 3, hair); // 鬓角一缕卷发
            // 珍珠额链：中央贝壳与细碎珍珠
            PCircle(px, 20, 51, 1, pearl); PCircle(px, 23, 52, 1, pearl); PCircle(px, 29, 52, 1, pearl); PCircle(px, 32, 51, 1, pearl);
            PCircle(px, 26, 53, 2, gold); PRect(px, 26, 52, 2, 1, pearl); PCircle(px, 26, 53, 1, rose);
            // 海星耳饰与垂珠
            PSpark(px, 35, 48, gold); PCircle(px, 34, 44, 1, pearl); PCircle(px, 34, 41, 1, gold);
            // 眉毛与清晰杏眼：青蓝虹膜 + 深色瞳孔 + 白色双高光 + 粗上睫/外翘眼线 + 下睫线
            var browLx = new Color32(0x1C, 0x6E, 0x88, 255);
            PRect(px, 19, 50, 4, 1, browLx); PRect(px, 27, 50, 4, 1, browLx);
            var iris = new Color32(0x20, 0xB8, 0xD4, 255); var irisDark = new Color32(0x0C, 0x62, 0x82, 255);
            var irisGlint = new Color32(0xD6, 0xFF, 0xFF, 255); var lowerLash = new Color32(0x2B, 0x86, 0x9B, 255);
            // 左眼永远睁开
            PRect(px, 19, 43, 5, 5, white);
            PRect(px, 20, 43, 3, 4, iris); PRect(px, 21, 47, 2, 1, iris);
            PRect(px, 20, 43, 3, 1, irisDark);
            PRect(px, 21, 44, 2, 3, ink);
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
                PRect(px, 28, 43, 3, 1, irisDark);
                PRect(px, 29, 44, 2, 3, ink);
                PRect(px, 28, 46, 1, 2, white); PRect(px, 30, 44, 1, 1, irisGlint);
                PRect(px, 26, 48, 7, 1, ink); PRect(px, 32, 49, 2, 1, ink);
                PRect(px, 27, 42, 5, 1, lowerLash);
            }
            // 脸颊腮红、鼻梁、微笑唇形
            PRect(px, 17, 42, 2, 1, rose); PRect(px, 30, 42, 2, 1, rose);
            PRect(px, 24, 44, 2, 1, PMix(skin, skinSh, 0.5f));
            PRect(px, 24, 42, 3, 1, new Color32(0xD6, 0x5C, 0x84, 255));
            PRect(px, 25, 41, 2, 1, rose); PRect(px, 23, 43, 1, 1, rose); PRect(px, 27, 43, 1, 1, rose);
            // 珍珠项链
            for (var i = 0; i < 5; i++) PCircle(px, 20 + i * 2, 38 - Mathf.Abs(i - 2), 1, pearl);
            // 裙摆与鞋尖的闪烁水光
            PSpark(px, 42, 35, hairHi); PCircle(px, 38, 29, 1, white); PCircle(px, 45, 15, 1, hairHi);

            Outline(px, PW, PH, ink);
            return px;
        }

        static Color32 creamOrWhite(Color32 c) { return c; }

        static void DrawConchMusicBoxNew(Color32[] px, int cx, int cy, Color32 gold, Color32 pearl, Color32 aqua, Color32 teal, Color32 deep, Color32 rose)
        {
            var white = new Color32(255, 255, 255, 255);
            // 金色八音盒座：底部小脚、上弦钥匙
            PRound(px, cx - 4, cy - 8, 12, 6, 2, gold);
            PRect(px, cx - 3, cy - 4, 10, 2, lightenGold(gold));
            PRect(px, cx - 2, cy - 8, 2, 1, deep); PRect(px, cx + 4, cy - 8, 2, 1, deep);
            PLine(px, cx - 4, cy - 6, cx - 8, cy - 6, 2, gold);
            PRing(px, cx - 9, cy - 5, 2, gold);
            // 珍珠海螺壳：从大口到螺尖的旋卷
            PCircle(px, cx - 1, cy + 1, 6, pearl);
            PCircle(px, cx + 1, cy + 4, 5, PMix(pearl, rose, 0.35f));
            PCircle(px, cx + 3, cy + 6, 4, PMix(pearl, aqua, 0.32f));
            PCircle(px, cx + 5, cy + 8, 3, aqua);
            PCircle(px, cx + 6, cy + 10, 2, gold);
            PRect(px, cx + 7, cy + 11, 1, 2, gold);
            // 海螺口
            PCircle(px, cx - 3, cy, 3, deep); PCircle(px, cx - 4, cy, 2, rose);
            PRect(px, cx - 4, cy, 1, 1, white);
            // 螺层深色弧线
            PRing(px, cx, cy + 3, 4, deep);
            PRing(px, cx + 3, cy + 6, 2, teal);
            PCircle(px, cx - 1, cy + 2, 1, white); PCircle(px, cx + 2, cy + 5, 1, white);
            // 螺尖顶着一颗发光珍珠
            PCircle(px, cx + 6, cy + 11, 2, white); PCircle(px, cx + 6, cy + 11, 1, aqua);
            PSpark(px, cx + 6, cy + 14, white);
            // 音符、气泡（常驻装饰，很小）
            PNote(px, cx - 8, cy + 5, aqua); PNote(px, cx + 9, cy + 14, gold);
            PCircle(px, cx + 1, cy + 14, 1, white); PCircle(px, cx - 7, cy + 9, 1, aqua);
        }
        static Color32 lightenGold(Color32 c) { return PMix(c, Color.white, 0.38f); }

        // ============================================================ 绯夜：夜想哥特偶师
        static Color32[] PFBuild(CharacterDef d, int walk, int air, bool wink)
        {
            var px = Fill(PW, PH, new Color32(0, 0, 0, 0));
            var hair = d.hair; var hairHi = d.hairLight; var crimson = d.cloak; var wine = d.cloakShade;
            var skin = PMix(d.skin, new Color32(0xFF, 0xE5, 0xEE, 255), 0.32f); var skinSh = d.skinShade;
            var gold = d.accent; var ink = Ink;
            var night = new Color32(0x2B, 0x1D, 0x47, 255);
            var dark = new Color32(0x18, 0x10, 0x2C, 255);
            var deepRose = new Color32(0x8B, 0x25, 0x58, 255);
            var pale = new Color32(0xC7, 0xB6, 0xDD, 255);
            var white = new Color32(255, 250, 247, 255);
            int dxL, dxR, dyL, dyR; PMotion(walk, air, out dxL, out dxR, out dyL, out dyR);

            // ---- 背后：燕尾式夜礼披风。底摆是参差的锯齿燕尾，和另外两位完全不同。
            for (var y = 4; y <= 39; y++)
            {
                var t = (39 - y) / 35f;
                var left = 24 - Mathf.RoundToInt(7f + t * 16f);
                var right = 24 + Mathf.RoundToInt(7f + t * 13f);
                left = Mathf.Max(2, left); right = Mathf.Min(45, right);
                for (var x = left; x <= right; x++)
                {
                    var jag = 4 + ((x / 2) % 3 == 0 ? 0 : ((x / 2) % 3 == 1 ? 3 : 1)) + (x > 31 ? 2 : 0);
                    if (y < jag) continue;
                    var c = night;
                    if (x <= left + 1 || x >= right - 1) c = deepRose;
                    else if (y < 17 && x > left + 4 && x < right - 4) c = dark;
                    px[y * PW + x] = c;
                }
            }
            // 披风上的金线星点与月牙边纹
            PSpark(px, 8, 22, gold); PSpark(px, 39, 23, gold); PSpark(px, 13, 13, hairHi);
            PSpark(px, 37, 11, gold); PCircle(px, 42, 39, 1, gold); PCircle(px, 7, 35, 1, hairHi);
            PCircle(px, 41, 16, 2, gold); PCircle(px, 42, 17, 2, night); // 披风上的小月牙
            // 右侧披风内衬翻出的暗红齿边
            for (var i = 0; i < 4; i++) PRect(px, 35 + i, 6 + i, 2, 2, crimson);

            // ---- 高束的深酒红长直发（从帽下垂到腰际），发尾切齐；没有卷发或波浪。
            PRect(px, 12, 19, 7, 27, hair); PRect(px, 30, 17, 7, 29, hair);
            PCircle(px, 15, 18, 3, hair); PCircle(px, 33, 16, 3, hair);
            PCircle(px, 24, 45, 11, hair);
            PRect(px, 14, 22, 2, 20, hairHi); PRect(px, 33, 20, 2, 22, hairHi);
            PRect(px, 18, 21, 1, 16, wine); PRect(px, 36, 19, 1, 18, wine);
            // 发尾的金环
            PRect(px, 14, 23, 4, 1, gold); PRect(px, 32, 21, 4, 1, gold);

            // ---- 细长的暗色长袜与高跟短靴（走路时轻抬脚）
            for (var side = 0; side < 2; side++)
            {
                var x = side == 0 ? 20 + dxL : 27 + dxR;
                var y = 3 + (side == 0 ? dyL : dyR);
                var stocking = new Color32(0x35, 0x24, 0x43, 255);
                PRect(px, x, y + 4, 3, 17, stocking);
                PRect(px, x + 1, y + 10, 1, 1, hairHi); PRect(px, x, y + 15, 1, 1, gold);
                PRound(px, x - 1, y, 6, 6, 2, dark);
                PRect(px, x + 4, y, 2, 2, ink); // 高跟
                PRect(px, x, y + 5, 5, 1, crimson);
                PCircle(px, x + 2, y + 3, 1, gold);
                PCircle(px, x + 3, y + 7, 1, gold);
            }

            // ---- 哥特尖摆前裙：深红 + 墨紫阴影 + 金线刺绣，裙摆呈倒 V 燕尾短前摆。
            for (var y = 10; y <= 30; y++)
            {
                var t = (30 - y) / 20f;
                var half = Mathf.RoundToInt(5f + t * 8f);
                if (y == 10) half -= 2;
                if (y == 11) half -= 1;
                PRect(px, 24 - half, y, half * 2 + 1, 1, y <= 12 ? deepRose : crimson);
                PRect(px, 24 - half, y, 2, 1, wine);
                PRect(px, 24 + half - 1, y, 2, 1, PMix(crimson, hairHi, 0.3f));
            }
            // 裙褶、金线、星纹
            PLine(px, 19, 30, 15, 11, 2, wine); PLine(px, 29, 30, 33, 12, 2, wine);
            PLine(px, 24, 28, 24, 11, 1, gold); PLine(px, 20, 28, 18, 13, 1, deepRose);
            PCircle(px, 18, 18, 1, gold); PCircle(px, 29, 16, 1, gold); PCircle(px, 24, 22, 2, deepRose);
            PRect(px, 24, 22, 1, 1, gold);
            for (var x = 16; x <= 32; x += 2) if (x != 24) PRect(px, x, 12, 1, 1, gold);
            // 裙底的墨紫褶边
            for (var x = 17; x <= 31; x += 3) PCircle(px, x, 11, 2, night);
            PCircle(px, 24, 10, 2, gold); PCircle(px, 24, 10, 1, crimson);
            // 腰间金色腰带与悬垂星链
            PRect(px, 17, 29, 15, 2, dark); PRect(px, 17, 30, 15, 1, gold); PCircle(px, 24, 30, 2, gold); PCircle(px, 24, 30, 1, crimson);
            PLine(px, 30, 29, 35, 25, 1, gold); PCircle(px, 36, 24, 1, gold); PCircle(px, 36, 21, 1, hairHi);

            // ---- 束腰胸衣：近黑梅紫，金色交叉系带；高立领与尖肩披肩。
            PRound(px, 18, 29, 13, 10, 4, night);
            PRect(px, 18, 29, 2, 9, ink); PRect(px, 29, 29, 2, 9, dark);
            PRect(px, 22, 30, 5, 8, wine);
            PRect(px, 20, 29, 1, 10, gold); PRect(px, 28, 29, 1, 10, gold);
            PLine(px, 22, 32, 27, 37, 1, gold); PLine(px, 27, 32, 22, 37, 1, gold);
            PLine(px, 22, 32, 27, 37, 1, deepRose); PLine(px, 27, 32, 22, 37, 1, gold);
            PRect(px, 22, 37, 5, 2, dark); PrF(px, 24, 37, gold);
            // 尖肩与披肩领
            PCircle(px, 15, 35, 4, night); PCircle(px, 33, 35, 4, night);
            PLine(px, 14, 36, 11, 39, 3, wine); PLine(px, 34, 36, 37, 39, 3, wine);
            PCircle(px, 15, 36, 1, gold); PCircle(px, 34, 36, 1, gold);
            // 高立领：从肩后立起的两片尖翼
            PLine(px, 17, 38, 13, 46, 4, night); PLine(px, 13, 46, 17, 47, 2, wine);
            PLine(px, 31, 38, 35, 46, 4, night); PLine(px, 35, 46, 31, 47, 2, wine);
            PCircle(px, 13, 46, 1, gold); PCircle(px, 35, 46, 1, gold);

            // ---- 右臂优雅抬起，指尖托着一颗星愿；星光是悬浮的魔法，不是提灯。
            PLine(px, 33, 36, 37, 39, 3, skin); PLine(px, 37, 39, 39, 43, 3, skinSh);
            PCircle(px, 40, 44, 2, skin);
            PCircle(px, 36, 39, 2, dark); PRect(px, 36, 40, 2, 1, gold); // 袖口
            PSpark(px, 41, 47, gold); PCircle(px, 41, 47, 1, white);
            PSpark(px, 44, 43, hairHi); PCircle(px, 37, 45, 1, gold);

            // ---- 左臂怀抱梦貘星偶，手覆在它背上
            PLine(px, 16, 35, 13, 31, 3, skin); PCircle(px, 16, 29, 2, skinSh);
            DrawTapirPlushNew(px, 11, 25, night, dark, pale, gold, hairHi, white);
            PCircle(px, 17, 29, 2, skin);

            // ---- 颈与苍白的小脸：完整眼白/琥珀金虹膜/瞳孔/高光/长睫的星眸，不是两条眯缝线。
            PRound(px, 22, 37, 4, 4, 2, skinSh);
            PRound(px, 17, 40, 15, 13, 5, skin);
            PRect(px, 17, 40, 2, 9, PMix(skin, skinSh, 0.25f));
            // 直发齐刘海（中分两片），发尾平切
            PCircle(px, 20, 51, 4, hair); PCircle(px, 30, 51, 4, hair); PCircle(px, 25, 52, 4, hair);
            PRect(px, 14, 40, 3, 12, hair); PRect(px, 32, 40, 3, 12, hair);
            PRect(px, 18, 53, 4, 2, hairHi); PRect(px, 27, 53, 4, 2, hairHi);
            PRect(px, 23, 50, 2, 2, skinSh); PRect(px, 24, 49, 1, 3, hairHi);
            // 眉形与猫系上挑长睫、明亮琥珀金双眸
            var browFx = new Color32(0x55, 0x24, 0x4C, 255);
            PRect(px, 18, 50, 5, 1, browFx); PRect(px, 27, 50, 5, 1, browFx);
            var iris = new Color32(0xF7, 0xB5, 0x3E, 255); var irisDark = new Color32(0xA5, 0x54, 0x20, 255);
            var irisGlint = new Color32(0xFF, 0xF4, 0xCC, 255); var lowerLash = new Color32(0x7C, 0x35, 0x5A, 255);
            // 左眼：5×5眼白 + 3×4虹膜 + 2×3瞳孔 + 双高光
            PRect(px, 19, 43, 5, 5, white);
            PRect(px, 20, 43, 3, 4, iris); PRect(px, 21, 47, 2, 1, iris);
            PRect(px, 20, 43, 3, 1, irisDark);
            PRect(px, 21, 44, 2, 3, ink);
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
                PRect(px, 28, 43, 3, 1, irisDark);
                PRect(px, 29, 44, 2, 3, ink);
                PRect(px, 28, 46, 1, 2, white); PRect(px, 30, 44, 1, 1, irisGlint);
                PRect(px, 26, 48, 7, 1, ink); PRect(px, 32, 49, 2, 1, ink);
                PRect(px, 27, 42, 5, 1, lowerLash);
            }
            // 腮红、鼻子、明显的暗玫唇形与眼下小星妆
            PRect(px, 17, 41, 2, 1, new Color32(0xDD, 0x9F, 0xC9, 255)); PRect(px, 30, 41, 2, 1, new Color32(0xDD, 0x9F, 0xC9, 255));
            PRect(px, 24, 44, 2, 1, PMix(skin, skinSh, 0.55f));
            PRect(px, 24, 41, 3, 1, deepRose); PRect(px, 25, 40, 2, 1, new Color32(0xB7, 0x42, 0x6C, 255));
            PRect(px, 23, 42, 1, 1, deepRose); PRect(px, 27, 42, 1, 1, deepRose);
            PSpark(px, 18, 41, gold); // 眼下小星星妆
            PCircle(px, 34, 42, 1, gold); PRect(px, 34, 39, 1, 2, gold); // 垂坠耳饰
            // 颈间黑丝绒颈带与星形坠
            PRect(px, 21, 38, 7, 1, dark); PCircle(px, 24, 37, 1, gold);

            // ---- 标志性的大弯月尖顶帽：宽檐、歪尖、金月徽。
            PRound(px, 4, 51, 40, 5, 2, night);
            PRect(px, 6, 51, 36, 1, deepRose); PRect(px, 6, 55, 36, 1, dark);
            // 帽檐的星点
            PSpark(px, 10, 54, gold); PSpark(px, 40, 54, hairHi); PCircle(px, 38, 53, 1, gold);
            // 歪尖帽冠
            for (var y = 54; y <= 59; y++)
            {
                var k = y - 54;
                var cx = 24 + k + (k > 3 ? 1 : 0);
                var half = Mathf.Max(1, 8 - k * 2 - (k > 2 ? 1 : 0));
                PRect(px, cx - half, y, half * 2 + 1, 1, night);
                PRect(px, cx - half, y, 1, 1, deepRose);
            }
            // 金色帽带与月徽（在帽冠上镂出弯月）
            PRect(px, 16, 55, 17, 1, gold); PRect(px, 23, 55, 4, 2, crimson);
            PCircle(px, 25, 57, 2, gold); PCircle(px, 26, 57, 1, night);
            // 帽尖垂下的星
            PCircle(px, 31, 59, 1, gold); PSpark(px, 34, 56, gold);
            // 帽檐金链与垂星
            PCircle(px, 7, 50, 1, gold); PCircle(px, 9, 49, 1, hairHi); PRect(px, 11, 50, 1, 1, gold);
            PSpark(px, 42, 49, gold);

            Outline(px, PW, PH, ink);
            return px;
        }

        static void PrF(Color32[] px, int x, int y, Color32 c) { PRect(px, x, y, 1, 1, c); }

        static void DrawTapirPlushNew(Color32[] px, int cx, int cy, Color32 night, Color32 dark, Color32 pale, Color32 gold, Color32 magenta, Color32 white)
        {
            var body = new Color32(0x3C, 0x30, 0x61, 255);
            // 圆滚滚的梦貘身体 + 发光肚皮
            PCircle(px, cx + 1, cy, 7, body);
            PCircle(px, cx + 1, cy, 5, PMix(body, pale, 0.25f));
            PCircle(px, cx + 1, cy, 4, pale);
            // 大鼻口、脑袋与小圆耳（像睡前故事里的貘）
            PCircle(px, cx - 1, cy + 8, 6, body);
            PRound(px, cx - 9, cy + 6, 9, 5, 2, PMix(body, pale, 0.25f));
            PCircle(px, cx - 8, cy + 9, 1, new Color32(255, 159, 190, 255));
            PCircle(px, cx - 4, cy + 13, 3, body); PCircle(px, cx + 3, cy + 13, 3, body);
            PCircle(px, cx - 4, cy + 13, 1, magenta); PCircle(px, cx + 3, cy + 13, 1, magenta);
            // 闭着眼的梦境睫毛
            PRect(px, cx - 4, cy + 9, 3, 1, dark); PRect(px, cx + 1, cy + 9, 3, 1, dark);
            PRect(px, cx - 5, cy + 8, 1, 1, dark); PRect(px, cx + 4, cy + 8, 1, 1, dark);
            // 额头月牙、肚皮星愿图
            PCircle(px, cx, cy + 6, 1, gold); PRect(px, cx - 1, cy + 6, 1, 1, gold);
            PSpark(px, cx + 1, cy, gold); PCircle(px, cx + 1, cy, 1, white);
            PSpark(px, cx - 2, cy + 2, gold); PCircle(px, cx + 4, cy - 3, 1, magenta);
            // 小短腿与星纹补丁
            PCircle(px, cx - 2, cy - 7, 2, body); PCircle(px, cx + 5, cy - 6, 2, body);
            PCircle(px, cx - 6, cy + 2, 2, body); PRect(px, cx + 7, cy - 1, 2, 3, body);
            PCircle(px, cx - 5, cy - 2, 1, gold); PRect(px, cx + 2, cy - 5, 2, 1, magenta);
            // 脖颈的星链
            PLine(px, cx - 5, cy + 5, cx + 3, cy + 4, 1, gold);
        }

        // ============================================================ 月相商城货币图标「🌙」
        /// <summary>
        /// UI 月相货币图：32×32 暖金弯月＋月牙高光＋两颗小星，透明底。
        /// UI 余额/价格旁边显示真正的彩色月亮图，而不是只写一个汉字或字体符号。
        /// </summary>
        static Color32[] UiMoonCoinPixels()
        {
            const int W = 32, H = 32;
            var p = Fill(W, H, new Color32(0, 0, 0, 0));
            var outline = new Color32(0x4B, 0x28, 0x69, 255);
            var deep = new Color32(0xE2, 0x86, 0x2E, 255);
            var gold = new Color32(0xFF, 0xD6, 0x5C, 255);
            var bright = new Color32(0xFF, 0xF2, 0xA8, 255);
            var white = new Color32(255, 255, 255, 255);
            // 实心圆盘减去右上偏移的圆，留下开口朝右的胖弯月；按高度/受光面做暖金渐变。
            for (var y = 0; y < H; y++)
            {
                for (var x = 0; x < W; x++)
                {
                    var dx1 = x - 13.2f; var dy1 = y - 16.0f;
                    var dx2 = x - 19.7f; var dx2y = y - 14.0f;
                    if (dx1 * dx1 + dy1 * dy1 > 12.25f * 12.25f) continue;
                    if (dx2 * dx2 + dx2y * dx2y <= 10.55f * 10.55f) continue;
                    var v = Mathf.Clamp01((y - 4f) / 23f);
                    var c = PMix(deep, gold, Mathf.Clamp01(v * 1.25f));
                    // 左上受光更亮，形成月牙的光泽。
                    if (dx1 < -2f && dy1 > -1f) c = PMix(c, bright, Mathf.Clamp01((0.28f + (-dx1) / 30f)));
                    if (dx1 + dy1 * 0.6f < -7f) c = bright;
                    p[y * W + x] = c;
                }
            }
            Outline(p, W, H, outline);
            // 右上与下方的两颗小星：白芯暖金边，明确是“月亮＋星光”的货币图标。
            PStar32(p, 25, 10, 3, bright, white);
            PStar32(p, 24, 23, 2, gold, white);
            // 月亮内缘的月牙亮点
            p[20 * W + 8] = white;
            p[19 * W + 8] = bright;
            p[18 * W + 9] = bright;
            return p;
        }

        static void PStar32(Color32[] p, int cx, int cy, int r, Color32 arm, Color32 core)
        {
            for (var d = -r; d <= r; d++)
            {
                var x = cx + d; var y = cy;
                if (x >= 0 && x < 32 && y >= 0 && y < 32) p[y * 32 + x] = arm;
                x = cx; y = cy + d;
                if (x >= 0 && x < 32 && y >= 0 && y < 32) p[y * 32 + x] = arm;
            }
            for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    var x = cx + dx; var y = cy + dy;
                    if (x >= 0 && x < 32 && y >= 0 && y < 32) p[y * 32 + x] = core;
                }
        }
    }
}
