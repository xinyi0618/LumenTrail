using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 敌人受击总入口：
    /// 玩家从上方落下 → 踩杀（不扣血）；否则 → 玩家受伤。
    /// 把"踩踏"和"接触伤害"统一到一个脚本里判定，彻底避免两者竞争。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class EnemyContact : MonoBehaviour
    {
        // ---- 全局减速（时光沙漏）
        static float slowFactor = 1f;
        static float slowUntil;

        /// <summary>开启全局减速。factor 0.5 = 敌人速度减半。</summary>
        public static void GrantGlobalSlow(float factor, float duration)
        {
            slowFactor = Mathf.Clamp(factor, 0.1f, 1f);
            slowUntil = Mathf.Max(slowUntil, Time.time + duration);
        }

        /// <summary>当前减速倍率（1 = 正常）。</summary>
        public static float SpeedFactor
        {
            get { return Time.time < slowUntil ? slowFactor : 1f; }
        }

        /// <summary>减速剩余时间。</summary>
        public static float SlowRemaining
        {
            get { return Mathf.Max(0f, slowUntil - Time.time); }
        }

        [Header("踩踏")]
        public float stompBounce = 16f;
        [Tooltip("踩踏判定：玩家底部高于敌人顶部的容差")]
        public float stompTolerance = 0.55f;

        [Header("受伤")]
        public int damage = 1;
        public float knockX = 11f;
        public float knockY = 7f;

        Collider2D col;
        Collider2D touchingHero;
        float stompCooldown;

        void Awake()
        {
            col = GetComponent<Collider2D>();
            // 普通怪物靠近显示名字+血条；首领已有更完整的专属状态牌（BossEnemy.BuildTag 里加血条）。
            if (GetComponent<BossEnemy>() == null && GetComponent<EnemyNameplate>() == null)
                gameObject.AddComponent<EnemyNameplate>();
        }

        void Update()
        {
            if (stompCooldown > 0f) stompCooldown -= Time.deltaTime;

            if (col == null || GameManager.Instance == null) return;

            // 关键兜底：原先用“最后一次碰撞回调的 collider”当接触对象，但甲虫同时会和
            // 地面瓦片碰撞，OnCollisionStay 会把它覆盖成 T_xx_y；一旦玩家把甲虫挤到墙/角
            // 或双方静止休眠，物理不再回调，等无敌结束也不会再触发接触伤害。
            // 这里每帧用真实的 OverlapBox 看当前是否有 Hero 与甲虫碰撞体重叠，避免
            // 接触对象被地面覆盖、也避免休眠后漏判；离开后自动清空，不会隔空受伤。
            var eb = col.bounds;
            var hits = Physics2D.OverlapBoxAll(new Vector2(eb.center.x, eb.center.y),
                new Vector2(eb.size.x + 0.08f, eb.size.y + 0.08f), 0f);
            Collider2D heroCol = null;
            foreach (var hit in hits)
            {
                if (hit == null) continue;
                if (hit.GetComponent<HeroController>() == null) continue;
                heroCol = hit;
                break;
            }
            touchingHero = heroCol;
            if (touchingHero != null && stompCooldown <= 0f) Handle(touchingHero, null);
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            if (c.collider.GetComponent<HeroController>() == null) return;
            touchingHero = c.collider;
            Handle(c.collider, c.contacts);
        }
        void OnCollisionStay2D(Collision2D c)
        {
            if (c.collider.GetComponent<HeroController>() == null) return;
            touchingHero = c.collider;
            Handle(c.collider, c.contacts);
        }
        void OnCollisionExit2D(Collision2D c) { if (touchingHero == c.collider) touchingHero = null; }
        void OnTriggerEnter2D(Collider2D c) { Handle(c, null); }
        void OnTriggerStay2D(Collider2D c) { Handle(c, null); }

        void Handle(Collider2D other, ContactPoint2D[] contacts)
        {
            if (other == null) return;

            var hero = other.GetComponent<HeroController>();
            if (hero == null) return;
            // 滑铲低姿穿过：首领/甲虫/灯蛾的侧向接触都不能打断滑行（滑铲期间不受伤）。
            if (hero.IsSliding) return;

            if (GameManager.Instance == null) return;
            if (GameManager.Instance.IsGameOver) return;

            // 刚踩过，跳过
            if (stompCooldown > 0f) return;

            if (IsStomp(hero, contacts))
            {
                DoStomp(hero);
                return;
            }

            // 不是踩踏 → 玩家受伤
            if (GameManager.Instance.IsInvulnerable) return;

            var dir = Mathf.Sign(hero.transform.position.x - transform.position.x);
            if (Mathf.Abs(dir) < 0.01f) dir = hero.FacingSign;

            hero.ApplyKnockback(dir * knockX, knockY);
            GameManager.Instance.DamageHero(damage, "被撞到了");
        }

        /// <summary>
        /// 踩踏判定：玩家在下落，且底部接近或高于敌人顶部。
        /// 这是唯一判据，不依赖接触点法线（法线在斜角接触时不可靠）。
        /// </summary>
        bool IsStomp(HeroController hero, ContactPoint2D[] contacts)
        {
            // 必须处于下落状态
            if (hero.VerticalVelocity > 1.0f) return false;

            var heroCol = hero.GetComponent<Collider2D>();
            if (heroCol == null || col == null) return false;

            var heroBottom = heroCol.bounds.min.y;
            var enemyTop = col.bounds.max.y;

            // 玩家底部必须接近敌人顶部（高于或略低于都可）
            var above = heroBottom >= enemyTop - stompTolerance;
            if (!above) return false;

            // 水平方向要重叠
            var hb = heroCol.bounds;
            var eb = col.bounds;
            var overlapX = hb.max.x > eb.min.x && hb.min.x < eb.max.x;
            if (!overlapX) return false;

            // 玩家中心必须在敌人中心之上
            if (hero.transform.position.y < transform.position.y) return false;

            return true;
        }

        void DoStomp(HeroController hero)
        {
            stompCooldown = 0.35f;

            hero.DoStompBounce(stompBounce);
            StompReceiver.LastStompTime = Time.time;
            // 清宵「护体剑光」：踩中敌人（含守塔首领）时凝剑；弹簧/机关弹跳不走这里，不会白给。
            hero.OnStompedEnemy();

            var fx = ParticleFx.Instance;
            // 守塔首领：每次踩踏只扣 1 点（共 5 点），不能用普通敌人的“一脚秒杀”
            var boss = GetComponent<BossEnemy>();
            if (boss != null)
            {
                // 护体反击中的贪踩不算一次有效踩踏：不推进教学、不扣首领血；
                // EnemyContact 仍先给了弹跳，所以玩家会从头顶被弹开而不是卡在首领身上。
                if (boss.TakeStomp(hero)) TutorialGuide.NotifyEnemyStomped();
                return;
            }

            if (fx != null) fx.Hit(transform.position, 1);

            var beetle = GetComponent<BeetleEnemy>();
            if (beetle != null) beetle.TakeDamage(99, 0);

            var moth = GetComponent<MothEnemy>();
            if (moth != null) moth.TakeDamage(99, 0);

            // 只有真正踩到敌人才推进第一关“踩头”教学（踩木箱不算）。
            if (beetle != null || moth != null) TutorialGuide.NotifyEnemyStomped();

            var crate = GetComponent<Crate>();
            if (crate != null) crate.Hit();
        }
    }
}
