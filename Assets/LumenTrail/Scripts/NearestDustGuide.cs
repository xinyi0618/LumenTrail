using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 闯关模式（单人 + 局域网双人）通用的最近光点指引：右下固定小徽章内箭头实时指向最近的可收集光屑，并显示距离。
    /// 只读 LumenDust 的位置/可用状态；不修改任何拾取物、尤其不修改幸运方块的样式、位置或动画。
    /// </summary>
    public class NearestDustGuide : MonoBehaviour
    {
        public static NearestDustGuide Instance { get; private set; }

        Canvas canvas;
        RectTransform canvasRect;
        RectTransform badgeRect;
        RectTransform arrowRect;
        CanvasGroup group;
        Text arrowText;
        Text distanceText;
        GameManager gm;
        HeroController hero;
        float bornAt;
        float smoothAngle;
        float fade;

        /// <summary>当前指向的光屑；没有可收集光屑时为 null。</summary>
        public LumenDust CurrentTarget { get; private set; }
        public float CurrentDistance { get; private set; }
        public float TargetAngle { get; private set; }
        public float VisibleAmount { get { return fade; } }
        public string DisplayedDistance { get { return distanceText != null ? distanceText.text : ""; } }
        public RectTransform BadgeRect { get { return badgeRect; } }
        public RectTransform ArrowRect { get { return arrowRect; } }

        void Awake()
        {
            Instance = this;
            gm = GameManager.Instance;
            Build();
            bornAt = Time.unscaledTime;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Build()
        {
            canvas = UiKit.CreateCanvas("NearestDustGuideCanvas", 95);
            canvas.transform.SetParent(transform, false);
            canvasRect = (RectTransform)canvas.transform;
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            badgeRect = UiKit.Rect(canvasRect, "NearestDustBadge");
            UiKit.Place(badgeRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 30f), new Vector2(330f, 64f));
            var bg = UiKit.Image(badgeRect, new Color(0.035f, 0.055f, 0.095f, 0.90f));
            bg.raycastTarget = false;

            var outlineRt = UiKit.Rect(badgeRect, "Outline");
            UiKit.Stretch(outlineRt);
            var outline = outlineRt.gameObject.AddComponent<Image>();
            outline.sprite = UiSkins.RoundedOutline;
            outline.type = Image.Type.Sliced;
            outline.color = new Color(1f, 0.84f, 0.40f, 0.72f);
            outline.raycastTarget = false;

            arrowRect = UiKit.Rect(badgeRect, "Arrow");
            UiKit.Place(arrowRect, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(54f, 54f));
            arrowText = UiKit.Label(arrowRect, "→", 48, new Color(1f, 0.88f, 0.46f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddOutline(arrowText, new Color(0.25f, 0.13f, 0.02f, 0.98f), 2f);
            UiKit.AddShadow(arrowText, new Color(0f, 0f, 0f, 0.72f), 2f);

            var titleRt = UiKit.Rect(badgeRect, "Title");
            UiKit.Place(titleRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(74f, 11f), new Vector2(238f, 27f));
            var title = UiKit.Label(titleRt, "最近光点", 20, new Color(1f, 0.95f, 0.78f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(title, new Color(0f, 0f, 0f, 0.65f), 1.5f);

            var distRt = UiKit.Rect(badgeRect, "Distance");
            UiKit.Place(distRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(74f, -13f), new Vector2(238f, 24f));
            distanceText = UiKit.Label(distRt, "距离 -- 格", 17, new Color(1f, 0.84f, 0.46f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(distanceText, new Color(0f, 0f, 0f, 0.65f), 1.5f);
        }

        void Update()
        {
            if (gm == null) gm = GameManager.Instance;
            if (hero == null && gm != null) hero = gm.hero;
            if (gm == null || hero == null || group == null) return;
            float dt = Time.unscaledDeltaTime;

            bool allowed = Time.unscaledTime - bornAt > 0.75f && !gm.IsPaused && !gm.IsLevelComplete && !gm.IsGameOver
                           && hero.State != HeroState.Dead;
            LumenDust nearest = null;
            float best = float.MaxValue;
            if (allowed)
            {
                Vector2 me = (Vector2)hero.transform.position;
                foreach (var d in FindObjectsOfType<LumenDust>())
                {
                    if (d == null || !d.IsAvailable || !d.gameObject.activeInHierarchy) continue;
                    float dist = ((Vector2)d.transform.position - me).sqrMagnitude;
                    if (dist < best) { best = dist; nearest = d; }
                }
            }

            CurrentTarget = nearest;
            bool show = allowed && nearest != null;
            if (nearest != null)
            {
                Vector2 dir = (Vector2)nearest.transform.position - (Vector2)hero.transform.position;
                CurrentDistance = dir.magnitude;
                TargetAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                smoothAngle = Mathf.MoveTowardsAngle(smoothAngle, TargetAngle, 900f * dt);
                arrowRect.localRotation = Quaternion.Euler(0f, 0f, smoothAngle);
                float bump = 1f + Mathf.Sin(Time.unscaledTime * 4.6f) * 0.065f;
                arrowRect.localScale = new Vector3(bump, bump, 1f);
                distanceText.text = "距离 " + CurrentDistance.ToString("0.0") + " 格";
            }
            else { CurrentDistance = 0f; }
            fade = Mathf.MoveTowards(fade, show ? 1f : 0f, dt * 6f);
            group.alpha = fade;
        }
    }
}
