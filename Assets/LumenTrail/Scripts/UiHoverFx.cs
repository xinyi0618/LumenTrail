using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// UI 悬停/按下反馈（使用 UGUI 事件监听接口）。
    /// 挂在任何带 RectTransform 的 UI 元素上：
    ///   IPointerEnterHandler / IPointerExitHandler  → 悬停放大 + 高亮描边
    ///   IPointerDownHandler / IPointerUpHandler     → 按下缩小（弹性感）
    /// </summary>
    public class UiHoverFx : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        [Tooltip("悬停时的缩放倍数")]
        public float hoverScale = 1.045f;

        [Tooltip("按下时的缩放倍数")]
        public float pressScale = 0.975f;

        [Tooltip("缩放跟随速度")]
        public float lerpSpeed = 14f;

        [Tooltip("悬停时叠加的高亮描边")]
        public Image glowImage;

        [Tooltip("是否播放音效")]
        public bool playSound = true;

        RectTransform rt;
        Vector3 baseScale = Vector3.one;
        Vector3 targetScale = Vector3.one;
        bool hovered;
        bool pressed;
        float glowTarget;

        void Awake()
        {
            rt = GetComponent<RectTransform>();
            if (rt != null) baseScale = rt.localScale;
            targetScale = baseScale;

            if (glowImage != null)
            {
                var c = glowImage.color;
                c.a = 0f;
                glowImage.color = c;
            }
        }

        void Update()
        {
            if (rt == null) return;

            var want = pressed ? pressScale : (hovered ? hoverScale : 1f);
            targetScale = baseScale * want;

            rt.localScale = Vector3.Lerp(rt.localScale, targetScale,
                1f - Mathf.Exp(-lerpSpeed * Time.unscaledDeltaTime));

            if (glowImage != null)
            {
                glowTarget = hovered && !pressed ? 1f : 0f;
                var c = glowImage.color;
                c.a = Mathf.Lerp(c.a, glowTarget * 0.55f,
                    1f - Mathf.Exp(-lerpSpeed * Time.unscaledDeltaTime));
                glowImage.color = c;
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            if (playSound) Sound.Play("ui");
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            pressed = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
        }

        /// <summary>非交互元素（不可点击的卡片）可以关掉声音。</summary>
        public static UiHoverFx Attach(GameObject go, Image glow = null, bool sound = true)
        {
            var fx = go.GetComponent<UiHoverFx>();
            if (fx == null) fx = go.AddComponent<UiHoverFx>();
            fx.glowImage = glow;
            fx.playSound = sound;
            return fx;
        }
    }
}
