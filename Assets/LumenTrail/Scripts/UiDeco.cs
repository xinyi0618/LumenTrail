using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 主菜单装饰层：用 UiDeco 素材构建星空氛围。
    ///
    /// 分层（从下到上）：
    ///   BG     底色渐变
    ///   GLOW   金色/蓝色径向光晕
    ///   MOTES  飘动的光尘
    ///   BEAM   顶部光柱
    ///   MOON   右上角月亮
    ///   SPARK  四角星芒
    ///   CORNER 四角描边
    ///   LANTERN 右下角灯笼
    ///   DIVIDER 底部分隔线
    ///   FRAME  中央内容框
    /// </summary>
    public static class UiDeco
    {
        const string Path = "UiDeco/";

        static Sprite cache(string name)
        {
            return Art.Get(Path + name);
        }

        /// <summary>构建全部静态装饰（挂在 root 上，位置在内容之下）。</summary>
        public static void BuildStatic(RectTransform root)
        {
            var layer = UiKit.Rect(root, "DecoLayer");
            UiKit.Stretch(layer);
            layer.SetAsFirstSibling();

            // ---- 1. 顶部中央金色光晕
            AddGlow(layer, "deco_glow_gold", new Vector2(0.5f, 1f), new Vector2(0f, -140f),
                new Vector2(1500f, 1100f), new Color(1f, 0.78f, 0.30f, 0.16f));

            // ---- 2. 右上蓝色光晕
            AddGlow(layer, "deco_glow_blue", new Vector2(1f, 1f), new Vector2(-180f, -120f),
                new Vector2(900f, 900f), new Color(0.55f, 0.72f, 1f, 0.20f));

            // ---- 3. 月亮（完整显示，不贴边）
            AddSprite(layer, "deco_moon", new Vector2(1f, 1f), new Vector2(-200f, -160f),
                new Vector2(140f, 140f), new Color(0.88f, 0.92f, 1f, 0.90f));

            // ---- 4. 顶部光柱
            AddSprite(layer, "deco_beam", new Vector2(0.5f, 1f), new Vector2(0f, 0f),
                new Vector2(320f, 1200f), new Color(1f, 0.92f, 0.65f, 0.28f));

            // ---- 5. 四角描边
            AddSprite(layer, "deco_corner_lt", new Vector2(0f, 1f), new Vector2(28f, -28f),
                new Vector2(220f, 220f), new Color(1f, 0.85f, 0.45f, 0.75f));
            AddSprite(layer, "deco_corner_rt", new Vector2(1f, 1f), new Vector2(-28f, -28f),
                new Vector2(220f, 220f), new Color(1f, 0.85f, 0.45f, 0.75f));
            AddSprite(layer, "deco_corner_lb", new Vector2(0f, 0f), new Vector2(28f, 28f),
                new Vector2(220f, 220f), new Color(1f, 0.85f, 0.45f, 0.75f));
            AddSprite(layer, "deco_corner_rb", new Vector2(1f, 0f), new Vector2(-28f, 28f),
                new Vector2(220f, 220f), new Color(1f, 0.85f, 0.45f, 0.75f));

            // ---- 6. 星芒（标题两侧）
            AddSprite(layer, "deco_sparkle_l", new Vector2(0.5f, 1f), new Vector2(-470f, -120f),
                new Vector2(110f, 110f), new Color(1f, 0.92f, 0.6f, 0.95f));
            AddSprite(layer, "deco_sparkle_l", new Vector2(0.5f, 1f), new Vector2(470f, -120f),
                new Vector2(110f, 110f), new Color(1f, 0.92f, 0.6f, 0.95f));
            AddSprite(layer, "deco_sparkle_m", new Vector2(0.5f, 1f), new Vector2(-700f, -260f),
                new Vector2(70f, 70f), new Color(1f, 0.9f, 0.55f, 0.8f));
            AddSprite(layer, "deco_sparkle_m", new Vector2(0.5f, 1f), new Vector2(700f, -260f),
                new Vector2(70f, 70f), new Color(1f, 0.9f, 0.55f, 0.8f));

            // 零散小星
            AddSprite(layer, "deco_sparkle_s", new Vector2(0f, 1f), new Vector2(300f, -420f),
                new Vector2(40f, 40f), new Color(1f, 0.9f, 0.6f, 0.6f));
            AddSprite(layer, "deco_sparkle_s", new Vector2(1f, 1f), new Vector2(-360f, -520f),
                new Vector2(40f, 40f), new Color(1f, 0.9f, 0.6f, 0.6f));
            AddSprite(layer, "deco_sparkle_s", new Vector2(1f, 0f), new Vector2(-220f, 340f),
                new Vector2(36f, 36f), new Color(1f, 0.9f, 0.6f, 0.5f));

            // ---- 7. 右下角灯笼
            AddGlow(layer, "deco_glow_gold", new Vector2(1f, 0f), new Vector2(-120f, 110f),
                new Vector2(420f, 420f), new Color(1f, 0.75f, 0.28f, 0.30f));
            AddSprite(layer, "deco_lantern", new Vector2(1f, 0f), new Vector2(-120f, 150f),
                new Vector2(76f, 125f), new Color(1f, 0.88f, 0.55f, 0.95f));

            // ---- 8. 底部装饰分隔线（带中央菱形）
            AddSprite(layer, "deco_divider", new Vector2(0.5f, 0f), new Vector2(0f, 96f),
                new Vector2(1180f, 130f), new Color(1f, 0.85f, 0.45f, 0.55f));

            // 分隔线中央的菱形宝石
            AddSprite(layer, "deco_sparkle_s", new Vector2(0.5f, 0f), new Vector2(0f, 108f),
                new Vector2(46f, 46f), new Color(1f, 0.87f, 0.5f, 0.95f));

            // ---- 9. 底部左右额外点缀
            AddSprite(layer, "deco_sparkle_s", new Vector2(0f, 0f), new Vector2(420f, 108f),
                new Vector2(30f, 30f), new Color(1f, 0.87f, 0.5f, 0.65f));
            AddSprite(layer, "deco_sparkle_s", new Vector2(1f, 0f), new Vector2(-420f, 108f),
                new Vector2(30f, 30f), new Color(1f, 0.87f, 0.5f, 0.65f));

            // ---- 10. 飘浮光尘（静态位置，营造星空）
            var rnd = new System.Random(20241208);
            for (var i = 0; i < 26; i++)
            {
                var ax = (float)rnd.NextDouble();
                var ay = (float)rnd.NextDouble();

                var px = Mathf.Lerp(-880f, 880f, ax);
                var py = Mathf.Lerp(-480f, 520f, ay);

                var isBlue = i % 3 == 0;
                var name = isBlue ? "deco_mote_blue" : "deco_mote";
                var sz = Mathf.Lerp(7f, 17f, (float)rnd.NextDouble());
                var alpha = Mathf.Lerp(0.28f, 0.85f, (float)rnd.NextDouble());

                AddSprite(layer, name, new Vector2(0.5f, 0.5f), new Vector2(px, py),
                    new Vector2(sz, sz), new Color(1f, 1f, 1f, alpha));
            }
        }

        /// <summary>在给定父节点下加一张装饰图。</summary>
        public static Image AddSprite(RectTransform parent, string spriteName, Vector2 anchor,
            Vector2 pos, Vector2 size, Color color)
        {
            var sp = cache(spriteName);
            var rt = UiKit.Rect(parent, spriteName);
            UiKit.Place(rt, anchor, anchor, pos, size);

            var img = rt.gameObject.AddComponent<Image>();
            if (sp != null)
            {
                img.sprite = sp;
                img.preserveAspect = false;
            }
            else
            {
                // 素材缺失时退化为柔和色块，避免布局塌陷
                img.sprite = UiSkins.RadialGlow;
                img.type = Image.Type.Simple;
            }
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>加一个径向光晕。</summary>
        public static Image AddGlow(RectTransform parent, string spriteName, Vector2 anchor,
            Vector2 pos, Vector2 size, Color color)
        {
            return AddSprite(parent, spriteName, anchor, pos, size, color);
        }

        /// <summary>卡片选中时的四角描边框。</summary>
        public static RectTransform AddCardFrame(RectTransform parent, Color color)
        {
            var rt = UiKit.Rect(parent, "DecoFrame");
            UiKit.Stretch(rt, -6, -6, -6, -6);

            var img = rt.gameObject.AddComponent<Image>();
            var sp = cache("deco_frame");
            if (sp != null)
            {
                img.sprite = sp;
                img.type = Image.Type.Sliced;
                // deco_frame 是 512×512，边框按圆角半径切
                img.pixelsPerUnitMultiplier = 1f;
            }
            else
            {
                img.sprite = UiSkins.RoundedOutline;
                img.type = Image.Type.Sliced;
            }
            img.color = color;
            img.raycastTarget = false;
            return rt;
        }

        /// <summary>卡片内的小星芒装饰（右下角）。</summary>
        public static void AddCardSparkle(RectTransform card, Color color)
        {
            AddSprite(card, "deco_sparkle_s", new Vector2(1f, 0f), new Vector2(-16f, 16f),
                new Vector2(30f, 30f), color);
        }

        /// <summary>卡片编号的圆环。</summary>
        public static Image AddBadgeRing(RectTransform parent, Vector2 pos, float size, Color color)
        {
            var sp = cache("deco_badge_ring");
            var rt = UiKit.Rect(parent, "BadgeRing");
            UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(size, size));

            var img = rt.gameObject.AddComponent<Image>();
            if (sp != null) img.sprite = sp;
            else
            {
                img.sprite = UiSkins.CircleSolid;
            }
            img.color = color;
            img.raycastTarget = false;
            return img;
        }
    }
}
