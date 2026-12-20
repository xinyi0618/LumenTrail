using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 木箱：可以踩上去当踏板，冲刺撞击或从上方踩会碎。
    /// 高度 1.5 格，必须借助它才能跳上更高的平台。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Crate : MonoBehaviour
    {
        [Tooltip("踩碎所需的踩踏次数")]
        public int breakHits = 2;

        Rigidbody2D body;
        SpriteRenderer sr;
        bool broken;
        int hits;
        float flash;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            body = GetComponent<Rigidbody2D>();
        }

        void Update()
        {
            if (flash > 0f)
            {
                flash -= Time.deltaTime;
                if (sr != null) sr.color = flash > 0f ? new Color(1f, 0.8f, 0.6f) : Color.white;
            }
        }

        public void Break()
        {
            if (broken) return;
            broken = true;

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Collect(transform.position, new Color(0.75f, 0.55f, 0.35f));
            Sound.Play("land");

            Destroy(gameObject, 0.02f);
        }

        /// <summary>被踩击一次。</summary>
        public void Hit()
        {
            hits++;
            flash = 0.15f;
            if (hits >= breakHits) Break();
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;

            // 冲刺撞击 → 直接碎
            if (hero.State == HeroState.Dash && Mathf.Abs(hero.VerticalVelocity) < 2f)
            {
                Break();
            }
        }
    }
}
