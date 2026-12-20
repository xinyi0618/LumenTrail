using UnityEngine;

namespace LumenTrail
{
    /// <summary>一颗从光屑里飞出的光点（由 DustSparkPool 复用，不再每次 new GameObject）。</summary>
    public class DustSpark : MonoBehaviour
    {
        SpriteRenderer sr;
        Vector3 vel;
        float life, maxLife, scale0, spin, phase;
        Color color;

        public void Bind(SpriteRenderer renderer) { sr = renderer; }

        public void Launch(Sprite sprite, Vector3 pos, Vector2 velocity, float lifeTime, Color tint, float scale)
        {
            gameObject.SetActive(true);
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = tint;
            sr.sortingOrder = 25;
            transform.position = pos;
            transform.localScale = Vector3.one * scale;
            transform.rotation = Quaternion.identity;
            vel = velocity;
            life = maxLife = Mathf.Max(0.01f, lifeTime);
            color = tint;
            scale0 = scale;
            spin = Random.Range(-160f, 160f);
            phase = Random.value * Mathf.PI * 2f;
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f)
            {
                DustSparkPool.Release(this);
                return;
            }

            transform.position += vel * Time.deltaTime;
            vel.y += 1.5f * Time.deltaTime;      // 轻轻向上飘
            transform.Rotate(0f, 0f, spin * Time.deltaTime);

            var k = life / maxLife;
            if (sr != null)
            {
                var c = color;
                c.a = Mathf.Clamp01(k * 1.8f);
                sr.color = c;
            }
            transform.localScale = Vector3.one * (scale0 * Mathf.Lerp(0.35f, 1f, k) * (0.88f + Mathf.Sin(Time.time * 13f + phase) * 0.12f));
        }
    }

    /// <summary>
    /// 光屑收集时的飞散光点池：基于泛型 ObjectPool&lt;DustSpark&gt;，DontDestroyOnLoad 跨关卡复用。
    /// 这是“光屑也池化”的落地之一：每次拾取只取池里的对象，飞完立即归还。
    /// </summary>
    public static class DustSparkPool
    {
        static ObjectPool<DustSpark> pool;
        static Transform root;

        public static int CreatedCount { get { return pool != null ? pool.CreatedCount : 0; } }
        public static int ReusedCount { get { return pool != null ? pool.ReusedCount : 0; } }
        public static int ActiveCount { get { return pool != null ? pool.ActiveCount : 0; } }

        static void Ensure()
        {
            if (pool != null && root != null) return;

            var go = new GameObject("DustSparkPool");
            Object.DontDestroyOnLoad(go);
            root = go.transform;
            pool = new ObjectPool<DustSpark>(Create, null, item => { if (item != null) item.gameObject.SetActive(false); }, 24, 96);
        }

        static DustSpark Create()
        {
            var go = new GameObject("DustSpark");
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 25;
            var spark = go.AddComponent<DustSpark>();
            spark.Bind(sr);
            return spark;
        }

        /// <summary>从 pos 迸出 count 颗金色小光点，复用池内对象。</summary>
        public static void Collect(Vector3 pos, int count, Color color)
        {
            Ensure();
            var a = Art.Get("sparkle");
            var b = Art.Get("dust_0");
            for (var i = 0; i < count; i++)
            {
                var s = pool.Get();
                if (s == null) break;
                var angle = (i + 0.5f) / count * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * 0.75f + 0.35f);
                var sprite = (i % 2 == 0 && a != null) ? a : b;
                s.Launch(sprite, pos + (Vector3)(Random.insideUnitCircle * 0.2f), dir * Random.Range(1.6f, 3.8f),
                    Random.Range(0.32f, 0.6f), color, Random.Range(0.22f, 0.36f));
            }
        }

        public static void Release(DustSpark spark)
        {
            if (pool != null && spark != null) pool.Release(spark);
        }
    }
}
