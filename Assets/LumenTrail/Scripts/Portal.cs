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
        Collider2D arrivalIgnore;
        float arrivalIgnoreUntil;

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

        void OnTriggerExit2D(Collider2D c)
        {
            // 玩家真正离开落点门后才再次允许触发，避免从落点走出来又被同一个门送回
            if (arrivalIgnore == c) arrivalIgnore = null;
        }

        void TryTeleport(Collider2D other)
        {
            if (linked == null || linked == this) return;
            if (cooldown > 0f) return;
            // 刚到达该门：站在落点判定圈内不重复触发。
            // 正常离开时由 OnTriggerExit2D 立即清除；30 秒只是极端情况下（退出事件丢失）的保险，避免永久锁死。
            if (other == arrivalIgnore && Time.time < arrivalIgnoreUntil) return;
            if (other.GetComponent<HeroController>() == null) return;

            var hero = other.GetComponent<HeroController>();
            var body = hero.GetComponent<Rigidbody2D>();
            if (body == null) return;

            // 传送到对方位置（稍微偏移避免立刻回传）
            var dest = (Vector2)linked.transform.position + Vector2.up * 0.8f;

            body.velocity = Vector2.zero;
            body.position = dest;
            hero.transform.position = dest;

            // 传送落点在目标门触发圈内：标记到达忽略，玩家离开后由 OnTriggerExit2D 清除
            linked.arrivalIgnore = other;
            linked.arrivalIgnoreUntil = Time.time + 30f;
            cooldown = 0.45f;
            linked.cooldown = 0.45f;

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
