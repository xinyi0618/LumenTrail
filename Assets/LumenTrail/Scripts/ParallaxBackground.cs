using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 五关各自的专属天空/远景舞台。每关不是同一套云换色，而是独立构图、独立 handmade 像素素材和独立动态：
    /// L1苔径=巨型树冠+薄雾+萤火；L2风廊=落日+长尾风云+飞鸟+风筝+风车；L3高塔=月牙+星座+钟塔群+流星；
    /// L4裂缝=极光帘+冰晶/裂缝/雪；L5熔心=火山+熔岩+火山灰云+上升余烬。纯视觉，不影响碰撞/玩法。
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class ParallaxBackground : MonoBehaviour
    {
        [Tooltip("关卡下标 0..4：选择这一关独有的天空/远景主题")]
        public int levelIndex;

        enum Motion { Sway, WrapX, Rise, Snow }
        class SkyItem
        {
            public Transform tr; public SpriteRenderer sr; public Vector3 home; public float phase;
            public Motion motion; public float vx, vy; public float swayX, swayY, swaySpeed;
            public float rot, rotAmp, spin, baseScale, pulseAmp, pulseSpeed, alpha, alphaAmp, alphaSpeed;
            public float rangeX = 34f, rangeY = 13f; public bool flip;
        }

        Camera cam; Transform root; System.Random rng; readonly List<SkyItem> items = new List<SkyItem>();

        void Start()
        {
            cam = GetComponent<Camera>();
            if (cam == null || !cam.orthographic) { enabled = false; return; }
            rng = new System.Random(7301 + Mathf.Clamp(levelIndex, 0, 4) * 193);
            root = new GameObject("ThemeSky_L" + (levelIndex + 1)).transform;
            root.SetParent(cam.transform, false);
            root.localPosition = new Vector3(0f, 0f, 15f);
            switch (Mathf.Clamp(levelIndex, 0, 4))
            {
                case 0: BuildMoss(); break;
                case 1: BuildWind(); break;
                case 2: BuildTower(); break;
                case 3: BuildRift(); break;
                default: BuildEmber(); break;
            }
        }

        float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

        SkyItem Add(string key, float x, float y, float scale, int order, Color color, float rot = 0f, Motion motion = Motion.Sway,
            float vx = 0f, float vy = 0f, float swayX = 0f, float swayY = 0f, float swaySpeed = 1f, float rotAmp = 0f, float spin = 0f,
            float pulseAmp = 0f, float alphaAmp = 0f, float rangeX = 34f, float rangeY = 13f, bool flip = false)
        {
            var sp = Art.Get(key); if (sp == null) return null;
            var go = new GameObject("Sky_" + key); go.transform.SetParent(root, false);
            var it = new SkyItem { tr = go.transform, home = new Vector3(x, y, 0f), phase = R(0f, Mathf.PI * 2f), motion = motion,
                vx = vx, vy = vy, swayX = swayX, swayY = swayY, swaySpeed = swaySpeed, rot = rot, rotAmp = rotAmp, spin = spin,
                baseScale = scale, pulseAmp = pulseAmp, pulseSpeed = R(0.7f, 1.7f), alpha = color.a, alphaAmp = alphaAmp, alphaSpeed = R(0.65f, 1.45f),
                rangeX = rangeX, rangeY = rangeY, flip = flip };
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.color = color; sr.sortingOrder = order; it.sr = sr;
            go.transform.localPosition = it.home; go.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
            go.transform.localScale = new Vector3(flip ? -scale : scale, scale, 1f);
            items.Add(it); return it;
        }

        // ============================================================ L1 苔径 · 萤光下的古林雾径
        void BuildMoss()
        {
            // 五棵遮天的巨树剪影（每棵位置和大小不同，构成古林纵深）
            float[] tx = { -12.6f, -7.3f, 1.1f, 7.8f, 12.4f }; float[] ts = { 4.1f, 3.3f, 4.5f, 3.5f, 4.0f };
            for (var i = 0; i < tx.Length; i++)
                Add(i % 2 == 0 ? "tree_0" : "tree_1", tx[i], -3.35f + 1.25f * ts[i], ts[i], -958 - i, new Color(0.28f, 0.52f, 0.55f, i % 2 == 0 ? 0.52f : 0.40f), i % 2 == 0 ? -2f : 2f, Motion.Sway, swayX: 0.10f, swayY: 0.02f, swaySpeed: 0.22f + i * 0.03f, flip: i == 1);
            // 专属树冠拱顶：左上/右上各一片，带悬垂藤蔓与花苞，随呼吸轻摆
            Add("sky_canopy_0", -7.0f, 6.25f, 3.15f, -941, new Color(1f, 1f, 1f, 0.88f), 2.5f, Motion.Sway, swayX: 0.14f, swayY: 0.08f, swaySpeed: 0.30f, rotAmp: 0.7f, alphaAmp: 0.025f);
            Add("sky_canopy_1", 8.3f, 6.55f, 2.95f, -940, new Color(1f, 1f, 1f, 0.86f), -2f, Motion.Sway, swayX: 0.12f, swayY: 0.07f, swaySpeed: 0.26f, rotAmp: 0.65f, alphaAmp: 0.025f);
            // 自己的雾气带（不是云）：五条明暗/宽度不同的横雾穿过林间
            for (var i = 0; i < 5; i++)
                Add("sky_mist_band", R(-16f, 16f), new[] { 4.9f, 2.7f, 0.9f, -0.8f, 3.7f }[i], 4.1f + i * 0.32f, -934, new Color(0.74f, 1f, 0.89f, i % 2 == 0 ? 0.30f : 0.23f), i % 2 == 0 ? 1.5f : -1.2f, Motion.WrapX, vx: 0.24f + i * 0.055f, swayY: 0.16f, swaySpeed: 0.55f, alphaAmp: 0.055f, rangeX: 38f);
            // 萤火与发光孢子：有的向上飘，有的横向游荡，共22只
            for (var i = 0; i < 22; i++)
            {
                bool gold = i % 4 == 0; var c = gold ? new Color(1f, 0.89f, 0.50f, 0.86f) : (i % 3 == 0 ? new Color(0.68f, 1f, 0.86f, 0.78f) : new Color(0.84f, 1f, 0.72f, 0.68f));
                if (i % 3 == 0) Add("sparkle", R(-15f, 15f), 1f, R(0.50f, 0.95f), -870, c, R(0f, 45f), Motion.Rise, vy: R(0.22f, 0.52f), swayX: R(0.20f, 0.55f), swaySpeed: R(0.45f, 0.9f), pulseAmp: 0.16f, alphaAmp: 0.24f, rangeY: 12.8f);
                else Add("sparkle", R(-15f, 15f), R(-2.4f, 6.2f), R(0.38f, 0.86f), -870, c, R(0f, 45f), Motion.Sway, swayX: R(0.35f, 0.85f), swayY: R(0.18f, 0.45f), swaySpeed: R(0.45f, 1.05f), pulseAmp: 0.14f, alphaAmp: 0.30f);
            }
        }

        // ============================================================ L2 风廊 · 赤金长风中的风车与纸鸢
        void BuildWind()
        {
            // 大落日：先放两层柔光晕，再放本体；不与其他关卡共享
            Add("sky_sun_disc", 4.8f, 1.7f, 3.7f, -958, new Color(1f, 0.59f, 0.43f, 0.19f), 0f, Motion.Sway, swayX: 0.10f, swaySpeed: 0.25f, pulseAmp: 0.025f, alphaAmp: 0.035f);
            Add("sky_sun_disc", 4.8f, 1.7f, 3.05f, -956, new Color(1f, 0.90f, 0.78f, 0.97f), 0f, Motion.Sway, swayX: 0.06f, swaySpeed: 0.25f, pulseAmp: 0.012f);
            // 风切云：被高空长风吹成扁长梭形，朝不同方向漂移（只属于风廊的云型）
            for (var i = 0; i < 9; i++)
            {
                bool warm = i % 3 != 1; var cc = warm ? new Color(1f, 0.76f, 0.64f, i % 2 == 0 ? 0.46f : 0.36f) : new Color(0.72f, 0.48f, 0.62f, 0.42f);
                Add(i % 2 == 0 ? "sky_windcloud_0" : "sky_windcloud_1", R(-17f, 17f), 1.7f + i * 0.56f, 2.3f + (i % 4) * 0.45f, -952 + i, cc, i % 2 == 0 ? -2f : 2.5f, Motion.WrapX, vx: 0.30f + (i % 4) * 0.078f, swayY: 0.13f, swaySpeed: 0.45f, rotAmp: 0.8f, alphaAmp: 0.035f, rangeX: 38f, flip: i % 3 == 1);
            }
            // 快速风痕：暖金色细弧线从右向后掠过
            for (var i = 0; i < 10; i++)
                Add("sky_windstreak", R(-17f, 17f), R(0.2f, 6.2f), R(1.8f, 3.1f), -945, i % 3 == 0 ? new Color(1f, 0.88f, 0.68f, 0.42f) : new Color(1f, 0.61f, 0.52f, 0.30f), R(-10f, -4f), Motion.WrapX, vx: R(0.85f, 1.65f), swayY: 0.12f, swaySpeed: 1.2f, alphaAmp: 0.10f, rangeX: 38f, flip: i % 2 == 0);
            // 远处风车剪影（画面左下和右中，两座一大一小）
            Add("sky_windmill", -10.4f, -1.0f, 2.6f, -950, new Color(1f, 0.84f, 0.77f, 0.72f), 0f, Motion.Sway, swayY: 0.02f, swaySpeed: 0.4f);
            Add("sky_windmill", 10.6f, -1.7f, 1.7f, -949, new Color(0.86f, 0.73f, 0.84f, 0.58f), 0f, Motion.Sway, swayY: 0.025f, swaySpeed: 0.35f, flip: true);
            // 高飞的两只纸鸢（一橙一青）和飘带
            Add("sky_kite_0", -1.0f, 4.45f, 1.9f, -862, new Color(1f, 0.95f, 0.88f, 1f), 6f, Motion.Sway, swayX: 0.62f, swayY: 0.34f, swaySpeed: 0.65f, rotAmp: 8f, pulseAmp: 0.03f);
            Add("sky_kite_0", -5.4f, 5.55f, 1.25f, -863, new Color(0.88f, 1f, 0.96f, 0.95f), -8f, Motion.Sway, swayX: 0.44f, swayY: 0.25f, swaySpeed: 0.82f, rotAmp: 10f, flip: true);
            // 归鸟：五只不同高度的小鸟逆风横穿
            for (var i = 0; i < 6; i++)
                Add("sky_bird", R(-16f, 16f), 3.4f + i * 0.45f, R(0.95f, 1.6f), -864, new Color(0.30f, 0.12f, 0.20f, 0.65f), R(-5f, 5f), Motion.WrapX, vx: -(0.46f + i * 0.065f), swayY: R(0.15f, 0.36f), swaySpeed: R(0.6f, 1.1f), alphaAmp: 0.08f, rangeX: 36f, flip: i % 2 == 0);
        }

        // ============================================================ L3 高塔 · 星月钟楼长夜
        void BuildTower()
        {
            // 巨大的月牙与冷光环：只属于高塔关
            Add("sky_moon", -7.4f, 4.35f, 2.55f, -955, new Color(1f, 0.98f, 0.95f, 0.98f), -8f, Motion.Sway, swayX: 0.12f, swayY: 0.08f, swaySpeed: 0.23f, alphaAmp: 0.035f, pulseAmp: 0.012f);
            // 两个不同的星图：带细线相连，缓慢明灭
            Add("sky_constellation_0", 2.8f, 5.25f, 2.05f, -950, new Color(0.78f, 0.88f, 1f, 0.82f), -6f, Motion.Sway, swayX: 0.08f, swayY: 0.06f, swaySpeed: 0.22f, alphaAmp: 0.15f, rangeX: 30f);
            Add("sky_constellation_1", -0.9f, 6.35f, 1.55f, -951, new Color(0.74f, 0.83f, 1f, 0.66f), 10f, Motion.Sway, swayX: 0.06f, swayY: 0.05f, swaySpeed: 0.26f, alphaAmp: 0.18f);
            // 远处悬浮的高塔/钟楼群：四座高低错落、有亮窗与钟面，是第三关独有的城市天际线
            Add("sky_tower_0", -11.1f, 1.15f, 2.1f, -939, new Color(0.72f, 0.78f, 1f, 0.80f), 0f, Motion.Sway, swayY: 0.035f, swaySpeed: 0.3f);
            Add("sky_tower_1", -6.9f, 1.5f, 2.0f, -938, new Color(0.82f, 0.84f, 1f, 0.78f), 0f, Motion.Sway, swayY: 0.045f, swaySpeed: 0.26f);
            Add("sky_tower_1", 4.5f, 1.1f, 2.35f, -939, new Color(0.72f, 0.80f, 1f, 0.72f), 0f, Motion.Sway, swayY: 0.05f, swaySpeed: 0.23f, flip: true);
            Add("sky_tower_0", 10.6f, 1.35f, 2.5f, -938, new Color(0.75f, 0.80f, 1f, 0.80f), 0f, Motion.Sway, swayY: 0.04f, swaySpeed: 0.27f, flip: true);
            // 细长波状夜云，只三缕、很薄；刻意与别人的大朵积云不同
            for (var i = 0; i < 5; i++)
                Add("sky_wisp", R(-16f, 16f), 2.0f + i * 0.98f, 3.0f + (i % 3) * 0.5f, -945, new Color(0.62f, 0.72f, 1f, i % 2 == 0 ? 0.24f : 0.17f), i % 2 == 0 ? 2f : -3f, Motion.WrapX, vx: 0.12f + i * 0.025f, swayY: 0.10f, swaySpeed: 0.5f, alphaAmp: 0.035f, rangeX: 38f);
            // 两颗不同时机的流星：从左下/右上斜掠
            Add("sky_shootingstar", -15f, 5.7f, 1.6f, -840, new Color(0.85f, 0.94f, 1f, 0.90f), -8f, Motion.WrapX, vx: 6.6f, swayY: 0.12f, swaySpeed: 0.8f, alphaAmp: 0.12f, rangeX: 36f);
            Add("sky_shootingstar", -4f, 6.55f, 1.15f, -841, new Color(0.84f, 0.91f, 1f, 0.72f), -7f, Motion.WrapX, vx: 5.4f, swayY: 0.10f, swaySpeed: 0.8f, alphaAmp: 0.10f, rangeX: 36f);
            // 会呼吸的亮星（不随机堆满，只在留白处点12颗，与渐变底上的细星区分大小层次）
            for (var i = 0; i < 12; i++)
            {
                float x = R(-14.5f, 14.5f), y = R(1.3f, 6.7f);
                if (System.Math.Abs(x + 7.4f) < 2.4f && System.Math.Abs(y - 4.35f) < 2.4f) x += 4.8f;
                Add("sparkle", x, y, R(0.42f, 0.82f), -860, i % 3 == 0 ? new Color(1f, 0.93f, 0.66f, 0.78f) : new Color(0.78f, 0.89f, 1f, 0.74f), 0f, Motion.Sway, swayX: 0.07f, swayY: 0.07f, swaySpeed: R(0.4f, 0.8f), pulseAmp: 0.20f, alphaAmp: 0.26f);
            }
        }

        // ============================================================ L4 裂缝 · 极光冰境与时空裂隙
        void BuildRift()
        {
            // 三层极光帘：两条弯绿紫、一条蓝粉，宽幅波浪 + 明暗流动；此关没有任何圆积云
            Add("sky_aurora_0", -1.6f, 4.35f, 3.25f, -955, new Color(1f, 1f, 1f, 0.82f), -5f, Motion.Sway, swayX: 0.42f, swayY: 0.32f, swaySpeed: 0.34f, rotAmp: 3.2f, alphaAmp: 0.13f, pulseAmp: 0.02f);
            Add("sky_aurora_1", 3.2f, 5.28f, 2.75f, -953, new Color(1f, 0.90f, 1f, 0.60f), -12f, Motion.Sway, swayX: 0.34f, swayY: 0.28f, swaySpeed: 0.27f, rotAmp: 2.8f, alphaAmp: 0.15f, flip: true);
            Add("sky_aurora_0", -6.3f, 2.82f, 2.35f, -952, new Color(0.76f, 0.95f, 1f, 0.48f), 9f, Motion.Sway, swayX: 0.38f, swayY: 0.22f, swaySpeed: 0.40f, rotAmp: 3.8f, alphaAmp: 0.14f);
            // 两层尖峭冰峰（第一层远、第二层近偏蓝），山脊与雪线都是像素锯齿轮廓
            Add("sky_icepeak_0", -1.0f, -1.40f, 3.25f, -939, new Color(0.77f, 0.93f, 1f, 0.72f), 0f, Motion.Sway, swayY: 0.02f, swaySpeed: 0.25f);
            Add("sky_icepeak_1", 8.1f, -1.95f, 2.7f, -936, new Color(0.72f, 0.88f, 1f, 0.62f), 0f, Motion.Sway, swayY: 0.017f, swaySpeed: 0.31f, flip: true);
            Add("sky_icepeak_0", -13.7f, -2.2f, 2.2f, -935, new Color(0.60f, 0.80f, 1f, 0.48f), 0f, Motion.Sway, swayY: 0.015f, swaySpeed: 0.29f, flip: true);
            // 时空裂缝：一条横贯画面的青紫折线裂隙，偶尔亮起；不与其它关共用任何元素
            Add("sky_rift", 0.6f, 3.75f, 2.5f, -928, new Color(0.76f, 0.98f, 1f, 0.68f), -16f, Motion.Sway, swayX: 0.14f, swayY: 0.11f, swaySpeed: 0.50f, alphaAmp: 0.20f, pulseAmp: 0.045f);
            // 悬浮的冰晶碎片：8枚不同朝向、缓慢自转，用专属冰晶素材
            for (var i = 0; i < 8; i++)
                Add(i % 2 == 0 ? "sky_crystal_0" : "sky_crystal_1", R(-14.5f, 14.5f), R(0.1f, 6.3f), R(0.85f, 1.55f), -865, new Color(0.81f, 0.97f, 1f, 0.74f), R(-25f, 25f), Motion.Sway, swayX: R(0.24f, 0.50f), swayY: R(0.22f, 0.48f), swaySpeed: R(0.35f, 0.62f), rotAmp: R(3f, 6f), spin: R(-5f, 5f), alphaAmp: 0.12f, flip: i % 3 == 0);
            // 细雪：28枚像素雪花斜向飘落，有大小与透明度层次，循环覆盖整个天空
            for (var i = 0; i < 28; i++)
                Add("sky_snow", R(-17f, 17f), R(0f, 13f), R(0.7f, 1.55f), -860, i % 4 == 0 ? new Color(1f, 1f, 0.92f, 0.73f) : new Color(0.78f, 0.97f, 1f, 0.55f), R(0f, 45f), Motion.Snow, vx: -R(0.22f, 0.62f), vy: R(0.46f, 0.98f), swayX: R(0.25f, 0.58f), swaySpeed: R(0.6f, 1.2f), alphaAmp: 0.17f);
        }

        // ============================================================ L5 熔心 · 赤焰火山与余烬风暴
        void BuildEmber()
        {
            // 火山本体：锥体、发光熔岩溪、飞溅熔岩与黑曜山脊都在同一幅专属像素画里
            Add("sky_volcano", -0.6f, 0.72f, 3.78f, -940, new Color(1f, 0.97f, 0.96f, 0.94f), 0f, Motion.Sway, swayX: 0.05f, swayY: 0.03f, swaySpeed: 0.26f, alphaAmp: 0.02f);
            // 火山口上方升起的巨型烟柱（三层暗烟叠加）
            Add("sky_ashcloud_0", 1.1f, 5.25f, 3.8f, -948, new Color(0.82f, 0.72f, 0.78f, 0.76f), -6f, Motion.Sway, swayX: 0.25f, swayY: 0.12f, swaySpeed: 0.28f, rotAmp: 1.8f, alphaAmp: 0.06f);
            Add("sky_ashcloud_1", 2.3f, 6.55f, 3.1f, -947, new Color(0.72f, 0.61f, 0.67f, 0.62f), 4f, Motion.Sway, swayX: 0.22f, swayY: 0.10f, swaySpeed: 0.24f, rotAmp: 1.4f, alphaAmp: 0.055f, flip: true);
            // 铺满天空的灰烬云（深紫黑云身、底缘带熔岩映亮的橙边；与其它关的蓝/桃色云完全不是一套）
            for (var i = 0; i < 8; i++)
                Add(i % 2 == 0 ? "sky_ashcloud_0" : "sky_ashcloud_1", R(-17f, 17f), 2.0f + i * 0.58f, 2.1f + (i % 4) * 0.33f, -955 + i, new Color(0.88f, 0.76f, 0.80f, 0.42f + (i % 3) * 0.06f), R(-4f, 4f), Motion.WrapX, vx: 0.13f + (i % 4) * 0.05f, swayY: 0.10f, swaySpeed: 0.38f, rotAmp: 0.9f, alphaAmp: 0.045f, rangeX: 38f, flip: i % 3 == 1);
            // 底部热浪/熔岩反光：用两片专属余烬/灰云贴图染成橙红，叠在低空火山脚
            for (var i = 0; i < 3; i++)
                Add("sky_windstreak", -8f + i * 8.2f, -2.1f + i * 0.22f, 3.4f, -931 + i, new Color(1f, 0.40f, 0.18f, 0.26f), i % 2 == 0 ? 2.4f : -2.4f, Motion.Sway, swayX: 0.6f, swayY: 0.12f, swaySpeed: 0.50f + i * 0.07f, alphaAmp: 0.07f);
            // 上升的岩浆余烬（28枚，从画面底部串到高空，有的亮黄有的橙红）
            for (var i = 0; i < 28; i++)
            {
                var c = i % 4 == 0 ? new Color(1f, 0.87f, 0.55f, 0.90f) : i % 3 == 0 ? new Color(1f, 0.52f, 0.30f, 0.78f) : new Color(1f, 0.69f, 0.34f, 0.72f);
                Add("sky_ember", R(-14.5f, 14.5f), R(0f, 12.8f), R(0.75f, 1.8f), -858, c, R(-20f, 20f), Motion.Rise, vy: R(0.48f, 1.42f), swayX: R(0.18f, 0.65f), swaySpeed: R(0.7f, 1.5f), alphaAmp: R(0.13f, 0.28f), pulseAmp: 0.13f, rangeY: 12.8f);
            }
            // 少量贴近火山的亮黄色余烬，强调岩浆喷口方向
            for (var i = 0; i < 8; i++)
                Add("sky_ember", R(-3.4f, 4.0f), R(0.4f, 8.2f), R(0.8f, 1.35f), -859, new Color(1f, 0.88f, 0.50f, 0.86f), R(-20f, 20f), Motion.Rise, vy: R(0.75f, 1.55f), swayX: R(0.2f, 0.5f), swaySpeed: R(0.8f, 1.3f), alphaAmp: 0.22f, rangeY: 12.8f);
        }

        void LateUpdate()
        {
            if (cam == null || root == null) return;
            // 适配超宽/稍窄屏幕：以16:9为基准向左右铺开，不改变垂直构图。
            root.localScale = new Vector3(cam.aspect / (16f / 9f), 1f, 1f);
            float t = Time.time;
            for (var i = 0; i < items.Count; i++)
            {
                var it = items[i]; if (it == null || it.tr == null) continue; var p = it.home;
                switch (it.motion)
                {
                    case Motion.WrapX:
                        p.x = Mathf.Repeat(it.home.x + it.vx * t + it.rangeX * 0.5f, it.rangeX) - it.rangeX * 0.5f;
                        p.y += Mathf.Sin(t * it.swaySpeed + it.phase) * it.swayY; break;
                    case Motion.Rise:
                        p.x += Mathf.Sin(t * it.swaySpeed + it.phase) * it.swayX;
                        p.y = -4.1f + Mathf.Repeat(it.home.y + it.vy * t, it.rangeY); break;
                    case Motion.Snow:
                        p.x = Mathf.Repeat(it.home.x + it.vx * t + it.rangeX * 0.5f, it.rangeX) - it.rangeX * 0.5f;
                        p.y = 8.4f - Mathf.Repeat(it.home.y + it.vy * t, it.rangeY); break;
                    default:
                        p.x += Mathf.Sin(t * it.swaySpeed + it.phase) * it.swayX;
                        p.y += Mathf.Sin(t * it.swaySpeed * 0.83f + it.phase + 1.1f) * it.swayY; break;
                }
                it.tr.localPosition = p;
                it.tr.localRotation = Quaternion.Euler(0f, 0f, it.rot + Mathf.Sin(t * it.swaySpeed + it.phase) * it.rotAmp + it.spin * t);
                float sc = it.baseScale * (1f + Mathf.Sin(t * it.pulseSpeed + it.phase) * it.pulseAmp); it.tr.localScale = new Vector3(it.flip ? -sc : sc, sc, 1f);
                if (it.alphaAmp > 0f && it.sr != null) { var c = it.sr.color; c.a = Mathf.Clamp01(it.alpha + Mathf.Sin(t * it.alphaSpeed + it.phase) * it.alphaAmp); it.sr.color = c; }
            }
        }
    }
}
