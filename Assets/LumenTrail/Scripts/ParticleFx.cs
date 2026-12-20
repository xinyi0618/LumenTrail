using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>对象池粒子系统。</summary>
    public class ParticleFx : MonoBehaviour
    {
        public static ParticleFx Instance { get; private set; }

        public int poolSize = 128;

        class P
        {
            public GameObject go;
            public SpriteRenderer sr;
            public Vector2 vel;
            public float life, maxLife, gravity, baseScale;
            public Color start;
        }

        readonly List<P> pool = new List<P>();

        Sprite spDust, spSpark, spRing;

        void Awake()
        {
            Instance = this;

            spDust = Art.Get("particle");
            spSpark = Art.Get("sparkle");
            spRing = Art.Get("ring");

            for (var i = 0; i < poolSize; i++)
            {
                var go = new GameObject("fx");
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.enabled = false;
                sr.sortingOrder = 30;
                pool.Add(new P { go = go, sr = sr });
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        P GetFree()
        {
            foreach (var p in pool) if (!p.go.activeSelf) return p;
            return null;
        }

        void Emit(Vector3 pos, Vector2 vel, float life, Color color, float scale, float gravity, Sprite sprite)
        {
            var p = GetFree();
            if (p == null) return;

            p.go.SetActive(true);
            p.go.transform.position = pos;
            p.go.transform.localScale = Vector3.one * scale;
            p.sr.enabled = true;
            p.sr.sprite = sprite != null ? sprite : spDust;
            p.sr.color = color;
            p.vel = vel;
            p.life = life;
            p.maxLife = life;
            p.gravity = gravity;
            p.start = color;
            p.baseScale = scale;
        }

        void Update()
        {
            var dt = Time.deltaTime;
            foreach (var p in pool)
            {
                if (!p.go.activeSelf) continue;

                p.life -= dt;
                if (p.life <= 0f)
                {
                    p.go.SetActive(false);
                    p.sr.enabled = false;
                    continue;
                }

                p.vel += Vector2.down * p.gravity * dt;
                p.go.transform.position += (Vector3)(p.vel * dt);

                var t = p.life / p.maxLife;
                var c = p.start;
                c.a = Mathf.Clamp01(t * 1.7f);
                p.sr.color = c;
                p.go.transform.localScale = Vector3.one * (p.baseScale * Mathf.Lerp(0.3f, 1f, t));
            }
        }

        // ---------- 效果

        public void Dust(Vector3 pos, int count)
        {
            for (var i = 0; i < count; i++)
            {
                Emit(pos + (Vector3)(Random.insideUnitCircle * 0.3f),
                    new Vector2(Random.Range(-3.5f, 3.5f), Random.Range(0.8f, 3.6f)),
                    Random.Range(0.22f, 0.45f), new Color(0.82f, 0.78f, 0.68f, 0.9f),
                    Random.Range(0.16f, 0.3f), 7f, spDust);
            }
        }

        public void Hit(Vector3 pos, int dir)
        {
            for (var i = 0; i < 9; i++)
            {
                Emit(pos, new Vector2(dir * Random.Range(2f, 8f), Random.Range(-3f, 5f)),
                    Random.Range(0.14f, 0.3f), new Color(1f, 0.55f, 0.45f, 1f),
                    Random.Range(0.14f, 0.26f), 11f, spSpark);
            }
        }

        public void Trail(Vector3 pos, int dir)
        {
            for (var i = 0; i < 7; i++)
            {
                Emit(pos + (Vector3)(Random.insideUnitCircle * 0.4f),
                    new Vector2(-dir * Random.Range(1f, 3.5f), Random.Range(-0.5f, 0.5f)),
                    Random.Range(0.12f, 0.26f), new Color(0.6f, 0.85f, 1f, 0.75f),
                    Random.Range(0.14f, 0.26f), 2f, spSpark);
            }
        }

        public void Ring(Vector3 pos)
        {
            Emit(pos, Vector2.zero, 0.32f, new Color(1f, 0.95f, 0.7f, 0.85f), 0.6f, 0f, spRing);
        }

        public void Collect(Vector3 pos, Color color)
        {
            for (var i = 0; i < 10; i++)
            {
                Emit(pos, new Vector2(Random.Range(-4.5f, 4.5f), Random.Range(2f, 6.5f)),
                    Random.Range(0.22f, 0.44f), color, Random.Range(0.16f, 0.3f), 9f, spSpark);
            }
        }

        public void Sparkle(Vector3 pos)
        {
            Emit(pos, Vector2.zero, 0.4f, new Color(1f, 1f, 0.85f, 1f), 0.45f, 0f, spSpark);
        }

        public void Beam(Vector3 pos, Color color)
        {
            for (var i = 0; i < 14; i++)
            {
                Emit(pos + (Vector3)(Random.insideUnitCircle * 0.5f),
                    new Vector2(Random.Range(-2f, 2f), Random.Range(2f, 7f)),
                    Random.Range(0.4f, 0.8f), color, Random.Range(0.2f, 0.4f), -1f, spSpark);
            }
        }

        /// <summary>风区飘动粒子。</summary>
        public void SpawnWind(Vector3 pos, Vector2 dir)
        {
            var perp = new Vector2(-dir.y, dir.x);
            Emit(pos,
                dir * Random.Range(3f, 6f) + perp * Random.Range(-1.5f, 1.5f),
                Random.Range(0.3f, 0.6f),
                new Color(0.75f, 0.9f, 1f, 0.5f),
                Random.Range(0.12f, 0.2f), 0f, spSpark);
        }

        // ============================================================ 幸运方块特效

        /// <summary>开箱爆发：环形喷射的彩色粒子。</summary>
        public void LuckyBurst(Vector3 pos)
        {
            // 16 个方向的彩色粒子
            for (var i = 0; i < 16; i++)
            {
                var a = i / 16f * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));

                var h = i / 16f;
                var col = Color.HSVToRGB(h, 0.75f, 1f);

                Emit(pos,
                    dir * Random.Range(5f, 11f),
                    Random.Range(0.5f, 0.9f),
                    col,
                    Random.Range(0.22f, 0.42f), 3.5f, spSpark);
            }

            // 中心白色闪光
            for (var i = 0; i < 8; i++)
            {
                Emit(pos,
                    Random.insideUnitCircle * 4f,
                    Random.Range(0.3f, 0.6f),
                    new Color(1f, 1f, 0.95f),
                    Random.Range(0.3f, 0.5f), 0f, spSpark);
            }

            Ring(pos);
        }

        /// <summary>抽奖滚动：持续向上飘的金色光点。</summary>
        public void LuckyRoll(Vector3 pos)
        {
            for (var i = 0; i < 4; i++)
            {
                var off = Random.insideUnitCircle * 0.6f;
                Emit(pos + (Vector3)off,
                    new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(3f, 6f)),
                    Random.Range(0.35f, 0.65f),
                    new Color(1f, 0.9f, 0.5f, 0.9f),
                    Random.Range(0.1f, 0.2f), -1.5f, spSpark);
            }
        }

        /// <summary>揭晓：从中心向上升起的道具光柱。</summary>
        public void LuckyReveal(Vector3 pos, Color itemColor)
        {
            // 上升光柱
            for (var i = 0; i < 18; i++)
            {
                var off = Random.insideUnitCircle * 0.35f;
                Emit(pos + (Vector3)off,
                    new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(6f, 12f)),
                    Random.Range(0.5f, 1.0f),
                    itemColor,
                    Random.Range(0.14f, 0.28f), -1f, spSpark);
            }

            // 底部环
            for (var i = 0; i < 12; i++)
            {
                var a = i / 12f * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.4f);
                Emit(pos,
                    dir * Random.Range(3f, 7f),
                    Random.Range(0.4f, 0.7f),
                    new Color(1f, 1f, 1f, 0.8f),
                    Random.Range(0.16f, 0.3f), 2f, spSpark);
            }

            Beam(pos, itemColor);
            Ring(pos);
        }
    }
}
