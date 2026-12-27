using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 苔甲虫：地面巡逻敌人，可被踩杀。
    /// 巡逻时用射线避开自身碰撞体做墙体/悬崖检测。
    /// </summary>
    public class BeetleEnemy : MonoBehaviour
    {
        [Header("移动")]
        public float speed = 2.2f;
        public float patrolRange = 3f;
        public bool startRight = true;
        [Tooltip("掉头后短暂停顿，避免在边缘来回抖动")]
        public float turnPause = 0.35f;

        [Header("战斗")]
        public int health = 2;

        Rigidbody2D body;
        SpriteRenderer sr;
        Collider2D col;
        Animator anim;
        Vector2 home;
        bool right;
        bool dead;
        float t;
        float flash;
        float stun;
        float sleepTimer;
        float fractureUntil;
        int fractureBonus;
        float turnCooldown;
        int maxHealth;

        public int CurrentHealth { get { return Mathf.Max(0, health); } }
        public int MaxHealth { get { return Mathf.Max(1, maxHealth); } }
        /// <summary>夜祈夜星命中后的入眠剩余秒数（不扣血；受击会醒）。</summary>
        public float SleepRemaining { get { return Mathf.Max(0f, sleepTimer); } }
        public bool IsAsleep { get { return sleepTimer > 0f && !dead; } }
        public bool IsFractured { get { return Time.time < fractureUntil && !dead; } }
        public bool IsDefeated { get { return dead; } }
        internal Vector3 NetworkAnchor { get { return home; } }

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<Collider2D>();
            anim = GetComponent<Animator>();
            home = transform.position;
            right = startRight;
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
                // Animator 状态机：Crawl ↔ Stunned（受击 0.22s 内定格）
                anim.SetBool("IsStunned", stun > 0f || sleepTimer > 0f);
            }
            else if (sr != null)
            {
                // 兜底：动画资产缺失时仍用旧的代码切帧
                var f = Mathf.FloorToInt(t * 8f) % 4;
                var s = Art.Get("beetle_" + f);
                if (s != null) sr.sprite = s;
            }
            if (sr != null && flash <= 0f) sr.color = IsFractured ? new Color(1f, 0.88f, 0.59f, 1f) : Color.white;
            if (sr != null) sr.flipX = !right;
        }

        /// <summary>调试用：当前内部状态。</summary>
        public string DebugState
        {
            get
            {
                return "right=" + right +
                       " turnCd=" + turnCooldown.ToString("0.00") +
                       " stun=" + stun.ToString("0.00") +
                       " vel=" + (body != null ? body.velocity.ToString("0.00") : "null") +
                       " pos=" + transform.position.ToString("0.00") +
                       " home=" + home.ToString("0.00");
            }
        }

        void FixedUpdate()
        {
            if (dead || body == null) return;

            if (stun > 0f) { stun -= Time.fixedDeltaTime; return; }

            if (sleepTimer > 0f)
            {
                sleepTimer -= Time.fixedDeltaTime;
                body.velocity = new Vector2(0f, body.velocity.y);
                return;
            }

            if (turnCooldown > 0f)
            {
                turnCooldown -= Time.fixedDeltaTime;
                body.velocity = new Vector2(0f, body.velocity.y);
                return;
            }

            // 检查是否需要掉头（所有条件都不再重复触发冷却）
            var needTurn = false;

            // 1. 超出巡逻范围
            if (right && body.position.x - home.x > patrolRange) needTurn = true;
            else if (!right && body.position.x - home.x < -patrolRange) needTurn = true;

            // 2. 前方有墙或无地面（先记住方向，掉头后再检测会反向）
            if (!needTurn)
            {
                var dir = right ? Vector2.right : Vector2.left;
                if (BlockedAhead(dir) || NoGroundAhead(dir)) needTurn = true;
            }

            if (needTurn)
            {
                right = !right;
                turnCooldown = turnPause;
                body.velocity = new Vector2(0f, body.velocity.y);
                return;
            }

            body.velocity = new Vector2(right ? speed * EnemyContact.SpeedFactor : -speed * EnemyContact.SpeedFactor, body.velocity.y);
        }

        void Turn(bool toRight)
        {
            right = toRight;
        }

        /// <summary>前方是否有墙（排除自身与触发器）。</summary>
        bool BlockedAhead(Vector2 dir)
        {
            if (col == null) return false;

            var b = col.bounds;
            var origin = new Vector2(
                dir.x > 0f ? b.max.x + 0.03f : b.min.x - 0.03f,
                b.center.y);

            var hits = Physics2D.RaycastAll(origin, dir, 0.2f);
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (h.collider == col) continue;
                if (h.collider.isTrigger) continue;
                if (h.collider.GetComponent<BeetleEnemy>() != null) continue;
                if (h.collider.GetComponent<MothEnemy>() != null) continue;
                return true;
            }
            return false;
        }

        /// <summary>
        /// 前方脚下是否还有地面。
        /// 从"身体中部高度"向前方发射一条向下的射线，避免起点落在 tile 内部导致误判。
        /// </summary>
        bool NoGroundAhead(Vector2 dir)
        {
            if (col == null) return false;

            var b = col.bounds;

            // 起点在身体中部高度（一定高于地面），前方约半格
            var probeX = b.center.x + dir.x * 0.5f;
            var probeY = b.center.y;
            var origin = new Vector2(probeX, probeY);

            // 向下探测足够远（能穿过地面顶面）
            var dist = b.extents.y + 0.7f;

            var hits = Physics2D.RaycastAll(origin, Vector2.down, dist);
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (h.collider == col) continue;
                if (h.collider.isTrigger) continue;
                if (h.collider.GetComponent<BeetleEnemy>() != null) continue;
                if (h.collider.GetComponent<MothEnemy>() != null) continue;

                return false;   // 有地面
            }

            return true;   // 前方是空的 → 掉头
        }

        public void TakeDamage(int amount, int fromSign)
        {
            if (dead) return;

            if (Time.time < fractureUntil) amount += fractureBonus;
            health -= amount;
            flash = 0.2f;
            stun = 0.22f;
            sleepTimer = 0f; // 受到伤害会惊醒

            if (body != null) body.velocity = new Vector2(fromSign * 7f, 4.5f);

            if (health <= 0) Die();
            else Sound.Play("stomp");
        }

        /// <summary>夜祈「夜星入梦」：不造成伤害，只让敌人原地入眠；可被任意伤害惊醒。</summary>
        public void Sleep(float seconds)
        {
            if (dead) return;
            sleepTimer = Mathf.Max(sleepTimer, seconds);
            if (body != null) body.velocity = new Vector2(0f, body.velocity.y);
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
            if (body != null) { body.velocity = Vector2.zero; body.simulated = false; }

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Hit(transform.position, 1);
                fx.Collect(transform.position, new Color(0.6f, 0.9f, 0.5f));
            }

            CodexCatalog.DiscoverEnemy("beetle");
            if (GameManager.Instance != null) GameManager.Instance.OnEnemyDefeated();
            Sound.Play("stomp");

            if (!fromNetwork && LanWorldSync.Instance != null) LanWorldSync.Instance.NotifyEnemyDefeated("beetle", this);

            // 不销毁：回收进 EnemyPool；玩家受伤回检查点不会复活（整关重开才刷新敌人）
            EnemyPool.Release("beetle", gameObject);
        }

        /// <summary>从对象池重新激活：把状态恢复到刚生成时的样子。</summary>
        public void ReviveFromPool()
        {
            dead = false;
            health = maxHealth;
            flash = 0f;
            stun = 0f;
            sleepTimer = 0f;
            fractureUntil = 0f; fractureBonus = 0;
            turnCooldown = 0f;
            right = startRight;
            t = 0f;
            transform.position = home;
            if (sr != null) sr.color = Color.white;
            if (anim != null) anim.SetBool("IsStunned", false);
            if (body != null)
            {
                body.simulated = true;
                body.velocity = Vector2.zero;
            }
        }

        void OnDrawGizmosSelected()
        {
            var c = Application.isPlaying ? (Vector3)home : transform.position;
            Gizmos.color = new Color(0.5f, 1f, 0.5f, 0.7f);
            Gizmos.DrawLine(c + Vector3.left * patrolRange, c + Vector3.right * patrolRange);
        }
    }
}
