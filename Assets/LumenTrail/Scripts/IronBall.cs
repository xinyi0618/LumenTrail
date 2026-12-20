using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 铁球机关（把原来的装饰 Rock 升级为可交互道具）：
    /// - 有重量，会滚动、受重力
    /// - 玩家可以推着走（站在侧面顶）
    /// - 可以踩上去当移动平台
    /// - 砸到敌人直接压死
    /// - 滚进 PressurePlate 可触发机关
    /// - 冲刺撞击能让它高速弹射
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public class IronBall : MonoBehaviour
    {
        [Header("物理")]
        public float mass = 6f;
        public float pushForce = 14f;
        public float maxSpeed = 9f;
        public float rollingFriction = 0.985f;

        [Header("冲刺撞击")]
        public float dashImpulse = 22f;

        Rigidbody2D body;
        SpriteRenderer sr;
        CircleCollider2D col;
        float flash;
        bool heavyStopped;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<CircleCollider2D>();

            body.mass = mass;
            body.gravityScale = 3.2f;
            body.freezeRotation = false;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.drag = 0.1f;
            body.angularDrag = 0.6f;
        }

        void Update()
        {
            if (flash > 0f)
            {
                flash -= Time.deltaTime;
                if (sr != null) sr.color = flash > 0f ? new Color(1f, 0.7f, 0.5f) : Color.white;
            }
        }

        void FixedUpdate()
        {
            if (body == null) return;

            var v = body.velocity;

            // 限速
            if (v.magnitude > maxSpeed) v = v.normalized * maxSpeed;

            // 地面滚动摩擦
            v.x *= rollingFriction;

            body.velocity = v;

            // 滚动视觉：按速度旋转
            if (Mathf.Abs(v.x) > 0.1f)
                transform.Rotate(0f, 0f, -v.x * 60f * Time.fixedDeltaTime);
        }

        void OnCollisionEnter2D(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;

            // 玩家冲刺撞球 → 球被弹射出去
            if (hero.State == HeroState.Dash)
            {
                var dir = Mathf.Sign(transform.position.x - hero.transform.position.x);
                if (Mathf.Abs(dir) < 0.01f) dir = hero.FacingSign;

                body.velocity = new Vector2(dir * dashImpulse, 2f);
                flash = 0.2f;
                Sound.Play("stomp");
            }
        }

        void OnCollisionStay2D(Collision2D c)
        {
            var hero = c.collider.GetComponent<HeroController>();
            if (hero == null) return;

            // 玩家在地面推球
            if (!hero.IsGrounded) return;

            foreach (var ct in c.contacts)
            {
                // 玩家从侧面推
                if (Mathf.Abs(ct.normal.x) > 0.5f && Mathf.Abs(ct.normal.y) < 0.6f)
                {
                    var pushDir = -Mathf.Sign(ct.normal.x);
                    body.AddForce(new Vector2(pushDir * pushForce, 0f), ForceMode2D.Force);
                }
            }
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null) return;

            // 压死敌人
            var beetle = other.GetComponent<BeetleEnemy>();
            if (beetle != null && Mathf.Abs(body.velocity.x) > 2f)
            {
                beetle.TakeDamage(99, body.velocity.x > 0f ? 1 : -1);
                return;
            }

            var moth = other.GetComponent<MothEnemy>();
            if (moth != null && Mathf.Abs(body.velocity.x) > 2f)
            {
                moth.TakeDamage(99, 1);
                return;
            }

            // 触发压力板
            var plate = other.GetComponent<PressurePlate>();
            if (plate != null) plate.Press(this);
        }
    }
}
