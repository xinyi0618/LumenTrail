using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 移动平台：沿指定轴往返移动，把站在上面的玩家一起带走。
    /// 不使用 SetParent（避免继承平台缩放导致角色变形），改用手动位移。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class MovingPlatform : MonoBehaviour
    {
        public Vector2 travel = new Vector2(4f, 0f);
        public float speed = 1.6f;
        public float pauseTime = 0.6f;

        [Tooltip("勾选表示一开局就动；否则要等压力板触发")]
        public bool startActive = true;

        Rigidbody2D body;
        Collider2D boxCol;
        Vector2 origin;
        float t;
        int dir = 1;
        float pause;
        bool active;

        readonly System.Collections.Generic.List<Rigidbody2D> riders =
            new System.Collections.Generic.List<Rigidbody2D>();

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            boxCol = GetComponent<Collider2D>();
            origin = transform.position;
            active = startActive;
        }

        void FixedUpdate()
        {
            if (!active) return;

            var pos = (Vector2)transform.position;
            Vector2 delta = Vector2.zero;

            if (pause > 0f)
            {
                pause -= Time.fixedDeltaTime;
            }
            else
            {
                t += dir * speed * Time.fixedDeltaTime / Mathf.Max(0.01f, travel.magnitude);
                if (t >= 1f) { t = 1f; dir = -1; pause = pauseTime; }
                else if (t <= 0f) { t = 0f; dir = 1; pause = pauseTime; }

                var target = origin + travel * t;
                body.MovePosition(target);
                delta = target - pos;
            }

            if (riders.Count > 0 && delta != Vector2.zero) MoveRiders(delta);
        }

        void MoveRiders(Vector2 delta)
        {
            for (var i = riders.Count - 1; i >= 0; i--)
            {
                var rb = riders[i];
                if (rb == null) { riders.RemoveAt(i); continue; }
                if (!IsStandingOn(rb)) { riders.RemoveAt(i); continue; }
                rb.MovePosition(rb.position + delta);
            }
        }

        bool IsStandingOn(Rigidbody2D rb)
        {
            if (boxCol == null) return false;

            var b = boxCol.bounds;
            var p = rb.position;
            var footY = p.y - 0.75f;

            return Mathf.Abs(footY - b.max.y) < 0.6f
                && p.x > b.min.x - 0.3f
                && p.x < b.max.x + 0.3f;
        }

        /// <summary>由压力板触发启动。</summary>
        public void StartMoving() { active = true; }

        public bool IsActive { get { return active; } }

        void OnCollisionEnter2D(Collision2D c) { Register(c); }
        void OnCollisionStay2D(Collision2D c) { Register(c); }

        void Register(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;

            foreach (var ct in c.contacts)
            {
                if (ct.normal.y < -0.3f)
                {
                    var rb = hero.GetComponent<Rigidbody2D>();
                    if (rb != null && !riders.Contains(rb)) riders.Add(rb);
                    return;
                }
            }
        }

        void OnCollisionExit2D(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;

            var rb = hero.GetComponent<Rigidbody2D>();
            if (rb != null) riders.Remove(rb);
        }
    }
}
