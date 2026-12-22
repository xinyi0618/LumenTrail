using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 导航页签的专属正向反馈（和角色卡的静态金框区分开）：
    ///   · 选中：蓝色底保留，页签上浮 4px；青色光带由短变长，金色光点沿光带往返滑动；底部柔光轻微呼吸。
    ///   · 点击：小弹跳 + 一圈细光环向外扩散 + 几粒青色/金色光屑向上飘散（每个页签相位不同，不会千篇一律）。
    ///   · 悬停 / 按下：轻轻抬起 / 缩一下。
    /// 只改视觉 transform 与装饰层透明度，不改页签顺序、点击判定或键盘导航。
    /// </summary>
    public class TabFeedback : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler
    {
        public Image aura;
        public Image underline;
        public Image bead;
        public Image ripple;
        public Image[] motes;

        RectTransform rt;
        Vector2 basePos;
        float selK;
        float hoverK;
        float pressK;
        float pop;
        float rippleT;
        float burst;
        float seed;
        bool selected;
        bool hovered;
        bool pressed;

        void Awake()
        {
            rt = (RectTransform)transform;
            basePos = rt.anchoredPosition;
            seed = (Mathf.Abs(GetInstanceID()) % 1000) * 0.37f;
        }

        public void SetSelected(bool on)
        {
            selected = on;
            if (on)
            {
                // 每次点中（即使已经是当前页签）都重新给一次弹跳、光环和光屑
                pop = 1f;
                rippleT = 1f;
                burst = 1f;
            }
        }

        public bool IsSelected { get { return selected; } }
        public float Lift { get { return rt != null ? rt.anchoredPosition.y - basePos.y : 0f; } }
        public float SelectionBlend { get { return selK; } }

        void Update()
        {
            if (rt == null) return;
            var dt = Time.unscaledDeltaTime;
            var k = 1f - Mathf.Exp(-15f * dt);
            selK = Mathf.Lerp(selK, selected ? 1f : 0f, k);
            hoverK = Mathf.Lerp(hoverK, hovered ? 1f : 0f, k);
            pressK = Mathf.Lerp(pressK, pressed ? 1f : 0f, 1f - Mathf.Exp(-28f * dt));
            pop = Mathf.MoveTowards(pop, 0f, dt * 3.6f);
            rippleT = Mathf.MoveTowards(rippleT, 0f, dt * 2.9f);
            burst = Mathf.MoveTowards(burst, 0f, dt * 1.65f);

            // 选中上浮 + 轻微放大；按下收缩；点击弹一下
            rt.anchoredPosition = basePos + new Vector2(0f, 4f * selK + 1.2f * hoverK);
            var scale = 1f + 0.035f * selK + 0.018f * hoverK - 0.035f * pressK + 0.085f * pop * pop;
            rt.localScale = new Vector3(scale, scale, 1f);

            var t = Time.unscaledTime;
            if (aura != null)
            {
                var c = aura.color;
                c.a = selK * (0.39f + 0.05f * Mathf.Sin(t * 2.4f + seed)) + hoverK * 0.16f + 0.38f * pop * pop;
                aura.color = c;
                aura.enabled = c.a > 0.005f;
            }
            if (underline != null)
            {
                var c = underline.color;
                c.a = 0.97f * selK * (0.88f + 0.12f * Mathf.Sin(t * 3.2f + seed));
                underline.color = c;
                underline.enabled = selK > 0.02f;
                var urt = underline.rectTransform;
                var w = Mathf.Lerp(24f, 94f, selK);
                urt.sizeDelta = new Vector2(w, 4f);
            }
            if (bead != null)
            {
                var c = bead.color;
                c.a = selK;
                bead.color = c;
                bead.enabled = selK > 0.02f;
                var brt = bead.rectTransform;
                brt.anchoredPosition = new Vector2(Mathf.Sin(t * 2.8f + seed) * 36f, 6f);
                var bs = 0.86f + 0.22f * (0.5f + 0.5f * Mathf.Sin(t * 5.2f + seed));
                brt.localScale = new Vector3(bs, bs, 1f);
            }
            if (ripple != null)
            {
                var c = ripple.color;
                c.a = 0.86f * rippleT * rippleT;
                ripple.color = c;
                ripple.enabled = rippleT > 0.01f;
                var rs = 1f + 0.30f * (1f - rippleT);
                ripple.rectTransform.localScale = new Vector3(rs, rs, 1f);
            }
            if (motes != null)
            {
                var p = 1f - burst;
                var ease = 1f - (1f - p) * (1f - p);
                for (var i = 0; i < motes.Length; i++)
                {
                    var m = motes[i];
                    if (m == null) continue;
                    var c = m.color;
                    c.a = 0.96f * burst * burst;
                    m.color = c;
                    m.enabled = burst > 0.01f;
                    // 四粒光屑从底边向上散开，各自有不同横向偏移和上升高度
                    var rise = (26f + 44f * (i % 2 + 1) * 0.5f) * ease;
                    // 从左右两侧飘起，不压住页签文字
                    var side = i % 2 == 0 ? -1f : 1f;
                    var depth = i < 2 ? 58f : 74f;
                    m.rectTransform.anchoredPosition = new Vector2(side * depth * (0.92f + 0.08f * ease), 6f + rise + 5f * Mathf.Sin(p * Mathf.PI + i));
                    var ms = 0.78f + 0.38f * Mathf.Sin(p * Mathf.PI) + (i % 2 == 0 ? 0.16f : 0f);
                    m.rectTransform.localScale = new Vector3(ms, ms, 1f);
                }
            }
        }

        public void OnPointerEnter(PointerEventData eventData) { hovered = true; }
        public void OnPointerExit(PointerEventData eventData) { hovered = false; pressed = false; }
        public void OnPointerDown(PointerEventData eventData) { pressed = true; }
        public void OnPointerUp(PointerEventData eventData) { pressed = false; }
    }
}
