using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 第一关的新手教学：一个跟随提灯少年的按键气泡 + 方向箭头。
    /// 完全运行时构建（UGUI，独立 Canvas 排序 90，位于 HUD(100) 下方、场景之上），不挡任何操作。
    /// 按英雄走过的进度依次提示：移动 → 跳跃 → 长按高跳 → 冲刺 → 踩头 → 点亮灯塔。
    /// </summary>
    public class TutorialGuide : MonoBehaviour
    {
        /// <summary>全局设置键：0 = 关闭第一关新手教学引导，1 = 开启（默认）。</summary>
        public const string SettingKey = "LumenTrail.TutorialEnabled";

        /// <summary>本关成功踩到敌人（甲虫或灯蛾）的次数；由 EnemyContact.DoStomp 通知。</summary>
        public static int StompCount { get; private set; }

        public static bool IsEnabled { get { return SaveStore.GetGlobalInt(SettingKey, 1) != 0; } }

        public static void NotifyEnemyStomped()
        {
            StompCount++;
        }

        struct Hint
        {
            public string key;
            public string action;
            public float arrowRot;   // 0=右 90=上 -90=下
            public float nextX;     // 英雄走过多少格后进入下一条（相对关卡原点）
        }

        static readonly Hint[] Hints =
        {
            new Hint { key = "A / D", action = "左右移动，沿着小径向前走", arrowRot = 0f,   nextX = 4.0f },
            new Hint { key = "空格",  action = "跳过前面的尖刺",            arrowRot = 90f,  nextX = 8.6f },
            new Hint { key = "空格",  action = "按住不放，可以跳得更高",    arrowRot = 90f,  nextX = 16f },
            new Hint { key = "Shift", action = "向前冲刺，越过断路",        arrowRot = 0f,   nextX = 24f },
            new Hint { key = "踩头",  action = "从上方踩到敌人头顶，把它击退", arrowRot = -90f, nextX = 38f },
            new Hint { key = "目标",  action = "集齐光屑与灯芯，再去点亮灯塔", arrowRot = 0f, nextX = 9999f }
        };

        Canvas canvas;
        RectTransform canvasRect;
        CanvasGroup group;
        RectTransform bubbleRt;
        RectTransform arrowRt;
        Text keyText;
        Text actionText;
        Text arrowText;

        GameManager gm;
        HeroController hero;
        float bornAt;
        float stepAt;
        int stepIndex = -1;

        void Awake()
        {
            StompCount = 0;
            gm = GameManager.Instance;
            hero = FindObjectOfType<HeroController>();
            if (!IsEnabled)
            {
                // 设置里关闭了教学引导：不创建气泡/箭头，也不参与后续更新。
                enabled = false;
                return;
            }
            Build();
            bornAt = Time.unscaledTime;
            ApplyHint(0);
        }

        void Build()
        {
            canvas = UiKit.CreateCanvas("TutorialCanvas", 90);
            canvas.transform.SetParent(transform, false);
            canvasRect = (RectTransform)canvas.transform;

            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // ---- 气泡
            bubbleRt = UiKit.Rect(canvasRect, "Bubble");
            UiKit.Place(bubbleRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(540f, 64f));
            var bg = UiKit.Image(bubbleRt, new Color(0.05f, 0.07f, 0.14f, 0.95f));
            bg.raycastTarget = false;

            var outline = UiKit.Rect(bubbleRt, "Outline");
            UiKit.Stretch(outline);
            var o = outline.gameObject.AddComponent<Image>();
            o.sprite = UiSkins.RoundedOutline;
            o.type = Image.Type.Sliced;
            o.color = new Color(1f, 0.85f, 0.38f, 0.62f);
            o.raycastTarget = false;

            // 金色键帽
            var keyRt = UiKit.Rect(bubbleRt, "Key");
            UiKit.Place(keyRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(112f, 42f));
            var keyBg = UiKit.Image(keyRt, new Color(1f, 0.85f, 0.38f, 1f));
            keyBg.raycastTarget = false;
            var keyLabelRt = UiKit.Rect(keyRt, "Label");
            UiKit.Stretch(keyLabelRt);
            keyText = UiKit.Label(keyLabelRt, "", 19, new Color(0.12f, 0.09f, 0.03f), TextAnchor.MiddleCenter, FontStyle.Bold);

            var actRt = UiKit.Rect(bubbleRt, "Action");
            UiKit.Place(actRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(142f, 0f), new Vector2(384f, 44f));
            actionText = UiKit.Label(actRt, "", 21, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(actionText, new Color(0f, 0f, 0f, 0.7f), 2f);

            // ---- 悬浮箭头（朝右的 “→”，用旋转表示上/下）
            arrowRt = UiKit.Rect(canvasRect, "Arrow");
            UiKit.Place(arrowRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f));
            arrowText = UiKit.Label(arrowRt, "→", 56, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddOutline(arrowText, new Color(0.24f, 0.13f, 0.02f, 0.95f), 2f);
            UiKit.AddShadow(arrowText, new Color(0f, 0f, 0f, 0.6f), 2f);
        }

        void ApplyHint(int idx)
        {
            stepIndex = Mathf.Clamp(idx, 0, Hints.Length - 1);
            stepAt = Time.unscaledTime;
            var h = Hints[stepIndex];
            var keyLabel = KeyLabelForStep(stepIndex);
            if (keyText != null)
            {
                keyText.text = keyLabel;
                keyText.fontSize = keyLabel.Length >= 4 ? 18 : 20;
            }
            if (actionText != null) actionText.text = h.action;
            if (arrowRt != null) arrowRt.localRotation = Quaternion.Euler(0f, 0f, h.arrowRot);
        }

        /// <summary>教学气泡上的键帽文字：跟随当前键位绑定（第 5、6 步是固定文案）。</summary>
        public static string KeyLabelForStep(int step)
        {
            switch (step)
            {
                case 0: return KeyBindings.PrimaryName(GameAction.MoveLeft) + " / " + KeyBindings.PrimaryName(GameAction.MoveRight);
                case 1:
                case 2: return KeyBindings.PrimaryName(GameAction.Jump);
                case 3: return KeyBindings.PrimaryName(GameAction.Dash);
                default: return Hints[Mathf.Clamp(step, 0, Hints.Length - 1)].key;
            }
        }

        Vector2 ToCanvas(Vector3 world, Camera cam)
        {
            var screen = cam.WorldToScreenPoint(world);
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out local);
            return local;
        }

        void Update()
        {
            if (gm == null) gm = GameManager.Instance;
            if (hero == null) hero = FindObjectOfType<HeroController>();
            if (gm == null || hero == null || canvasRect == null) return;

            var dt = Time.unscaledDeltaTime;

            // 暂停 / 结算 / 死亡时让位给正式面板；开场字幕淡出后再出现
            var visible = !gm.IsPaused && !gm.IsLevelComplete && !gm.IsGameOver
                          && hero.State != HeroState.Dead
                          && Time.unscaledTime - bornAt > 0.85f;
            group.alpha = Mathf.MoveTowards(group.alpha, visible ? 1f : 0f, dt * 7f);
            if (!visible) return;

            // 踩头这一步由真实的踩踏命中推进，而不是按走过距离自动略过/反复提醒。
            // 如果玩家在提示出现前已经踩过敌人，直接跳到“点亮灯塔”的目标提示。
            if (stepIndex == 4)
            {
                if (StompCount > 0) ApplyHint(5);
            }
            // 其余步骤按走过的距离推进（每步至少展示 1.1 秒，避免一闪而过）
            else if (stepIndex < Hints.Length - 1 && Time.unscaledTime - stepAt > 1.1f)
            {
                var progressX = hero.transform.position.x - LevelCatalog.OriginX;
                if (progressX >= Hints[stepIndex].nextX)
                {
                    var next = stepIndex + 1;
                    if (next == 4 && StompCount > 0) next = 5;
                    ApplyHint(next);
                }
            }

            var cam = Camera.main;
            if (cam == null) return;

            var halfW = canvasRect.rect.width * 0.5f;
            var halfH = canvasRect.rect.height * 0.5f;

            // 气泡跟在提灯少年头顶（稍微平滑、并夹在屏幕内）
            var bubbleWorld = hero.transform.position + new Vector3(0f, 3.35f, 0f);
            var bLocal = ToCanvas(bubbleWorld, cam);
            bLocal.x = Mathf.Clamp(bLocal.x, -halfW + 290f, halfW - 290f);
            bLocal.y = Mathf.Clamp(bLocal.y, -halfH + 130f, halfH - 120f);
            bubbleRt.anchoredPosition = Vector2.Lerp(bubbleRt.anchoredPosition, bLocal, 1f - Mathf.Exp(-16f * dt));

            // 箭头放在英雄旁边，指向这条提示对应的方向，轻轻前后浮动
            var h = Hints[stepIndex];
            var dir = Quaternion.Euler(0f, 0f, h.arrowRot) * Vector3.right;
            var arrowWorld = hero.transform.position + new Vector3(0f, 0.6f, 0f) + dir * (1.55f + Mathf.Sin(Time.unscaledTime * 4.6f) * 0.12f);
            var aLocal = ToCanvas(arrowWorld, cam);
            aLocal.x = Mathf.Clamp(aLocal.x, -halfW + 50f, halfW - 50f);
            aLocal.y = Mathf.Clamp(aLocal.y, -halfH + 80f, halfH - 80f);
            arrowRt.anchoredPosition = Vector2.Lerp(arrowRt.anchoredPosition, aLocal, 1f - Mathf.Exp(-18f * dt));
        }
    }
}
