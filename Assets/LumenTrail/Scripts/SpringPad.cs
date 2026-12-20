using UnityEngine;

namespace LumenTrail
{
    /// <summary>弹簧：玩家踩上即被高高弹起。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class SpringPad : MonoBehaviour
    {
        public float power = 26f;

        SpriteRenderer sr;
        float animT;
        int frame;
        float cooldown;

        void Awake() { sr = GetComponent<SpriteRenderer>(); }

        void Update()
        {
            if (sr == null) return;

            if (animT > 0f)
            {
                animT -= Time.deltaTime;
                var f = animT > 0.16f ? 1 : (animT > 0.06f ? 2 : 0);
                var s = Art.Get("spring_" + f);
                if (s != null) sr.sprite = s;
            }
            else
            {
                var s = Art.Get("spring_2");
                if (s != null) sr.sprite = s;
            }

            if (cooldown > 0f) cooldown -= Time.deltaTime;
        }

        void OnCollisionEnter2D(Collision2D c) { Try(c.collider); }
        void OnTriggerEnter2D(Collider2D c) { Try(c); }

        void Try(Collider2D other)
        {
            if (other == null || cooldown > 0f) return;

            var hero = other.GetComponent<HeroController>();
            if (hero == null) return;

            // 只从上方踩才触发
            if (hero.transform.position.y < transform.position.y) return;

            cooldown = 0.25f;
            animT = 0.26f;

            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null) body.velocity = new Vector2(body.velocity.x, power);

            hero.DoStompBounce(power);

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Ring(transform.position + Vector3.up * 0.4f);

            Sound.Play("spring");
        }
    }
}
