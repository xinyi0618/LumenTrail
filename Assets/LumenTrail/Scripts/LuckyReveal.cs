using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 幸运方块开箱界面。
    ///
    /// 流程：
    ///   1. 方块爆开 → 弹出面板
    ///   2. 道具图标快速滚动（0.9 秒），配 rolling 音效
    ///   3. 减速停止，定格在抽中的道具
    ///   4. 图标放大 + 光环 + 名字揭示，配 reveal 音效
    ///   5. 1.4 秒后自动关闭
    ///
    /// 用法：
    ///   LuckyReveal.Show(itemKind, worldPos, onDone)
    /// </summary>
    public class LuckyReveal : MonoBehaviour
    {
        static LuckyReveal instance;

        Canvas canvas;
        RectTransform root;
        RectTransform boxRt;
        Image itemIcon;
        Text itemNameText;
        Text titleText;
        Image glowImg;
        RectTransform iconRt;

        // 滚动阶段用
        PickupKind finalKind;
        PickupKind[] cycleKinds;
        float rollTime = 0.9f;
        float rollTimer;
        float rollInterval = 0.05f;
        float rollAcc;
        int rollIndex;

        System.Action onComplete;
        bool closed;

        /// <summary>显示开箱动画。</summary>
        public static void Show(PickupKind kind, Vector3 worldPos, System.Action onDone)
        {
            EnsureInstance();

            instance.finalKind = kind;
            instance.onComplete = onDone;
            instance.closed = false;

            instance.BuildIfNeeded();
            instance.StartCoroutine(instance.RunRoutine(worldPos));
        }

        static void EnsureInstance()
        {
            if (instance != null) return;

            var go = new GameObject("LuckyReveal");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LuckyReveal>();
        }

        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
        }

        // ============================================================ 构建 UI

        void BuildIfNeeded()
        {
            if (canvas != null) return;

            canvas = UiKit.CreateCanvas("LuckyCanvas", 600);
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;

            // 半透明遮罩
            var dim = UiKit.Rect(root, "Dim");
            UiKit.Stretch(dim);
            var dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.55f);
            dimImg.raycastTarget = false;

            // ---- 主面板
            boxRt = UiKit.Rect(root, "Box");
            UiKit.Place(boxRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 40f), new Vector2(560f, 420f));

            // 外发光（更亮更明显）
            var glowRt = UiKit.Rect(boxRt, "Glow");
            UiKit.Stretch(glowRt, -90, -90, -90, -90);
            glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = UiSkins.RadialGlow;
            glowImg.type = Image.Type.Simple;
            glowImg.color = new Color(1f, 0.85f, 0.4f, 0.45f);
            glowImg.raycastTarget = false;

            // 面板主体（提高不透明度，确保边界清晰）
            var bodyRt = UiKit.Rect(boxRt, "Body");
            UiKit.Stretch(bodyRt);
            var bodyImg = bodyRt.gameObject.AddComponent<Image>();
            bodyImg.sprite = UiSkins.RoundedPanel;
            bodyImg.type = Image.Type.Sliced;
            bodyImg.color = new Color(0.05f, 0.07f, 0.13f, 1f);   // 完全不透明
            bodyImg.raycastTarget = false;

            // 内部高光边（让面板有厚度）
            var innerRt = UiKit.Rect(bodyRt, "Inner");
            UiKit.Stretch(innerRt, 3, 3, 3, 3);
            var innerImg = innerRt.gameObject.AddComponent<Image>();
            innerImg.sprite = UiSkins.RoundedOutline;
            innerImg.type = Image.Type.Sliced;
            innerImg.color = new Color(0.35f, 0.5f, 0.85f, 0.35f);
            innerImg.raycastTarget = false;

            // 描边（金色，更粗更亮）
            var strokeRt = UiKit.Rect(boxRt, "Stroke");
            UiKit.Stretch(strokeRt);
            var strokeImg = strokeRt.gameObject.AddComponent<Image>();
            strokeImg.sprite = UiSkins.RoundedOutline;
            strokeImg.type = Image.Type.Sliced;
            strokeImg.color = new Color(1f, 0.85f, 0.4f, 1f);
            strokeImg.raycastTarget = false;

            // 上下装饰线
            var topLine = UiKit.Rect(bodyRt, "TopLine");
            topLine.anchorMin = new Vector2(0.1f, 1f);
            topLine.anchorMax = new Vector2(0.9f, 1f);
            topLine.pivot = new Vector2(0.5f, 1f);
            topLine.anchoredPosition = new Vector2(0f, -62f);
            topLine.sizeDelta = new Vector2(0f, 2f);
            var tlImg = topLine.gameObject.AddComponent<Image>();
            tlImg.sprite = UiSkins.RoundedSolid;
            tlImg.type = Image.Type.Sliced;
            tlImg.color = new Color(1f, 0.85f, 0.4f, 0.45f);
            tlImg.raycastTarget = false;

            // ---- 标题
            var titleRt = UiKit.Rect(boxRt, "Title");
            UiKit.Place(titleRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -30f), new Vector2(480f, 40f));
            titleText = UiKit.Label(titleRt, "幸 运 方 块", 30, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(titleText, new Color(0f, 0f, 0f, 0.8f), 3f);
            UiKit.AddOutline(titleText, new Color(0.3f, 0.18f, 0.02f, 0.9f), 2f);

            // ---- 图标容器
            iconRt = UiKit.Rect(boxRt, "IconBox");
            UiKit.Place(iconRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 10f), new Vector2(140f, 140f));

            // 图标背后的光环
            var iconGlowRt = UiKit.Rect(iconRt, "IconGlow");
            UiKit.Stretch(iconGlowRt, -50, -50, -50, -50);
            var igImg = iconGlowRt.gameObject.AddComponent<Image>();
            igImg.sprite = UiSkins.RadialGlow;
            igImg.type = Image.Type.Simple;
            igImg.color = new Color(1f, 0.9f, 0.5f, 0.3f);
            igImg.raycastTarget = false;

            // 图标本体
            var iconImgRt = UiKit.Rect(iconRt, "Icon");
            UiKit.Stretch(iconImgRt, 10, 10, 10, 10);
            itemIcon = iconImgRt.gameObject.AddComponent<Image>();
            itemIcon.preserveAspect = true;
            itemIcon.raycastTarget = false;

            // ---- 道具名字
            var nameRt = UiKit.Rect(boxRt, "Name");
            UiKit.Place(nameRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 34f), new Vector2(480f, 44f));
            itemNameText = UiKit.Label(nameRt, "", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(itemNameText, new Color(0f, 0f, 0f, 0.8f), 3f);

            // 初始隐藏名字
            itemNameText.color = new Color(1f, 1f, 1f, 0f);

            canvas.gameObject.SetActive(false);
        }

        // ============================================================ 流程

        IEnumerator RunRoutine(Vector3 worldPos)
        {
            canvas.gameObject.SetActive(true);

            // 面板初始缩放为 0，弹出
            boxRt.localScale = Vector3.one * 0.2f;

            // ---- 阶段 1：方块爆开
            var fx = ParticleFx.Instance;
            if (fx != null) fx.LuckyBurst(worldPos);
            Sound.Play("lucky_hit");
            Sound.Play("lucky_burst");

            // 弹出动画
            var t = 0f;
            while (t < 0.3f)
            {
                t += Time.unscaledDeltaTime;
                var k = Mathf.Clamp01(t / 0.3f);
                // 弹性曲线
                var s = 0.2f + 0.8f * (1f - Mathf.Pow(1f - k, 3f));
                boxRt.localScale = Vector3.one * s;
                yield return null;
            }
            boxRt.localScale = Vector3.one;

            // ---- 阶段 2：滚动抽奖
            cycleKinds = new[]
            {
                PickupKind.Heart, PickupKind.JumpBoots, PickupKind.Shield,
                PickupKind.Magnet, PickupKind.Feather, PickupKind.Hourglass
            };

            Sound.Play("lucky_roll");

            rollTimer = rollTime;
            rollAcc = 0f;
            rollIndex = 0;

            while (rollTimer > 0f)
            {
                rollTimer -= Time.unscaledDeltaTime;
                rollAcc += Time.unscaledDeltaTime;

                // 滚动速度逐渐减慢
                var progress = 1f - Mathf.Clamp01(rollTimer / rollTime);
                var interval = Mathf.Lerp(0.045f, 0.18f, progress);

                if (rollAcc >= interval)
                {
                    rollAcc = 0f;
                    rollIndex = (rollIndex + 1) % cycleKinds.Length;

                    var k = cycleKinds[rollIndex];
                    var sp = Art.Get(Pickup.SpriteName(k));
                    if (sp != null) itemIcon.sprite = sp;

                    // 每次切换微抖
                    iconRt.localScale = Vector3.one * 1.06f;

                    if (fx != null) fx.LuckyRoll(iconRt.position);
                    Sound.Play("dust");
                }

                iconRt.localScale = Vector3.Lerp(iconRt.localScale, Vector3.one,
                    1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));

                yield return null;
            }

            // ---- 阶段 3：揭晓
            var finalSprite = Art.Get(Pickup.SpriteName(finalKind));
            if (finalSprite != null) itemIcon.sprite = finalSprite;

            Sound.Play("lucky_reveal");
            if (fx != null) fx.LuckyReveal(iconRt.position, Pickup.EffectColor(finalKind));

            // 名字淡入
            var nameColor = Pickup.EffectColor(finalKind);
            itemNameText.text = Pickup.DisplayName(finalKind);

            // 图标放大弹跳 + 名字淡入
            t = 0f;
            while (t < 0.55f)
            {
                t += Time.unscaledDeltaTime;
                var k = Mathf.Clamp01(t / 0.55f);

                // 放大后回弹
                var bounce = 1f + Mathf.Sin(k * Mathf.PI) * 0.35f;
                iconRt.localScale = Vector3.one * bounce;

                var a = Mathf.Clamp01((k - 0.25f) / 0.5f);
                itemNameText.color = new Color(nameColor.r, nameColor.g, nameColor.b, a);

                // 光环随节奏脉动
                if (glowImg != null)
                {
                    var pulse = 0.25f + Mathf.Sin(k * Mathf.PI * 3f) * 0.12f;
                    glowImg.color = new Color(1f, 0.85f, 0.4f, pulse);
                }

                yield return null;
            }

            iconRt.localScale = Vector3.one;

            // ---- 阶段 4：停留后关闭
            yield return new WaitForSecondsRealtime(1.3f);

            // 淡出
            t = 0f;
            while (t < 0.25f)
            {
                t += Time.unscaledDeltaTime;
                var k = 1f - Mathf.Clamp01(t / 0.25f);
                boxRt.localScale = Vector3.one * k;
                yield return null;
            }

            canvas.gameObject.SetActive(false);
            Close();
        }

        void Close()
        {
            if (closed) return;
            closed = true;

            if (onComplete != null)
            {
                var cb = onComplete;
                onComplete = null;
                cb();
            }
        }
    }
}
