using UnityEngine;

namespace LumenTrail
{
    /// <summary>光屑：可收集的基础资源。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class LumenDust : MonoBehaviour
    {
        public int value = 1;

        SpriteRenderer sr;
        SpriteRenderer halo;
        Vector3 home;
        float phase, t;
        bool taken;

        public bool IsAvailable { get { return !taken; } }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            LumenFx.ApplyPulse(sr);
            var haloSp = Art.Get("endless_halo_32");
            if (haloSp != null)
            {
                var hg = new GameObject("PickupGlow");
                hg.transform.SetParent(transform, false);
                hg.transform.localPosition = Vector3.zero;
                hg.transform.localScale = Vector3.one * 0.90f;
                halo = hg.AddComponent<SpriteRenderer>();
                halo.sprite = haloSp; halo.color = new Color(1f, 0.72f, 0.28f, 0.36f);
                // 热更主题光晕自带配色（圣诞暖金绿 / 跨年午夜紫 / 新春梅红金），不再用旧版橙色乘染。
                if (HotUpdateRuntime.GetSprite("endless_halo_32") != null) halo.color = new Color(1f, 1f, 1f, 0.60f);
                halo.sortingOrder = sr != null ? sr.sortingOrder - 1 : 5;
            }
            home = transform.position;
            phase = Random.Range(0f, Mathf.PI * 2f);
        }

        void Update()
        {
            if (taken) return;

            t += Time.deltaTime;

            if (sr != null)
            {
                // 五关与无尽共用同一套手绘像素星晶：24×24、三帧棱面切光，不再用旧16px圆点。
                var f = Mathf.FloorToInt(t * 8.5f + phase * 0.22f) % 3; if (f < 0) f += 3;
                var s = Art.Get("endless_dust_" + f);
                if (s != null) sr.sprite = s;
                if (halo != null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5.2f + phase);
                    var c = halo.color; c.a = 0.25f + pulse * 0.22f; halo.color = c;
                    float hs = 0.86f + pulse * 0.14f; halo.transform.localScale = new Vector3(hs, hs, 1f);
                }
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
