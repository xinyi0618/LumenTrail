using UnityEngine;

namespace LumenTrail
{
    /// <summary>钥匙：拾取后可开门。</summary>
    [RequireComponent(typeof(Collider2D))]
    public class KeyItem : MonoBehaviour
    {
        SpriteRenderer sr;
        float t;
        bool taken;
        Vector3 home;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            home = transform.position;
        }

        void Update()
        {
            if (taken) return;
            t += Time.deltaTime;
            transform.position = home + new Vector3(0f, Mathf.Sin(t * 3f) * 0.14f, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 2f) * 12f);
        }

        void OnTriggerEnter2D(Collider2D c)
        {
            if (taken) return;
            if (c.GetComponent<HeroController>() == null) return;

            taken = true;

            if (GameManager.Instance != null) GameManager.Instance.AddKey();

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Collect(transform.position, new Color(1f, 0.85f, 0.3f));

            Sound.Play("key");
            Destroy(gameObject, 0.02f);
        }
    }
}
