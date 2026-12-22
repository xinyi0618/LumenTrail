using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>五关守塔首领的主题信息（名字、美术键、强调色）。全部只影响表现，不涉玩法数值。</summary>
    public struct BossInfo
    {
        public string spriteKey;
        public string name;
        public string subtitle;
        public Color accent;
    }

    public static class BossCatalog
    {
        public const int HitsToDefeat = 3;

        static readonly BossInfo[] Infos =
        {
            new BossInfo { spriteKey = "boss_moss",  name = "苔冠王虫", subtitle = "苔径 · 守塔首领", accent = new Color(0.56f, 1.00f, 0.70f, 1f) },
            new BossInfo { spriteKey = "boss_wind",  name = "逐风枭王", subtitle = "风廊 · 守塔首领", accent = new Color(1.00f, 0.68f, 0.42f, 1f) },
            new BossInfo { spriteKey = "boss_star",  name = "星辉石像", subtitle = "高塔 · 守塔首领", accent = new Color(0.76f, 0.82f, 1.00f, 1f) },
            new BossInfo { spriteKey = "boss_rift",  name = "裂晶蛛后", subtitle = "裂缝 · 守塔首领", accent = new Color(0.38f, 1.00f, 0.90f, 1f) },
            new BossInfo { spriteKey = "boss_magma", name = "岩浆怪王", subtitle = "熔心 · 守塔首领", accent = new Color(1.00f, 0.54f, 0.26f, 1f) }
        };

        public static BossInfo Get(int levelIndex)
        {
            return Infos[Mathf.Clamp(levelIndex, 0, Infos.Length - 1)];
        }
    }

    /// <summary>
    /// 每关终点的守塔首领：从上方踩踏 3 下才会被打倒；侧面碰到会受伤。
    /// 不进入对象池，不随普通敌人复活；玩家在检查点复活时，已造成的踩踏进度保留。
    /// 未击败前 GameManager.ReachGoal 会拒绝通关。
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class BossEnemy : MonoBehaviour
    {
        [Header("主题")]
        public int themeIndex;
        public string displayName = "";
        public Color accent = Color.white;

        [Header("战斗")]
        public int maxStomps = 3;
        public int remainingStomps = 3;

        public bool IsDefeated { get; private set; }
        public int RemainingStomps { get { return remainingStomps; } }
        public int StompsTaken { get { return Mathf.Max(0, maxStomps - remainingStomps); } }

        Transform visual;
        Vector3 visualBasePos;
        SpriteRenderer sr;
        BoxCollider2D col;
        GameObject tagRoot;
        Text nameText;
        Text pipsText;
        float flashTimer;
        float squash;
        float phase;
        bool announced;
        Color baseVisualColor = Color.white;

        void Awake()
        {
            sr = GetComponentInChildren<SpriteRenderer>(true);
            col = GetComponent<BoxCollider2D>();
            visual = transform.Find("Visual");
            if (visual == null) visual = transform;
            visualBasePos = visual.localPosition;
            phase = (themeIndex + 1) * 1.37f;
            if (sr != null) baseVisualColor = sr.color;
        }

        void Start()
        {
            if (maxStomps <= 0) maxStomps = BossCatalog.HitsToDefeat;
            if (string.IsNullOrEmpty(displayName))
            {
                var info = BossCatalog.Get(themeIndex);
                displayName = info.name;
                accent = info.accent;
            }
            remainingStomps = maxStomps;
            BuildTag();
            UpdatePips();
        }

        void BuildTag()
        {
            if (tagRoot != null) return;
            tagRoot = new GameObject("BossTag", typeof(RectTransform));
            tagRoot.transform.SetParent(transform, false);
            var rt = (RectTransform)tagRoot.transform;
            rt.sizeDelta = new Vector2(300f, 84f);
            rt.localPosition = new Vector3(0f, 1.52f, 0f);
            rt.localScale = Vector3.one * 0.0095f;

            var canvas = tagRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 40;

            var bgRt = UiKit.Rect(rt, "Bg");
            UiKit.Stretch(bgRt);
            var bgi = bgRt.gameObject.AddComponent<Image>();
            bgi.sprite = UiSkins.RoundedPanel;
            bgi.type = Image.Type.Sliced;
            bgi.color = new Color(0.025f, 0.03f, 0.06f, 0.80f);
            bgi.raycastTarget = false;

            var nRt = UiKit.Rect(rt, "Name");
            UiKit.Place(nRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(286f, 36f));
            nameText = UiKit.Label(nRt, "♛ " + displayName, 26, Color.Lerp(accent, Color.white, 0.35f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddOutline(nameText, new Color(0f, 0f, 0f, 0.9f), 1.2f);

            var pRt = UiKit.Rect(rt, "Pips");
            UiKit.Place(pRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(286f, 32f));
            pipsText = UiKit.Label(pRt, "", 23, accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddOutline(pipsText, new Color(0f, 0f, 0f, 0.9f), 1.0f);
        }

        void UpdatePips()
        {
            if (pipsText == null) return;
            var s = "";
            for (var i = 0; i < maxStomps; i++)
            {
                if (i > 0) s += "  ";
                s += i < remainingStomps ? "◆" : "◇";
            }
            pipsText.text = "踩踏 " + s;
        }

        void Update()
        {
            if (IsDefeated) return;

            if (!announced && GameManager.Instance != null && GameManager.Instance.hero != null)
            {
                var d = Vector2.Distance(transform.position, GameManager.Instance.hero.transform.position);
                if (d < 8.5f)
                {
                    announced = true;
                    GameManager.Instance.Toast("守塔首领「" + displayName + "」：从头顶踩 " + maxStomps + " 下才能击败！");
                }
            }

            if (flashTimer > 0f) flashTimer -= Time.deltaTime;
            if (squash > 0f) squash = Mathf.Max(0f, squash - Time.deltaTime * 6f);

            if (sr != null) sr.color = flashTimer > 0f ? new Color(1f, 0.55f, 0.45f, 1f) : baseVisualColor;
            if (visual != null && visual != transform)
            {
                // 纯表现：呼吸起伏 + 被踩后的压扁恢复（碰撞体不动，避免影响踩踏判定）
                var bob = Mathf.Sin(Time.time * 2.4f + phase) * 0.035f;
                visual.localPosition = visualBasePos + new Vector3(0f, bob - squash * 0.10f, 0f);
                visual.localScale = new Vector3(1f + squash * 0.07f, 1f - squash * 0.11f, 1f);
            }
        }

        /// <summary>由 EnemyContact 的踩踏判定调用：每次有效踩踏扣除 1 点；第 3 次击败并解除灯塔封锁。</summary>
        public void TakeStomp(HeroController hero)
        {
            if (IsDefeated) return;

            remainingStomps = Mathf.Max(0, remainingStomps - 1);
            flashTimer = 0.24f;
            squash = 1f;
            UpdatePips();

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Hit(transform.position + Vector3.up * 0.45f, 1);
                fx.Ring(transform.position + Vector3.up * 0.35f);
            }

            var gm = GameManager.Instance;
            if (remainingStomps > 0)
            {
                Sound.Play("stomp");
                if (gm != null) gm.Toast("守塔首领「" + displayName + "」还剩 " + remainingStomps + " 次踩踏！");
                return;
            }

            Die();
        }

        void Die()
        {
            IsDefeated = true;
            remainingStomps = 0;
            if (col != null) col.enabled = false;
            var contact = GetComponent<EnemyContact>();
            if (contact != null) contact.enabled = false;
            if (visual != null) visual.gameObject.SetActive(false);
            if (tagRoot != null) tagRoot.SetActive(false);

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Hit(transform.position + Vector3.up * 0.4f, 1);
                fx.Collect(transform.position + Vector3.up * 0.4f, accent);
                fx.Ring(transform.position + Vector3.up * 0.3f);
            }
            Sound.Play("lucky_burst");

            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.OnEnemyDefeated();
                gm.OnBossDefeated(this);
            }
        }
    }
}
