using UnityEngine;

namespace LumenTrail
{
    /// <summary>灯芯：每关 3 枚的珍稀收集物，影响 S/A/B 评级。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class Wick : MonoBehaviour
    {
        SpriteRenderer sr;
        Light glow;
        float t;
        bool taken;

        public bool IsAvailable { get { return !taken; } }

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            LumenFx.ApplyPulse(sr);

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
                var f = Mathf.FloorToInt(t * 5f) % 2;
                var s = Art.Get("wick_" + f);
                if (s != null) sr.sprite = s;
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
            taken = true;

            if (GameManager.Instance != null) GameManager.Instance.AddWick();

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
