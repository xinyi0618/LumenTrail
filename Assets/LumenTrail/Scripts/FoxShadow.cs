using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 心月狐「万相分形」：冲刺起点留下金色狐影，短暂延迟后化雷落入敌方；
    /// 照心 Buff 下狐影0.4秒即动，并在0.7秒后再分形补一道雷（共2次，每次2点）。
    /// </summary>
    public class FoxShadow : MonoBehaviour
    {
        HeroController owner;
        SpriteRenderer sr;
        float fuse;
        float life;
        float radius;
        int damage;
        bool big;
        int pulsesLeft;
        float pulseInterval = 0.70f;
        float t;

        public static FoxShadow Create(HeroController owner, Vector2 pos, bool big)
        {
            var go = new GameObject(big ? "FoxShadow_Zhaoxin" : "FoxShadow_Fenxing");
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Get("sparkle");
            sr.sortingOrder = 8;
            sr.color = big ? new Color(1f, 0.82f, 0.40f, 0.95f) : new Color(0.92f, 0.66f, 0.95f, 0.86f);
            go.transform.localScale = Vector3.one * (big ? 1.45f : 1.02f);
            var s = go.AddComponent<FoxShadow>();
            s.owner = owner; s.sr = sr; s.big = big;
            s.fuse = big ? 0.40f : 0.55f;
            s.life = big ? 2.65f : 1.25f;
            s.radius = big ? 5.2f : 4.5f;
            s.damage = big ? 2 : 1;
            s.pulsesLeft = big ? 2 : 1;
            return s;
        }

        void Update()
        {
            if (owner == null) { Destroy(gameObject); return; }
            var dt = Time.deltaTime;
            t += dt; life -= dt;
            if (sr != null)
            {
                var k = 1f + Mathf.Sin(t * 18f) * 0.13f;
                transform.localScale = Vector3.one * ((big ? 1.45f : 1.02f) * k);
                var c = sr.color;
                c.a = Mathf.Clamp01(fuse / 0.35f) * (big ? 0.95f : 0.82f) + 0.15f;
                sr.color = c;
            }
            if (pulsesLeft > 0)
            {
                fuse -= dt;
                if (fuse <= 0f)
                {
                    owner.ApplyFoxShadowBurst(transform.position, radius, damage, pulsesLeft == 1 && big);
                    pulsesLeft--;
                    if (pulsesLeft > 0) fuse = pulseInterval;
                }
            }
            if (life <= 0f || (pulsesLeft <= 0 && fuse <= -0.25f)) Destroy(gameObject);
        }
    }
}
