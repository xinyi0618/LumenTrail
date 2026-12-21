using UnityEngine;
using UnityEditor;
using LumenTrail;

namespace LumenTrail.EditorTools
{
    /// <summary>构建五关的独特元素。</summary>
    public static class ThemeBuilder
    {
        public static void Build(Transform parent, int levelIndex)
        {
            var root = new GameObject("ThemeElements");
            root.transform.SetParent(parent, false);

            BuildTeachingPlatforms(root.transform, levelIndex);
            BuildWinds(root.transform, levelIndex);
            BuildCrumbling(root.transform, levelIndex);
            BuildPortals(root.transform, levelIndex);
            BuildLava(root.transform, levelIndex);
        }

        // ---------- 第一关：教学移动平台（替代已删除的藤蔓）
        static void BuildTeachingPlatforms(Transform parent, int idx)
        {
            var list = LevelThemes.TeachingPlatforms(idx);
            if (list == null || list.Length == 0) return;

            for (var i = 0; i < list.Length; i++)
            {
                var cd = list[i];

                var go = new GameObject("TeachingPlatform_" + (i + 1));
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(LevelCatalog.OriginX + cd.start.x, cd.start.y, 0f);
                go.transform.localScale = Vector3.one;   // 保持 1:1，避免拉伸乘客

                var vis = new GameObject("Visual");
                vis.transform.SetParent(go.transform, false);
                vis.transform.localScale = new Vector3(1.8f, 1f, 1f);
                var sr = vis.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("moving_platform_m");
                sr.sortingOrder = 3;
                sr.color = new Color(0.75f, 0.95f, 1f, 1f);   // 淡蓝，和其他平台区分

                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.interpolation = RigidbodyInterpolation2D.Interpolate;

                var col = go.AddComponent<BoxCollider2D>();
                // 贴合：与 moving_platform_m 可见木板（格顶 9px）对齐，避免角色脚陷进板面
                col.size = new Vector2(1.8f, 0.28125f);
                col.offset = new Vector2(0f, 0.359375f);

                var cp = go.AddComponent<CarrierPlatform>();
                cp.waypoints = cd.path;
                cp.speed = cd.speed;
                cp.stopTime = cd.stopTime;
                cp.loop = true;
            }

            Debug.Log("[Theme] 第一关教学平台：" + list.Length + " 个");
        }

        // ---------- 第一关：藤蔓
        static void BuildVines(Transform parent, int idx)
        {
            var vines = LevelThemes.Vines(idx);
            if (vines.Length == 0) return;

            for (var i = 0; i < vines.Length; i++)
            {
                var v = vines[i];

                var go = new GameObject("Vine_" + (i + 1));
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(LevelCatalog.OriginX + v.x, v.y, 0f);

                // 视觉：用 series 的绿色长条
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("grass");
                sr.sortingOrder = 2;
                sr.color = new Color(0.45f, 0.85f, 0.4f, 1f);
                go.transform.localScale = new Vector3(0.8f, 8f, 1f);

                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(0.7f, 1f);   // 本地大小，scale 会放大

                var vine = go.AddComponent<VineRope>();
                vine.height = 8f;
                vine.climbSpeed = 4.5f;
            }
        }

        // ---------- 第二关：风区
        static void BuildWinds(Transform parent, int idx)
        {
            var winds = LevelThemes.Winds(idx);
            if (winds.Length == 0) return;

            for (var i = 0; i < winds.Length; i++)
            {
                var w = winds[i];

                var go = new GameObject("Wind_" + (i + 1));
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(LevelCatalog.OriginX + w.pos.x, w.pos.y, 0f);

                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = w.size;

                var wz = go.AddComponent<WindZone>();
                wz.windForce = w.dir;
                wz.strength = w.strength;

                // 用半透明蓝色标记风区
                var vis = new GameObject("Vis");
                vis.transform.SetParent(go.transform, false);
                var sr = vis.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("cloud_0");
                sr.sortingOrder = -5;
                sr.color = new Color(0.5f, 0.8f, 1f, 0.08f);
                vis.transform.localScale = new Vector3(w.size.x / 3f, w.size.y / 3f, 1f);
            }
        }

        // ---------- 第三关：崩塌平台
        static void BuildCrumbling(Transform parent, int idx)
        {
            var list = LevelThemes.CrumblingPlatforms(idx);
            if (list.Length == 0) return;

            var created = 0;

            for (var i = 0; i < list.Length; i++)
            {
                var p = list[i];
                var world = new Vector3(LevelCatalog.OriginX + p.x, p.y, 0f);

                // 安全检查：该位置不能有静态平台，否则崩塌后玩家踩不到虚空
                var overlaps = Physics2D.OverlapBoxAll(world, new Vector2(0.9f, 0.9f), 0f);
                var blocked = false;
                foreach (var h in overlaps)
                {
                    if (h == null) continue;
                    if (h.isTrigger) continue;
                    if (h.GetComponent<CrumblingPlatform>() != null) continue;
                    blocked = true;
                    break;
                }

                if (blocked)
                {
                    Debug.LogWarning("[Theme] 崩塌平台 " + p + " 与静态平台重叠，已跳过");
                    continue;
                }

                created++;

                var go = new GameObject("Crumbling_" + created);
                go.transform.SetParent(parent, false);
                go.transform.position = world;

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("platform_m");
                sr.sortingOrder = 3;
                sr.color = new Color(1f, 0.85f, 0.7f, 1f);

                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Kinematic;
                rb.simulated = true;

                var col = go.AddComponent<BoxCollider2D>();
                col.size = Vector2.one;

                var cp = go.AddComponent<CrumblingPlatform>();
                cp.Configure(0.65f, 2.2f);
            }

            Debug.Log("[Theme] 第三关崩塌平台：创建 " + created + " / " + list.Length);
        }

        // ---------- 第四关：传送门
        static void BuildPortals(Transform parent, int idx)
        {
            var list = LevelThemes.Portals(idx);
            if (list.Length == 0) return;

            var created = new System.Collections.Generic.List<Portal>();

            for (var i = 0; i < list.Length; i++)
            {
                var p = list[i];

                var go = new GameObject("Portal_" + (i + 1));
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(LevelCatalog.OriginX + p.x, p.y, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("ring");
                sr.sortingOrder = 6;
                sr.color = new Color(0.5f, 0.8f, 1f, 1f);
                go.transform.localScale = Vector3.one * 1.2f;

                var col = go.AddComponent<CircleCollider2D>();
                col.isTrigger = true;
                col.radius = 0.8f;

                var portal = go.AddComponent<Portal>();
                portal.portalId = i;
                created.Add(portal);
            }

            // 两两配对
            for (var i = 0; i + 1 < created.Count; i += 2)
            {
                created[i].linked = created[i + 1];
                created[i + 1].linked = created[i];
            }
        }

        // ---------- 第五关：上升熔岩
        static void BuildLava(Transform parent, int idx)
        {
            if (!LevelThemes.HasRisingLava(idx)) return;

            var go = new GameObject("RisingLava");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(LevelCatalog.OriginX + 45f, 0f, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load("particle");
            // 熔岩要「淹没并覆盖」地面：排序在土地/平台瓦片（2）之上，
            // 但低于尖刺（4）、敌人（5）、主角（6）、道具（7），所以被淹时角色仍看得清。
            sr.sortingOrder = 3;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;

            var lava = go.AddComponent<RisingLava>();
            lava.startY = LevelThemes.LavaStartY(idx);
            lava.riseSpeed = LevelThemes.LavaRiseSpeed(idx);
            lava.maxY = LevelThemes.LavaMaxY(idx);

            // 暖色背景光
            var lightGo = new GameObject("LavaGlow");
            lightGo.transform.SetParent(go.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.45f, 0.15f);
            l.range = 20f;
            l.intensity = 1.5f;
        }
    }
}
