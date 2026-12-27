using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 灯蛾：在领地内自由漂移。
    /// 追击规则改为"冲刺式"：靠近一次后必须退回领地中心休息，
    /// 不会一直黏着玩家，给玩家留下通过窗口。
    /// </summary>
    public class MothEnemy : MonoBehaviour
    {
        [Header("漂移")]
        public float driftSpeed = 1.7f;
        public float verticalRange = 2.8f;
        public float horizontalRange = 3.4f;

        [Header("领地")]
        public float leashRadius = 5.5f;
        public float aggroRadius = 5.0f;

        [Header("攻击节奏")]
        [Tooltip("一次俯冲持续多久")]
        public float swoopDuration = 1.4f;
        [Tooltip("俯冲后必须回巢休息多久")]
        public float restDuration = 2.2f;
        [Tooltip("两次俯冲之间最短间隔")]
        public float attackCooldown = 2.5f;

        public int health = 1;

        enum Mode { Drift, Swoop, Rest }

        Rigidbody2D body;
        SpriteRenderer sr;
        Animator anim;
        Vector2 home;
        float noiseSeed;
        float t;
        bool dead;
        float flash;
        float sleepTimer;
        float fractureUntil;
        int fractureBonus;
        int maxHealth;

        public int CurrentHealth { get { return Mathf.Max(0, health); } }
        public int MaxHealth { get { return Mathf.Max(1, maxHealth); } }
        /// <summary>夜祈夜星命中后的入眠剩余秒数（不扣血；受击会醒）。</summary>
        public float SleepRemaining { get { return Mathf.Max(0f, sleepTimer); } }
        public bool IsAsleep { get { return sleepTimer > 0f && !dead; } }
        public bool IsFractured { get { return Time.time < fractureUntil && !dead; } }
        public bool IsDefeated { get { return dead; } }
        internal Vector3 NetworkAnchor { get { return home; } }

        Mode mode = Mode.Drift;
        float modeTimer;
        float cooldownTimer;
        Vector2 swoopTarget;

        public bool IsChasing { get { return mode == Mode.Swoop; } }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            sr = GetComponent<SpriteRenderer>();
            anim = GetComponent<Animator>();
            home = transform.position;
            noiseSeed = Random.Range(0f, 1000f);
            modeTimer = Random.Range(0.5f, 2f);
            maxHealth = Mathf.Max(1, health);
        }

        void Update()
        {
            if (dead) return;

            t += Time.deltaTime;

            if (flash > 0f)
            {
                flash -= Time.deltaTime;
                if (sr != null) sr.color = flash > 0f ? new Color(1f, 0.45f, 0.45f) : Color.white;
            }

            if (anim != null && anim.runtimeAnimatorController != null)
            {
                // Animator 状态机：Drift(0) / Swoop(1) / Rest(2)，三态用不同播放速度
                anim.SetInteger("Mode", (int)mode);
            }
            else if (sr != null)
            {
                // 兜底：动画资产缺失时旧代码切帧
                var f = Mathf.FloorToInt(t * 9f) % 4;
                var s = Art.Get("moth_" + f);
                if (s != null) sr.sprite = s;
            }
            if (sr != null && flash <= 0f) sr.color = IsFractured ? new Color(1f, 0.88f, 0.59f, 1f) : Color.white;
        }

        void FixedUpdate()
        {
            if (dead || body == null) return;

            if (sleepTimer > 0f)
            {
                sleepTimer -= Time.fixedDeltaTime;
                body.velocity = Vector2.zero;
                return;
            }

            var hero = GameManager.Instance != null ? GameManager.Instance.hero : null;
            var pos = (Vector2)transform.position;
            var distFromHome = Vector2.Distance(pos, home);

            // 硬性领地限制：无论如何不许出圈
            if (distFromHome > leashRadius)
            {
                mode = Mode.Rest;
                modeTimer = Mathf.Max(modeTimer, 0.6f);
                body.velocity = (home - pos).normalized * driftSpeed * EnemyContact.SpeedFactor * 3.2f;
                return;
            }

            if (cooldownTimer > 0f) cooldownTimer -= Time.fixedDeltaTime;
            if (modeTimer > 0f) modeTimer -= Time.fixedDeltaTime;

            switch (mode)
            {
                case Mode.Drift:
                    Drift();
                    // 满足条件才发起俯冲
                    if (modeTimer <= 0f && cooldownTimer <= 0f && hero != null)
                    {
                        var distToHero = Vector2.Distance(pos, (Vector2)hero.transform.position);
                        if (distToHero < aggroRadius)
                        {
                            // 只朝领地内的方向俯冲
                            var heroPos = (Vector2)hero.transform.position;
                            if (Vector2.Distance(heroPos, home) < leashRadius)
                            {
                                swoopTarget = heroPos;
                                mode = Mode.Swoop;
                                modeTimer = swoopDuration;
                            }
                        }
                    }
                    break;

                case Mode.Swoop:
                    {
                        var dir = (swoopTarget - pos);
                        // 到点或超时就转入休息
                        if (dir.magnitude < 0.6f || modeTimer <= 0f)
                        {
                            mode = Mode.Rest;
                            modeTimer = restDuration;
                            cooldownTimer = attackCooldown;
                            body.velocity = Vector2.zero;
                            return;
                        }
                        body.velocity = dir.normalized * driftSpeed * EnemyContact.SpeedFactor * 2.6f;
                        if (sr != null && Mathf.Abs(dir.x) > 0.05f) sr.flipX = dir.x < 0f;
                    }
                    break;

                case Mode.Rest:
                    {
                        // 回巢休息，给玩家通过的时间
                        var toHome = home - pos;
                        if (toHome.magnitude > 0.4f)
                        {
                            body.velocity = toHome.normalized * driftSpeed * EnemyContact.SpeedFactor * 1.6f;
                        }
                        else
                        {
                            body.velocity = Vector2.zero;
                        }

                        if (modeTimer <= 0f)
                        {
                            mode = Mode.Drift;
                            modeTimer = Random.Range(1.2f, 2.5f);
                        }
                    }
                    break;
            }
        }

        void Drift()
        {
            var pos = (Vector2)transform.position;
            var nt = Time.time + noiseSeed;

            var targetX = home.x + Mathf.Sin(nt * 0.55f) * horizontalRange;
            var targetY = home.y + Mathf.Sin(nt * 0.9f) * verticalRange * 0.5f
                                 + Mathf.Sin(nt * 0.37f) * verticalRange * 0.5f;

            var toTarget = new Vector2(targetX, targetY) - pos;
            body.velocity = toTarget.magnitude > 0.1f
                ? toTarget.normalized * driftSpeed
                : Vector2.zero;

            if (sr != null && Mathf.Abs(body.velocity.x) > 0.05f) sr.flipX = body.velocity.x < 0f;
        }

        public void TakeDamage(int amount, int fromSign)
        {
            if (dead) return;

            if (Time.time < fractureUntil) amount += fractureBonus;
            health -= amount;
            flash = 0.2f;
            sleepTimer = 0f; // 受到伤害会惊醒

            if (body != null) body.velocity = new Vector2(fromSign * 9f, 5f);

            if (health <= 0) Die();
        }

        /// <summary>夜祈「夜星入梦」：不造成伤害，只让灯蛾悬停入眠；可被任意伤害惊醒。</summary>
        public void Sleep(float seconds)
        {
            if (dead) return;
            sleepTimer = Mathf.Max(sleepTimer, seconds);
            if (body != null) body.velocity = Vector2.zero;
        }

        /// <summary>琳奈【折光】：不直接扣血，只让本目标在一段时间内受到的每次伤害增加 bonus。</summary>
        public void MarkFracture(float seconds, int bonus)
        {
            if (dead) return;
            if (Time.time >= fractureUntil) fractureBonus = 0;
            fractureUntil = Mathf.Max(fractureUntil, Time.time + seconds);
            fractureBonus = Mathf.Max(fractureBonus, bonus);
        }

        void Die() { Defeat(false); }

        /// <summary>队友先击败时，本端对同一只怪执行一次真实击败（只统计一次，不回发事件）。</summary>
        internal void ApplyNetworkDefeat() { if (!dead) Defeat(true); }

        void Defeat(bool fromNetwork)
        {
            dead = true;
            sleepTimer = 0f;
            fractureUntil = 0f; fractureBonus = 0;

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Hit(transform.position, 1);
                fx.Collect(transform.position, new Color(0.85f, 0.9f, 1f));
            }

            CodexCatalog.DiscoverEnemy("moth");
            if (GameManager.Instance != null) GameManager.Instance.OnEnemyDefeated();
            Sound.Play("stomp");

            if (!fromNetwork && LanWorldSync.Instance != null) LanWorldSync.Instance.NotifyEnemyDefeated("moth", this);

            // 不销毁：回收进 EnemyPool；玩家受伤回检查点不会复活（整关重开才刷新敌人）
            EnemyPool.Release("moth", gameObject);
        }

        /// <summary>从对象池重新激活：把状态恢复到刚生成时的样子。</summary>
        public void ReviveFromPool()
        {
            dead = false;
            health = maxHealth;
            flash = 0f;
            sleepTimer = 0f;
            fractureUntil = 0f; fractureBonus = 0;
            mode = Mode.Drift;
            modeTimer = Random.Range(0.5f, 2f);
            cooldownTimer = 0f;
            t = 0f;
            transform.position = home;
            if (sr != null) sr.color = Color.white;
            if (anim != null) anim.SetInteger("Mode", (int)Mode.Drift);
            if (body != null)
            {
                body.simulated = true;
                body.velocity = Vector2.zero;
            }
        }

        void OnDrawGizmosSelected()
        {
            var c = Application.isPlaying ? (Vector3)home : transform.position;
            Gizmos.color = new Color(1f, 0.55f, 0.2f, 0.8f);
            Gizmos.DrawWireSphere(c, leashRadius);
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.4f);
            Gizmos.DrawWireSphere(c, aggroRadius);
        }
    }
}
