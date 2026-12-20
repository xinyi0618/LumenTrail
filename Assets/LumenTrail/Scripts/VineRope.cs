using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 【第一关·苔径】藤蔓：从地面长出的可攀爬植物。
    /// 玩家贴住藤蔓时可以上下攀爬，不消耗跳跃次数。
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class VineRope : MonoBehaviour
    {
        public float climbSpeed = 4f;
        public float height = 6f;

        SpriteRenderer sr;
        BoxCollider2D col;
        float swayPhase;

        readonly System.Collections.Generic.HashSet<HeroController> climbers =
            new System.Collections.Generic.HashSet<HeroController>();

        void Awake()
        {
            col = GetComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(0.7f, height);

            sr = GetComponent<SpriteRenderer>();
            swayPhase = Random.Range(0f, 6.28f);
        }

        void Update()
        {
            // 轻微摇曳
            if (sr != null)
            {
                transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.2f + swayPhase) * 1.2f);
            }
        }

        void OnTriggerEnter2D(Collider2D c)
        {
            var hero = c.GetComponent<HeroController>();
            if (hero != null) climbers.Add(hero);
        }

        void OnTriggerExit2D(Collider2D c)
        {
            var hero = c.GetComponent<HeroController>();
            if (hero != null) climbers.Remove(hero);
        }

        void FixedUpdate()
        {
            // 攀爬中：取消重力，跟随玩家输入上下移动
            foreach (var hero in climbers)
            {
                if (hero == null) continue;
                if (!hero.IsClimbingEnabled) continue;

                var rb = hero.GetComponent<Rigidbody2D>();
                if (rb == null) continue;

                var vy = hero.ClimbInput * climbSpeed;
                rb.velocity = new Vector2(rb.velocity.x, vy);
                hero.MarkClimbing(this);
            }
        }

        public bool IsOnVine(HeroController hero)
        {
            return climbers.Contains(hero);
        }
    }
}
