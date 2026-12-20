using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 踩踏接收器：玩家从上方落到敌人头顶 → 击杀 + 弹起。
    /// 与 ContactDamage 互斥：判定为踩踏时，本帧不再扣血。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class StompReceiver : MonoBehaviour
    {
        public float bounce = 15f;
        public int damage = 99;

        /// <summary>全局：本物理帧刚刚发生过踩踏，ContactDamage 会跳过。</summary>
        public static float LastStompTime = -10f;

        Collider2D col;
        ContactDamage contact;

        void Awake()
        {
            col = GetComponent<Collider2D>();
            contact = GetComponent<ContactDamage>();
        }

        void OnCollisionEnter2D(Collision2D c) { Check(c); }
        void OnCollisionStay2D(Collision2D c) { Check(c); }

        void Check(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

            // 必须处于下落或水平移动状态（上升中撞到算受伤）
            if (hero.VerticalVelocity > 2f) return;

            var stomp = false;

            // 主判定：接触点法线朝上（玩家在敌上方）
            foreach (var ct in c.contacts)
            {
                if (ct.normal.y > 0.3f) { stomp = true; break; }
            }

            // 兜底判定：玩家底部接近或高于敌人顶部
            if (!stomp)
            {
                var heroCol = hero.GetComponent<CapsuleCollider2D>();
                var heroBottom = heroCol != null ? heroCol.bounds.min.y : hero.transform.position.y - 0.7f;
                var enemyTop = col.bounds.max.y;
                if (heroBottom >= enemyTop - 0.35f) stomp = true;
            }

            if (!stomp) return;

            LastStompTime = Time.time;

            // 玩家弹起
            hero.DoStompBounce(bounce);

            // 敌人受击（甲虫 2 血也会被 99 秒杀）
            var beetle = GetComponent<BeetleEnemy>();
            if (beetle != null) { beetle.TakeDamage(damage, 0); return; }

            var moth = GetComponent<MothEnemy>();
            if (moth != null) { moth.TakeDamage(damage, 0); return; }

            var crate = GetComponent<Crate>();
            if (crate != null) crate.Break();
        }
    }
}
