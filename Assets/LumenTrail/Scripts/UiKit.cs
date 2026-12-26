using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 运行时 UGUI 工具：用代码构建 Canvas、文本、按钮、图像等，
    /// 按 1920×1080 设计，CanvasScaler 自动适配 16:9。
    /// </summary>
    public static class UiKit
    {
        public const float DesignW = 1920f;
        public const float DesignH = 1080f;

        // 配色
    // 可由热更新主题包在构建主界面前整体换肤（无热更时由 ResetThemePalette 恢复这些原值）。
    public static Color Ink = new Color(0.06f, 0.07f, 0.12f, 0.96f);
    public static Color Panel = new Color(0.10f, 0.13f, 0.22f, 0.94f);
    public static Color PanelHi = new Color(0.15f, 0.23f, 0.40f, 0.97f);
    public static Color PanelLo = new Color(0.05f, 0.06f, 0.10f, 0.92f);
    public static Color Gold = new Color(1f, 0.85f, 0.38f, 1f);
    public static Color GoldSoft = new Color(1f, 0.92f, 0.62f, 1f);
    public static Color Green = new Color(0.42f, 0.88f, 0.55f, 1f);
    public static Color Blue = new Color(0.42f, 0.66f, 1f, 1f);
    public static Color TextMain = new Color(0.96f, 0.97f, 1f, 1f);
    public static Color TextDim = new Color(0.68f, 0.76f, 0.88f, 1f);
    public static Color Red = new Color(1f, 0.46f, 0.46f, 1f);
    public static Color Cyan = new Color(0.45f, 0.92f, 1f, 1f);

    /// <summary>恢复原始夜蓝/金色 UI 调色板。</summary>
    public static void ResetThemePalette()
    {
        Ink = new Color(0.06f, 0.07f, 0.12f, 0.96f);
        Panel = new Color(0.10f, 0.13f, 0.22f, 0.94f);
        PanelHi = new Color(0.15f, 0.23f, 0.40f, 0.97f);
        PanelLo = new Color(0.05f, 0.06f, 0.10f, 0.92f);
        Gold = new Color(1f, 0.85f, 0.38f, 1f);
        GoldSoft = new Color(1f, 0.92f, 0.62f, 1f);
        Green = new Color(0.42f, 0.88f, 0.55f, 1f);
        Blue = new Color(0.42f, 0.66f, 1f, 1f);
        TextMain = new Color(0.96f, 0.97f, 1f, 1f);
        TextDim = new Color(0.68f, 0.76f, 0.88f, 1f);
        Red = new Color(1f, 0.46f, 0.46f, 1f);
        Cyan = new Color(0.45f, 0.92f, 1f, 1f);
    }

    /// <summary>按当前热更层载入的 palette_* 十六进制颜色整体换肤；未给某键则保留原色。</summary>
    public static bool ApplyHotPalette()
    {
        ResetThemePalette();
        if (!HotUpdateRuntime.HasOverrides) return false;
        Ink = HotUpdateRuntime.GetColor("palette_ink", Ink);
        Panel = HotUpdateRuntime.GetColor("palette_panel", Panel);
        PanelHi = HotUpdateRuntime.GetColor("palette_panel_hi", PanelHi);
        PanelLo = HotUpdateRuntime.GetColor("palette_panel_lo", PanelLo);
        Gold = HotUpdateRuntime.GetColor("palette_gold", Gold);
        GoldSoft = HotUpdateRuntime.GetColor("palette_gold_soft", GoldSoft);
        Green = HotUpdateRuntime.GetColor("palette_green", Green);
        Blue = HotUpdateRuntime.GetColor("palette_blue", Blue);
        TextMain = HotUpdateRuntime.GetColor("palette_text_main", TextMain);
        TextDim = HotUpdateRuntime.GetColor("palette_text_dim", TextDim);
        Red = HotUpdateRuntime.GetColor("palette_red", Red);
        Cyan = HotUpdateRuntime.GetColor("palette_cyan", Cyan);
        return true;
    }

        static Font cachedFont;

        public static Font Font
        {
            get
            {
                if (cachedFont != null) return cachedFont;

                // 优先系统字体（中文支持好）
                var names = new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "SimSun", "Arial" };
                foreach (var n in names)
                {
                    try
                    {
                        var f = Font.CreateDynamicFontFromOSFont(n, 32);
                        if (f != null) { cachedFont = f; return f; }
                    }
                    catch { }
                }

                // 兜底：内置字体
                cachedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (cachedFont == null)
                    cachedFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return cachedFont;
            }
        }

        /// <summary>创建带 CanvasScaler 的 Canvas。</summary>
        public static Canvas CreateCanvas(string name, int sortOrder = 0)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignW, DesignH);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();

            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>全屏拉伸。</summary>
        public static RectTransform Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>以某个锚点定位。</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(RectTransform rt, Color color, Sprite sprite = null)
        {
            var img = rt.gameObject.AddComponent<Image>();

            // 默认使用圆角九宫格，摆脱方块感
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }
            else
            {
                img.sprite = UiSkins.RoundedSolid;
                img.type = UnityEngine.UI.Image.Type.Sliced;
            }

            img.color = color;
            return img;
        }

        public static Image SpriteImage(RectTransform rt, Sprite sprite, Color? tint = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.color = tint ?? Color.white;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(RectTransform rt, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.text = text;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(RectTransform rt, string label, int fontSize, Color bg, Color fg)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UiSkins.RoundedButton;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = bg;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.18f, 1.18f, 1.18f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
            colors.fadeDuration = 0.08f;
            btn.colors = colors;

            if (!string.IsNullOrEmpty(label))
            {
                var txtRt = Rect(rt, "Text");
                Stretch(txtRt, 10, 4, 10, 4);
                var t = Label(txtRt, label, fontSize, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
                AddShadow(t, new Color(0f, 0f, 0f, 0.55f), 2f);
            }

            return btn;
        }

        /// <summary>加描边。</summary>
        public static void AddOutline(Graphic g, Color color, float dist = 2f)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(dist, -dist);
        }

        /// <summary>加阴影。</summary>
        public static void AddShadow(Graphic g, Color color, float dist = 3f)
        {
            var s = g.gameObject.AddComponent<Shadow>();
            s.effectColor = color;
            s.effectDistance = new Vector2(dist, -dist);
        }

        /// <summary>半透明遮罩。</summary>
        public static Image Overlay(Transform parent, float alpha = 0.75f)
        {
            var rt = Rect(parent, "Overlay");
            Stretch(rt);
            return Image(rt, new Color(0f, 0f, 0f, alpha));
        }

        /// <summary>圆角面板：外发光 + 圆角底 + 细描边。</summary>
        public static RectTransform PanelBox(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size,
            Color bg, Color? border = null, float borderWidth = 2f)
        {
            var rt = Rect(parent, "Panel");
            Place(rt, anchor, new Vector2(0.5f, 0.5f), pos, size);

            // 外发光（比面板大一点，营造悬浮感）
            var glow = Rect(rt, "Glow");
            Stretch(glow, -8, -8, -8, -8);
            var gimg = glow.gameObject.AddComponent<Image>();
            gimg.sprite = UiSkins.RoundedGlow;
            gimg.type = UnityEngine.UI.Image.Type.Sliced;
            gimg.color = new Color(0.35f, 0.55f, 0.95f, 0.16f);
            gimg.raycastTarget = false;

            // 主体：圆角 + 竖向渐变
            var body = Rect(rt, "Body");
            Stretch(body);
            var bimg = body.gameObject.AddComponent<Image>();
            bimg.sprite = UiSkins.RoundedPanel;
            bimg.type = UnityEngine.UI.Image.Type.Sliced;
            bimg.color = bg;

            // 细描边
            if (border.HasValue)
            {
                var bd = Rect(rt, "Stroke");
                Stretch(bd);
                var simg = bd.gameObject.AddComponent<Image>();
                simg.sprite = UiSkins.RoundedOutline;
                simg.type = UnityEngine.UI.Image.Type.Sliced;
                simg.color = border.Value;
                simg.raycastTarget = false;
            }

            return rt;
        }

        /// <summary>圆形图标底。</summary>
        public static Image Circle(RectTransform rt, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UiSkins.CircleSolid;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>发光高亮（选中态）。</summary>
        public static Image Glow(RectTransform rt, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UiSkins.RoundedGlow;
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>竖向渐变遮罩。</summary>
        public static Image Gradient(RectTransform rt, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UiSkins.GradientV;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static void Edge(RectTransform parent, Color color, Vector2 anchor, Vector2 dir, float thick, bool horizontal)
        {
            var rt = Rect(parent, "Edge");
            if (horizontal)
            {
                rt.anchorMin = new Vector2(0f, anchor.y);
                rt.anchorMax = new Vector2(1f, anchor.y);
                rt.pivot = new Vector2(0.5f, anchor.y);
                rt.sizeDelta = new Vector2(0f, thick);
                rt.anchoredPosition = Vector2.zero;
            }
            else
            {
                rt.anchorMin = new Vector2(anchor.x, 0f);
                rt.anchorMax = new Vector2(anchor.x, 1f);
                rt.pivot = new Vector2(anchor.x, 0.5f);
                rt.sizeDelta = new Vector2(thick, 0f);
                rt.anchoredPosition = Vector2.zero;
            }
            var img = Image(rt, color);
            img.raycastTarget = false;
        }
    }
}
