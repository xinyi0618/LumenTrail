using UnityEngine;

namespace LumenTrail
{
    public class LightBridge : MonoBehaviour
    {
        public bool isOn;
        public float fadeSpeed = 6f;

        SpriteRenderer sr;
        Collider2D col;
        float alpha;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<Collider2D>();

            alpha = 0f;
            if (sr != null) sr.color = new Color(0.6f, 0.9f, 1f, 0f);
            if (col != null) col.enabled = false;
        }

        public void SetOn(bool on)
        {
            if (isOn == on) return;
            isOn = on;

            var fx = ParticleFx.Instance;
            if (fx != null && on) fx.Beam(transform.position, new Color(0.6f, 0.9f, 1f));
        }

        void Update()
        {
            var target = isOn ? 1f : 0f;
            alpha = Mathf.MoveTowards(alpha, target, fadeSpeed * Time.deltaTime);

            if (sr != null) sr.color = new Color(0.6f, 0.9f, 1f, alpha * 0.95f);
            if (col != null) col.enabled = alpha > 0.5f;   // 半透明时不实体
        }
    }
}
