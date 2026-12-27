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
        SpriteRenderer coreBoost;
        SpriteRenderer outsideHalo;
        Light dustLight;
        bool themedHalo;
        Vector3 home;
        float phase, t;
        bool taken;

        public bool IsAvailable { get { return !taken; } }
        internal Vector3 NetworkAnchor { get { return home; } }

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
            // 光屑在关卡里有十二枚，原 24px 主体+低透明小光晕在复杂背景上很容易被当成环境粒子。
            // 只增强光屑自身的可读性：放大的暖金外晕、加亮的核心切光、轻量点光；碰撞体、收集逻辑、数量都不变。
            var outerSp = Art.Get("endless_halo_64");
            if (outerSp != null)
            {
                var og = new GameObject("DustOuterBeacon");
                og.transform.SetParent(transform, false);
                og.transform.localPosition = new Vector3(0f, 0f, 0f);
                outsideHalo = og.AddComponent<SpriteRenderer>();
                outsideHalo.sprite = outerSp;
                themedHalo = HotUpdateRuntime.GetSprite("endless_halo_32") != null || HotUpdateRuntime.GetSprite("endless_halo_64") != null;
                outsideHalo.color = themedHalo ? new Color(1f, 1f, 1f, 0.50f) : new Color(1f, 0.82f, 0.38f, 0.50f);
                outsideHalo.sortingOrder = sr != null ? sr.sortingOrder - 2 : 4;
            }
            if (sr != null)
            {
                var cg = new GameObject("DustBrightCore");
                cg.transform.SetParent(transform, false);
                cg.transform.localPosition = Vector3.zero;
                cg.transform.localScale = Vector3.one * 1.38f;
                coreBoost = cg.AddComponent<SpriteRenderer>();
                coreBoost.sprite = sr.sprite;
                coreBoost.sharedMaterial = sr.sharedMaterial;
                coreBoost.color = new Color(1f, 0.985f, 0.9f, 0.96f);
                coreBoost.sortingOrder = sr.sortingOrder + 1;
            }
            var lg = new GameObject("DustBeaconLight");
            lg.transform.SetParent(transform, false);
            dustLight = lg.AddComponent<Light>();
            dustLight.type = LightType.Point;
            dustLight.color = new Color(1f, 0.83f, 0.48f);
            dustLight.range = 3.2f;
            dustLight.intensity = 1.45f;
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
                if (coreBoost != null)
                {
                    coreBoost.sprite = s;
                    float cs = 1.38f + 0.07f * Mathf.Sin(t * 4.4f + phase);
                    coreBoost.transform.localScale = new Vector3(cs, cs, 1f);
                }
                if (halo != null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5.2f + phase);
                    var c = halo.color; c.a = (themedHalo ? 0.62f : 0.48f) + pulse * 0.24f; halo.color = c;
                    float hs = 1.04f + pulse * 0.22f; halo.transform.localScale = new Vector3(hs, hs, 1f);
                }
                if (outsideHalo != null)
                {
                    float breathe = 0.5f + 0.5f * Mathf.Sin(t * 3.8f + phase);
                    var oc = outsideHalo.color; oc.a = 0.34f + breathe * 0.24f; outsideHalo.color = oc;
                    float os = 1.18f + breathe * 0.26f; outsideHalo.transform.localScale = new Vector3(os, os, 1f);
                }
                if (dustLight != null) dustLight.intensity = 1.38f + 0.32f * Mathf.Sin(t * 4.1f + phase);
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
            // 双人联机：客人只提交收集请求，由房主确认同一物件 ID 后，两端各记一次；本地等待确认，不重复加分。
            if (LanWorldSync.TryCollectDust(this)) return;
            ApplyAuthoritativeCollect();
        }

        /// <summary>只由房主批准或收到房主确认时调用：本端将同一件光屑实际移除并只记一次分。</summary>
        internal void ApplyAuthoritativeCollect()
        {
            if (taken) return;
            taken = true;

            if (GameManager.Instance != null) GameManager.Instance.AddDustShared(value);

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Collect(transform.position, new Color(1f, 0.88f, 0.45f));
            // 光屑飞散的小光点也走对象池（DustSparkPool + 泛型 ObjectPool<T>），不再反复创建/销毁
            DustSparkPool.Collect(transform.position, 6, new Color(1f, 0.88f, 0.45f));
            Sound.Play("dust");

            Destroy(gameObject, 0.02f);
        }
    }
}
