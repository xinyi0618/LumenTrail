using UnityEngine;

namespace LumenTrail
{
    /// <summary>需要钥匙的门：持有钥匙时靠近即自动开启。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class KeyDoor : MonoBehaviour
    {
        public bool needsKey = true;

        SpriteRenderer sr;
        Collider2D col;
        bool opened;
        float t;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<Collider2D>();
        }

        void Update()
        {
            if (opened) return;

            t += Time.deltaTime;

            if (GameManager.Instance == null) return;

            // 有钥匙且玩家靠近 → 开门
            if (needsKey && !GameManager.Instance.HasKey) return;

            var hero = GameObject.FindObjectOfType<HeroController>();
            if (hero == null) return;

            if (Mathf.Abs(hero.transform.position.x - transform.position.x) < 2.2f &&
                Mathf.Abs(hero.transform.position.y - transform.position.y) < 3.2f)
            {
                Open();
            }
        }

        void Open()
        {
            opened = true;

            if (sr != null)
            {
                var s = Art.Get("door_open");
                if (s != null) sr.sprite = s;
            }

            if (col != null) col.enabled = false;

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Beam(transform.position, new Color(1f, 0.92f, 0.6f));

            Sound.Play("door");

            if (GameManager.Instance != null) GameManager.Instance.ConsumeKey();
        }

        /// <summary>由压力板 / 机关强制打开（不消耗钥匙）。</summary>
        public void ForceOpen()
        {
            if (opened) return;

            opened = true;
            if (sr != null)
            {
                var s = Art.Get("door_open");
                if (s != null) sr.sprite = s;
            }
            if (col != null) col.enabled = false;

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Beam(transform.position, new Color(0.7f, 0.9f, 1f));
            Sound.Play("door");
        }

        public bool IsOpen { get { return opened; } }
    }
}
