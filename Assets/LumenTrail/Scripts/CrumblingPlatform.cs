using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 【第三关·高塔】崩塌平台：踩上去后闪烁，延迟后坠落消失，一段时间后重生。
    /// 下落时会彻底穿过所有碰撞体，确保玩家真的会掉下去。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class CrumblingPlatform : MonoBehaviour
    {
        [Tooltip("踩上后多久开始崩塌")]
        public float crumbleDelay = 0.65f;

        [Tooltip("崩塌后多久重新出现")]
        public float respawnTime = 2.2f;

        [Tooltip("下落速度")]
        public float fallAccel = 22f;

        SpriteRenderer sr;
        Collider2D col;
        Rigidbody2D rb;
        Vector3 homePos;

        bool triggered;
        bool falling;
        float delayTimer;
        float fallTimer;
        float fallSpeed;
        float respawnTimer;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<Collider2D>();
            rb = GetComponent<Rigidbody2D>();
            homePos = transform.position;
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;

            foreach (var ct in c.contacts)
            {
                if (ct.normal.y < -0.3f)   // 从上方踩到
                {
                    Trigger();
                    return;
                }
            }
        }

        public void Trigger()
        {
            if (triggered || falling) return;
            triggered = true;
            delayTimer = crumbleDelay;
        }

        void Update()
        {
            // ---- 阶段 1：闪烁警告
            if (triggered && !falling)
            {
                delayTimer -= Time.deltaTime;

                if (sr != null)
                {
                    var blink = Mathf.FloorToInt(Time.time * 14f) % 2 == 0;
                    sr.color = blink ? new Color(1f, 0.45f, 0.35f) : new Color(1f, 0.9f, 0.8f);
                }

                if (delayTimer <= 0f) StartFall();
                return;
            }

            // ---- 阶段 2：坠落
            if (falling)
            {
                fallTimer += Time.deltaTime;
                fallSpeed += fallAccel * Time.deltaTime;

                transform.position += Vector3.down * fallSpeed * Time.deltaTime;

                if (sr != null)
                {
                    var c = sr.color;
                    c.a = Mathf.Clamp01(1f - fallTimer / 1.2f);
                    sr.color = c;
                }

                // 掉够远就重生
                if (fallTimer > respawnTime)
                {
                    Respawn();
                }
            }
        }

        void StartFall()
        {
            falling = true;
            fallTimer = 0f;
            fallSpeed = 0f;

            // 关键：关闭碰撞体，确保玩家真的掉下去
            if (col != null) col.enabled = false;

            // 清掉刚体，避免和其它物体互相推挤
            if (rb != null) rb.simulated = false;

            if (sr != null) sr.color = new Color(1f, 0.7f, 0.6f, 1f);

            Sound.Play("land");

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Dust(homePos, 8);
        }

        void Respawn()
        {
            transform.position = homePos;
            triggered = false;
            falling = false;
            fallSpeed = 0f;

            if (col != null) col.enabled = true;
            if (rb != null) rb.simulated = true;
            if (sr != null) sr.color = new Color(1f, 0.85f, 0.7f, 1f);
        }

        /// <summary>编辑器辅助：标记安全位置需要的参数。</summary>
        public void Configure(float delay, float respawn)
        {
            crumbleDelay = delay;
            respawnTime = respawn;
        }
    }
}
