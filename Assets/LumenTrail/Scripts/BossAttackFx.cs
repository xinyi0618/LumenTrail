using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 守塔首领的轻量视觉特效（无碰撞、自动消失）：光环 / 孢子尘 / 星屑 / 余烬 / 晶光。
    /// 用像素精灵缩放、旋转、上浮与淡出，不进入物理层，不阻挡角色。
    /// </summary>
    public class BossFxMarker : MonoBehaviour
    {
        SpriteRenderer sr;
        Vector2 scaleFrom, scaleTo;
        Vector3 startPos;
        float age, life, rise, spin, fadePow;
        Color baseColor;

        public void Init(Sprite sp, Vector3 pos, Vector2 s0, Vector2 s1, float lifetime, Color color, float riseSpeed, float spinDeg, float fadePower)
        {
            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = 9;
            sr.color = color;
            startPos = pos;
            transform.position = pos;
            scaleFrom = s0; scaleTo = s1; life = Mathf.Max(0.01f, lifetime);
            baseColor = color; rise = riseSpeed; spin = spinDeg; fadePow = Mathf.Max(0.05f, fadePower);
            transform.localScale = new Vector3(s0.x, s0.y, 1f);
        }

        void Update()
        {
            age += Time.deltaTime;
            var t = Mathf.Clamp01(age / life);
            transform.position = startPos + Vector3.up * (rise * t);
            var sc = Vector2.LerpUnclamped(scaleFrom, scaleTo, 1f - (1f - t) * (1f - t));
            transform.localScale = new Vector3(sc.x, sc.y, 1f);
            if (Mathf.Abs(spin) > 0.001f) transform.Rotate(0f, 0f, spin * Time.deltaTime);
            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * Mathf.Pow(1f - t, fadePow);
                sr.color = c;
            }
            if (age >= life) Destroy(gameObject);
        }
    }

    public static class BossFx
    {
        public static BossFxMarker Spawn(string spriteKey, Vector3 pos, Vector2 s0, Vector2 s1, float life,
            Color color, float rise = 0f, float spinDeg = 0f, float fadePower = 1f)
        {
            var sp = Art.Get(spriteKey);
            if (sp == null) return null;
            var go = new GameObject("BossFx_" + spriteKey);
            go.transform.position = pos;
            var m = go.AddComponent<BossFxMarker>();
            m.Init(sp, pos, s0, s1, life, color, rise, spinDeg, fadePower);
            return m;
        }

        /// <summary>向下找最高的静态地形/平台拼块顶面（只认关卡拼块 T_x_y，避免把敌人、英雄、机关当“地面”）。</summary>
        public static bool TryGroundY(float x, float fromY, float maxDist, out float groundY)
        {
            groundY = float.NaN;
            var best = float.NaN;
            foreach (var h in Physics2D.RaycastAll(new Vector2(x, fromY), Vector2.down, maxDist))
            {
                var c = h.collider;
                if (c == null || c.isTrigger) continue;
                if (!c.gameObject.name.StartsWith("T_")) continue;
                if (float.IsNaN(best) || h.point.y > best) best = h.point.y;
            }
            if (float.IsNaN(best)) return false;
            groundY = best;
            return true;
        }
    }

    public enum BossAttackKind { Spore, WindBlade, StarBolt, CrystalSpire, MagmaBomb }

    /// <summary>
    /// 首领攻击的伤害体。五种行为完全独立：
    ///  · Spore：重力抛物线 + 两次落地弹跳（苔径）
    ///  · WindBlade：水平飞行的风刃，拉出风屑尾迹（风廊）
    ///  · StarBolt：从预警圈上方垂直坠落的星箭（高塔）
    ///  · CrystalSpire：地面渐次刺出的晶柱，短时存在（裂缝）
    ///  · MagmaBomb：抛物岩浆弹，落地化作短暂燃烧熔池（熔心）
    /// 命中未无敌的玩家才扣血并击退；首领倒下或通关时立即清除全部在途攻击。
    /// </summary>
    public class BossProjectile : MonoBehaviour
    {
        public BossAttackKind kind;
        public Vector2 velocity;
        public float gravity;
        public int bouncesLeft;
        public int damage = 1;
        public float life = 3f;
        public float age;
        public float floorY;
        public float radius = 0.34f;
        public bool pooled;

        SpriteRenderer sr;
        float trailTimer;
        bool done;
        float spin;

        static BossProjectile New(string kindName, string spriteKey, Vector3 pos, Vector2 scale, int order)
        {
            var go = new GameObject("Boss_" + kindName);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            // 精灵放子节点：晶柱以地面为轴心向上生长，其它飞行物也保持根节点位置=命中中心。
            var vis = new GameObject("Vis");
            vis.transform.SetParent(go.transform, false);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Get(spriteKey);
            sr.sortingOrder = order;
            var p = go.AddComponent<BossProjectile>();
            p.sr = sr;
            return p;
        }

        public static BossProjectile SpawnSpore(Vector2 pos, Vector2 vel)
        {
            var p = New("Spore", "bossfx_spore", pos, new Vector2(0.95f, 0.95f), 9);
            p.kind = BossAttackKind.Spore;
            p.velocity = vel; p.gravity = 18f; p.bouncesLeft = 2; p.life = 4.2f; p.radius = 0.34f;
            return p;
        }

        public static BossProjectile SpawnWindBlade(Vector2 pos, float dir)
        {
            var p = New("WindBlade", "bossfx_wind", pos, new Vector2(1.25f, 1.15f), 9);
            p.kind = BossAttackKind.WindBlade;
            p.velocity = new Vector2(dir * 8.2f, 0f); p.life = 2.4f; p.damage = 1;
            if (p.sr != null) p.sr.flipX = dir < 0f;
            return p;
        }

        public static BossProjectile SpawnStarBolt(Vector2 pos, float floorY)
        {
            var p = New("StarBolt", "bossfx_star", pos, new Vector2(1.15f, 1.15f), 9);
            p.kind = BossAttackKind.StarBolt;
            p.velocity = new Vector2(0f, -12.5f); p.floorY = floorY; p.life = 1.6f; p.damage = 1;
            return p;
        }

        public static BossProjectile SpawnCrystalSpire(Vector2 groundPos)
        {
            // 根节点放地面，子精灵向上生长，保证底部贴地而不是围绕中心缩放。
            var p = New("CrystalSpire", "bossfx_crystal", new Vector3(groundPos.x, groundPos.y, 0f), Vector2.one, 8);
            p.kind = BossAttackKind.CrystalSpire;
            p.floorY = groundPos.y; p.gravity = 0f; p.velocity = Vector2.zero; p.life = 0.64f; p.damage = 1;
            var sp = p.sr != null ? p.sr.sprite : null;
            var h = sp != null ? sp.bounds.size.y : 0.875f;
            if (p.sr != null) p.sr.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
            p.transform.localScale = new Vector3(1f, 0.06f, 1f);
            return p;
        }

        public static BossProjectile SpawnMagmaBomb(Vector2 pos, Vector2 vel, float floorY)
        {
            var p = New("MagmaBomb", "bossfx_magma", pos, new Vector2(1.15f, 1.15f), 9);
            p.kind = BossAttackKind.MagmaBomb;
            p.velocity = vel; p.gravity = 20f; p.floorY = floorY; p.life = 4f; p.damage = 1; p.radius = 0.34f;
            return p;
        }

        public static void DestroyAll()
        {
            foreach (var p in FindObjectsOfType<BossProjectile>()) if (p != null) Destroy(p.gameObject);
        }

        public static void DestroyAllFx()
        {
            foreach (var f in FindObjectsOfType<BossFxMarker>()) if (f != null) Destroy(f.gameObject);
        }

        void Update()
        {
            if (done) return;
            var gm = GameManager.Instance;
            if (gm == null || gm.IsGameOver || gm.IsLevelComplete) { Destroy(gameObject); return; }

            var dt = Time.deltaTime;
            age += dt;
            if (age >= life) { Destroy(gameObject); return; }

            switch (kind)
            {
                case BossAttackKind.Spore: UpdateSpore(dt, gm); break;
                case BossAttackKind.WindBlade: UpdateWind(dt, gm); break;
                case BossAttackKind.StarBolt: UpdateStar(dt, gm); break;
                case BossAttackKind.CrystalSpire: UpdateCrystal(dt, gm); break;
                case BossAttackKind.MagmaBomb: UpdateMagma(dt, gm); break;
            }
        }

        bool HeroHit(Bounds box, bool consume, bool circle, Vector2 center, float r, GameManager gm)
        {
            var hero = gm.hero;
            if (hero == null) return false;
            var hc = hero.GetComponent<Collider2D>();
            if (hc == null || !hc.enabled) return false;
            var hb = hc.bounds;
            bool overlap;
            if (circle)
            {
                var c3 = new Vector3(center.x, center.y, 0f);
                var closest = hb.ClosestPoint(c3);
                overlap = (closest - c3).sqrMagnitude <= r * r;
            }
            else overlap = hb.Intersects(box);
            if (!overlap) return false;

            if (!gm.IsInvulnerable)
            {
                var dir = hero.transform.position.x >= center.x ? 1f : -1f;
                hero.ApplyKnockback(dir * 6.5f, 7.5f);
                gm.DamageHero(1, "被守塔首领的攻击击中");
            }
            if (consume) { Burst(center, Color.white); Destroy(gameObject); done = true; }
            return true;
        }

        void Burst(Vector2 center, Color c)
        {
            BossFx.Spawn("ring", center, new Vector2(0.15f, 0.15f), new Vector2(0.75f, 0.75f), 0.24f, new Color(c.r, c.g, c.b, 0.75f), 0f, 0f, 1.2f);
            for (var i = 0; i < 3; i++)
                BossFx.Spawn("particle", center, new Vector2(0.3f, 0.3f), new Vector2(0.05f, 0.05f), 0.24f,
                    new Color(c.r, c.g, c.b, 0.8f), 0.3f + i * 0.1f, 0f, 1f);
        }

        void UpdateSpore(float dt, GameManager gm)
        {
            velocity.y -= gravity * dt;
            var pos = (Vector2)transform.position + velocity * dt;
            transform.position = new Vector3(pos.x, pos.y, 0f);
            if (sr != null) sr.transform.Rotate(0f, 0f, 180f * dt);

            // 主角碰撞（用圆与角色碰撞体最近点）
            if (HeroHit(new Bounds(pos, Vector3.one * radius * 2f), true, true, pos, radius, gm)) return;

            // 落地反弹两次；落到更低地形也会继续弹
            if (velocity.y < 0f)
            {
                float gy;
                if (BossFx.TryGroundY(pos.x, pos.y, 6f, out gy) && pos.y - radius <= gy + 0.01f)
                {
                    pos.y = gy + radius;
                    transform.position = new Vector3(pos.x, pos.y, 0f);
                    BossFx.Spawn("ring", new Vector3(pos.x, gy + 0.04f), new Vector2(0.25f, 0.12f), new Vector2(0.8f, 0.35f), 0.28f,
                        new Color(0.62f, 1f, 0.65f, 0.65f), 0f, 0f, 1f);
                    velocity.y = -velocity.y * 0.62f;
                    velocity.x *= 0.9f;
                    bouncesLeft--;
                    if (bouncesLeft < 0) { Burst(pos, new Color(0.62f, 1f, 0.65f, 1f)); Destroy(gameObject); return; }
                }
            }
            if (pos.y < -14f) Destroy(gameObject);
        }

        void UpdateWind(float dt, GameManager gm)
        {
            var pos = (Vector2)transform.position + velocity * dt;
            transform.position = new Vector3(pos.x, pos.y, 0f);
            var box = new Bounds(new Vector3(pos.x, pos.y, 0f), new Vector3(1.2f, 0.62f, 0.2f));
            if (HeroHit(box, true, false, pos, 0f, gm)) return;

            trailTimer -= dt;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.055f;
                var dir = Mathf.Sign(velocity.x);
                BossFx.Spawn("particle", new Vector3(pos.x - dir * 0.5f, pos.y + Random.Range(-0.22f, 0.22f), 0f),
                    new Vector2(0.25f, 0.25f), new Vector2(0.05f, 0.05f), 0.25f,
                    new Color(1f, 0.72f, 0.45f, 0.8f), 0.1f, 0f, 1f);
            }
            if (Mathf.Abs(pos.x - LevelCatalog.OriginX) > 115f) Destroy(gameObject);
        }

        void UpdateStar(float dt, GameManager gm)
        {
            var pos = (Vector2)transform.position + velocity * dt;
            transform.position = new Vector3(pos.x, pos.y, 0f);
            var box = new Bounds(new Vector3(pos.x, pos.y, 0f), new Vector3(0.56f, 1.0f, 0.2f));
            if (HeroHit(box, true, false, pos, 0f, gm)) return;

            trailTimer -= dt;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.045f;
                BossFx.Spawn("sparkle", new Vector3(pos.x + Random.Range(-0.18f, 0.18f), pos.y + 0.45f, 0f),
                    new Vector2(0.7f, 0.7f), new Vector2(0.15f, 0.15f), 0.22f,
                    new Color(0.78f, 0.72f, 1f, 0.8f), 0.3f, 0f, 1f);
            }

            if (pos.y - 0.42f <= floorY + 0.02f)
            {
                BossFx.Spawn("ring", new Vector3(pos.x, floorY + 0.08f), new Vector2(0.25f, 0.14f), new Vector2(1.5f, 0.72f), 0.32f,
                    new Color(1f, 0.86f, 0.5f, 0.9f), 0f, 0f, 1f);
                Burst(new Vector2(pos.x, floorY + 0.18f), new Color(1f, 0.86f, 0.5f, 1f));
                BossFx.Spawn("sparkle", new Vector3(pos.x, floorY + 0.25f), new Vector2(1.8f, 1.8f), new Vector2(0.2f, 0.2f), 0.3f,
                    new Color(1f, 0.9f, 0.62f, 0.95f), 0.2f, 120f, 1f);
                Destroy(gameObject);
            }
        }

        void UpdateCrystal(float dt, GameManager gm)
        {
            var grow = 0.14f;
            var k = Mathf.Clamp01(age / grow);
            var eased = 1f - (1f - k) * (1f - k);
            transform.localScale = new Vector3(1f, Mathf.Lerp(0.06f, 1f, eased), 1f);

            if (age >= grow * 0.65f)
            {
                // 晶柱底、顶坐标（世界）用于伤害与淡出
                var sh = 1.1f;
                var box = new Bounds(new Vector3(transform.position.x, floorY + sh * 0.52f, 0f), new Vector3(0.68f, sh, 0.2f));
                HeroHit(box, false, false, new Vector2(transform.position.x, floorY + sh * 0.5f), 0f, gm);
            }
            if (sr != null)
            {
                var left = life - age;
                var c = sr.color;
                c.a = Mathf.Clamp01(left / 0.2f);
                sr.color = c;
            }
        }

        void UpdateMagma(float dt, GameManager gm)
        {
            if (!pooled)
            {
                velocity.y -= gravity * dt;
                var pos = (Vector2)transform.position + velocity * dt;
                transform.position = new Vector3(pos.x, pos.y, 0f);
                transform.Rotate(0f, 0f, 220f * dt);

                if (HeroHit(new Bounds(new Vector3(pos.x, pos.y, 0f), new Vector3(0.62f, 0.62f, 0.2f)), true, false, pos, 0f, gm)) return;

                trailTimer -= dt;
                if (trailTimer <= 0f)
                {
                    trailTimer = 0.06f;
                    BossFx.Spawn("particle", new Vector3(pos.x + Random.Range(-0.12f, 0.12f), pos.y + Random.Range(0f, 0.18f), 0f),
                        new Vector2(0.42f, 0.42f), new Vector2(0.05f, 0.05f), 0.3f,
                        new Color(1f, 0.48f, 0.16f, 0.85f), 0.2f, 0f, 1f);
                }

                if (velocity.y < 0f && pos.y - radius <= floorY + 0.01f)
                {
                    pooled = true;
                    age = 0f;
                    life = 1.35f;
                    velocity = Vector2.zero;
                    transform.position = new Vector3(pos.x, floorY + 0.16f, 0f);
                    transform.rotation = Quaternion.identity;
                    transform.localScale = new Vector3(1.9f, 0.55f, 1f);
                    BossFx.Spawn("ring", new Vector3(pos.x, floorY + 0.08f), new Vector2(0.3f, 0.16f), new Vector2(2.2f, 1.05f), 0.34f,
                        new Color(1f, 0.5f, 0.2f, 0.9f), 0f, 0f, 1f);
                    BossFx.Spawn("ring", new Vector3(pos.x, floorY + 0.1f), new Vector2(0.15f, 0.1f), new Vector2(1.25f, 0.6f), 0.45f,
                        new Color(1f, 0.88f, 0.42f, 0.85f), 0f, 0f, 1f);
                    for (var i = 0; i < 4; i++)
                        BossFx.Spawn("particle", new Vector3(pos.x + (i - 1.5f) * 0.3f, floorY + 0.35f, 0f),
                            new Vector2(0.5f, 0.5f), new Vector2(0.08f, 0.08f), 0.38f + i * 0.05f,
                            new Color(1f, 0.55f + i * 0.08f, 0.18f, 0.9f), 0.55f + i * 0.12f, 0f, 1f);
                    return;
                }
            }
            else
            {
                // 地面熔池：约 1.35 秒内持续灼烧；明显膨胀收缩的橙红警示区。
                var pulse = 0.5f + 0.5f * Mathf.Sin(age * 16f);
                transform.localScale = new Vector3(1.9f + pulse * 0.12f, 0.56f + pulse * 0.08f, 1f);
                if (sr != null)
                {
                    var c = Color.Lerp(new Color(1f, 0.42f, 0.16f, 1f), new Color(1f, 0.85f, 0.38f, 1f), pulse * 0.55f);
                    c.a = Mathf.Clamp01((life - age) / 0.3f);
                    sr.color = c;
                }
                var box = new Bounds(new Vector3(transform.position.x, floorY + 0.28f, 0f), new Vector3(1.78f, 0.52f, 0.2f));
                HeroHit(box, false, false, new Vector2(transform.position.x, floorY + 0.25f), 0f, gm);
            }
        }
    }
}
