using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 【第五关·熔心】上升熔岩：底部不断上涨的岩浆，逼迫玩家向上逃。
    /// 触碰到即扣血并击退。
    /// </summary>
    public class RisingLava : MonoBehaviour
    {
        [Tooltip("岩浆起始高度")]
        public float startY = -3f;

        [Tooltip("上升速度（单位/秒）")]
        public float riseSpeed = 0.18f;

        [Tooltip("最高升到哪")]
        public float maxY = 14f;

        [Tooltip("碰到扣几点血")]
        public int damage = 1;

        SpriteRenderer sr;
        BoxCollider2D col;
        float currentY;
        float hurtCooldown;

        readonly float width = 120f;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            LumenFx.ApplyLava(sr);
            col = GetComponent<BoxCollider2D>();

            if (col == null) col = gameObject.AddComponent<BoxCollider2D>();
            col.isTrigger = true;

            currentY = startY;
            Resize();
        }

        void Resize()
        {
            // 岩浆向下延伸一个大块，顶部在 currentY
            var depth = 24f;
            col.size = new Vector2(width, depth);

            transform.position = new Vector3(transform.position.x, currentY - depth * 0.5f, 0f);

            if (sr != null)
            {
                sr.drawMode = SpriteDrawMode.Tiled;
                sr.size = new Vector2(width, depth);
                sr.color = new Color(1f, 0.35f, 0.1f, 0.92f);
            }
        }

        void Update()
        {
            if (hurtCooldown > 0f) hurtCooldown -= Time.deltaTime;

            // 正确写法：每秒上升 riseSpeed 个单位
            // 之前是 riseSpeed * Time.deltaTime * 60f * 0.016f，多乘了 0.96，速度不可控
            currentY = Mathf.Min(maxY, currentY + riseSpeed * Time.deltaTime);

            Resize();

            // 脉动
            if (sr != null)
            {
                var pulse = 0.9f + Mathf.Sin(Time.time * 4f) * 0.06f;
                sr.color = new Color(1f, 0.32f * pulse, 0.08f * pulse, 0.92f);
            }
        }

        void OnTriggerStay2D(Collider2D c)
        {
            var hero = c.GetComponent<HeroController>();
            if (hero == null) return;
            if (hero.IsSliding) return;
            if (GameManager.Instance == null) return;
            if (GameManager.Instance.IsInvulnerable) return;

            // 只有真正浸入才扣血
            var top = transform.position.y + col.size.y * 0.5f;
            // 改为「脚底碰到熔岩表面」即判定：用角色碰撞体的下边缘而不是身体中心
            // （以前要角色中心低于熔岩面才扣血，视觉上大约要没入身体 1/3～1/2 才开始受伤）
            var heroCol = c;
            if (heroCol != null && heroCol.bounds.min.y > top + 0.03f) return;
            if (heroCol == null && hero.transform.position.y > top) return;

            hero.ApplyKnockback(Random.Range(-4f, 4f), 12f);
            GameManager.Instance.DamageHero(damage, "被岩浆烫到");
        }

        public float CurrentTopY
        {
            get { return transform.position.y + col.size.y * 0.5f; }
        }
    }
}
