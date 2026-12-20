using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 【第二关·风廊】风区：持续对玩家施加一个方向的风力。
    /// 顺风时跳得更远，逆风时寸步难行，侧风会把玩家推向尖刺。
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class WindZone : MonoBehaviour
    {
        public Vector2 windForce = new Vector2(0f, 0f);

        [Tooltip("风力强度倍数")]
        public float strength = 12f;

        SpriteRenderer sr;
        BoxCollider2D col;

        readonly System.Collections.Generic.HashSet<Rigidbody2D> bodies =
            new System.Collections.Generic.HashSet<Rigidbody2D>();

        void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            col.isTrigger = true;

            sr = GetComponent<SpriteRenderer>();
            if (sr != null) sr.enabled = false;   // 默认不显示，用粒子表现
        }

        void OnTriggerEnter2D(Collider2D c) { Register(c); }
        void OnTriggerStay2D(Collider2D c) { Register(c); }
        void OnTriggerExit2D(Collider2D c) { Unregister(c); }

        void Register(Collider2D c)
        {
            var rb = c.GetComponent<Rigidbody2D>();
            if (rb != null) bodies.Add(rb);
        }

        void Unregister(Collider2D c)
        {
            var rb = c.GetComponent<Rigidbody2D>();
            if (rb != null) bodies.Remove(rb);
        }

        void FixedUpdate()
        {
            foreach (var rb in bodies)
            {
                if (rb == null) continue;
                rb.AddForce(windForce * strength, ForceMode2D.Force);
            }
        }

        void Update()
        {
            // 偶尔生成飘动粒子
            if (Random.value < 0.06f)
            {
                var fx = ParticleFx.Instance;
                if (fx == null) return;

                var b = col.bounds;
                var pos = new Vector3(
                    Random.Range(b.min.x, b.max.x),
                    Random.Range(b.min.y, b.max.y), 0f);

                fx.SpawnWind(pos, windForce.normalized);
            }
        }
    }
}
