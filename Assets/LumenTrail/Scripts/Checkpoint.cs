using UnityEngine;

namespace LumenTrail
{
    /// <summary>检查点：激活后作为复活点。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        public Transform respawn;
        public int index = 1;
        public bool preActivated;

        SpriteRenderer sr;
        Light glow;
        bool active;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            active = preActivated;

            var go = new GameObject("glow");
            go.transform.SetParent(transform, false);
            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.85f, 0.5f);
            glow.range = 3.5f;
            glow.intensity = 0f;

            Apply();
        }

        void Apply()
        {
            if (sr == null) return;
            var s = Art.Get(active ? "lantern_1" : "lantern_0");
            if (s != null) sr.sprite = s;
            if (glow != null) glow.intensity = active ? 1.6f : 0f;
        }

        void Update()
        {
            if (glow != null && active)
                glow.intensity = 1.6f + Mathf.Sin(Time.time * 4f) * 0.25f;

            if (sr != null)
            {
                var f = Mathf.FloorToInt(Time.time * 4f) % 3;
                var key = active ? "lantern_" + f : "lantern_0";
                var s = Art.Get(key);
                if (s != null) sr.sprite = s;
            }
        }

        void OnTriggerEnter2D(Collider2D c)
        {
            if (active) return;
            if (c.GetComponent<HeroController>() == null) return;

            active = true;
            Apply();

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Beam(transform.position, new Color(1f, 0.9f, 0.6f));

            Sound.Play("checkpoint");

            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetCheckpoint(respawn != null ? respawn : transform);
                GameManager.Instance.Toast("灯已点亮（检查点 " + index + "）");
            }
        }
    }
}
