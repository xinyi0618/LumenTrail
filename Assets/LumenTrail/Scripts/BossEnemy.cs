using System.Collections;
using System.Collections.Generic;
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
        public string hitFxKey;
        public Color accent;
    }

    public static class BossCatalog
    {
        public const int HitsToDefeat = 5;

        static readonly BossInfo[] Infos =
        {
            new BossInfo { spriteKey = "boss_moss",  name = "苔冠王虫", subtitle = "苔径 · 守塔首领", hitFxKey = "bossfx_spore",   accent = new Color(0.56f, 1.00f, 0.70f, 1f) },
            new BossInfo { spriteKey = "boss_wind",  name = "逐风枭王", subtitle = "风廊 · 守塔首领", hitFxKey = "bossfx_wind",    accent = new Color(1.00f, 0.68f, 0.42f, 1f) },
            new BossInfo { spriteKey = "boss_star",  name = "星辉石像", subtitle = "高塔 · 守塔首领", hitFxKey = "bossfx_star",    accent = new Color(0.76f, 0.82f, 1.00f, 1f) },
            new BossInfo { spriteKey = "boss_rift",  name = "裂晶蛛后", subtitle = "裂缝 · 守塔首领", hitFxKey = "bossfx_crystal", accent = new Color(0.38f, 1.00f, 0.90f, 1f) },
            new BossInfo { spriteKey = "boss_magma", name = "岩浆怪王", subtitle = "熔心 · 守塔首领", hitFxKey = "bossfx_magma",   accent = new Color(1.00f, 0.54f, 0.26f, 1f) }
        };

        public static BossInfo Get(int levelIndex)
        {
            return Infos[Mathf.Clamp(levelIndex, 0, Infos.Length - 1)];
        }
    }

    /// <summary>
    /// 每关终点的守塔首领：从上方踩踏 5 下才会被打倒；侧面碰到会受伤。
    /// 踩中不会打断出招：每次有效踩踏后首领短暂护体并立刻反击，剩余踩踏越少越狂怒。
    /// 护体期间贪踩只会被弹开，不扣首领血量；玩家必须先躲招，等“破绽”再踩。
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
        public float moveMinX;
        public float moveMaxX;
        public float attackInterval = 2.8f;
        public int maxStomps = 5;
        public int remainingStomps = 5;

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
        Text stateText;
        Text traitText;
        Image bossHpFill;
        float flashTimer;
        float squash;
        float phase;
        bool announced;
        Color baseVisualColor = Color.white;
        Rigidbody2D body;
        float homeY;
        float moveClock;
        float attackTimer = 1.6f;
        bool casting;
        string hitFxKey = "sparkle";
        float hitGuardTimer;
        float blockedNoticeAt;
        string pipsSignature;
        float mossNoHitTimer;
        float windGustTimer;
        float blinkTimer;
        float blinkHoldUntil;
        float blinkTargetX;
        float traitNoticeAt;

        /// <summary>本场首领专属特性的触发次数，便于 HUD 调试与自动验证。</summary>
        public int TraitCount { get; private set; }
        public string TraitLabel
        {
            get
            {
                switch (themeIndex)
                {
                    case 0: return "苔甲再生 · 7秒未受击回1◆";
                    case 1: return "阵风压制 · 下蹲可稳住";
                    case 2: return "星辉反震 · 护体贪踩会受伤";
                    case 3: return "裂隙闪现 · 周期性换位";
                    default: return "熔火报复 · 受击后落下熔池弹";
                }
            }
        }

        /// <summary>0=完整，1=压低血量，2=最后一下前的狂怒。</summary>
        public int PhaseIndex
        {
            get
            {
                if (remainingStomps <= 1) return 2;
                if (remainingStomps <= 3) return 1;
                return 0;
            }
        }
        public bool IsGuarding { get { return !IsDefeated && hitGuardTimer > 0f; } }
        public float GuardRemaining { get { return Mathf.Max(0f, hitGuardTimer); } }
        /// <summary>护体结束后才有新的踩踏破绽窗口。</summary>
        public bool CanBeStomped { get { return !IsDefeated && hitGuardTimer <= 0f; } }

        float CounterDelay { get { return PhaseIndex == 2 ? 0.12f : PhaseIndex == 1 ? 0.22f : 0.30f; } }
        float GuardDuration { get { return PhaseIndex == 2 ? 0.82f : PhaseIndex == 1 ? 1.04f : 1.24f; } }
        float WindupScale { get { return PhaseIndex == 2 ? 0.72f : PhaseIndex == 1 ? 0.86f : 1f; } }
        float RepeatIntervalScale { get { return PhaseIndex == 2 ? 0.64f : PhaseIndex == 1 ? 0.82f : 1f; } }
        float MovePace { get { return PhaseIndex == 2 ? 1.30f : PhaseIndex == 1 ? 1.12f : 1f; } }

        void Awake()
        {
            sr = GetComponentInChildren<SpriteRenderer>(true);
            col = GetComponent<BoxCollider2D>();
            body = GetComponent<Rigidbody2D>();
            visual = transform.Find("Visual");
            if (visual == null) visual = transform;
            visualBasePos = visual.localPosition;
            phase = (themeIndex + 1) * 1.37f;
            if (sr != null) baseVisualColor = sr.color;
        }

        void Start()
        {
            if (maxStomps <= 0) maxStomps = BossCatalog.HitsToDefeat;
            homeY = transform.position.y;
            if (moveMaxX - moveMinX < 0.3f)
            {
                moveMinX = transform.position.x - 0.4f;
                moveMaxX = transform.position.x + 0.4f;
            }
            if (string.IsNullOrEmpty(displayName))
            {
                var info = BossCatalog.Get(themeIndex);
                displayName = info.name;
                accent = info.accent;
            }
            hitFxKey = BossCatalog.Get(themeIndex).hitFxKey;
            remainingStomps = maxStomps;
            attackTimer = 1.15f + themeIndex * 0.10f;
            mossNoHitTimer = 7f;
            windGustTimer = 3.6f;
            blinkTimer = 3.2f;
            TraitCount = 0;
            BuildTag();
            UpdatePips();
            // 客人的首领是房主权威状态的显示/交互镜像：不自行巡逻、回血、出招；仍保留踩踏代理供客人发起请求。
            if (LanWorldSync.IsGuestReplicaMode && body != null)
            {
                body.bodyType = RigidbodyType2D.Kinematic;
                body.velocity = Vector2.zero;
            }
        }

        void BuildTag()
        {
            if (tagRoot != null) return;
            tagRoot = new GameObject("BossTag", typeof(RectTransform));
            tagRoot.transform.SetParent(transform, false);
            var rt = (RectTransform)tagRoot.transform;
            rt.sizeDelta = new Vector2(300f, 154f);
            rt.localPosition = new Vector3(0f, 1.81f, 0f);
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

            var sRt = UiKit.Rect(rt, "State");
            UiKit.Place(sRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -68f), new Vector2(286f, 28f));
            stateText = UiKit.Label(sRt, "", 20, accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddOutline(stateText, new Color(0f, 0f, 0f, 0.9f), 1.0f);

            var tRt = UiKit.Rect(rt, "Trait");
            UiKit.Place(tRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -98f), new Vector2(286f, 26f));
            traitText = UiKit.Label(tRt, TraitLabel, 17, new Color(0.72f, 0.86f, 1f, 0.94f), TextAnchor.MiddleCenter, FontStyle.Normal);
            UiKit.AddOutline(traitText, new Color(0f, 0f, 0f, 0.9f), 1.0f);

            // 首领血条：与菱形耐久读数同样来自 remainingStomps / maxStomps，受击/再生实时变化。
            var barRt = UiKit.Rect(rt, "HpBar");
            UiKit.Place(barRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -129f), new Vector2(264f, 13f));
            var barBg = barRt.gameObject.AddComponent<Image>();
            barBg.sprite = UiSkins.RoundedPanel;
            barBg.type = Image.Type.Sliced;
            barBg.color = new Color(0.035f, 0.045f, 0.07f, 0.95f);
            barBg.raycastTarget = false;
            var fillRt = UiKit.Rect(barRt, "Fill");
            fillRt.anchorMin = new Vector2(0f, 0.19f);
            fillRt.anchorMax = new Vector2(0f, 0.81f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.anchoredPosition = new Vector2(2f, 0f);
            fillRt.sizeDelta = new Vector2(260f, 0f);
            bossHpFill = fillRt.gameObject.AddComponent<Image>();
            bossHpFill.color = new Color(1f, 0.38f, 0.31f, 1f);
            bossHpFill.raycastTarget = false;
        }

        void UpdatePips()
        {
            if (pipsText == null) return;
            var sig = remainingStomps + "|" + IsGuarding + "|" + casting + "|" + IsDefeated;
            if (sig == pipsSignature) return;
            pipsSignature = sig;
            var s = "";
            for (var i = 0; i < maxStomps; i++)
            {
                if (i > 0) s += "  ";
                s += i < remainingStomps ? "◆" : "◇";
            }
            pipsText.text = "踩踏 " + s;
            if (bossHpFill != null)
                bossHpFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, 260f * Mathf.Clamp01((float)remainingStomps / Mathf.Max(1, maxStomps))), 0f);
            if (stateText != null)
            {
                if (IsDefeated) stateText.text = "";
                else if (IsGuarding) stateText.text = "反击中 · 踩踏无效";
                else stateText.text = casting ? "出招中 · 蓄力" : "破绽 · 可踩踏";
                stateText.color = IsGuarding ? new Color(1f, 0.78f, 0.36f) : accent;
            }
        }

        void Update()
        {
            if (IsDefeated) return;

            var gm = GameManager.Instance;
            if (!announced && gm != null && gm.hero != null)
            {
                var d = Vector2.Distance(transform.position, gm.hero.transform.position);
                if (d < 8.5f)
                {
                    announced = true;
                    gm.Toast("守塔首领「" + displayName + "」：" + TraitLabel + "。看准破绽踩头 " + maxStomps + " 下！");
                }
            }

            if (flashTimer > 0f) flashTimer -= Time.deltaTime;
            if (squash > 0f) squash = Mathf.Max(0f, squash - Time.deltaTime * 6f);
            if (hitGuardTimer > 0f)
            {
                hitGuardTimer -= Time.deltaTime;
                if (hitGuardTimer <= 0f)
                {
                    hitGuardTimer = 0f;
                    UpdatePips();
                }
            }

            if (sr != null)
            {
                var guardTint = Color.Lerp(baseVisualColor, new Color(1f, 0.82f, 0.36f, 1f), 0.42f);
                sr.color = flashTimer > 0f ? new Color(1f, 0.55f, 0.45f, 1f)
                    : (IsGuarding ? guardTint : baseVisualColor);
                if (gm != null && gm.hero != null) sr.flipX = gm.hero.transform.position.x < transform.position.x;
            }
            if (visual != null && visual != transform)
            {
                // 纯表现：呼吸起伏 + 被踩后的压扁恢复（碰撞体不动，避免影响踩踏判定）
                var bob = Mathf.Sin(Time.time * 2.4f + phase) * 0.035f;
                visual.localPosition = visualBasePos + new Vector3(0f, bob - squash * 0.10f, 0f);
                visual.localScale = new Vector3(1f + squash * 0.07f, 1f - squash * 0.11f, 1f);
            }

            UpdatePips();
            if (LanWorldSync.IsGuestReplicaMode) return;
            if (gm == null || gm.hero == null || gm.IsGameOver || gm.IsLevelComplete) return;
            // 锁定只看横向是否进入场地范围；玩家站在更高的台阶/平台上（纵向差几格甚至十几格）
            // 仍然会出招并按其真实高度瞄准，不能再靠高低差安全站桩。
            var dx = Mathf.Abs(gm.hero.transform.position.x - transform.position.x);
            var dy = Mathf.Abs(gm.hero.transform.position.y - transform.position.y);
            UpdateTraits(Time.deltaTime, gm, dx, dy);
            if (casting) return;
            if (dx < 13f && dy < 30f)
            {
                attackTimer -= Time.deltaTime;
                if (attackTimer <= 0f)
                {
                    attackTimer = 999f;
                    StartCoroutine(AttackRoutine());
                }
            }
            else attackTimer = Mathf.Max(attackTimer, 1.3f);
        }

        /// <summary>
        /// 五个首领各有一个改变打法的专属特性（不是只换弹幕贴图）：
        ///   0 苔冠王虫 苔甲再生：7 秒没有有效踩中会恢复 1 点（把“拖时间”变成代价）
        ///   1 逐风枭王 阵风压制：周期性把站立 Hero 横向吹离（按住 S 下蹲可稳住）
        ///   2 星辉石像 星辉反震：护体期间的贪踩不仅无效，还会反震 1 心并击退
        ///   3 裂晶蛛后 裂隙闪现：破绽期间周期性从场地一端瞬移到另一端（需要追位）
        ///   4 岩浆怪王 熔火报复：每次有效踩中立刻在 Hero 脚下迫降一发岩浆池弹
        /// </summary>
        void UpdateTraits(float dt, GameManager gm, float dx, float dy)
        {
            var h = gm.hero;
            if (themeIndex == 0 && announced && remainingStomps < maxStomps)
            {
                mossNoHitTimer -= dt;
                if (mossNoHitTimer <= 0f)
                {
                    mossNoHitTimer = 7f;
                    remainingStomps = Mathf.Min(maxStomps, remainingStomps + 1);
                    TraitCount++;
                    UpdatePips();
                    BossFx.Spawn("ring", transform.position + Vector3.up * 0.3f, new Vector2(0.4f, 0.3f), new Vector2(2.1f, 1.3f), 0.5f,
                        new Color(0.55f, 1f, 0.62f, 0.75f), 0f, 0f, 1f);
                    Sound.Play("lucky_reveal");
                    gm.Toast("苔冠王虫·苔甲再生：7秒没被踩住，恢复了1点踩踏耐久！");
                }
            }
            else if (themeIndex == 1 && announced && dx < 12.5f && dy < 24f)
            {
                windGustTimer -= dt;
                if (windGustTimer <= 0f)
                {
                    windGustTimer = 4.6f;
                    if (!h.IsCrouching)
                    {
                        var dir = h.transform.position.x >= transform.position.x ? 1f : -1f;
                        h.ApplyCrouchTrialWind(dir * 8.5f, Time.time + 0.62f);
                        TraitCount++;
                        BossFx.Spawn("bossfx_wind", h.transform.position + new Vector3(0f, 0.35f, 0f),
                            new Vector2(0.35f, 0.35f), new Vector2(1.1f, 0.9f), 0.42f, new Color(0.62f, 1f, 0.98f, 0.8f), 0f, 0f, 1f);
                        if (Time.time >= traitNoticeAt)
                        {
                            traitNoticeAt = Time.time + 3f;
                            gm.Toast("逐风枭王·阵风压制：站着会被吹离场地，按住 S 下蹲可稳住！");
                        }
                    }
                }
            }
            else if (themeIndex == 3 && announced && !casting && hitGuardTimer <= 0f && dx < 13f && dy < 30f)
            {
                blinkTimer -= dt;
                if (blinkTimer <= 0f)
                {
                    blinkTimer = PhaseIndex == 2 ? 2.6f : 4.0f;
                    BlinkCrystal();
                }
            }
        }

        void BlinkCrystal()
        {
            var cur = transform.position.x;
            var tx = Mathf.Abs(cur - moveMinX) > Mathf.Abs(cur - moveMaxX) ? moveMinX : moveMaxX;
            if (Mathf.Abs(tx - cur) < 0.2f) tx = cur < (moveMinX + moveMaxX) * 0.5f ? moveMaxX : moveMinX;
            if (Mathf.Abs(tx - cur) < 0.15f) return;
            var old = transform.position;
            blinkTargetX = tx;
            blinkHoldUntil = Time.time + 0.45f;
            transform.position = new Vector3(tx, old.y, old.z);
            if (body != null) body.position = new Vector2(tx, homeY);
            TraitCount++;
            BossFx.Spawn("ring", old + Vector3.up * 0.2f, new Vector2(0.3f, 0.25f), new Vector2(1.5f, 1.1f), 0.32f,
                new Color(accent.r, accent.g, accent.b, 0.82f), 0f, 0f, 1f);
            BossFx.Spawn("bossfx_crystal", new Vector3(tx, old.y + 0.25f, old.z), new Vector2(0.25f, 0.25f), new Vector2(0.85f, 0.85f), 0.36f,
                new Color(0.62f, 1f, 0.94f, 0.85f), 0.25f, 160f, 1f);
        }

        void DropMagmaRetaliation(HeroController hero)
        {
            if (hero == null) return;
            var baseX = LevelCatalog.OriginX;
            var len = LevelCatalog.All()[Mathf.Clamp(themeIndex, 0, 4)].length;
            var tx = Mathf.Clamp(hero.transform.position.x, baseX + 1.2f, baseX + len - 1.5f);
            float gy;
            if (!BossFx.TryGroundY(tx, Mathf.Max(transform.position.y, hero.transform.position.y) + 2f, 26f, out gy)) return;
            var origin = (Vector2)transform.position + new Vector2(0f, 0.32f);
            const float T = 0.68f;
            const float g = 20f;
            var vel = new Vector2((tx - origin.x) / T, (gy + 0.26f - origin.y + 0.5f * g * T * T) / T);
            BossProjectile.SpawnMagmaBomb(origin, vel, gy);
            TraitCount++;
            BossFx.Spawn("ring", new Vector3(tx, gy + 0.06f, 0f), new Vector2(0.25f, 0.16f), new Vector2(1.0f, 0.52f), 0.38f,
                new Color(1f, 0.52f, 0.2f, 0.8f), 0f, 0f, 1f);
        }

        void FixedUpdate()
        {
            if (IsDefeated || body == null || casting) return;
            if (LanWorldSync.IsGuestReplicaMode) return;
            var gm = GameManager.Instance;
            if (gm != null && (gm.IsGameOver || gm.IsLevelComplete)) return;

            if (themeIndex == 3 && Time.time < blinkHoldUntil)
            {
                body.MovePosition(new Vector2(blinkTargetX, homeY));
                return;
            }
            moveClock += Time.fixedDeltaTime * MovePace;
            if (themeIndex == 1)
            {
                // 风廊：枭王在灯塔高台上空来回滑翔，并上下浮动（不是站桩）。
                var nx = Mathf.Lerp(moveMinX, moveMaxX, Mathf.PingPong(moveClock * 0.48f + 0.08f, 1f));
                var ny = homeY + 0.38f + Mathf.Sin(moveClock * 2.3f + phase) * 0.20f;
                body.MovePosition(new Vector2(nx, ny));
            }
            else
            {
                var norm = 0.27f;
                switch (themeIndex)
                {
                    case 2: norm = 0.30f; break;
                    case 3: norm = 0.44f; break;
                    case 4: norm = 0.24f; break;
                }
                var nx = Mathf.Lerp(moveMinX, moveMaxX, Mathf.PingPong(moveClock * norm + 0.13f, 1f));
                body.MovePosition(new Vector2(nx, homeY));
            }
        }

        static bool AliveForAttack(GameManager gm)
        {
            return gm != null && gm.hero != null && !gm.IsGameOver && !gm.IsLevelComplete;
        }

        IEnumerator AttackRoutine()
        {
            if (IsDefeated) yield break;
            casting = true;
            attackTimer = 999f;
            switch (themeIndex)
            {
                case 0: yield return AttackMoss(); break;
                case 1: yield return AttackWind(); break;
                case 2: yield return AttackStar(); break;
                case 3: yield return AttackCrystal(); break;
                default: yield return AttackMagma(); break;
            }
            casting = false;
            if (!IsDefeated) attackTimer = attackInterval * RepeatIntervalScale;
            UpdatePips();
        }

        // ---- 苔径：孢子团弹（蓄力 + 会落地弹跳的扇形孢子球；血量越低扇面越宽）
        IEnumerator AttackMoss()
        {
            var gm = GameManager.Instance;
            if (!AliveForAttack(gm)) yield break;
            squash = 1f;
            Sound.Play("spring");
            BossFx.Spawn("ring", transform.position + new Vector3(0f, 0.25f, 0f), new Vector2(0.6f, 0.35f), new Vector2(1.9f, 1.1f), 0.48f, new Color(0.62f, 1f, 0.64f, 0.72f), 0f, 0f, 1f);
            for (var i = 0; i < 6; i++)
            {
                var sx = (i % 2 == 0 ? -1f : 1f) * (0.45f + (i % 3) * 0.14f);
                BossFx.Spawn("particle", transform.position + new Vector3(sx, 0.3f + i * 0.1f, 0f),
                    new Vector2(0.38f, 0.38f), new Vector2(0.06f, 0.06f), 0.5f,
                    new Color(0.62f, 1f, 0.64f, 0.8f), 0.45f, 0f, 1f);
            }
            yield return new WaitForSeconds(0.55f * WindupScale);
            if (!AliveForAttack(gm) || IsDefeated) yield break;
            var dir = gm.hero.transform.position.x >= transform.position.x ? 1 : -1;
            var origin = (Vector2)transform.position + new Vector2(dir * 0.95f, 0.28f);
            // 三发孢子都按玩家当前所在高度（台阶/平台也算）求解抛物线；
            // 不再固定低抛，所以站在高台上也会被锁定。
            var hc = gm.hero.GetComponent<Collider2D>();
            var target = (Vector2)(hc != null ? hc.bounds.center : gm.hero.transform.position);
            const float g = 18f;
            var shots = PhaseIndex == 0 ? 3 : PhaseIndex == 1 ? 4 : 5;
            for (var i = 0; i < shots; i++)
            {
                var fan = i - (shots - 1) * 0.5f;
                var tx = target.x + fan * 0.58f;
                var ty = target.y + Mathf.Abs(fan) * 0.12f;
                var T = Mathf.Clamp(Mathf.Abs(tx - origin.x) / 4.4f, 0.58f, 1.15f) + i * 0.04f;
                var vx = (tx - origin.x) / T;
                var vy = (ty - origin.y + 0.5f * g * T * T) / T;
                BossProjectile.SpawnSpore(origin + new Vector2(0f, 0.05f * fan), new Vector2(vx, vy));
            }
        }

        // ---- 风廊：横掠风刃（振翼蓄风 + 在玩家所在高度放出高速新月风刃，台阶上也够得到）
        IEnumerator AttackWind()
        {
            var gm = GameManager.Instance;
            if (!AliveForAttack(gm)) yield break;
            squash = 1f;
            Sound.Play("dash");
            BossFx.Spawn("ring", transform.position, new Vector2(0.5f, 0.4f), new Vector2(2.4f, 1.7f), 0.5f, new Color(0.55f, 1f, 0.98f, 0.65f), 0f, 0f, 1f);
            var dir = gm.hero.transform.position.x >= transform.position.x ? 1 : -1;
            BossFx.Spawn("bossfx_wind", transform.position + new Vector3(-dir * 0.85f, 0.05f, 0f),
                new Vector2(0.35f, 0.35f), new Vector2(0.85f, 0.75f), 0.45f, new Color(1f, 0.8f, 0.55f, 0.8f), 0f, 0f, 1f);
            BossFx.Spawn("bossfx_wind", transform.position + new Vector3(dir * 0.85f, -0.05f, 0f),
                new Vector2(0.35f, 0.35f), new Vector2(0.85f, 0.75f), 0.45f, new Color(0.72f, 1f, 0.98f, 0.85f), 0f, 0f, 1f);
            yield return new WaitForSeconds(0.55f * WindupScale);
            if (!AliveForAttack(gm) || IsDefeated) yield break;
            var hc = gm.hero.GetComponent<Collider2D>();
            var targetY = hc != null ? hc.bounds.center.y : gm.hero.transform.position.y;
            var origin = new Vector2(transform.position.x + dir * 1.0f, targetY);
            var blades = PhaseIndex == 0 ? 1 : PhaseIndex == 1 ? 2 : 3;
            for (var i = 0; i < blades; i++)
            {
                var off = blades == 1 ? 0f : (i - (blades - 1) * 0.5f) * 0.86f;
                BossProjectile.SpawnWindBlade(origin + new Vector2(0f, off), dir);
            }
        }

        // ---- 高塔：星辉坠雨（三道地面星纹预警后，垂直落下星箭）
        IEnumerator AttackStar()
        {
            var gm = GameManager.Instance;
            if (!AliveForAttack(gm)) yield break;
            squash = 1f;
            Sound.Play("lucky_reveal");
            BossFx.Spawn("ring", transform.position + new Vector3(0f, 0.5f, 0f), new Vector2(0.6f, 0.5f), new Vector2(2.6f, 2.0f), 0.55f, new Color(0.74f, 0.66f, 1f, 0.7f), 0f, 0f, 1f);
            for (var i = 0; i < 4; i++)
                BossFx.Spawn("sparkle", transform.position + new Vector3(-0.45f + i * 0.3f, 0.6f + (i % 2) * 0.25f, 0f),
                    new Vector2(0.5f, 0.5f), new Vector2(1.2f, 1.2f), 0.6f, new Color(0.82f, 0.8f, 1f, 0.8f), 0.6f, 90f, 1f);

            var targets = new List<Vector2>();
            var hx = gm.hero.transform.position.x;
            var baseX = LevelCatalog.OriginX;
            var len = LevelCatalog.All()[Mathf.Clamp(themeIndex, 0, 4)].length;
            var offsets = PhaseIndex == 0 ? new[] { -1.8f, 0f, 1.8f }
                : PhaseIndex == 1 ? new[] { -2.4f, -1.2f, 0f, 1.2f, 2.4f }
                : new[] { -3f, -1.5f, 0f, 1.5f, 3f };
            for (var i = 0; i < offsets.Length; i++)
            {
                var tx = Mathf.Clamp(hx + offsets[i], baseX + 1.2f, baseX + len - 1.5f);
                var dup = false;
                foreach (var t in targets) if (Mathf.Abs(t.x - tx) < 0.7f) { dup = true; break; }
                if (dup) continue;
                float gy;
                if (!BossFx.TryGroundY(tx, gm.hero.transform.position.y + 1.5f, 32f, out gy)) continue;
                targets.Add(new Vector2(tx, gy));
                BossFx.Spawn("ring", new Vector3(tx, gy + 0.07f), new Vector2(0.35f, 0.2f), new Vector2(1.25f, 0.72f), 0.85f, new Color(1f, 0.82f, 0.48f, 0.8f), 0f, 0f, 1f);
                BossFx.Spawn("sparkle", new Vector3(tx, gy + 0.28f), new Vector2(0.7f, 0.7f), new Vector2(1.9f, 1.9f), 0.85f, new Color(0.82f, 0.82f, 1f, 0.8f), 0.35f, 120f, 1f);
            }
            yield return new WaitForSeconds(0.85f * WindupScale);
            if (!AliveForAttack(gm) || IsDefeated) yield break;
            foreach (var t in targets)
                BossProjectile.SpawnStarBolt(new Vector2(t.x, t.y + 8f), t.y);
        }

        // ---- 裂缝：地脉晶簇（快速潜行 + 在玩家脚下所在台阶/平台上一路刺出的晶柱波）
        IEnumerator AttackCrystal()
        {
            var gm = GameManager.Instance;
            if (!AliveForAttack(gm)) yield break;
            squash = 1f;
            Sound.Play("lucky_hit");
            BossFx.Spawn("ring", transform.position + new Vector3(0f, 0.3f, 0f), new Vector2(0.45f, 0.3f), new Vector2(2.1f, 1.2f), 0.45f, new Color(0.38f, 1f, 0.88f, 0.7f), 0f, 0f, 1f);
            BossFx.Spawn("bossfx_crystal", transform.position + new Vector3(0f, 0.15f, 0f), new Vector2(0.25f, 0.25f), new Vector2(0.6f, 0.6f), 0.42f, new Color(0.55f, 1f, 0.93f, 0.8f), 0.3f, 180f, 1f);
            yield return new WaitForSeconds(0.45f * WindupScale);
            if (!AliveForAttack(gm) || IsDefeated) yield break;
            var dir = gm.hero.transform.position.x >= transform.position.x ? 1 : -1;
            var hx = gm.hero.transform.position.x;
            // 从玩家脚边前方两格起，依次扫过玩家所在位置；用足够高的射线起点，
            // 这样玩家站在台阶/高台上时，晶柱也会从那一层地面刺出，而不是只在下层放空。
            var startX = hx - dir * 2f * 1.10f;
            var fromY = Mathf.Max(gm.hero.transform.position.y, transform.position.y) + 2f;
            var baseX = LevelCatalog.OriginX;
            var len = LevelCatalog.All()[Mathf.Clamp(themeIndex, 0, 4)].length;
            var spires = PhaseIndex == 0 ? 7 : PhaseIndex == 1 ? 9 : 11;
            var stepDelay = PhaseIndex == 2 ? 0.072f : 0.09f;
            for (var i = 0; i < spires; i++)
            {
                var x = startX + dir * i * 1.10f;
                if (x < baseX + 1.2f || x > baseX + len - 1.5f) continue;
                float gy;
                if (BossFx.TryGroundY(x, fromY, 32f, out gy))
                {
                    BossProjectile.SpawnCrystalSpire(new Vector2(x, gy));
                    BossFx.Spawn("ring", new Vector3(x, gy + 0.05f), new Vector2(0.2f, 0.12f), new Vector2(0.85f, 0.45f), 0.25f, new Color(0.35f, 1f, 0.88f, 0.75f), 0f, 0f, 1f);
                }
                yield return new WaitForSeconds(stepDelay);
                if (IsDefeated) yield break;
            }
        }

        // ---- 熔心：熔岩爆弹（高举蓄火 + 三发抛物线岩浆弹，落地留短时熔池）
        IEnumerator AttackMagma()
        {
            var gm = GameManager.Instance;
            if (!AliveForAttack(gm)) yield break;
            squash = 1f;
            Sound.Play("lucky_roll");
            BossFx.Spawn("ring", transform.position + new Vector3(0f, 0.2f, 0f), new Vector2(0.5f, 0.35f), new Vector2(2.2f, 1.3f), 0.55f, new Color(1f, 0.5f, 0.2f, 0.75f), 0f, 0f, 1f);
            BossFx.Spawn("bossfx_magma", transform.position + new Vector3(0f, 0.45f, 0f), new Vector2(0.3f, 0.3f), new Vector2(1.0f, 1.0f), 0.5f, new Color(1f, 0.85f, 0.5f, 0.85f), 0.45f, 140f, 1f);
            yield return new WaitForSeconds(0.6f * WindupScale);
            if (!AliveForAttack(gm) || IsDefeated) yield break;

            var hx = gm.hero.transform.position.x;
            var baseX = LevelCatalog.OriginX;
            var len = LevelCatalog.All()[Mathf.Clamp(themeIndex, 0, 4)].length;
            var offsets = PhaseIndex == 0 ? new[] { -1.55f, 0f, 1.55f }
                : PhaseIndex == 1 ? new[] { -2.3f, -0.77f, 0.77f, 2.3f }
                : new[] { -3f, -1.5f, 0f, 1.5f, 3f };
            var origin = (Vector2)transform.position + new Vector2(0f, 0.32f);
            const float g = 20f;
            for (var i = 0; i < offsets.Length; i++)
            {
                var tx = Mathf.Clamp(hx + offsets[i], baseX + 1.2f, baseX + len - 1.5f);
                float gy;
                if (BossFx.TryGroundY(tx, Mathf.Max(transform.position.y, gm.hero.transform.position.y) + 2f, 26f, out gy))
                {
                    var T = 0.9f + i * 0.14f;
                    var vel = new Vector2((tx - origin.x) / T, (gy + 0.26f - origin.y + 0.5f * g * T * T) / T);
                    BossProjectile.SpawnMagmaBomb(origin + new Vector2(0f, 0.12f), vel, gy);
                    BossFx.Spawn("ring", origin, new Vector2(0.2f, 0.2f), new Vector2(0.9f, 0.9f), 0.25f, new Color(1f, 0.55f, 0.22f, 0.8f), 0f, 0f, 1f);
                }
                yield return new WaitForSeconds(0.12f);
                if (IsDefeated) yield break;
            }
        }

        /// <summary>
        /// 由 EnemyContact 的踩踏判定调用。房主是本关首领的权威模拟端；客人只发送一次踩踏请求，
        /// 不自行扣首领血量，由房主校验护体/出招状态后广播权威状态。
        /// </summary>
        public bool TakeStomp(HeroController hero)
        {
            if (IsDefeated) return false;
            if (LanWorldSync.IsGuestReplica)
            {
                if (hitGuardTimer > 0f) return false;
                return LanWorldSync.RequestBossStomp(this);
            }
            return ApplyStompCore(hero);
        }

        /// <summary>房主收到客人的踩踏请求后调用（不替客人触发近身反伤类的角色专属效果）。</summary>
        internal bool ApplyGuestStompRequest()
        {
            if (IsDefeated || hitGuardTimer > 0f) return false;
            return ApplyStompCore(null);
        }

        bool ApplyStompCore(HeroController hero)
        {
            if (IsDefeated) return false;
            if (hitGuardTimer > 0f)
            {
                // 护体反击中贪踩：照样被弹开，但首领不受伤、正在蓄的招也绝不会被打断。
                if (Time.time >= blockedNoticeAt && GameManager.Instance != null)
                {
                    blockedNoticeAt = Time.time + 1.25f;
                    GameManager.Instance.Toast("首领护体反击中——踩踏无效！躲完这招，等它露出破绽再踩");
                }
                flashTimer = Mathf.Max(flashTimer, 0.07f);
                BossFx.Spawn("ring", transform.position + Vector3.up * 0.35f, new Vector2(0.35f, 0.3f), new Vector2(1.5f, 1.15f), 0.2f,
                    new Color(1f, 0.82f, 0.36f, 0.78f), 0f, 0f, 1f);
                // 星辉石像专属：护体时贪踩不只是无效，还会被石刺反震掉 1 心并击退。
                if (themeIndex == 2 && hero != null && GameManager.Instance != null && !GameManager.Instance.IsInvulnerable)
                {
                    var rdir = hero.transform.position.x >= transform.position.x ? 1f : -1f;
                    hero.ApplyKnockback(rdir * 7.5f, 8.5f);
                    TraitCount++;
                    GameManager.Instance.DamageHero(1, "星辉石像·星辉反震：护体反击期间不能贪踩");
                }
                return false;
            }

            remainingStomps = Mathf.Max(0, remainingStomps - 1);
            flashTimer = 0.24f;
            squash = 1f;
            hitGuardTimer = GuardDuration;
            mossNoHitTimer = 7f;
            if (themeIndex == 3) blinkTimer = Mathf.Max(blinkTimer, 0.8f);
            UpdatePips();

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Hit(transform.position + Vector3.up * 0.45f, 1);
                fx.Ring(transform.position + Vector3.up * 0.35f);
            }
            BossFx.Spawn(hitFxKey, transform.position + Vector3.up * 0.35f, new Vector2(0.45f, 0.45f), new Vector2(1.35f, 1.35f), 0.38f,
                new Color(accent.r, accent.g, accent.b, 0.9f), 0.22f, themeIndex == 1 ? 0f : 55f, 1f);

            var gm = GameManager.Instance;
            if (remainingStomps > 0)
            {
                Sound.Play("stomp");
                // 不 StopAllCoroutines：原来踩一下就能打断所有出招，玩家连续弹跳五下时攻击永远放不出来。
                // 正在施放的招继续生效；若当前空闲，则短蓄力后立刻以反击招回应这一脚。
                if (!casting) attackTimer = Mathf.Min(attackTimer, CounterDelay);
                // 岩浆怪王专属：被踩中立刻在 Hero 脚下落一发熔池弹，逼玩家踩完就换位。
                if (themeIndex == 4) DropMagmaRetaliation(hero);
                if (gm != null) gm.Toast("守塔首领「" + displayName + "」还剩 " + remainingStomps + " 次踩踏！它已开始反击，先躲招再踩");
                return true;
            }

            Die();
            return true;
        }

        void Die() { Defeat(false); }

        internal void DieFromNetwork() { if (!IsDefeated) Defeat(true); }

        void Defeat(bool fromNetwork)
        {
            StopAllCoroutines();
            casting = false;
            attackTimer = 999f;
            IsDefeated = true;
            remainingStomps = 0;
            if (col != null) col.enabled = false;
            var contact = GetComponent<EnemyContact>();
            if (contact != null) contact.enabled = false;
            if (visual != null) visual.gameObject.SetActive(false);
            if (tagRoot != null) tagRoot.SetActive(false);

            // 所有在途弹幕、预警圈、熔池一并清掉，胜利后不会被余波补刀。
            BossProjectile.DestroyAll();
            BossProjectile.DestroyAllFx();

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Hit(transform.position + Vector3.up * 0.4f, 1);
                fx.Collect(transform.position + Vector3.up * 0.4f, accent);
                fx.Ring(transform.position + Vector3.up * 0.3f);
            }
            for (var i = 0; i < 5; i++)
            {
                var off = Quaternion.Euler(0f, 0f, i * 72f) * new Vector3(0f, 0.55f, 0f);
                BossFx.Spawn(hitFxKey, transform.position + off, new Vector2(0.45f, 0.45f), new Vector2(1.55f, 1.55f), 0.68f,
                    new Color(accent.r, accent.g, accent.b, 0.95f), 0.75f, i % 2 == 0 ? 110f : -110f, 1f);
            }
            Sound.Play("lucky_burst");

            var gm = GameManager.Instance;
            if (gm != null)
            {
                gm.OnEnemyDefeated();
                gm.OnBossDefeated(this);
            }
        }

        /// <summary>房主发送的权威快照内容；位置以千分之一格整数表示，避免不同系统语言的小数解析差异。</summary>
        internal string BuildNetworkSnapshot()
        {
            var p = transform.position;
            return remainingStomps + "|" + Mathf.Max(0, Mathf.CeilToInt(hitGuardTimer * 1000f)) + "|"
                   + (casting ? 1 : 0) + "|" + (IsDefeated ? 1 : 0) + "|"
                   + Mathf.RoundToInt(p.x * 1000f) + "|" + Mathf.RoundToInt(p.y * 1000f);
        }

        /// <summary>客人只应用房主快照；真正死亡时执行一次本端击败表现/计数，之后随快照保持消失。</summary>
        internal void ApplyNetworkSnapshot(int rem, float guard, bool hostCasting, bool defeated, Vector2 pos)
        {
            if (!LanWorldSync.IsGuestReplicaMode) return;
            if (defeated)
            {
                if (body != null) body.velocity = Vector2.zero;
                if (!IsDefeated) DieFromNetwork();
                return;
            }
            if (IsDefeated) return;
            remainingStomps = Mathf.Clamp(rem, 0, Mathf.Max(1, maxStomps));
            hitGuardTimer = Mathf.Max(0f, guard);
            casting = hostCasting;
            if (body != null)
            {
                body.bodyType = RigidbodyType2D.Kinematic;
                body.position = pos;
                body.velocity = Vector2.zero;
            }
            transform.position = new Vector3(pos.x, pos.y, transform.position.z);
            UpdatePips();
        }
    }
}
