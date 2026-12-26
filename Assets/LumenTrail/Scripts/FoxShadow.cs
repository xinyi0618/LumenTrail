using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 心月狐「万相分形」：冲刺起点留下狐影。同一道狐影按形态分两种结果：
    /// 常态·归心：0.30秒后归位，追最近普通敌人1点，并让冲刺冷却缩短0.28秒；
    /// 照心：0.40秒即化金雷，5.2格内普通敌人各2点，0.7秒后对同一批目标再补一道2点（共2次，不归位减冷却）。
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
        List<GameObject> echoTargets;

        public static FoxShadow Create(HeroController owner, Vector2 pos, bool big)
        {
            var go = new GameObject(big ? "FoxShadow_Zhaoxin" : "FoxShadow_Fenxing");
            go.transform.position = new Vector3(pos.x, pos.y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Get("sparkle");
            sr.sortingOrder = 8;
            sr.color = big ? new Color(1f, 0.82f, 0.40f, 0.95f) : new Color(0.62f, 0.84f, 1f, 0.9f);
            go.transform.localScale = Vector3.one * (big ? 1.45f : 1.02f);
            var s = go.AddComponent<FoxShadow>();
            s.owner = owner; s.sr = sr; s.big = big;
            s.fuse = big ? 0.40f : 0.30f;
            s.life = big ? 2.65f : 1.25f;
            s.radius = big ? 5.2f : 5.5f;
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
                    if (big)
                    {
                        if (echoTargets == null)
                        {
                            // 第1道：选5.2格内普通敌人并锁定名单。
                            echoTargets = owner.ApplyFoxShadowBurst(transform.position, radius, damage);
                            pulsesLeft = 1;
                            fuse = pulseInterval;
                        }
                        else
                        {
                            // 第2道：追补同一批目标，不因首道击退而丢失。
                            owner.ApplyFoxShadowEcho(transform.position, echoTargets, damage);
                            pulsesLeft = 0;
                            life = Mathf.Min(life, 0.22f);
                        }
                    }
                    else
                    {
                        owner.ApplyFoxShadowStrike(transform.position);
                        pulsesLeft = 0;
                    }
                }
            }
            if (life <= 0f || (pulsesLeft <= 0 && big && fuse <= -0.25f)) Destroy(gameObject);
            else if (!big && pulsesLeft <= 0) Destroy(gameObject);
        }
    }
}
