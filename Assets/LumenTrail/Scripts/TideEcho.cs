using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 露汐「潮音回响」留下的海沫音泡：只有本人回身碰到才生效，不伤害敌人。
    /// 拾取后刷新冲刺冷却，并补回一次已用的空中跳跃/空中冲刺。
    /// </summary>
    public class TideEcho : MonoBehaviour
    {
        HeroController owner;
        SpriteRenderer sr;
        bool buffEcho;
        float life;
        float maxLife;
        float armAfter;
        float pulse;
        bool picked;

        public static TideEcho Create(HeroController owner, Vector2 pos, float lifetime, bool buffEcho)
        {
            var go = new GameObject(buffEcho ? "TideEcho_Double" : "TideEcho");
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Get("ring");
            if (sr.sprite == null) sr.sprite = Art.Get("sparkle");
            sr.sortingOrder = 7;
            sr.color = buffEcho ? new Color(0.72f, 1f, 0.99f, 0.95f) : new Color(0.36f, 0.91f, 1f, 0.86f);
            go.transform.localScale = Vector3.one * (buffEcho ? 1.42f : 1.08f);

            var col = go.AddComponent<CircleCollider2D>();
            col.isTrigger = true;
            col.radius = buffEcho ? 0.84f : 0.66f;

            var echo = go.AddComponent<TideEcho>();
            echo.owner = owner;
            echo.sr = sr;
            echo.buffEcho = buffEcho;
            echo.life = lifetime;
            echo.maxLife = Mathf.Max(0.01f, lifetime);
            echo.armAfter = Time.time + 0.45f;
            return echo;
        }

        void Update()
        {
            life -= Time.deltaTime;
            pulse += Time.deltaTime;
            if (sr != null)
            {
                var c = sr.color;
                c.a = Mathf.Clamp01(life / 0.45f) * (buffEcho ? 0.95f : 0.86f);
                sr.color = c;
                var k = 1f + Mathf.Sin(pulse * 5.2f) * 0.08f;
                transform.localScale = new Vector3(k, k * 0.78f, 1f) * (buffEcho ? 1.42f : 1.08f);
            }
            if (life <= 0f && !picked) Destroy(gameObject);
        }

        void OnTriggerStay2D(Collider2D c)
        {
            if (picked || Time.time < armAfter || owner == null) return;
            var hero = c != null ? c.GetComponent<HeroController>() : null;
            if (hero != owner) return;
            picked = true;
            owner.OnLuxiTideEchoPicked(buffEcho);
            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Ring(transform.position);
                fx.Sparkle(transform.position);
            }
            Destroy(gameObject, 0.04f);
        }
    }
}
