using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// UI 圆角贴图工厂：用代码生成圆角矩形、渐变、边框等九宫格贴图。
    /// 全部在运行时生成并缓存，不依赖外部美术资源。
    /// </summary>
    public static class UiSkins
    {
        const int Size = 64;          // 贴图尺寸
        const int Radius = 18;        // 圆角半径
        const float Border = 18f;     // 九宫格边框（与圆角匹配）

        static Sprite roundedSolid;
        static Sprite roundedOutline;
        static Sprite roundedGlow;
        static Sprite roundedPanel;
        static Sprite roundedButton;
        static Sprite circleSolid;
        static Sprite gradientV;

        /// <summary>纯圆角矩形（白色，用 color 染色）。</summary>
        public static Sprite RoundedSolid
        {
            get
            {
                if (roundedSolid == null) roundedSolid = BuildRounded(1f, false, 0f);
                return roundedSolid;
            }
        }

        /// <summary>圆角描边（只有边框）。</summary>
        public static Sprite RoundedOutline
        {
            get
            {
                if (roundedOutline == null) roundedOutline = BuildRounded(1f, true, 3f);
                return roundedOutline;
            }
        }

        /// <summary>圆角带轻微内阴影，适合面板。</summary>
        public static Sprite RoundedPanel
        {
            get
            {
                if (roundedPanel == null) roundedPanel = BuildPanel();
                return roundedPanel;
            }
        }

        /// <summary>圆角按钮底（顶上略亮，有立体感）。</summary>
        public static Sprite RoundedButton
        {
            get
            {
                if (roundedButton == null) roundedButton = BuildButton();
                return roundedButton;
            }
        }

        /// <summary>柔和光晕圆角（用于高亮/选中）。</summary>
        public static Sprite RoundedGlow
        {
            get
            {
                if (roundedGlow == null) roundedGlow = BuildGlow();
                return roundedGlow;
            }
        }

        /// <summary>实心圆。</summary>
        public static Sprite CircleSolid
        {
            get
            {
                if (circleSolid == null) circleSolid = BuildCircle();
                return circleSolid;
            }
        }

        /// <summary>竖向渐变（上亮下暗）。</summary>
        public static Sprite GradientV
        {
            get
            {
                if (gradientV == null) gradientV = BuildGradient();
                return gradientV;
            }
        }

        /// <summary>九宫格边框值。</summary>
        public static Vector4 Border4 { get { return new Vector4(Border, Border, Border, Border); } }

        // ---------------------------------------------------------------- 生成

        static Sprite MakeSprite(Texture2D tex, Vector4 border)
        {
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();

            var rect = new Rect(0, 0, tex.width, tex.height);
            var pivot = new Vector2(0.5f, 0.5f);
            var sprite = Sprite.Create(tex, rect, pivot, 100f, 0, SpriteMeshType.FullRect, border);
            sprite.name = tex.name;
            return sprite;
        }

        /// <summary>圆角矩形距离场：返回 0~1 的覆盖率。</summary>
        static float RoundedCoverage(float x, float y, float w, float h, float r)
        {
            // 计算到圆角矩形边缘的距离
            var cx = w * 0.5f;
            var cy = h * 0.5f;

            var dx = Mathf.Abs(x - cx) - (cx - r);
            var dy = Mathf.Abs(y - cy) - (cy - r);

            var outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
            var inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
            var dist = outside + inside - r;

            // dist < 0 在内部
            return Mathf.Clamp01(0.5f - dist);
        }

        static Sprite BuildRounded(float alpha, bool onlyBorder, float borderWidth)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.name = onlyBorder ? "UiOutline" : "UiRounded";
            var px = new Color32[Size * Size];

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var cov = RoundedCoverage(x + 0.5f, y + 0.5f, Size, Size, Radius);

                    if (onlyBorder)
                    {
                        // 只保留边缘一圈
                        var inner = RoundedCoverage(x + 0.5f, y + 0.5f, Size, Size, Radius - borderWidth);
                        cov = Mathf.Clamp01(cov - inner);
                    }

                    var a = (byte)(cov * alpha * 255);
                    px[y * Size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(px);
            return MakeSprite(tex, Border4);
        }

        static Sprite BuildPanel()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.name = "UiPanel";
            var px = new Color32[Size * Size];

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var cov = RoundedCoverage(x + 0.5f, y + 0.5f, Size, Size, Radius);

                    // 顶部略亮、底部略暗，做出玻璃质感
                    var t = y / (float)Size;
                    var shade = Mathf.Lerp(0.82f, 1.06f, t);

                    var a = (byte)(cov * 255);
                    var v = (byte)(Mathf.Clamp01(shade) * 255);
                    px[y * Size + x] = new Color32(v, v, v, a);
                }
            }

            tex.SetPixels32(px);
            return MakeSprite(tex, Border4);
        }

        static Sprite BuildButton()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.name = "UiButton";
            var px = new Color32[Size * Size];

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    var cov = RoundedCoverage(x + 0.5f, y + 0.5f, Size, Size, Radius - 2);

                    var t = y / (float)Size;
                    // 上亮下暗，更有按键盘感
                    var shade = Mathf.Lerp(0.72f, 1.12f, t);

                    var a = (byte)(cov * 255);
                    var v = (byte)(Mathf.Clamp01(shade) * 255);
                    px[y * Size + x] = new Color32(v, v, v, a);
                }
            }

            tex.SetPixels32(px);
            return MakeSprite(tex, Border4);
        }

        /// <summary>
        /// 柔和外发光。
        /// 关键：只在"贴着边缘的一圈"有透明度，中心必须完全透明，
        /// 否则九宫格拉伸时会把中心也填满，出现矩形色块。
        /// </summary>
        static Sprite BuildGlow()
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.name = "UiGlow";
            var px = new Color32[Size * Size];

            const float fadeWidth = 11f;   // 光晕向内衰减的宽度（像素）

            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    // 到圆角矩形边缘的有符号距离（负数在内部）
                    var d = SignedDistance(x + 0.5f, y + 0.5f, Size, Size, Radius);

                    float a;
                    if (d > 1f)
                    {
                        // 完全在形状外：不画
                        a = 0f;
                    }
                    else
                    {
                        // 从边缘向内 fadeWidth 像素内逐渐消失
                        var depth = -d;                        // 进入内部的深度
                        a = Mathf.Clamp01(1f - depth / fadeWidth);
                        a = a * a;                             // 平方衰减，更柔和
                    }

                    px[y * Size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }

            tex.SetPixels32(px);
            return MakeSprite(tex, Border4);
        }

        /// <summary>
        /// 柔和径向光晕（不是九宫格，直接拉伸）。
        /// 从中心向外的椭圆衰减，用在面板背后作为氛围光。
        /// </summary>
        static Sprite BuildRadialGlow()
        {
            const int s = 128;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.name = "UiRadialGlow";
            var px = new Color32[s * s];
            var c = (s - 1) * 0.5f;

            for (var y = 0; y < s; y++)
            {
                for (var x = 0; x < s; x++)
                {
                    var dx = (x - c) / c;
                    var dy = (y - c) / c;
                    var d = Mathf.Sqrt(dx * dx + dy * dy);

                    // 中心 1 → 边缘 0，四次方衰减更柔和
                    var a = Mathf.Clamp01(1f - d);
                    a = a * a * a;

                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }

            tex.SetPixels32(px);
            return MakeSprite(tex, Vector4.zero);   // 无九宫格，整体拉伸
        }

        static Sprite radialGlow;

        /// <summary>径向柔光。</summary>
        public static Sprite RadialGlow
        {
            get
            {
                if (radialGlow == null) radialGlow = BuildRadialGlow();
                return radialGlow;
            }
        }

        /// <summary>圆角矩形的有符号距离场（负数在内部）。</summary>
        static float SignedDistance(float x, float y, float w, float h, float r)
        {
            var cx = w * 0.5f;
            var cy = h * 0.5f;

            var dx = Mathf.Abs(x - cx) - (cx - r);
            var dy = Mathf.Abs(y - cy) - (cy - r);

            var outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude;
            var inside = Mathf.Min(Mathf.Max(dx, dy), 0f);
            return outside + inside - r;
        }

        static Sprite BuildCircle()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.name = "UiCircle";
            var px = new Color32[s * s];
            var c = s * 0.5f;

            for (var y = 0; y < s; y++)
            {
                for (var x = 0; x < s; x++)
                {
                    var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c));
                    var cov = Mathf.Clamp01(c - 0.5f - d);
                    px[y * s + x] = new Color32(255, 255, 255, (byte)(cov * 255));
                }
            }

            tex.SetPixels32(px);
            return MakeSprite(tex, Vector4.zero);
        }

        static Sprite BuildGradient()
        {
            const int w = 8, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "UiGradient";
            var px = new Color32[w * h];

            for (var y = 0; y < h; y++)
            {
                var t = y / (float)(h - 1);
                var v = (byte)(Mathf.Lerp(70f, 255f, t));
                for (var x = 0; x < w; x++)
                    px[y * w + x] = new Color32(v, v, v, 255);
            }

            tex.SetPixels32(px);
            return MakeSprite(tex, Vector4.zero);
        }
    }
}
