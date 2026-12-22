using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 接触伤害：玩家撞到敌人受伤。
    /// 只有"明确从上方踩下来"才交给 StompReceiver 处理，
    /// 站在地面/侧向撞击都必须扣血。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class ContactDamage : MonoBehaviour
    {
        public int damage = 1;
        public float knockX = 11f;
        public float knockY = 7f;

        void OnCollisionEnter2D(Collision2D c) { TryHit(c.collider); }
        void OnCollisionStay2D(Collision2D c) { TryHit(c.collider); }
        void OnTriggerEnter2D(Collider2D c) { TryHit(c); }
        void OnTriggerStay2D(Collider2D c) { TryHit(c); }

        void TryHit(Collider2D other)
        {
            if (other == null) return;

            var hero = other.GetComponent<HeroController>();
            if (hero == null) return;
            if (hero.IsSliding) return;

            if (GameManager.Instance == null) return;
            if (GameManager.Instance.IsInvulnerable || GameManager.Instance.IsGameOver) return;

            // 刚发生过踩踏 → 本帧不扣血
            if (Time.time - StompReceiver.LastStompTime < 0.2f) return;

            // 仅当"正在下落 + 明显在敌人上方"才让给踩踏逻辑
            // 必须同时满足，避免站地面时误判
            var falling = hero.VerticalVelocity < -1.5f;
            var above = transform.position.y < hero.transform.position.y - 0.6f;
            if (falling && above) return;

            var dir = Mathf.Sign(hero.transform.position.x - transform.position.x);
            if (Mathf.Abs(dir) < 0.01f) dir = hero.FacingSign;

            hero.ApplyKnockback(dir * knockX, knockY);
            GameManager.Instance.DamageHero(damage, "被撞到了");
        }
    }
}
