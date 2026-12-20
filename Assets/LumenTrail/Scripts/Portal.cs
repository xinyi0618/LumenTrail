using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 【第四关·裂缝】传送门：一对互相连接的传送点。
    /// 走过裂缝时利用传送跨越，减少对冲刺的依赖。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Portal : MonoBehaviour
    {
        public Portal linked;
        public int portalId;

        SpriteRenderer sr;
        Collider2D col;
        float cooldown;
        float phase;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<Collider2D>();
            col.isTrigger = true;
            phase = Random.Range(0f, 6.28f);
        }

        void Update()
        {
            if (cooldown > 0f) cooldown -= Time.deltaTime;

            if (sr != null)
            {
                var pulse = 0.85f + Mathf.Sin(Time.time * 3f + phase) * 0.15f;
                sr.color = new Color(0.5f * pulse, 0.8f * pulse, 1f, 1f);
                transform.Rotate(0f, 0f, 40f * Time.deltaTime);
            }
        }

        void OnTriggerEnter2D(Collider2D c) { TryTeleport(c); }
        void OnTriggerStay2D(Collider2D c) { TryTeleport(c); }

        void TryTeleport(Collider2D other)
        {
            if (linked == null) return;
            if (cooldown > 0f) return;
            if (other.GetComponent<HeroController>() == null) return;

            var hero = other.GetComponent<HeroController>();
            var body = hero.GetComponent<Rigidbody2D>();
            if (body == null) return;

            // 传送到对方位置（稍微偏移避免立刻回传）
            var dest = (Vector2)linked.transform.position + Vector2.up * 0.8f;

            body.velocity = Vector2.zero;
            body.position = dest;
            hero.transform.position = dest;

            cooldown = 0.8f;
            linked.cooldown = 0.8f;

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Beam(dest, new Color(0.6f, 0.9f, 1f));
                fx.Beam(transform.position, new Color(0.6f, 0.9f, 1f));
            }

            Sound.Play("checkpoint");
        }
    }
}
