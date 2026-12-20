using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 载人台阶：沿折线路径循环移动，载着站在上面的玩家一起走。
    /// 注意：不使用 SetParent 挂载玩家（会继承平台缩放导致角色变形），
    /// 改为每物理帧把平台的位移量直接加到乘客身上。
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class CarrierPlatform : MonoBehaviour
    {
        [Header("路径（相对起始点的偏移）")]
        public Vector2[] waypoints = new Vector2[]
        {
            new Vector2(0f, 0f),
            new Vector2(0f, 5f),
            new Vector2(6f, 5f),
            new Vector2(6f, 0f)
        };

        [Header("运动")]
        public float speed = 2.2f;
        [Tooltip("每个路径点停靠时间")]
        public float stopTime = 1.0f;
        public bool loop = true;
        public bool pingPong = false;

        [Tooltip("勾选表示开局即动；否则等协作机关触发")]
        public bool startActive = true;

        bool active = true;

        Rigidbody2D body;
        Collider2D boxCol;

        Vector2 origin;
        int currentIndex;
        int direction = 1;
        float waitTimer;
        Vector2 prevPos;

        readonly System.Collections.Generic.List<Rigidbody2D> riders =
            new System.Collections.Generic.List<Rigidbody2D>();

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;

            boxCol = GetComponent<Collider2D>();

            origin = transform.position;
            prevPos = origin;

            if (waypoints == null || waypoints.Length == 0)
                waypoints = new Vector2[] { Vector2.zero };

            active = startActive;
        }

        /// <summary>由协作机关触发启动。</summary>
        public void StartMoving() { active = true; }

        public bool IsActive { get { return active; } }

        Vector2 WaypointWorld(int i)
        {
            return origin + waypoints[Mathf.Clamp(i, 0, waypoints.Length - 1)];
        }

        void FixedUpdate()
        {
            if (!active) return;

            var pos = (Vector2)transform.position;
            Vector2 delta = Vector2.zero;

            if (waitTimer > 0f)
            {
                // 停靠中
                waitTimer -= Time.fixedDeltaTime;
                body.velocity = Vector2.zero;
                prevPos = pos;
            }
            else
            {
                var target = WaypointWorld(currentIndex);
                var toTarget = target - pos;

                if (toTarget.magnitude < 0.08f)
                {
                    body.MovePosition(target);
                    delta = target - pos;

                    currentIndex = NextIndex();
                    if (waypoints.Length > 1) waitTimer = stopTime;

                    prevPos = target;
                }
                else
                {
                    var step = toTarget.normalized * speed * Time.fixedDeltaTime;
                    if (step.magnitude > toTarget.magnitude) step = toTarget;

                    var newPos = pos + step;
                    body.MovePosition(newPos);
                    delta = newPos - pos;
                    prevPos = newPos;
                }
            }

            // 把位移量加到乘客身上（不用 parent，避免缩放/旋转污染）
            if (riders.Count > 0 && delta != Vector2.zero) MoveRiders(delta);
        }

        void MoveRiders(Vector2 delta)
        {
            for (var i = riders.Count - 1; i >= 0; i--)
            {
                var rb = riders[i];
                if (rb == null) { riders.RemoveAt(i); continue; }

                // 只带还站在平台上的
                if (!IsStandingOn(rb)) { riders.RemoveAt(i); continue; }

                rb.MovePosition(rb.position + delta);
            }
        }

        bool IsStandingOn(Rigidbody2D rb)
        {
            if (boxCol == null) return false;

            var b = boxCol.bounds;
            var p = rb.position;

            // 乘客底部接近平台顶面，且水平在平台范围内
            var footY = p.y - 0.75f;
            return Mathf.Abs(footY - b.max.y) < 0.6f
                && p.x > b.min.x - 0.3f
                && p.x < b.max.x + 0.3f;
        }

        int NextIndex()
        {
            if (waypoints.Length <= 1) return 0;

            if (pingPong)
            {
                var next = currentIndex + direction;
                if (next >= waypoints.Length) { direction = -1; next = waypoints.Length - 2; }
                else if (next < 0) { direction = 1; next = 1; }
                return Mathf.Clamp(next, 0, waypoints.Length - 1);
            }

            if (loop) return (currentIndex + 1) % waypoints.Length;

            return Mathf.Min(currentIndex + 1, waypoints.Length - 1);
        }

        void OnCollisionEnter2D(Collision2D c) { Register(c); }
        void OnCollisionStay2D(Collision2D c) { Register(c); }

        void Register(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;

            // 只登记从上方落到平台上的玩家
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

        void OnDrawGizmosSelected()
        {
            if (waypoints == null || waypoints.Length == 0) return;

            Gizmos.color = new Color(0.4f, 1f, 0.8f, 0.9f);
            var b = (Vector2)transform.position;
            var prev = b;

            foreach (var wp in waypoints)
            {
                var w = b + wp;
                Gizmos.DrawLine(prev, w);
                Gizmos.DrawWireSphere(w, 0.2f);
                prev = w;
            }
        }
    }
}
