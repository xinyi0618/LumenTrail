using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 五关的视觉主题。每关一套独立的天空、地形/装饰染色和 HUD 强调色，
    /// 让「苔径 / 风廊 / 高塔 / 裂缝 / 熔心」从背景到界面都有明显区别。
    /// 只提供颜色与文字，不改动碰撞、数值或任何玩法逻辑。
    /// </summary>
    public static class LevelVisuals
    {
        public const int Count = 5;

        static int Idx(int i) { return Mathf.Clamp(i, 0, Count - 1); }

        // ---------------------------------------------------------------- 文字
        static readonly string[] MoodNames =
        {
            "萤火苔径 · 青绿晨雾",
            "暮霞风廊 · 赤金长风",
            "星河高塔 · 紫蓝夜空",
            "极光裂缝 · 冰青幻境",
            "赤焰熔心 · 暗红火域"
        };

        static readonly string[] IntroLines =
        {
            "萤火引路，沿青苔小径走向灯楼",
            "暮霞漫天，借长风越过层层台阶",
            "星河在头顶，拾级而上点亮塔灯",
            "极光撕开裂隙，一闪而过不留痕",
            "赤焰吞没归途，在熔心守住那点光"
        };

        public static string MoodName(int levelIndex) { return MoodNames[Idx(levelIndex)]; }
        public static string MoodBadge(int levelIndex) { return MoodNames[Idx(levelIndex)].Split('·')[0].Trim(); }
        public static string IntroLine(int levelIndex) { return IntroLines[Idx(levelIndex)]; }

        // ---------------------------------------------------------------- 天空
        public static Color SkyTop(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.015f, 0.095f, 0.085f);   // 苔径：深青绿
                case 1: return new Color(0.120f, 0.035f, 0.170f);   // 风廊：紫暮
                case 2: return new Color(0.015f, 0.020f, 0.090f);   // 高塔：深空蓝
                case 3: return new Color(0.005f, 0.075f, 0.120f);   // 裂缝：极夜青
                default: return new Color(0.070f, 0.008f, 0.015f);  // 熔心：暗红
            }
        }

        public static Color SkyBottom(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.075f, 0.300f, 0.230f);
                case 1: return new Color(0.580f, 0.210f, 0.180f);
                case 2: return new Color(0.055f, 0.075f, 0.260f);
                case 3: return new Color(0.020f, 0.300f, 0.340f);
                default: return new Color(0.300f, 0.055f, 0.035f);
            }
        }

        public static Color SkyNebula(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.18f, 0.65f, 0.45f);
                case 1: return new Color(1.00f, 0.50f, 0.28f);
                case 2: return new Color(0.30f, 0.36f, 0.95f);
                case 3: return new Color(0.12f, 1.00f, 0.82f);
                default: return new Color(1.00f, 0.22f, 0.08f);
            }
        }

        public static Color CameraBg(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.025f, 0.12f, 0.10f);
                case 1: return new Color(0.12f, 0.04f, 0.13f);
                case 2: return new Color(0.025f, 0.03f, 0.12f);
                case 3: return new Color(0.015f, 0.10f, 0.14f);
                default: return new Color(0.10f, 0.015f, 0.02f);
            }
        }

        public static float NebulaAmount(int i)
        {
            switch (Idx(i)) { case 0: return 0.46f; case 1: return 0.56f; case 2: return 0.38f; case 3: return 0.68f; default: return 0.60f; }
        }

        public static float StarAmount(int i)
        {
            switch (Idx(i)) { case 0: return 0.30f; case 1: return 0.24f; case 2: return 0.95f; case 3: return 0.35f; default: return 0.10f; }
        }

        public static float TwinkleSpeed(int i)
        {
            switch (Idx(i)) { case 0: return 1.3f; case 1: return 1.0f; case 2: return 1.6f; case 3: return 2.1f; default: return 1.2f; }
        }

        // ---------------------------------------------------------------- 云层 / 环境染色
        public static Color CloudFar(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.55f, 1.00f, 0.78f, 0.18f);
                case 1: return new Color(1.00f, 0.64f, 0.48f, 0.20f);
                case 2: return new Color(0.55f, 0.66f, 1.00f, 0.18f);
                case 3: return new Color(0.45f, 1.00f, 0.90f, 0.16f);
                default: return new Color(0.80f, 0.26f, 0.16f, 0.15f);
            }
        }

        public static Color CloudNear(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.72f, 1.00f, 0.85f, 0.24f);
                case 1: return new Color(1.00f, 0.78f, 0.55f, 0.27f);
                case 2: return new Color(0.70f, 0.80f, 1.00f, 0.24f);
                case 3: return new Color(0.55f, 1.00f, 0.95f, 0.23f);
                default: return new Color(1.00f, 0.40f, 0.22f, 0.22f);
            }
        }

        /// <summary>地形 / 平台 / 植物石材的乘法染色。苔径保持自然绿色，其余四关明显换季换地貌。</summary>
        public static Color TerrainTint(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.90f, 1.00f, 0.88f);
                case 1: return new Color(1.00f, 0.78f, 0.64f);   // 赤金 / 秋色
                case 2: return new Color(0.68f, 0.78f, 1.00f);   // 冷蓝月夜
                case 3: return new Color(0.55f, 0.94f, 1.00f);   // 冰青
                default: return new Color(1.00f, 0.55f, 0.42f);  // 焦红
            }
        }

        // ---------------------------------------------------------------- HUD 主题色
        public static Color Accent(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.55f, 1.00f, 0.78f);   // 萤光薄荷
                case 1: return new Color(1.00f, 0.62f, 0.42f);   // 赤霞橙
                case 2: return new Color(0.72f, 0.78f, 1.00f);   // 星辉淡紫蓝
                case 3: return new Color(0.36f, 1.00f, 0.88f);   // 极光青
                default: return new Color(1.00f, 0.56f, 0.28f);  // 熔火橙
            }
        }

        public static Color AccentSoft(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.84f, 1.00f, 0.88f);
                case 1: return new Color(1.00f, 0.84f, 0.68f);
                case 2: return new Color(0.86f, 0.89f, 1.00f);
                case 3: return new Color(0.78f, 1.00f, 0.95f);
                default: return new Color(1.00f, 0.80f, 0.55f);
            }
        }

        public static Color PanelBg(int i)
        {
            switch (Idx(i))
            {
                case 0: return new Color(0.035f, 0.11f, 0.095f, 0.90f);
                case 1: return new Color(0.105f, 0.045f, 0.075f, 0.90f);
                case 2: return new Color(0.045f, 0.050f, 0.15f, 0.90f);
                case 3: return new Color(0.030f, 0.075f, 0.115f, 0.90f);
                default: return new Color(0.115f, 0.035f, 0.028f, 0.91f);
            }
        }

        public static Color PanelDeep(int i)
        {
            var c = PanelBg(i); c.a = 0.97f; return c;
        }

        public static Color Tint(Color c, Color accent, float alpha = -1f)
        {
            return new Color(accent.r, accent.g, accent.b, alpha < 0f ? c.a : alpha);
        }
    }
}
