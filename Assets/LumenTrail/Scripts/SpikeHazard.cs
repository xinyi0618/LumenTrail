using UnityEngine;

namespace LumenTrail
{
    /// <summary>尖刺：接触扣血并弹开。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class SpikeHazard : MonoBehaviour
    {
        public int damage = 1;
        public float knockX = 9f;
        public float knockY = 10f;

        SpriteRenderer sr;
        float t;

        void Awake() { sr = GetComponent<SpriteRenderer>(); }

        void Update()
        {
            if (sr == null) return;
            t += Time.deltaTime;
            var f = Mathf.FloorToInt(t * 1.6f) % 2;
            var s = Art.Get(f == 0 ? "spike" : "spike_b");
            if (s != null) sr.sprite = s;
        }

        void OnTriggerEnter2D(Collider2D c) { Hit(c); }
        void OnTriggerStay2D(Collider2D c) { Hit(c); }
        void OnCollisionEnter2D(Collision2D c) { Hit(c.collider); }
        void OnCollisionStay2D(Collision2D c) { Hit(c.collider); }

        void Hit(Collider2D other)
        {
            if (other == null) return;

            var hero = other.GetComponent<HeroController>();
            if (hero == null) return;
            // 滑铲是贴近地面的低姿闪避：滑行期间可穿过地刺，不被打断。
            if (hero.IsSliding) return;

            if (GameManager.Instance == null) return;
            if (GameManager.Instance.IsInvulnerable || GameManager.Instance.IsGameOver) return;

            var dir = Mathf.Sign(hero.transform.position.x - transform.position.x);
            if (Mathf.Abs(dir) < 0.01f) dir = -hero.FacingSign;

            hero.ApplyKnockback(dir * knockX, knockY);
            GameManager.Instance.DamageHero(damage, "被尖刺扎到");
        }
    }
}
