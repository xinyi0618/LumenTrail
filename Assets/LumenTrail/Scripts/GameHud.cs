using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace LumenTrail
{
    /// <summary>
    /// 游戏内 HUD（UGUI 版）：生命、光屑、灯芯、冲刺冷却、钥匙、计时、提示、
    /// 暂停菜单、结算界面。按 1920×1080 设计。
    /// </summary>
    public class GameHud : MonoBehaviour
    {
        public static GameHud Instance { get; private set; }

        Canvas canvas;
        RectTransform root;

        // 左上状态
        readonly List<Image> hearts = new List<Image>();
        readonly List<RectTransform> heartRects = new List<RectTransform>();
        Text dustText;
        Image dustIcon;
        readonly List<Image> wicks = new List<Image>();
        Image dashFill;
        Image keyIcon;

        // 右上
        Text levelText;
        Text timeText;

        // 第五关：熔岩位置提示（常驻，跑动时看不到熔岩也能知道它在哪）
        GameObject lavaBox;
        Text lavaText;
        Image lavaFill;
        RisingLava lavaHud;
        bool lavaSearched;

        // 道具状态（画面左下）
        Text pickupText;

        // 中央
        Text toastText;
        CanvasGroup toastBgGroup;
        float toastTimer;

        // 开场
        CanvasGroup introGroup;
        Text introTitle;
        Text introSub;
        float introTimer;

        // 暂停
        GameObject pausePanel;
        // 复活卡选择弹框（仅单人致命伤且持有复活卡）
        GameObject revivePanel;
        Text reviveCountText;
        Text reviveUseLabel;

        // 结算
        GameObject endPanel;
        Text endTitle;
        Text endGrade;
        Text endStats;
        Text endHint;
        Image gradeGlowImg;

        // 操作提示
        Text controlsText;
        CharacterGuideHud characterGuide;

        // 每关一套 HUD 主题（和背景 / 地形 / 开场字幕同一套配色）
        int themeIndex;
        Color themeAccent;
        Color themeSoft;

        void Awake()
        {
            Instance = this;
            themeIndex = GameManager.Instance != null ? GameManager.Instance.levelIndex : 0;
            themeAccent = LevelVisuals.Accent(themeIndex);
            themeSoft = LevelVisuals.AccentSoft(themeIndex);
            Build();
            ApplyLevelHudTheme();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        // ============================================================ 构建

        void Build()
        {
            canvas = UiKit.CreateCanvas("HudCanvas", 100);
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;

            BuildTopLeft();
            BuildTopRight();
            BuildLavaHud();
            BuildCenter();
            BuildControls();
            BuildPause();
            BuildRevivePrompt();
            BuildEnd();
            // 局内角色详情框：小卡片常驻左下；鼠标悬停展开完整技能/招牌 Buff（不改角色数值）。
            characterGuide = gameObject.AddComponent<CharacterGuideHud>();
            characterGuide.Build(root, 24f, 72f, 440f);
        }

        Image HudImage(string path)
        {
            var t = root.Find(path);
            return t != null ? t.GetComponent<Image>() : null;
        }

        Text HudText(string path)
        {
            var t = root.Find(path);
            return t != null ? t.GetComponent<Text>() : null;
        }

        static Color Alpha(Color c, float a) { c.a = a; return c; }

        /// <summary>
        /// 把同一套关卡主题色铺到 HUD 各处：
        /// 苔径薄荷绿 / 风廊赤霞橙 / 高塔星蓝紫 / 裂缝极光青 / 熔心熔火橙。
        /// 只改 Image / Text 颜色，不改布局、字号、交互。
        /// </summary>
        void ApplyLevelHudTheme()
        {
            var accent = themeAccent;
            var soft = themeSoft;
            var panel = LevelVisuals.PanelBg(themeIndex);
            var deep = LevelVisuals.PanelDeep(themeIndex);
            var slot = new Color(accent.r * 0.16f, accent.g * 0.16f, accent.b * 0.16f, 1f);
            var ink = Color.Lerp(Color.white, soft, 0.55f);
            ink.a = 1f;

            // ---- 左上状态栏
            var im = HudImage("StatusBar"); if (im != null) im.color = panel;
            im = HudImage("StatusBar/Glow"); if (im != null) im.color = Alpha(accent, 0.14f);
            im = HudImage("StatusBar/Stroke"); if (im != null) im.color = Alpha(accent, 0.44f);
            im = HudImage("StatusBar/TopLine"); if (im != null) im.color = Alpha(soft, 0.30f);
            var tx = HudText("StatusBar/DustText"); if (tx != null) tx.color = soft;
            tx = HudText("StatusBar/DashLabel"); if (tx != null) tx.color = soft;
            im = HudImage("StatusBar/DashBg"); if (im != null) im.color = slot;
            im = HudImage("StatusBar/DashBg/Stroke"); if (im != null) im.color = Alpha(accent, 0.36f);
            im = HudImage("StatusBar/DashBg/Fill"); if (im != null) im.color = accent;

            // ---- 右上关卡 / 计时 / 进度
            im = HudImage("TopRight"); if (im != null) im.color = panel;
            im = HudImage("TopRight/Glow"); if (im != null) im.color = Alpha(accent, 0.13f);
            im = HudImage("TopRight/Stroke"); if (im != null) im.color = Alpha(accent, 0.38f);
            im = HudImage("TopRight/TopLine"); if (im != null) im.color = Alpha(soft, 0.32f);
            tx = HudText("TopRight/Level"); if (tx != null) tx.color = accent;
            tx = HudText("TopRight/Time"); if (tx != null) tx.color = ink;
            tx = HudText("TopRight/ProgLabel"); if (tx != null) tx.color = soft;
            im = HudImage("TopRight/ProgBg"); if (im != null) im.color = slot;
            im = HudImage("TopRight/ProgBg/Stroke"); if (im != null) im.color = Alpha(accent, 0.38f);
            im = HudImage("TopRight/ProgBg/Fill"); if (im != null) im.color = accent;

            im = HudImage("GoalBg"); if (im != null) im.color = Alpha(panel, 0.74f);
            tx = HudText("GoalBg/GoalText"); if (tx != null) tx.color = soft;

            // ---- 中央提示 / 开场字幕
            im = HudImage("ToastBg"); if (im != null) im.color = Alpha(panel, 0.82f);
            im = HudImage("Intro/Glow"); if (im != null) im.color = Alpha(accent, 0.20f);
            tx = HudText("Intro/Title"); if (tx != null) tx.color = accent;
            tx = HudText("Intro/Sub"); if (tx != null) tx.color = soft;
            var titleOutline = root.Find("Intro/Title").GetComponent<Outline>();
            if (titleOutline != null)
                titleOutline.effectColor = new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 0.92f);

            // ---- 底部操作提示
            im = HudImage("ControlsBg"); if (im != null) im.color = Alpha(panel, 0.86f);
            im = HudImage("ControlsBg/Stroke"); if (im != null) im.color = Alpha(accent, 0.28f);
            tx = HudText("Controls"); if (tx != null) tx.color = soft;

            // ---- 暂停 / 结算面板
            im = HudImage("Pause/Box"); if (im != null) im.color = deep;
            im = HudImage("Pause/Box/Glow"); if (im != null) im.color = Alpha(accent, 0.17f);
            im = HudImage("Pause/Box/Stroke"); if (im != null) im.color = Alpha(accent, 0.52f);
            tx = HudText("Pause/Box/T"); if (tx != null) tx.color = accent;
            im = HudImage("Pause/Box/Divider"); if (im != null) im.color = Alpha(accent, 0.28f);
            tx = HudText("Pause/Box/Hint"); if (tx != null) tx.color = Alpha(soft, 0.78f);

            im = HudImage("End/Box"); if (im != null) im.color = deep;
            im = HudImage("End/Box/Glow"); if (im != null) im.color = Alpha(accent, 0.17f);
            im = HudImage("End/Box/Stroke"); if (im != null) im.color = Alpha(accent, 0.56f);
            tx = HudText("End/Box/Title"); if (tx != null) tx.color = accent;
            tx = HudText("End/Box/Grade"); if (tx != null) tx.color = accent;
            tx = HudText("End/Box/Hint"); if (tx != null) tx.color = soft;
            tx = HudText("End/Box/Stats"); if (tx != null) tx.color = ink;
            im = HudImage("End/Box/GradeGlow"); if (im != null) im.color = Alpha(accent, 0.20f);
            var gradeOutline = root.Find("End/Box/Grade").GetComponent<Outline>();
            if (gradeOutline != null)
                gradeOutline.effectColor = new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 0.92f);
        }

        void BuildTopLeft()
        {
            // ---- 半透明底板（圆角 + 描边 + 顶部高光）
            // 高度 228：最下面的钥匙槽底边在 -180-38 = -218，必须留够，否则会溢出面板
            var bar = UiKit.Rect(root, "StatusBar");
            UiKit.Place(bar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -26f), new Vector2(290f, 228f));

            // 外发光
            var barGlow = UiKit.Rect(bar, "Glow");
            UiKit.Stretch(barGlow, -40, -30, -40, -30);
            var bgi = barGlow.gameObject.AddComponent<Image>();
            bgi.sprite = UiSkins.RadialGlow;
            bgi.type = Image.Type.Simple;
            bgi.color = new Color(0.35f, 0.55f, 1f, 0.13f);
            bgi.raycastTarget = false;

            // 主体（alpha 0.88：压过关卡边界石墙 / 明亮背景时仍能看清里面的数字）
            var bg = UiKit.Image(bar, new Color(0.05f, 0.07f, 0.14f, 0.88f));
            bg.sprite = UiSkins.RoundedPanel;
            bg.raycastTarget = false;

            // 描边
            var barStroke = UiKit.Rect(bar, "Stroke");
            UiKit.Stretch(barStroke);
            var bsImg = barStroke.gameObject.AddComponent<Image>();
            bsImg.sprite = UiSkins.RoundedOutline;
            bsImg.type = Image.Type.Sliced;
            bsImg.color = new Color(0.35f, 0.55f, 0.9f, 0.42f);
            bsImg.raycastTarget = false;

            // 顶部一条高光
            var topLine = UiKit.Rect(bar, "TopLine");
            topLine.anchorMin = new Vector2(0.06f, 1f);
            topLine.anchorMax = new Vector2(0.94f, 1f);
            topLine.pivot = new Vector2(0.5f, 1f);
            topLine.anchoredPosition = new Vector2(0f, -1f);
            topLine.sizeDelta = new Vector2(0f, 2f);
            var tlImg = topLine.gameObject.AddComponent<Image>();
            tlImg.sprite = UiSkins.RoundedSolid;
            tlImg.type = Image.Type.Sliced;
            tlImg.color = new Color(0.6f, 0.85f, 1f, 0.28f);
            tlImg.raycastTarget = false;

            // ---- 生命（准备 8 个图标：生命上限可被红心顶到 8 格）
            var heartSp = Art.Get("heart_on");
            for (var i = 0; i < 8; i++)
            {
                var rt = UiKit.Rect(bar, "Heart" + i);
                UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f + i * 46f, -16f), new Vector2(40f, 40f));

                Image img;
                if (heartSp != null) img = UiKit.SpriteImage(rt, heartSp);
                else img = UiKit.Image(rt, UiKit.Red);

                img.enabled = false;
                hearts.Add(img);
                heartRects.Add(rt);
            }

            // ---- 光屑
            var dIconRt = UiKit.Rect(bar, "DustIcon");
            UiKit.Place(dIconRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -70f), new Vector2(28f, 28f));
            var dSp = Art.Get("endless_dust_0"); if (dSp == null) dSp = Art.Get("dust_1");
            if (dSp != null) dustIcon = UiKit.SpriteImage(dIconRt, dSp);
            else dustIcon = UiKit.Image(dIconRt, UiKit.Gold);
            dustIcon.enabled = false;

            var dTextRt = UiKit.Rect(bar, "DustText");
            UiKit.Place(dTextRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -68f), new Vector2(240f, 30f));
            dustText = UiKit.Label(dTextRt, "", 24, UiKit.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(dustText, new Color(0f, 0f, 0f, 0.6f), 2f);

            // ---- 灯芯（用小圆底衬托）
            var wickSp = Art.Get("endless_light_0"); if (wickSp == null) wickSp = Art.Get("wick_0");
            for (var i = 0; i < 3; i++)
            {
                // 圆底
                var slot = UiKit.Rect(bar, "WickSlot" + i);
                UiKit.Place(slot, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(20f + i * 40f, -106f), new Vector2(36f, 36f));
                var slotImg = UiKit.Circle(slot, new Color(0.12f, 0.16f, 0.26f, 0.9f));

                var rt = UiKit.Rect(bar, "Wick" + i);
                UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(24f + i * 40f, -110f), new Vector2(28f, 28f));

                Image img;
                if (wickSp != null) img = UiKit.SpriteImage(rt, wickSp);
                else img = UiKit.Image(rt, UiKit.Gold);

                img.enabled = false;
                wicks.Add(img);
            }

            // ---- 冲刺条
            var dl = UiKit.Rect(bar, "DashLabel");
            UiKit.Place(dl, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -150f), new Vector2(60f, 26f));
            var dlText = UiKit.Label(dl, "冲刺", 17, new Color(0.72f, 0.82f, 0.95f), TextAnchor.MiddleLeft);
            UiKit.AddShadow(dlText, new Color(0f, 0f, 0f, 0.6f), 1.5f);

            var dBg = UiKit.Rect(bar, "DashBg");
            UiKit.Place(dBg, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(80f, -156f), new Vector2(150f, 18f));
            var dbgImg = UiKit.Image(dBg, new Color(0.10f, 0.13f, 0.20f, 1f));
            dbgImg.raycastTarget = false;

            // 内描边让槽看起来凹进去
            var dStroke = UiKit.Rect(dBg, "Stroke");
            UiKit.Stretch(dStroke);
            var dsImg = dStroke.gameObject.AddComponent<Image>();
            dsImg.sprite = UiSkins.RoundedOutline;
            dsImg.type = Image.Type.Sliced;
            dsImg.color = new Color(0.3f, 0.4f, 0.6f, 0.35f);
            dsImg.raycastTarget = false;

            var dFill = UiKit.Rect(dBg, "Fill");
            UiKit.Stretch(dFill, 2, 2, 2, 2);
            dashFill = UiKit.Image(dFill, new Color(0.45f, 0.75f, 1f, 1f));
            dashFill.type = UnityEngine.UI.Image.Type.Filled;
            dashFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            dashFill.fillAmount = 1f;

            // ---- 钥匙（带圆底）
            var kSlot = UiKit.Rect(bar, "KeySlot");
            UiKit.Place(kSlot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -180f), new Vector2(38f, 38f));
            var kSlotImg = UiKit.Circle(kSlot, new Color(0.14f, 0.12f, 0.08f, 0.9f));

            var kRt = UiKit.Rect(bar, "KeyIcon");
            UiKit.Place(kRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(25f, -185f), new Vector2(28f, 28f));
            var kSp = Art.Get("key");
            keyIcon = kSp != null ? UiKit.SpriteImage(kRt, kSp) : UiKit.Image(kRt, UiKit.Gold);
            keyIcon.enabled = false;
        }

        void BuildTopRight()
        {
            var rt = UiKit.Rect(root, "TopRight");
            UiKit.Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -26f), new Vector2(340f, 128f));

            // 柔光
            var glow = UiKit.Rect(rt, "Glow");
            UiKit.Stretch(glow, -40, -30, -40, -30);
            var gi = glow.gameObject.AddComponent<Image>();
            gi.sprite = UiSkins.RadialGlow;
            gi.type = Image.Type.Simple;
            gi.color = new Color(0.4f, 0.6f, 1f, 0.12f);
            gi.raycastTarget = false;

            // 主体（alpha 0.90：原来 0.78 在夜空背景下几乎看不出面板轮廓）
            var bg = UiKit.Image(rt, new Color(0.05f, 0.07f, 0.14f, 0.90f));
            bg.sprite = UiSkins.RoundedPanel;
            bg.raycastTarget = false;

            // 描边
            var stroke = UiKit.Rect(rt, "Stroke");
            UiKit.Stretch(stroke);
            var si = stroke.gameObject.AddComponent<Image>();
            si.sprite = UiSkins.RoundedOutline;
            si.type = Image.Type.Sliced;
            si.color = new Color(1f, 0.85f, 0.4f, 0.35f);
            si.raycastTarget = false;

            // 顶部高光线
            var topLine = UiKit.Rect(rt, "TopLine");
            topLine.anchorMin = new Vector2(0.06f, 1f);
            topLine.anchorMax = new Vector2(0.94f, 1f);
            topLine.pivot = new Vector2(0.5f, 1f);
            topLine.anchoredPosition = new Vector2(0f, -1f);
            topLine.sizeDelta = new Vector2(0f, 2f);
            var tlImg = topLine.gameObject.AddComponent<Image>();
            tlImg.sprite = UiSkins.RoundedSolid;
            tlImg.type = Image.Type.Sliced;
            tlImg.color = new Color(1f, 0.9f, 0.6f, 0.3f);
            tlImg.raycastTarget = false;

            // ---- 第 1 行：关卡名（只放关卡名，缺失提示另起一处，避免文字溢出重叠）
            var lvRt = UiKit.Rect(rt, "Level");
            UiKit.Place(lvRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -12f), new Vector2(300f, 34f));
            levelText = UiKit.Label(lvRt, "", 26, UiKit.Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            UiKit.AddShadow(levelText, new Color(0f, 0f, 0f, 0.75f), 2.5f);

            // ---- 第 2 行：计时
            var tRt = UiKit.Rect(rt, "Time");
            UiKit.Place(tRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -48f), new Vector2(300f, 28f));
            timeText = UiKit.Label(tRt, "", 22, new Color(0.82f, 0.88f, 0.98f), TextAnchor.MiddleRight);
            UiKit.AddShadow(timeText, new Color(0f, 0f, 0f, 0.6f), 2f);

            // ---- 第 3 行：关卡进度条
            var pLabel = UiKit.Rect(rt, "ProgLabel");
            UiKit.Place(pLabel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -88f), new Vector2(60f, 24f));
            var plText = UiKit.Label(pLabel, "进度", 17, new Color(0.72f, 0.82f, 0.95f), TextAnchor.MiddleLeft);
            UiKit.AddShadow(plText, new Color(0f, 0f, 0f, 0.6f), 1.5f);

            var pBg = UiKit.Rect(rt, "ProgBg");
            UiKit.Place(pBg, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(74f, -93f), new Vector2(244f, 14f));
            var pbgImg = UiKit.Image(pBg, new Color(0.18f, 0.23f, 0.34f, 1f));
            pbgImg.raycastTarget = false;

            var pStroke = UiKit.Rect(pBg, "Stroke");
            UiKit.Stretch(pStroke);
            var psImg = pStroke.gameObject.AddComponent<Image>();
            psImg.sprite = UiSkins.RoundedOutline;
            psImg.type = Image.Type.Sliced;
            psImg.color = new Color(0.3f, 0.4f, 0.6f, 0.35f);
            psImg.raycastTarget = false;

            var pFill = UiKit.Rect(pBg, "Fill");
            UiKit.Stretch(pFill, 2, 2, 2, 2);
            progressFill = UiKit.Image(pFill, UiKit.Gold, UiSkins.RoundedSolid);
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Horizontal;
            progressFill.fillAmount = 0f;

            // ---- 顶部居中：当前目标（还差什么 / 可以去灯塔了）
            var goalBg = UiKit.Rect(root, "GoalBg");
            UiKit.Place(goalBg, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(560f, 44f));
            var goalImg = goalBg.gameObject.AddComponent<Image>();
            goalImg.sprite = UiSkins.RoundedPanel;
            goalImg.type = Image.Type.Sliced;
            goalImg.color = new Color(0.04f, 0.06f, 0.12f, 0.7f);
            goalImg.raycastTarget = false;

            var goalRt = UiKit.Rect(goalBg, "GoalText");
            UiKit.Stretch(goalRt, 18, 0, 18, 0);
            goalText = UiKit.Label(goalRt, "", 20, new Color(0.92f, 0.95f, 1f), TextAnchor.MiddleCenter);
            UiKit.AddShadow(goalText, new Color(0f, 0f, 0f, 0.7f), 2f);

            // 道具状态：紧贴在状态栏下方（放在左下角会和底部操作提示栏重叠）
            // 宽度给足：五种道具同时生效时一行放得下，不会折行压住下面的合作提示
            var pkRt = UiKit.Rect(root, "PickupStatus");
            UiKit.Place(pkRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -264f), new Vector2(1300f, 30f));
            pickupBg = MakeHudBackplate(pkRt);
            pickupText = UiKit.Label(pkRt, "", 20, new Color(0.5f, 1f, 0.75f), TextAnchor.MiddleLeft);
            UiKit.AddShadow(pickupText, new Color(0f, 0f, 0f, 0.7f), 2f);

            // ---- 合作印记提示：同样紧贴状态栏下方
            var coopRt = UiKit.Rect(root, "CoopHint");
            UiKit.Place(coopRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -300f), new Vector2(1300f, 30f));
            coopBg = MakeHudBackplate(coopRt);
            coopText = UiKit.Label(coopRt, "", 18, new Color(1f, 0.88f, 0.55f), TextAnchor.MiddleLeft);
            UiKit.AddShadow(coopText, new Color(0f, 0f, 0f, 0.7f), 2f);
        }

        /// <summary>
        /// 第五关熔岩水位 / 距离提示：固定在右上角关卡面板下方。
        /// 镜头跟着玩家往上走时熔岩常常在屏幕下方之外，这条提示让玩家始终知道熔岩到哪里了。
        /// </summary>
        void BuildLavaHud()
        {
            var rt = UiKit.Rect(root, "LavaHud");
            UiKit.Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -162f), new Vector2(340f, 88f));
            var bg = UiKit.Image(rt, new Color(0.12f, 0.05f, 0.04f, 0.90f));
            bg.sprite = UiSkins.RoundedPanel;
            bg.raycastTarget = false;

            var stroke = UiKit.Rect(rt, "Stroke");
            UiKit.Stretch(stroke);
            var si = stroke.gameObject.AddComponent<Image>();
            si.sprite = UiSkins.RoundedOutline;
            si.type = Image.Type.Sliced;
            si.color = new Color(1f, 0.45f, 0.2f, 0.55f);
            si.raycastTarget = false;

            var titleRt = UiKit.Rect(rt, "LavaTitle");
            UiKit.Place(titleRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -8f), new Vector2(304f, 32f));
            lavaText = UiKit.Label(titleRt, "", 20, new Color(1f, 0.62f, 0.25f), TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(lavaText, new Color(0f, 0f, 0f, 0.75f), 2f);

            var barBg = UiKit.Rect(rt, "LavaBarBg");
            UiKit.Place(barBg, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 12f), new Vector2(304f, 12f));
            var barBgImg = UiKit.Image(barBg, new Color(0.22f, 0.14f, 0.1f, 1f));
            barBgImg.raycastTarget = false;

            var fill = UiKit.Rect(barBg, "Fill");
            UiKit.Stretch(fill, 2, 2, 2, 2);
            lavaFill = UiKit.Image(fill, new Color(1f, 0.48f, 0.14f, 1f), UiSkins.RoundedSolid);
            lavaFill.type = Image.Type.Filled;
            lavaFill.fillMethod = Image.FillMethod.Horizontal;
            lavaFill.fillAmount = 0f;
            lavaFill.raycastTarget = false;

            lavaBox = rt.gameObject;
            lavaBox.SetActive(false);
        }

        void RefreshLavaHud(GameManager gm)
        {
            if (lavaBox == null) return;

            if (!lavaSearched)
            {
                lavaSearched = true;
                lavaHud = FindObjectOfType<RisingLava>();
            }

            if (lavaHud == null || gm.hero == null || gm.IsLevelComplete || gm.IsGameOver)
            {
                if (lavaBox.activeSelf) lavaBox.SetActive(false);
                return;
            }
            if (!lavaBox.activeSelf) lavaBox.SetActive(true);

            var top = lavaHud.CurrentTopY;
            var heroCol = gm.hero.GetComponent<Collider2D>();
            var feet = heroCol != null ? heroCol.bounds.min.y : gm.hero.transform.position.y;
            var dist = feet - top;
            var stopped = top >= lavaHud.maxY - 0.01f;

            string txt;
            if (dist > 0.05f)
                txt = "熔岩距你 " + dist.ToString("0.0") + " 格" + (stopped ? "（已到顶）" : "");
            else
                txt = stopped ? "熔岩已到顶 · 已在脚下！" : "熔岩已到脚下！";

            var danger = dist <= 2f;
            if (lavaText != null)
            {
                lavaText.text = txt;
                if (danger)
                {
                    var pulse = 0.75f + Mathf.Sin(Time.unscaledTime * 10f) * 0.25f;
                    lavaText.color = new Color(1f, Mathf.Lerp(0.25f, 0.58f, pulse), 0.2f, 1f);
                }
                else lavaText.color = new Color(1f, 0.62f, 0.25f, 1f);
            }

            if (lavaFill != null)
            {
                var span = Mathf.Max(0.01f, lavaHud.maxY - lavaHud.startY);
                lavaFill.fillAmount = Mathf.Clamp01((top - lavaHud.startY) / span);
                lavaFill.color = danger ? new Color(1f, 0.25f, 0.15f, 1f) : new Color(1f, 0.48f, 0.14f, 1f);
            }
        }

        /// <summary>
        /// 给左上的道具状态行 / 合作提示加一块贴合文字宽度的深色半透明底板。
        /// 没有底板时这两行文字会直接压在关卡边界石墙 / 地形上，几乎读不清。
        /// 底板宽度每帧按 preferredWidth 更新，文字为空时自动隐藏。
        /// </summary>
        static Image MakeHudBackplate(RectTransform owner)
        {
            var rt = UiKit.Rect(owner, "Backplate");
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(-10f, 0f);
            rt.sizeDelta = new Vector2(100f, 30f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UiSkins.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.05f, 0.07f, 0.14f, 0.80f);
            img.raycastTarget = false;
            img.enabled = false;
            return img;
        }

        static void FitBackplate(Image plate, Text label)
        {
            if (plate == null || label == null) return;
            var has = !string.IsNullOrEmpty(label.text);
            plate.enabled = has;
            if (has)
            {
                var rt = plate.rectTransform;
                rt.sizeDelta = new Vector2(label.preferredWidth + 24f, 30f);
            }
        }

        Text coopText;
        Image pickupBg;
        Image coopBg;
        Text goalText;
        Image progressFill;

        void RefreshPickupStatus(GameManager gm)
        {
            if (pickupText == null) return;

            pickupText.text = BuildPickupStatus(gm, gm.hero);

            // 合作印记提示
            if (coopText != null)
            {
                if (CoopSeal.Instance == null)
                {
                    coopText.text = "";
                }
                else if (CoopSeal.Instance.unlocked)
                {
                    coopText.text = "✦ 合作印记已点亮";
                    coopText.color = new Color(0.55f, 1f, 0.72f);
                }
                else
                {
            coopText.text = "✦ 合作印记待点亮 · 找「协作星印」：" + CoopSeal.Instance.CurrentHint;
                    coopText.color = new Color(1f, 0.88f, 0.55f);
                }
            }

            FitBackplate(pickupBg, pickupText);
            FitBackplate(coopBg, coopText);
        }

        /// <summary>拼出左上角的道具状态文字（限时道具 + 冲刺水晶加成）。</summary>
        public static string BuildPickupStatus(GameManager gm, HeroController hero)
        {
            var parts = new List<string>();
            if (gm == null) return "";

            if (gm.HasShield)
                parts.Add("护盾 " + gm.ShieldRemaining.ToString("0.0") + "s");

            if (hero != null && hero.HasSignatureBuff)
                parts.Add("招牌·" + hero.SignatureBuffName + " " + hero.SignatureBuffRemaining.ToString("0.0") + "s");

            if (hero != null && hero.BonusJumpRemaining > 0f)
                parts.Add("跳跃鞋 +1（" + hero.BonusJumpRemaining.ToString("0.0") + "s）");

            if (gm.HasMagnet)
                parts.Add("磁铁 " + gm.MagnetRemaining.ToString("0.0") + "s");

            if (hero != null && hero.FeatherRemaining > 0f)
                parts.Add("轻羽 " + hero.FeatherRemaining.ToString("0.0") + "s");

            if (EnemyContact.SlowRemaining > 0f)
                parts.Add("缓时 " + EnemyContact.SlowRemaining.ToString("0.0") + "s");

            if (hero != null && hero.BonusAirDashes > 0)
                parts.Add("冲刺水晶 +" + hero.BonusAirDashes + "（本关）");

            return parts.Count > 0 ? string.Join("　", parts.ToArray()) : "";
        }

        /// <summary>自动化测试用：当前英雄的道具状态文字。</summary>
        public static string PickupStatusForTest(HeroController hero)
        {
            return BuildPickupStatus(GameManager.Instance, hero);
        }

        void BuildCenter()
        {
            // Toast：加一层圆角底衬，压在场景上也读得清
            var toastBg = UiKit.Rect(root, "ToastBg");
            UiKit.Place(toastBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(840f, 54f));
            toastBgGroup = toastBg.gameObject.AddComponent<CanvasGroup>();
            toastBgGroup.alpha = 0f;
            var tbImg = toastBg.gameObject.AddComponent<Image>();
            tbImg.sprite = UiSkins.RoundedPanel;
            tbImg.type = Image.Type.Sliced;
            tbImg.color = new Color(0.04f, 0.06f, 0.12f, 0.78f);
            tbImg.raycastTarget = false;

            var toastRt = UiKit.Rect(root, "Toast");
            UiKit.Place(toastRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 210f), new Vector2(800f, 48f));
            toastText = UiKit.Label(toastRt, "", 26, UiKit.GoldSoft, TextAnchor.MiddleCenter, FontStyle.Bold);
            toastText.color = new Color(1f, 1f, 1f, 0f);
            UiKit.AddShadow(toastText, new Color(0f, 0f, 0f, 0.85f), 3f);

            // 开场
            var intro = UiKit.Rect(root, "Intro");
            UiKit.Place(intro, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(1200f, 170f));
            introGroup = intro.gameObject.AddComponent<CanvasGroup>();

            // 开场柔光
            var iglow = UiKit.Rect(intro, "Glow");
            UiKit.Stretch(iglow, -100, -110, -100, -110);
            var igImg = iglow.gameObject.AddComponent<Image>();
            igImg.sprite = UiSkins.RadialGlow;
            igImg.type = Image.Type.Simple;
            igImg.color = new Color(0.4f, 0.6f, 1f, 0.18f);
            igImg.raycastTarget = false;

            var itRt = UiKit.Rect(intro, "Title");
            UiKit.Place(itRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1200f, 80f));
            introTitle = UiKit.Label(itRt, "", 62, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(introTitle, new Color(0f, 0f, 0f, 0.85f), 4f);
            UiKit.AddOutline(introTitle, new Color(0.28f, 0.17f, 0.02f, 0.9f), 2f);

            var isRt = UiKit.Rect(intro, "Sub");
            UiKit.Place(isRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(1200f, 40f));
            introSub = UiKit.Label(isRt, "照亮前路，抵达灯塔", 26, new Color(0.88f, 0.92f, 1f));
            UiKit.AddShadow(introSub, new Color(0f, 0f, 0f, 0.75f), 2.5f);
        }

        void BuildControls()
        {
            // 底部操作提示：加深底衬 + 提亮文字，避免压在场景上看不清
            var bgRt = UiKit.Rect(root, "ControlsBg");
            UiKit.Place(bgRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1060f, 44f));
            var cbg = bgRt.gameObject.AddComponent<Image>();
            cbg.sprite = UiSkins.RoundedPanel;
            cbg.type = Image.Type.Sliced;
            cbg.color = new Color(0.04f, 0.06f, 0.12f, 0.82f);
            cbg.raycastTarget = false;

            // 底衬描边
            var cst = UiKit.Rect(bgRt, "Stroke");
            UiKit.Stretch(cst);
            var csImg = cst.gameObject.AddComponent<Image>();
            csImg.sprite = UiSkins.RoundedOutline;
            csImg.type = Image.Type.Sliced;
            csImg.color = new Color(0.35f, 0.55f, 0.9f, 0.28f);
            csImg.raycastTarget = false;

            var rt = UiKit.Rect(root, "Controls");
            UiKit.Place(rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1740f, 30f));
            controlsText = UiKit.Label(rt, ControlsLine(), 17, new Color(0.86f, 0.92f, 1f, 1f));
            UiKit.AddShadow(controlsText, new Color(0f, 0f, 0f, 0.85f), 2f);
        }

        /// <summary>底部操作提示：跟随当前键位绑定。</summary>
        public static string ControlsLine()
        {
            return KeyBindings.PrimaryName(GameAction.MoveLeft) + " / " + KeyBindings.PrimaryName(GameAction.MoveRight) + " 移动　" +
                   KeyBindings.PrimaryName(GameAction.Jump) + " 跳跃　" +
                   KeyBindings.PrimaryName(GameAction.Dash) + " 冲刺　" +
                   KeyBindings.PrimaryName(GameAction.Crouch) + " 蹲伏　" +
                   KeyBindings.PrimaryName(GameAction.Slide) + " 滑铲　" +
                   KeyBindings.PrimaryName(GameAction.Signature) + " 招牌动作　贴墙跳　踩头击杀　" +
                   KeyBindings.PrimaryName(GameAction.Pause) + " 暂停　" +
                   KeyBindings.PrimaryName(GameAction.Restart) + " 重开　" +
                   KeyBindings.PrimaryName(GameAction.Menu) + " 回菜单";
        }

        /// <summary>暂停面板里的快捷键提示：跟随当前键位绑定。</summary>
        public static string PauseShortcutLine()
        {
            return "快捷键：" + KeyBindings.PrimaryName(GameAction.Restart) + " 重开本局　　" +
                   KeyBindings.PrimaryName(GameAction.Menu) + " 回主菜单";
        }

        /// <summary>结算面板提示：跟随当前键位绑定。</summary>
        public static string EndHintLine(bool win)
        {
            return win
                ? KeyBindings.PrimaryName(GameAction.Restart) + " 重玩　　" + KeyBindings.PrimaryName(GameAction.Pause) + " 返回菜单"
                : KeyBindings.PrimaryName(GameAction.Restart) + " 重新开始　　" + KeyBindings.PrimaryName(GameAction.Pause) + " 返回菜单";
        }

        void BuildPause()
        {
            var p = UiKit.Rect(root, "Pause");
            UiKit.Stretch(p);
            pausePanel = p.gameObject;

            var ov = UiKit.Rect(p, "Ov");
            UiKit.Stretch(ov);
            var ovImg = ov.gameObject.AddComponent<Image>();
            ovImg.color = new Color(0.01f, 0.02f, 0.05f, 0.82f);
            ovImg.raycastTarget = true;

            var box = UiKit.Rect(p, "Box");
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 440f));

            // 柔光
            var pglow = UiKit.Rect(box, "Glow");
            UiKit.Stretch(pglow, -70, -50, -70, -50);
            var pgImg = pglow.gameObject.AddComponent<Image>();
            pgImg.sprite = UiSkins.RadialGlow;
            pgImg.type = Image.Type.Simple;
            pgImg.color = new Color(0.4f, 0.6f, 1f, 0.16f);
            pgImg.raycastTarget = false;

            // 主体
            var boxImg = UiKit.Image(box, new Color(0.09f, 0.12f, 0.21f, 0.97f));
            boxImg.sprite = UiSkins.RoundedPanel;

            // 描边
            var pstroke = UiKit.Rect(box, "Stroke");
            UiKit.Stretch(pstroke);
            var psImg = pstroke.gameObject.AddComponent<Image>();
            psImg.sprite = UiSkins.RoundedOutline;
            psImg.type = Image.Type.Sliced;
            psImg.color = new Color(1f, 0.85f, 0.4f, 0.5f);
            psImg.raycastTarget = false;

            var tRt = UiKit.Rect(box, "T");
            UiKit.Place(tRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(420f, 56f));
            var titleTxt = UiKit.Label(tRt, "暂 停", 44, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(titleTxt, new Color(0f, 0f, 0f, 0.8f), 3f);

            // 标题下的装饰分割线
            var divider = UiKit.Rect(box, "Divider");
            UiKit.Place(divider, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(340f, 2f));
            var dvImg = divider.gameObject.AddComponent<Image>();
            dvImg.sprite = UiSkins.RoundedSolid;
            dvImg.type = Image.Type.Sliced;
            dvImg.color = new Color(1f, 0.85f, 0.4f, 0.28f);
            dvImg.raycastTarget = false;

            var labels = new[] { "继续游戏", "放弃本局（重新开始）", "返回主菜单" };
            for (var i = 0; i < labels.Length; i++)
            {
                var rt = UiKit.Rect(box, "B" + i);
                UiKit.Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -122f - i * 72f), new Vector2(410f, 58f));

                var bg = i == 1 ? new Color(0.58f, 0.28f, 0.24f) : UiKit.PanelHi;
                var b = UiKit.Button(rt, labels[i], i == 1 ? 20 : 22, bg, UiKit.TextMain);
                var idx = i;
                b.onClick.AddListener(() => OnPauseButton(idx));
            }

            // 快捷键提示
            var hintRt = UiKit.Rect(box, "Hint");
            UiKit.Place(hintRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(480f, 24f));
            UiKit.Label(hintRt, PauseShortcutLine(), 16, new Color(0.62f, 0.70f, 0.84f));

            pausePanel.SetActive(false);
        }

        void BuildEnd()
        {
            var p = UiKit.Rect(root, "End");
            UiKit.Stretch(p);
            endPanel = p.gameObject;

            var ov = UiKit.Rect(p, "Ov");
            UiKit.Stretch(ov);
            var ovImg = ov.gameObject.AddComponent<Image>();
            ovImg.color = new Color(0.01f, 0.02f, 0.05f, 0.85f);
            ovImg.raycastTarget = true;

            var box = UiKit.Rect(p, "Box");
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 540f));

            // 柔光
            var eglow = UiKit.Rect(box, "Glow");
            UiKit.Stretch(eglow, -90, -60, -90, -60);
            var egImg = eglow.gameObject.AddComponent<Image>();
            egImg.sprite = UiSkins.RadialGlow;
            egImg.type = Image.Type.Simple;
            egImg.color = new Color(1f, 0.82f, 0.35f, 0.16f);
            egImg.raycastTarget = false;

            // 主体
            var boxImg = UiKit.Image(box, new Color(0.09f, 0.12f, 0.21f, 0.97f));
            boxImg.sprite = UiSkins.RoundedPanel;

            // 描边
            var estroke = UiKit.Rect(box, "Stroke");
            UiKit.Stretch(estroke);
            var esImg = estroke.gameObject.AddComponent<Image>();
            esImg.sprite = UiSkins.RoundedOutline;
            esImg.type = Image.Type.Sliced;
            esImg.color = new Color(1f, 0.85f, 0.4f, 0.55f);
            esImg.raycastTarget = false;

            var tRt = UiKit.Rect(box, "Title");
            UiKit.Place(tRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -42f), new Vector2(660f, 70f));
            endTitle = UiKit.Label(tRt, "", 52, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(endTitle, new Color(0f, 0f, 0f, 0.85f), 3.5f);

            // 评级背后的光环
            var gradeGlow = UiKit.Rect(box, "GradeGlow");
            UiKit.Place(gradeGlow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(420f, 300f));
            gradeGlowImg = gradeGlow.gameObject.AddComponent<Image>();
            gradeGlowImg.sprite = UiSkins.RadialGlow;
            gradeGlowImg.type = Image.Type.Simple;
            gradeGlowImg.color = new Color(1f, 0.85f, 0.4f, 0.20f);
            gradeGlowImg.raycastTarget = false;

            var gRt = UiKit.Rect(box, "Grade");
            UiKit.Place(gRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(320f, 120f));
            endGrade = UiKit.Label(gRt, "", 96, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddOutline(endGrade, new Color(0.3f, 0.18f, 0.02f, 0.9f), 2.5f);

            var sRt = UiKit.Rect(box, "Stats");
            UiKit.Place(sRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(640f, 120f));
            endStats = UiKit.Label(sRt, "", 24, new Color(0.88f, 0.92f, 1f), TextAnchor.UpperCenter);

            var hRt = UiKit.Rect(box, "Hint");
            UiKit.Place(hRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 112f), new Vector2(640f, 32f));
            endHint = UiKit.Label(hRt, "", 22, UiKit.GoldSoft);

            var btnRt = UiKit.Rect(box, "Btn");
            UiKit.Place(btnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(340f, 58f));
            var b = UiKit.Button(btnRt, "返回主菜单", 22, UiKit.PanelHi, UiKit.TextMain);
            b.onClick.AddListener(() =>
            {
                Time.timeScale = 1f;
                SceneFlow.Load(MainMenu.SceneName);
            });

            endPanel.SetActive(false);
        }

        void BuildRevivePrompt()
        {
            var p = UiKit.Rect(root, "ReviveChoice");
            UiKit.Stretch(p);
            revivePanel = p.gameObject;

            var ov = UiKit.Rect(p, "Ov");
            UiKit.Stretch(ov);
            var ovImg = ov.gameObject.AddComponent<Image>();
            ovImg.color = new Color(0.015f, 0.01f, 0.035f, 0.84f);
            ovImg.raycastTarget = true;

            var box = UiKit.Rect(p, "Box");
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 510f));

            var glow = UiKit.Rect(box, "Glow");
            UiKit.Stretch(glow, -80f, -70f, -80f, -70f);
            var glowImg = glow.gameObject.AddComponent<Image>();
            glowImg.sprite = UiSkins.RadialGlow;
            glowImg.color = new Color(1f, 0.55f, 0.68f, 0.20f);
            glowImg.raycastTarget = false;

            var boxImg = UiKit.Image(box, new Color(0.085f, 0.065f, 0.13f, 0.98f));
            boxImg.sprite = UiSkins.RoundedPanel;
            var stroke = UiKit.Rect(box, "Stroke");
            UiKit.Stretch(stroke);
            var stImg = stroke.gameObject.AddComponent<Image>();
            stImg.sprite = UiSkins.RoundedOutline;
            stImg.type = Image.Type.Sliced;
            stImg.color = new Color(1f, 0.72f, 0.78f, 0.70f);
            stImg.raycastTarget = false;

            var titleRt = UiKit.Rect(box, "Title");
            UiKit.Place(titleRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(600f, 56f));
            var title = UiKit.Label(titleRt, "复 活 卡 · 是否续行？", 36, new Color(1f, 0.78f, 0.84f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddOutline(title, new Color(0.22f, 0.06f, 0.10f, 0.9f), 2f);

            var bodyRt = UiKit.Rect(box, "Body");
            UiKit.Place(bodyRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(600f, 112f));
            var body = UiKit.Label(bodyRt, "刚才的一击将耗尽生命。\n要消耗 1 张复活卡，原地保留 1 心并弹起续行吗？", 23, UiKit.TextMain);
            body.lineSpacing = 1.22f;

            var countRt = UiKit.Rect(box, "Count");
            UiKit.Place(countRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(560f, 36f));
            reviveCountText = UiKit.Label(countRt, "当前持有复活卡：0 张", 22, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);

            var useRt = UiKit.Rect(box, "Use");
            UiKit.Place(useRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -284f), new Vector2(470f, 62f));
            var useBtn = UiKit.Button(useRt, "使用复活卡（剩 0 张）", 24, new Color(0.50f, 0.25f, 0.38f, 0.97f), UiKit.TextMain);
            useBtn.onClick.AddListener(() => OnReviveChoice(true));
            reviveUseLabel = useRt.Find("Text").GetComponent<Text>();

            var noRt = UiKit.Rect(box, "Decline");
            UiKit.Place(noRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -358f), new Vector2(470f, 54f));
            var noBtn = UiKit.Button(noRt, "不用，接受本局结束", 21, new Color(0.18f, 0.16f, 0.25f, 0.96f), UiKit.TextDim);
            noBtn.onClick.AddListener(() => OnReviveChoice(false));

            var hintRt = UiKit.Rect(box, "Hint");
            UiKit.Place(hintRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -430f), new Vector2(600f, 26f));
            UiKit.Label(hintRt, "使用后：复活卡 -1 · 保留 1 心 · 原地弹起 · 1.8 秒护幕", 17, new Color(0.72f, 0.74f, 0.86f));

            revivePanel.SetActive(false);
        }

        void OnReviveChoice(bool use)
        {
            Sound.Play("ui");
            if (GameManager.Instance != null) GameManager.Instance.ResolveRevivePrompt(use);
        }

        // ============================================================ 更新

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            var t = Time.unscaledDeltaTime;

            // 开场淡出
            if (introGroup != null && introTimer > 0f)
            {
                introTimer -= t;
                introGroup.alpha = Mathf.Clamp01(introTimer / 1.6f);
                if (introTimer <= 0f) introGroup.gameObject.SetActive(false);
            }

            // Toast
            // 暂停 / 结算面板出现时必须把 Toast 藏掉：Toast 画在 HUD 层、面板是半透明的，
            // 不藏的话 Toast 文字会透过面板变成"幽灵文字"。
            var panelOpen = gm.IsPaused || gm.IsLevelComplete || gm.IsGameOver;
            if (characterGuide != null) characterGuide.SetBlocked(panelOpen);

            if (toastTimer > 0f && !panelOpen)
            {
                toastTimer -= t;
                var a = Mathf.Clamp01(toastTimer * 2f);
                if (toastText != null)
                {
                    var c = toastText.color;
                    c.a = a;
                    toastText.color = c;
                }
                if (toastBgGroup != null) toastBgGroup.alpha = a;
            }
            else if (toastBgGroup != null && toastBgGroup.alpha > 0f)
            {
                toastBgGroup.alpha = 0f;
                if (toastText != null)
                {
                    var c = toastText.color;
                    c.a = 0f;
                    toastText.color = c;
                }
            }

            Refresh(gm);
        }

        void Refresh(GameManager gm)
        {
            // 生命
            // 超过 6 格时同时收紧间距和图标尺寸，保证 8 颗心也完整放得进状态栏
            var many = gm.MaxHearts > 6;
            var spacing = many ? 31f : 46f;
            var iconSize = many ? 30f : 40f;
            for (var i = 0; i < hearts.Count; i++)
            {
                if (i < heartRects.Count)
                {
                    heartRects[i].anchoredPosition = new Vector2(22f + i * spacing, many ? -21f : -16f);
                    heartRects[i].sizeDelta = new Vector2(iconSize, iconSize);
                }

                var show = i < gm.MaxHearts;
                hearts[i].enabled = show;
                if (!show) continue;

                var sp = i < gm.Hearts ? "heart_on" : "heart_off";
                var s = Art.Get(sp);
                if (s != null) hearts[i].sprite = s;
                hearts[i].color = i < gm.Hearts ? Color.white : new Color(0.5f, 0.5f, 0.55f, 0.55f);
            }

            // 光屑
            if (dustIcon != null) dustIcon.enabled = true;
            if (dustText != null)
                dustText.text = gm.Dust + (gm.RequiredDust > 0 ? " / " + gm.RequiredDust : "");

            // 灯芯
            for (var i = 0; i < wicks.Count; i++)
            {
                var show = i < gm.totalWicks;
                wicks[i].enabled = show;
                if (!show) continue;
                wicks[i].color = i < gm.Wicks ? Color.white : new Color(1f, 1f, 1f, 0.22f);
            }

            // 冲刺
            if (dashFill != null && gm.hero != null)
            {
                var r = 1f - gm.hero.DashCooldown01;
                dashFill.fillAmount = r;
                dashFill.color = r >= 1f ? UiKit.Green : UiKit.Blue;
            }

            // 钥匙
            if (keyIcon != null) keyIcon.enabled = gm.HasKey;

            // 时间
            if (levelText != null) levelText.text = gm.levelName;
            if (timeText != null) timeText.text = gm.Elapsed.ToString("0.0") + " 秒";

            // 关卡进度条
            if (progressFill != null && gm.hero != null)
            {
                var all = LevelCatalog.All();
                var idx = Mathf.Clamp(gm.levelIndex, 0, all.Length - 1);
                var len = Mathf.Max(1f, all[idx].length);
                var gx = gm.hero.transform.position.x - LevelCatalog.OriginX;
                progressFill.fillAmount = Mathf.Clamp01(gx / len);
            }

            // 顶部目标提示
            if (goalText != null)
            {
                if (gm.IsLevelComplete)
                {
                    goalText.text = "灯塔已点亮";
                    goalText.color = UiKit.Gold;
                }
                else if (!gm.AllCollected)
                {
                    goalText.text = "目标：" + gm.MissingHint + "，再去点亮灯塔";
                    goalText.color = new Color(0.92f, 0.95f, 1f);
                }
                else if (CoopSeal.Instance != null && !CoopSeal.Instance.unlocked)
                {
                    goalText.text = "目标：" + CoopSeal.Instance.CurrentHint;
                    goalText.color = new Color(1f, 0.88f, 0.55f);
                }
                else if (gm.HasLivingBoss)
                {
                    var boss = gm.LevelBoss;
                    goalText.text = "目标：踩倒守塔首领「" + boss.displayName + "」（还差 " + boss.RemainingStomps + " 次）";
                    goalText.color = new Color(1f, 0.72f, 0.48f);
                }
                else
                {
                    goalText.text = "已集齐，前往灯塔！";
                    goalText.color = UiKit.Green;
                }
            }

            // 道具状态
            RefreshPickupStatus(gm);

            // 第五关熔岩位置提示
            RefreshLavaHud(gm);

            // 暂停
            if (revivePanel != null)
            {
                var reviveShow = gm.RevivePromptOpen;
                if (revivePanel.activeSelf != reviveShow) revivePanel.SetActive(reviveShow);
                if (reviveShow)
                {
                    if (reviveCountText != null) reviveCountText.text = "当前持有复活卡：" + ShopAccount.ReviveCards + " 张";
                    if (reviveUseLabel != null) reviveUseLabel.text = "使用复活卡（剩 " + ShopAccount.ReviveCards + " 张）";
                }
            }

            // 暂停
            if (pausePanel != null) pausePanel.SetActive(gm.IsPaused && !gm.RevivePromptOpen);

            // 结算
            if (endPanel != null)
            {
                var show = gm.IsGameOver || gm.IsLevelComplete;
                endPanel.SetActive(show);

                if (show)
                {
                    if (gm.IsLevelComplete)
                    {
                        var g = gm.Grade();
                        endTitle.text = "灯 塔 点 亮";
                        endTitle.color = themeAccent;
                        endGrade.text = g;
                        endGrade.color = g == "S" ? themeAccent : (g == "A" ? UiKit.Green : UiKit.Blue);
                        endStats.text = "用时  " + gm.Elapsed.ToString("0.0") + " 秒\n" +
                                        "光屑  " + gm.Dust + " / " + gm.RequiredDust + "　　灯芯  " + gm.Wicks + " / " + gm.totalWicks + "\n" +
                                        "击败敌人  " + gm.EnemiesKilled;
                        endHint.text = EndHintLine(true);
                    }
                    else
                    {
                        endTitle.text = "光 熄 灭 了";
                        endTitle.color = UiKit.Red;
                        endGrade.text = "";
                        // 失败时没有评级，把评级光晕收起来（否则中间会空留一团金光）
                        if (gradeGlowImg != null)
                        {
                            gradeGlowImg.color = new Color(1f, 0.35f, 0.3f, 0.10f);
                        }
                        endStats.text = "光屑  " + gm.Dust + "　　灯芯  " + gm.Wicks + " / " + gm.totalWicks;
                        endHint.text = EndHintLine(false);
                    }

                    if (gm.IsLevelComplete && gradeGlowImg != null)
                        gradeGlowImg.color = new Color(themeAccent.r, themeAccent.g, themeAccent.b, 0.20f);
                }
            }
        }

        // ============================================================ 对外

        public void ShowToast(string msg)
        {
            if (toastText == null) return;
            toastText.text = msg;
            // 首次招牌增益的说明较长：按长度自适应字号，保证 800 宽的一行 Toast 完整可读。
            toastText.fontSize = msg.Length > 36 ? 18 : (msg.Length > 27 ? 21 : 26);
            toastText.color = new Color(themeSoft.r, themeSoft.g, themeSoft.b, 1f);
            toastTimer = 2.8f;
        }

        public void ShowIntro(string levelName)
        {
            if (introGroup == null) return;
            introGroup.gameObject.SetActive(true);
            introTitle.text = levelName;
            introSub.text = LevelVisuals.IntroLine(themeIndex);
            introGroup.alpha = 1f;
            introTimer = 1.6f;
        }

        void OnPauseButton(int idx)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;

            Sound.Play("ui");

            if (idx == 0) gm.TogglePause();
            else if (idx == 1)
            {
                Time.timeScale = 1f;
                SceneFlow.Load(SceneManager.GetActiveScene().name);
            }
            else
            {
                Time.timeScale = 1f;
                SceneFlow.Load(MainMenu.SceneName);
            }
        }
    }
}
