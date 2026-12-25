using UnityEngine;

namespace LumenTrail
{
    /// <summary>光屑：可收集的基础资源。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class LumenDust : MonoBehaviour
    {
        public int value = 1;

        SpriteRenderer sr;
        Vector3 home;
        float phase, t;
        bool taken;

        public bool IsAvailable { get { return !taken; } }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            LumenFx.ApplyPulse(sr);
            home = transform.position;
            phase = Random.Range(0f, Mathf.PI * 2f);
        }

        void Update()
        {
            if (taken) return;

            t += Time.deltaTime;

            if (sr != null)
            {
                var f = Mathf.FloorToInt(t * 8f) % 4;
                var s = Art.Get("dust_" + f);
                if (s != null) sr.sprite = s;
            }

            // 磁铁生效时：飞向玩家
            var gm = GameManager.Instance;
            if (gm != null && gm.HasMagnet && gm.hero != null)
            {
                var toHero = gm.hero.transform.position - transform.position;
                if (toHero.magnitude < GameManager.MagnetRadius)
                {
                    // 离得越近吸得越快
                    var speed = Mathf.Lerp(14f, 4f, toHero.magnitude / GameManager.MagnetRadius);
                    home = Vector3.MoveTowards(home, gm.hero.transform.position,
                        speed * Time.deltaTime);
                }
            }

            transform.position = home + new Vector3(0f, Mathf.Sin(t * 2.6f + phase) * 0.12f, 0f);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (taken) return;
            if (other.GetComponent<HeroController>() == null) return;
            Collect();
        }

        /// <summary>霜绯「踏雪寻珍」的霜蝶代拾：与角色亲自碰到走同一入账/特效流程，taken 防重复。</summary>
        public bool CollectBySkill()
        {
            if (taken) return false;
            Collect();
            return true;
        }

        void Collect()
        {
            taken = true;

            if (GameManager.Instance != null)
            {
                // AddDust 内部会负责广播，这里不要再发一次
                GameManager.Instance.AddDust(value);
            }

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Collect(transform.position, new Color(1f, 0.88f, 0.45f));
            // 光屑飞散的小光点也走对象池（DustSparkPool + 泛型 ObjectPool<T>），不再反复创建/销毁
            DustSparkPool.Collect(transform.position, 6, new Color(1f, 0.88f, 0.45f));
            Sound.Play("dust");

            Destroy(gameObject, 0.02f);
        }
    }
}
