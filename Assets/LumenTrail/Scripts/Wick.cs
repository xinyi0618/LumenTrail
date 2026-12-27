using UnityEngine;

namespace LumenTrail
{
    /// <summary>灯芯：每关 3 枚的珍稀收集物，影响 S/A/B 评级。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class Wick : MonoBehaviour
    {
        SpriteRenderer sr;
        SpriteRenderer halo;
        Light glow;
        float t;
        bool taken;

        public bool IsAvailable { get { return !taken; } }
        internal Vector3 NetworkAnchor { get { return transform.position; } }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            LumenFx.ApplyPulse(sr);
            var haloSp = Art.Get("endless_halo_64");
            if (haloSp != null)
            {
                var hg = new GameObject("PickupGlow");
                hg.transform.SetParent(transform, false);
                hg.transform.localPosition = Vector3.zero;
                hg.transform.localScale = Vector3.one * 1.05f;
                halo = hg.AddComponent<SpriteRenderer>();
                halo.sprite = haloSp; halo.color = new Color(1f, 0.78f, 0.38f, 0.60f);
                halo.sortingOrder = sr != null ? sr.sortingOrder - 1 : 5;
            }

            var go = new GameObject("glow");
            go.transform.SetParent(transform, false);
            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.82f, 0.4f);
            glow.range = 4.5f;
            glow.intensity = 1.8f;
        }

        void Update()
        {
            if (taken) return;

            t += Time.deltaTime;

            if (sr != null)
            {
                // 灯芯=五关里的高阶光点：40×40曜光星核，三帧星子旋转/明暗呼吸，与无尽光点同源。
                var f = Mathf.FloorToInt(t * 5.2f) % 3;
                var s = Art.Get("endless_light_" + f);
                if (s != null) sr.sprite = s;
                if (halo != null)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(t * 4.6f);
                    var c = halo.color; c.a = 0.47f + pulse * 0.24f; halo.color = c;
                    float hs = 1.03f + pulse * 0.12f; halo.transform.localScale = new Vector3(hs, hs, 1f);
                }
            }

            if (glow != null)
                glow.intensity = 1.8f + Mathf.Sin(t * 4f) * 0.35f;

            transform.position += new Vector3(0f, Mathf.Sin(t * 2f) * 0.004f, 0f);
        }

        void OnTriggerEnter2D(Collider2D other)
        {
            if (taken) return;
            if (other.GetComponent<HeroController>() == null) return;
            Collect();
        }

        /// <summary>霜绯「踏雪寻珍」的霜蝶代拾：与角色亲自碰到走同一计数/特效流程，taken 防重复。</summary>
        public bool CollectBySkill()
        {
            if (taken) return false;
            Collect();
            return true;
        }

        void Collect()
        {
            // 与光屑同一套逐物件确认：客人先请求房主，确认后才在两端各移除同一枚并记一次；外观样式不变。
            if (LanWorldSync.TryCollectWick(this)) return;
            ApplyAuthoritativeCollect();
        }

        internal void ApplyAuthoritativeCollect()
        {
            if (taken) return;
            taken = true;

            if (GameManager.Instance != null) GameManager.Instance.AddWickShared();

            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Beam(transform.position, new Color(1f, 0.9f, 0.5f));
                fx.Ring(transform.position);
            }

            Sound.Play("wick");

            Destroy(gameObject, 0.05f);
        }
    }
}
