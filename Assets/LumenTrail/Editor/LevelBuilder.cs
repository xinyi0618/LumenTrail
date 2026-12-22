using System.Collections.Generic;
using Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace LumenTrail.EditorTools
{
    /// <summary>鍏冲崱涓庝富鑿滃崟鍦烘櫙鐢熸垚鍣ㄣ€?/summary>
    public static class LevelBuilder
    {
        const float OriginX = LevelCatalog.OriginX;

        [MenuItem("Tools/LumenTrail/鐢熸垚鍏ㄩ儴鍏冲崱")]
        public static void BuildAll()
        {
            ArtBaker.BakeAll(false);
            ConfigBuilder.Ensure();    // ScriptableObject 参数资产（角色库/关卡库/手感）
            AudioMixerSetup.Build();   // Master / BGM / SFX 三组 AudioMixer
            CinematicSetup.EnsureShakeNoise();   // Cinemachine 震屏 NoiseSettings
            PostFxSetup.RebuildProfile();       // Bloom / Vignette / 色调映射
            VisualFxSetup.Run();   // 生成/刷新材质（PulseGlow / LavaFlow / Starfield）
            AnimatorBuilder.Build();   // 生成主角 Animator 状态机与各角色 Override

            var all = LevelCatalog.All();
            for (var i = 0; i < all.Length; i++) BuildOne(all[i], i);

            BuildMenu();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[LumenTrail] 全部场景生成完成。");
        }

        // ---------------------------------------------------------- 鍗曞叧

        static void BuildOne(LevelDef lv, int idx)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var root = new GameObject("Level").transform;
            var terrain = Grp(root, "Terrain");
            var oneWay = Grp(root, "OneWayPlatforms");
            var deco = Grp(root, "Decorations");
            var collect = Grp(root, "Collectibles");
            var enemies = Grp(root, "Enemies");
            var hazards = Grp(root, "Hazards");
            var mech = Grp(root, "Mechanisms");
            var cps = Grp(root, "Checkpoints");
            var marks = Grp(root, "Markers");

            BuildTerrain(terrain, lv);
            BuildPlatforms(terrain, oneWay, lv);
            BuildDecor(deco, lv);
            // 关卡主题：地形/平台/装饰的整体染色（各关植被与岩土色季相不同）
            ApplyLevelPalette(terrain, oneWay, deco, idx);

            // 地刺位置必须先算出来：收集品/道具的摆放要避开它们，
            // 否则会出现「捡东西必然掉血」的陷阱（第二关原来的幸运方块就在地刺正上方）。
            var plannedSpikes = PlanSpikes(lv);

            BuildCollect(collect, lv, plannedSpikes);
            BuildEnemies(enemies, lv, idx);
            BuildBoss(enemies, lv, idx);
            BuildHazards(hazards, lv, plannedSpikes);
            BuildMechanisms(mech, lv);

            // 每关的独特元素（藤蔓 / 风区 / 崩塌平台 / 传送门 / 熔岩）
            ThemeBuilder.Build(root, idx);

            // 每关的双人合作机关（CoopThemeBuilder）
            CoopThemeBuilder.Build(root, idx);

            // 妫€鏌ョ偣
            var respawns = new List<Transform>();
            var cpXs = CheckpointXs(lv);
            for (var i = 0; i < lv.checkpoints.Length; i++)
            {
                var cx = cpXs[i];
                var gh = Height(lv, cx);
                var basePos = Cell(cx, gh);
                var rs = Marker(marks, "Respawn_" + i, Cell(cx, gh + 1.6f));
                respawns.Add(rs);
                BuildCheckpoint(cps, basePos, i + 1, i == 0, rs);
            }

            // 缁堢偣鐏
            // 缁堢偣鐏锛氱洿鎺ヤ娇鐢ㄥ叧鍗℃暟鎹噷鐨?goal 鍧愭爣锛堜笉濂楃敤鍦板舰楂樺害锛?            // 鍚﹀垯濉旈《涔嬬被鐨勭┖涓洰鏍囦細琚敊璇媺鍥炲湴闈級
            // 终点灯塔：按该格真实可站立的最高表面（地形或实心/薄平台顶面）摆放，
            // 避免依赖过期的 goal.y 让灯塔半埋进地里（L1/L2/L4/L5）或浮空（L3 塔顶）。
            // 灯塔底座宽约 1.2：落点必须整格平整，否则一半悬在崖边
            var goalX = SnapFlatTop(lv, lv.goal.x, 0.6f, 3f);
            if (float.IsNaN(goalX)) goalX = lv.goal.x;
            var goalSurface = SupportTop(lv, goalX);
            var goalPos = new Vector3(OriginX + goalX, goalSurface, 0f);
            var goalMarker = Marker(marks, "GoalPoint", new Vector3(OriginX + goalX, goalSurface + 1.6f, 0f));
            BuildBeacon(cps, goalPos, goalMarker);

            // 鐜╁
            var start = Cell(0f, Height(lv, 0f) + 1.8f);
            var hero = BuildHero(root, start);
            BuildCamera(root, start, lv, hero.transform, idx);
            BuildSystems(root, hero, respawns[0], idx, lv, collect);

            var path = "Assets/Scenes/LumenTrail_Level0" + (idx + 1) + ".unity";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
            AddBuild(path, false);

            Debug.Log("[LumenTrail] 鐢熸垚 " + path);
        }

        // ---------------------------------------------------------- 鍦板舰

        static int Height(LevelDef lv, float x)
        {
            if (lv.heights == null || lv.heights.Length == 0) return 0;
            var i = Mathf.Clamp(Mathf.RoundToInt(x), 0, lv.heights.Length - 1);
            return lv.heights[i];
        }

        static Vector3 Cell(float x, float y)
        {
            return new Vector3(OriginX + x, y, 0f);
        }

        /// <summary>该格地表（地形顶面）的世界 y 坐标。tile 高 1 格、中心在整数高度，所以顶面 = h + 0.5。</summary>
        public static float TerrainTop(LevelDef lv, float gx)
        {
            return Height(lv, gx) + 0.5f;
        }

        /// <summary>该格处可站立的最高顶面：地形 + 上方实心/薄平台。</summary>
        public static float SupportTop(LevelDef lv, float gx)
        {
            var top = TerrainTop(lv, gx);

            if (lv.platforms != null)
            {
                foreach (var p in lv.platforms)
                    if (gx >= p.x - 0.5f && gx <= p.x + p.z - 0.5f)
                        top = Mathf.Max(top, p.y + 0.5f);
            }

            if (lv.thinPlatforms != null)
            {
                foreach (var p in lv.thinPlatforms)
                    if (gx >= p.x - 0.5f && gx <= p.x + p.z - 0.5f)
                        top = Mathf.Max(top, p.y + 0.5f);
            }

            return top;
        }

        // ---------------------------------------------------------- 落地安全（防止物件跨台阶 / 悬空 / 被墙裁掉）

        /// <summary>物件底座覆盖的所有列是否都是同一个地形顶面（不跨台阶）。</summary>
        public static bool FlatSupport(LevelDef lv, float gx, float halfWidth, out float surface)
        {
            surface = TerrainTop(lv, gx);
            // 底座覆盖到的所有列（按格子边界判定；两侧各缩 0.1，容忍肉眼不可见的极小越界）
            var c0 = Mathf.CeilToInt(gx - halfWidth + 0.10f - 0.5f);
            var c1 = Mathf.FloorToInt(gx + halfWidth - 0.10f + 0.5f);
            for (var c = c0; c <= c1; c++)
            {
                if (c < 0 || c >= lv.length) return false;
                if (Mathf.Abs(TerrainTop(lv, c) - surface) > 0.01f) return false;
            }
            return true;
        }

        /// <summary>同上，但按「地形 + 上方平台」的最高可站立面判断（给可能落在平台上的物件用）。</summary>
        public static bool FlatSupportTop(LevelDef lv, float gx, float halfWidth, out float surface)
        {
            surface = SupportTop(lv, gx);
            var c0 = Mathf.CeilToInt(gx - halfWidth + 0.10f - 0.5f);
            var c1 = Mathf.FloorToInt(gx + halfWidth - 0.10f + 0.5f);
            for (var c = c0; c <= c1; c++)
            {
                if (c < 0 || c >= lv.length) return false;
                if (Mathf.Abs(SupportTop(lv, c) - surface) > 0.01f) return false;
            }
            return true;
        }

        /// <summary>落点是否会和某只甲虫的出生点重叠（甲虫碰撞体宽 0.82）。</summary>
        public static bool BeetleOverlap(LevelDef lv, float gx, float halfWidth)
        {
            if (lv.beetles == null) return false;
            foreach (var b in lv.beetles)
                if (Mathf.Abs(b.x - gx) < halfWidth + 0.41f + 0.05f) return true;
            return false;
        }

        /// <summary>就近找一块底座不会跨台阶的位置；找不到返回 NaN。reject 可额外否决某些位置。</summary>
        public static float SnapFlat(LevelDef lv, float gx, float halfWidth, float maxShift, System.Func<float, bool> reject = null)
        {
            float s;
            if (FlatSupport(lv, gx, halfWidth, out s) && (reject == null || !reject(gx))) return gx;
            for (var d = 0.5f; d <= maxShift + 0.001f; d += 0.5f)
            {
                if (gx - d >= 0.5f && FlatSupport(lv, gx - d, halfWidth, out s) && (reject == null || !reject(gx - d))) return gx - d;
                if (gx + d <= lv.length - 1.5f && FlatSupport(lv, gx + d, halfWidth, out s) && (reject == null || !reject(gx + d))) return gx + d;
            }
            return float.NaN;
        }

        public static float SnapFlatTop(LevelDef lv, float gx, float halfWidth, float maxShift, System.Func<float, bool> reject = null)
        {
            float s;
            if (FlatSupportTop(lv, gx, halfWidth, out s) && (reject == null || !reject(gx))) return gx;
            for (var d = 0.5f; d <= maxShift + 0.001f; d += 0.5f)
            {
                if (gx - d >= 0.5f && FlatSupportTop(lv, gx - d, halfWidth, out s) && (reject == null || !reject(gx - d))) return gx - d;
                if (gx + d <= lv.length - 1.5f && FlatSupportTop(lv, gx + d, halfWidth, out s) && (reject == null || !reject(gx + d))) return gx + d;
            }
            return float.NaN;
        }

        /// <summary>某高度范围内是否有平台板面横穿（树冠 / 灌木不能被平台板面切开）。</summary>
        static bool PlatformCrosses(LevelDef lv, float gx, float halfWidth, float y0, float y1)
        {
            if (lv.platforms != null)
                foreach (var p in lv.platforms)
                    if (gx + halfWidth > p.x - 0.5f && gx - halfWidth < p.x + p.z - 0.5f &&
                        p.y + 0.5f > y0 && p.y - 0.5f < y1) return true;
            if (lv.thinPlatforms != null)
                foreach (var p in lv.thinPlatforms)
                    if (gx + halfWidth > p.x - 0.5f && gx - halfWidth < p.x + p.z - 0.5f &&
                        p.y + 0.5f > y0 && p.y - 0.5f < y1) return true;
            return false;
        }

        /// <summary>树 / 灌木落点：底座平整 + 两侧不能更高（树在地面之后渲染，会被墙裁掉一半）+ 上方不能有平台穿过。</summary>
        static float FindDecorSpot(LevelDef lv, float gx, float halfWidth, float height, float maxShift)
        {
            for (var s = 0f; s <= maxShift + 0.001f; s += 0.5f)
            {
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    if (s == 0f && sign == 1) continue;
                    var x = gx + s * sign;
                    if (x < 0.5f || x > lv.length - 1.5f) continue;
                    float surface;
                    if (!FlatSupport(lv, x, halfWidth, out surface)) continue;
                    var ci = Mathf.RoundToInt(x);
                    if (lv.heights[Mathf.Clamp(ci - 1, 0, lv.length - 1)] > lv.heights[ci]) continue;
                    if (lv.heights[Mathf.Clamp(ci + 1, 0, lv.length - 1)] > lv.heights[ci]) continue;
                    if (PlatformCrosses(lv, x, halfWidth + 0.45f, surface, surface + height)) continue;
                    return x;
                }
            }
            return float.NaN;
        }

        /// <summary>弹簧的实际落点（已就近吸附到平整地面），供地刺避让与生成共用。</summary>
        public static float[] SpringXs(LevelDef lv)
        {
            if (lv.springs == null) return new float[0];
            var arr = new float[lv.springs.Length];
            for (var i = 0; i < arr.Length; i++)
                arr[i] = SnapFlat(lv, lv.springs[i].x, 0.5f, 3f, x => BeetleOverlap(lv, x, 0.5f));
            return arr;
        }

        /// <summary>检查点的实际落点（灯笼底座不跨台阶）。</summary>
        public static float[] CheckpointXs(LevelDef lv)
        {
            if (lv.checkpoints == null) return new float[0];
            var arr = new float[lv.checkpoints.Length];
            for (var i = 0; i < arr.Length; i++)
            {
                var x = SnapFlat(lv, lv.checkpoints[i].x, 0.3f, 2f);
                arr[i] = float.IsNaN(x) ? lv.checkpoints[i].x : x;
            }
            return arr;
        }

        /// <summary>
        /// 让一个以精灵中点为轴心的物件"坐"在 <paramref name="surfaceY"/> 上：
        /// 用精灵真实不透明像素的底边（而不是把整张带透明边的贴图底边）去对地面。
        /// </summary>
        static Vector3 StandCenter(string spriteKey, float worldX, float surfaceY)
        {
            var sprite = ArtBaker.Load(spriteKey);
            var bottom = GetOpaqueBottomOffset(sprite);   // 相对中心，通常为负
            return new Vector3(worldX, surfaceY - bottom, 0f);
        }

        static Transform Grp(Transform p, string n)
        {
            var t = new GameObject(n).transform;
            t.SetParent(p, false);
            return t;
        }

        static Transform Marker(Transform p, string n, Vector3 pos)
        {
            var t = new GameObject(n).transform;
            t.SetParent(p, false);
            t.position = pos;
            return t;
        }

        static void BuildTerrain(Transform parent, LevelDef lv)
        {
            var rnd = new System.Random(4242 + lv.length);

            for (var x = 0; x < lv.length; x++)
            {
                var h = lv.heights[x];

                for (var y = 0; y >= -4; y--)
                {
                    var key = y == 0
                        ? (rnd.Next(2) == 0 ? "ground_top" : "ground_top_b")
                        : (rnd.Next(2) == 0 ? "ground_fill" : "ground_fill_b");
                    Tile(parent, x, y, key);
                }

                for (var y = 1; y <= h; y++)
                {
                    var key = y == h
                        ? (rnd.Next(2) == 0 ? "ground_top" : "ground_top_b")
                        : "ground_fill";
                    Tile(parent, x, y, key);
                }
            }

            for (var y = 0; y <= 8; y++)
            {
                Tile(parent, -1, y, "stone");
                Tile(parent, lv.length, y, "stone");
            }
        }

        static void BuildPlatforms(Transform solid, Transform oneWay, LevelDef lv)
        {
            // 关键修复：空中平台原来是实心 BoxCollider2D，从下方跳起会撞头，
            // 从侧面走过去会被平台侧壁挡住 —— 这就是「台阶卡住」的根源。
            // 现在所有空中平台都改成单向（可以从下方/侧面穿过，落在顶面才站住）。
            foreach (var p in lv.platforms)
            {
                for (var i = 0; i < p.z; i++)
                {
                    var key = i == 0 ? "platform_l" : (i == p.z - 1 ? "platform_r" : "platform_m");
                    var go = Tile(solid, p.x + i, p.y, key, false);

                    // platform_* 贴图 32x32，只有顶部 13px 有内容（0.406 世界单位）。
                    // 碰撞体顶面必须对齐贴图顶面（+0.5），否则角色会陷进木板里。
                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = new Vector2(1f, 0.40625f);
                    col.offset = new Vector2(0f, 0.296875f);

                    var eff = go.AddComponent<PlatformEffector2D>();
                    eff.useOneWay = true;
                    eff.surfaceArc = 170f;
                    col.usedByEffector = true;
                }
            }

            if (lv.thinPlatforms == null) return;

            foreach (var p in lv.thinPlatforms)
            {
                for (var i = 0; i < p.z; i++)
                {
                    var key = i == 0 ? "platform_thin_l" : (i == p.z - 1 ? "platform_thin_r" : "platform_thin_m");
                    var go = Tile(oneWay, p.x + i, p.y, key, false);

                    // 单向平台：只从上方通过
                    // platform_thin_* 贴图只有顶部 9px 有内容（0.281 世界单位），
                    // 原来碰撞体是 0.18 高、顶面在 +0.39，比可见板面低 0.11，角色会陷进去。
                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = new Vector2(1f, 0.28125f);
                    col.offset = new Vector2(0f, 0.359375f);

                    var eff = go.AddComponent<PlatformEffector2D>();
                    eff.useOneWay = true;
                    eff.surfaceArc = 170f;
                    col.usedByEffector = true;
                }
            }
        }

        static GameObject Tile(Transform parent, float gx, float gy, string key, bool solid = true)
        {
            var go = new GameObject("T_" + gx + "_" + gy);
            go.transform.SetParent(parent, false);
            go.transform.position = Cell(gx, gy);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load(key);
            sr.sortingOrder = 2;

            if (solid)
            {
                var b = go.AddComponent<BoxCollider2D>();
                b.size = Vector2.one;
            }

            return go;
        }

        /// <summary>
        /// 鎶婅楗扮墿精灵‘鍧愯惤鍒板湴闈㈤《閮紙y = surfaceY锛夈€?        /// 鎸夌簿鐏电殑瀹為檯涓嶉€忔槑鍍忕礌鑼冨洿璁＄畻搴曢儴锛岄伩鍏嶉€忔槑杈硅窛閫犳垚"鎮┖"銆?        /// </summary>
        static GameObject DecoOnGround(Transform parent, string name, string spriteKey,
            float worldX, float surfaceY, int order, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var sr = go.AddComponent<SpriteRenderer>();
            var sprite = ArtBaker.Load(spriteKey);
            sr.sprite = sprite;
            sr.sortingOrder = order;

            go.transform.localScale = Vector3.one * scale;

            // 精灵‘姹備笉閫忔槑鍍忕礌鐨勬渶浣庣偣锛堢浉瀵圭簿鐏典腑蹇冿紝鍗曚綅锛氫笘鐣屽崟浣嶏級
            var bottomOffset = GetOpaqueBottomOffset(sprite) * scale;

            go.transform.position = new Vector3(worldX, surfaceY - bottomOffset, 0f);
            return go;
        }

        static readonly System.Collections.Generic.Dictionary<string, float> BottomCache =
            new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>
        /// 返回精灵伒鏈€搴曢儴涓嶉€忔槑鍍忕礌鐩稿"精灵伒涓績"鐨?y 鍋忕Щ锛堣礋鍊硷級銆?        /// 渚嬪鏍戝簳閮ㄦ湁 9px 閫忔槑杈癸紝鍒欒繑鍥?-halfHeight + 9/PPU銆?        /// </summary>
        static float GetOpaqueBottomOffset(Sprite sprite)
        {
            if (sprite == null) return 0f;

            var key = sprite.name;
            float cached;
            if (BottomCache.TryGetValue(key, out cached)) return cached;

            var tex = sprite.texture;
            var rect = sprite.rect;

            var ppu = sprite.pixelsPerUnit <= 0.01f ? 32f : sprite.pixelsPerUnit;
            var pivotY = sprite.pivot.y;   // 轴心（像素，相对精灵矩形左下角）；不能假设一定在正中

            try
            {
                var px = tex.GetPixels(
                    Mathf.RoundToInt(rect.x),
                    Mathf.RoundToInt(rect.y),
                    Mathf.RoundToInt(rect.width),
                    Mathf.RoundToInt(rect.height));

                var w = Mathf.RoundToInt(rect.width);

                // 浠庝笅寰€涓婃壘绗竴琛屾湁涓嶉€忔槑鍍忕礌鐨?
            for (var y = 0; y < Mathf.RoundToInt(rect.height); y++)
                {
                    for (var x = 0; x < w; x++)
                    {
                        if (px[y * w + x].a > 0.1f)
                        {
                            // 该行中心相对轴心的世界偏移
                            var offset = (y + 0.5f - pivotY) / ppu;
                            BottomCache[key] = offset;
                            return offset;
                        }
                    }
                }
            }
            catch { }

            // 读不到像素时退回整张贴图底边（相对轴心）
            var fb = -pivotY / ppu;
            BottomCache[key] = fb;
            return fb;
        }

        /// <summary>某个精灵「最低不透明像素」相对精灵轴心的 y 偏移（世界单位，未缩放）。</summary>
        public static float OpaqueBottom(string spriteKey)
        {
            return GetOpaqueBottomOffset(ArtBaker.Load(spriteKey));
        }

        static readonly System.Collections.Generic.Dictionary<string, float> BaseHalfCache =
            new System.Collections.Generic.Dictionary<string, float>();

        /// <summary>
        /// 精灵底座（最低不透明行及其上一行）不透明像素的横向半宽（世界单位，未缩放，取轴心两侧较大者）。
        /// 用来判断物件放在这里会不会跨到相邻的台阶上。
        /// </summary>
        static float GetOpaqueBaseHalfWidth(Sprite sprite)
        {
            if (sprite == null) return 0.5f;
            var key = sprite.name;
            float cached;
            if (BaseHalfCache.TryGetValue(key, out cached)) return cached;

            var tex = sprite.texture;
            var rect = sprite.rect;
            var ppu = sprite.pixelsPerUnit <= 0.01f ? 32f : sprite.pixelsPerUnit;
            var pivotX = sprite.pivot.x;
            var half = 0.5f;

            try
            {
                var w = Mathf.RoundToInt(rect.width);
                var h = Mathf.RoundToInt(rect.height);
                var px = tex.GetPixels(Mathf.RoundToInt(rect.x), Mathf.RoundToInt(rect.y), w, h);

                var firstRow = -1;
                for (var y = 0; y < h && firstRow < 0; y++)
                    for (var x = 0; x < w; x++)
                        if (px[y * w + x].a > 0.1f) { firstRow = y; break; }

                if (firstRow >= 0)
                {
                    var minC = w;
                    var maxC = -1;
                    for (var y = firstRow; y < Mathf.Min(h, firstRow + 2); y++)
                        for (var x = 0; x < w; x++)
                            if (px[y * w + x].a > 0.1f) { if (x < minC) minC = x; if (x > maxC) maxC = x; }
                    var left = (minC + 0.5f - pivotX) / ppu;
                    var right = (maxC + 0.5f - pivotX) / ppu;
                    half = Mathf.Max(Mathf.Abs(left), Mathf.Abs(right));
                }
            }
            catch { }

            BaseHalfCache[key] = half;
            return half;
        }

        // ---------------------------------------------------------- 瑁呴グ

        static void BuildDecor(Transform parent, LevelDef lv)
        {
            var rnd = new System.Random(31 + lv.length);

            // 杩滄櫙浜?
            for (var i = 0; i < 8; i++)
            {
                var go = new GameObject("Cloud");
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(
                    OriginX + rnd.Next(0, lv.length) + (float)rnd.NextDouble(),
                    14 + rnd.Next(0, 5), 0f);
                go.transform.localScale = Vector3.one * (1.4f + (float)rnd.NextDouble() * 0.9f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load(rnd.Next(2) == 0 ? "cloud_0" : "cloud_1");
                sr.sortingOrder = -20;
                sr.color = new Color(1f, 1f, 1f, 0.55f);
            }

            // 树与灌木：精确贴地（按精灵真实不透明底边），并且底座必须落在平整地面上、
            // 两侧不能有更高的墙（树在地面之后渲染，会被墙裁掉一半）、上方不能有平台穿过。
            for (var x = 0; x < lv.length; x++)
            {
                var r = rnd.Next(100);
                if (r > 16) continue;

                var isTree = rnd.Next(100) > 35;
                var key = isTree
                    ? (rnd.Next(2) == 0 ? "tree_0" : "tree_1")
                    : "bush";
                var scale = isTree ? (0.9f + (float)rnd.NextDouble() * 0.25f) : 1f;
                var jitter = (float)rnd.NextDouble() * 0.5f - 0.25f;

                var half = GetOpaqueBaseHalfWidth(ArtBaker.Load(key)) * scale + 0.02f;
                var gx = FindDecorSpot(lv, x + jitter, half, isTree ? 2.5f * scale : 0.7f, 3f);
                if (float.IsNaN(gx)) continue;   // 这附近没有干净的位置就不放，避免半悬空 / 被墙裁切

                DecoOnGround(parent, isTree ? "Tree" : "Bush", key, OriginX + gx, TerrainTop(lv, gx), -1, scale);
            }

            // 草 / 花 / 蘑菇：统一按各自精灵的真实不透明底边贴地
            // （原来一律 +0.25，花和蘑菇比草高，会整朵陷进土里 0.11）
            for (var x = 0; x < lv.length; x++)
            {
                var r = rnd.Next(100);
                if (r > 42) continue;

                var roll = rnd.Next(10);
                var key = roll > 7 ? "mushroom" : (roll > 6 ? "glowflower" : "grass");
                var jitter = (float)rnd.NextDouble() * 0.5f - 0.25f;

                var half = GetOpaqueBaseHalfWidth(ArtBaker.Load(key)) + 0.02f;
                var gx = SnapFlat(lv, x + jitter, half, 2f);
                if (float.IsNaN(gx)) continue;

                DecoOnGround(parent, "Grass", key, OriginX + gx, TerrainTop(lv, gx), 3);
            }

            // 石头
            for (var x = 2; x < lv.length; x += 9)
            {
                var rockKey = rnd.Next(2) == 0 ? "rock_0" : "rock_1";
                var gx = SnapFlat(lv, x, GetOpaqueBaseHalfWidth(ArtBaker.Load(rockKey)) + 0.02f, 3f);
                if (float.IsNaN(gx)) continue;
                DecoOnGround(parent, "Rock", rockKey, OriginX + gx, TerrainTop(lv, gx), 3);
            }

            // 路牌：立在出生点附近平整的地面上（原来固定 +0.9，整块牌子悬空 0.42）
            var signX = SnapFlat(lv, 3f, GetOpaqueBaseHalfWidth(ArtBaker.Load("sign")) + 0.02f, 3f);
            if (!float.IsNaN(signX))
                DecoOnGround(parent, "Sign", "sign", OriginX + signX, TerrainTop(lv, signX), 3);
        }

        // ---------------------------------------------------------- 鏀堕泦

        static void BuildCollect(Transform parent, LevelDef lv, List<Vector2> plannedSpikes)
        {
            foreach (var d in lv.dust)
            {
                var go = new GameObject("Dust");
                go.transform.SetParent(parent, false);
                go.transform.position = AvoidSpikes(Cell(d.x, d.y), plannedSpikes, lv.length);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("dust_0");
                sr.sortingOrder = 6;

                var c = go.AddComponent<CircleCollider2D>();
                c.isTrigger = true;
                c.radius = 0.45f;

                go.AddComponent<LumenDust>();
            }

            foreach (var w in lv.wicks)
            {
                var go = new GameObject("Wick");
                go.transform.SetParent(parent, false);
                go.transform.position = AvoidSpikes(Cell(w.x, w.y), plannedSpikes, lv.length);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("wick_0");
                sr.sortingOrder = 6;

                var c = go.AddComponent<CircleCollider2D>();
                c.isTrigger = true;
                c.radius = 0.55f;

                go.AddComponent<Wick>();

                // 2D 柔光：Built-in 下 2D 精灵不接收 Light 组件，用加色径向光晕让灯芯真正“发光”
                var wickHalo = go.AddComponent<GlowAura>();
                wickHalo.color = new Color(1f, 0.86f, 0.46f, 0.48f);
                wickHalo.radius = 1.8f;
                wickHalo.sortingOrder = 5;
            }

            // ---- 道具：回血 / 跳跃鞋 / 护盾
            BuildPickups(parent, lv, plannedSpikes);
        }

        /// <summary>
        /// 道具生成：每关只放 3 个幸运方块，不再生成固定道具。
        /// 所有道具都从幸运方块随机开出（回血、跳跃鞋、护盾、磁铁、护符、沙漏）。
        ///
        /// 位置策略：1~2 个放在空中平台上方，需要跳跃才能拿到。
        /// 硬性约束：任何候选位置只要会让玩家「拿了就掉血」（地刺在正下方/旁边），一律不用。
        /// </summary>
        static void BuildPickups(Transform parent, LevelDef lv, List<Vector2> plannedSpikes)
        {
            var len = lv.length;

            // 收集本关所有可站立的平台（含普通平台与薄平台），供放置空中道具
            var airSpots = new List<Vector3>();

            if (lv.platforms != null)
            {
                foreach (var p in lv.platforms)
                {
                    // Vector3Int(x, y, width)：道具放在平台正中上方
                    var cx = p.x + (p.z - 1) * 0.5f;
                    airSpots.Add(new Vector3(LevelCatalog.OriginX + cx, p.y + 1.6f, 0f));
                }
            }

            if (lv.thinPlatforms != null)
            {
                foreach (var p in lv.thinPlatforms)
                {
                    var cx = p.x + (p.z - 1) * 0.5f;
                    airSpots.Add(new Vector3(LevelCatalog.OriginX + cx, p.y + 1.6f, 0f));
                }
            }

            // 关键：剔掉会被地刺威胁的空中位（否则玩家跳上去拿道具，落地就是地刺）
            airSpots.RemoveAll(s => IsSpikeTrap(s, plannedSpikes));

            // ---- 3 个幸运方块的位置策略
            // 第 1 个：地面，约 30% 处
            // 第 2 个：空中平台，约 55% 处附近
            // 第 3 个：空中平台，约 80% 处附近

            // 已占用的位置（幸运方块 / 新道具彼此错开）
            var used = new List<Vector3>();

            // 地面位
            var groundX = len * 0.30f;
            used.Add(AddLuckyAtGround(parent, lv, groundX, plannedSpikes));

            // 空中位：从平台列表里挑两个，位置分散开
            if (airSpots.Count > 0)
            {
                // 按 x 排序，取靠中段和后段各一个
                airSpots.Sort((a, b) => a.x.CompareTo(b.x));

                var midTarget = LevelCatalog.OriginX + len * 0.55f;
                var lateTarget = LevelCatalog.OriginX + len * 0.82f;

                var mid = FindClosest(airSpots, midTarget, null);
                var late = FindClosest(airSpots, lateTarget, mid);

                if (mid != null) used.Add(AddLuckyAt(parent, mid.Value));
                if (late != null) used.Add(AddLuckyAt(parent, late.Value));

                // 平台不足时退回地面
                if (mid == null && late == null)
                {
                    used.Add(AddLuckyAtGround(parent, lv, len * 0.55f, plannedSpikes));
                    used.Add(AddLuckyAtGround(parent, lv, len * 0.82f, plannedSpikes));
                }
                else if (mid == null)
                {
                    used.Add(AddLuckyAtGround(parent, lv, len * 0.55f, plannedSpikes));
                }
                else if (late == null)
                {
                    used.Add(AddLuckyAtGround(parent, lv, len * 0.82f, plannedSpikes));
                }
            }
            else
            {
                // 没有平台：全部放地面
                used.Add(AddLuckyAtGround(parent, lv, len * 0.55f, plannedSpikes));
                used.Add(AddLuckyAtGround(parent, lv, len * 0.82f, plannedSpikes));
            }

            // ---- 生命灯 / 冲刺水晶（任务书要求的两个道具）：每关各 1 个
            //      优先放在空中平台位（与幸运方块错开），平台不够时退回地面安全位
            AddExtraPickup(parent, lv, PickupKind.LifeLamp, len * 0.45f, airSpots, used, plannedSpikes);
            AddExtraPickup(parent, lv, PickupKind.DashCrystal, len * 0.68f, airSpots, used, plannedSpikes);
        }

        /// <summary>放置生命灯 / 冲刺水晶：空中平台位优先，否则地面安全位；避开已占用位置与地刺。</summary>
        static void AddExtraPickup(Transform parent, LevelDef lv, PickupKind kind, float targetX,
            List<Vector3> airSpots, List<Vector3> used, List<Vector2> plannedSpikes)
        {
            Vector3? best = null;
            var bestDist = float.MaxValue;
            var worldTarget = LevelCatalog.OriginX + targetX;

            foreach (var s in airSpots)
            {
                var clash = false;
                foreach (var u in used)
                    if (Mathf.Abs(u.x - s.x) < 2.0f && Mathf.Abs(u.y - s.y) < 2.0f) { clash = true; break; }
                if (clash) continue;

                var d = Mathf.Abs(s.x - worldTarget);
                if (d < bestDist) { bestDist = d; best = s; }
            }

            if (best.HasValue)
            {
                AddPickupWorld(parent, kind, best.Value);
                used.Add(best.Value);
                return;
            }

            AddPickupAtGround(parent, lv, kind, targetX, plannedSpikes);
        }

        /// <summary>在指定世界坐标生成一个道具（生命灯 / 冲刺水晶）。</summary>
        static void AddPickupWorld(Transform parent, PickupKind kind, Vector3 world)
        {
            var go = new GameObject("Pickup_" + kind);
            go.transform.SetParent(parent, false);
            go.transform.position = world;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load(Pickup.SpriteName(kind));
            sr.sortingOrder = 7;

            var c = go.AddComponent<CircleCollider2D>();
            c.isTrigger = true;
            c.radius = 0.7f;

            var p = go.AddComponent<Pickup>();
            p.kind = kind;
            p.amount = 1;

            Debug.Log("[Pickup] " + kind + " @ " + world + "  sprite=" + Pickup.SpriteName(kind));
        }

        /// <summary>在地面指定 x 处生成一个道具；该处被地刺威胁时沿地面左右找最近的安全位。</summary>
        static void AddPickupAtGround(Transform parent, LevelDef lv, PickupKind kind, float gx, List<Vector2> plannedSpikes)
        {
            var candidates = new[] { 0f, 1.6f, -1.6f, 2.4f, -2.4f, 3.2f, -3.2f, 4.5f, -4.5f, 6f, -6f, 8f, -8f };

            foreach (var dx in candidates)
            {
                var x = gx + dx;
                if (x < 1f || x > lv.length - 2f) continue;

                var idx = Mathf.Clamp(Mathf.RoundToInt(x), 0, lv.heights.Length - 1);
                var world = new Vector3(LevelCatalog.OriginX + x, lv.heights[idx] + 2.2f, 0f);

                if (IsSpikeTrap(world, plannedSpikes)) continue;

                AddPickupWorld(parent, kind, world);
                return;
            }

            Debug.LogWarning("[Pickup] " + kind + " 地面 x=" + gx.ToString("0.0") + " 附近全是地刺，改放高处");
            AddPickupWorld(parent, kind, new Vector3(LevelCatalog.OriginX + gx, lv.heights[
                Mathf.Clamp(Mathf.RoundToInt(gx), 0, lv.heights.Length - 1)] + 6.5f, 0f));
        }

        /// <summary>找离目标 x 最近的空中位（可排除已用过的）。</summary>
        static Vector3? FindClosest(System.Collections.Generic.List<Vector3> spots, float targetX, Vector3? exclude)
        {
            Vector3? best = null;
            var bestDist = float.MaxValue;

            foreach (var s in spots)
            {
                if (exclude.HasValue && Mathf.Abs(s.x - exclude.Value.x) < 0.5f) continue;

                var d = Mathf.Abs(s.x - targetX);
                if (d < bestDist) { bestDist = d; best = s; }
            }

            return best;
        }

        /// <summary>在指定世界坐标生成一个幸运方块。</summary>
        static Vector3 AddLuckyAt(Transform parent, Vector3 world)
        {
            var go = new GameObject("Pickup_Lucky");
            go.transform.SetParent(parent, false);
            go.transform.position = world;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load("pickup_lucky");
            sr.sortingOrder = 7;

            var c = go.AddComponent<CircleCollider2D>();
            c.isTrigger = true;
            c.radius = 0.75f;

            var p = go.AddComponent<Pickup>();
            p.kind = PickupKind.Lucky;

            Debug.Log("[Pickup] Lucky(air) @ " + world);
            return world;
        }

        /// <summary>
        /// 在地面指定 x 处生成一个幸运方块。
        /// 如果该处被地刺威胁，就沿着地面左右找最近的安全位置（保持「离地 2.2 格」的高度）。
        /// </summary>
        static Vector3 AddLuckyAtGround(Transform parent, LevelDef lv, float gx, List<Vector2> plannedSpikes)
        {
            var candidates = new[] { 0f, 1.6f, -1.6f, 2.4f, -2.4f, 3.2f, -3.2f, 4.5f, -4.5f, 6f, -6f, 8f, -8f };

            foreach (var dx in candidates)
            {
                var x = gx + dx;
                if (x < 1f || x > lv.length - 2f) continue;

                var idx = Mathf.Clamp(Mathf.RoundToInt(x), 0, lv.heights.Length - 1);
                var world = new Vector3(LevelCatalog.OriginX + x, lv.heights[idx] + 2.2f, 0f);

                if (IsSpikeTrap(world, plannedSpikes)) continue;

                if (dx != 0f)
                    Debug.Log("[Pickup] 地面幸运方块从 x=" + gx.ToString("0.0") +
                              " 挪到 x=" + x.ToString("0.0") + "（避开地刺）");

                return AddLuckyAt(parent, world);
            }

            // 整段地面都躲不开地刺：放到高处的平台上
            Debug.LogWarning("[Pickup] 地面 x=" + gx.ToString("0.0") + " 附近全是地刺，改放高处");
            return AddLuckyAt(parent, new Vector3(LevelCatalog.OriginX + gx, lv.heights[
                Mathf.Clamp(Mathf.RoundToInt(gx), 0, lv.heights.Length - 1)] + 6.5f, 0f));
        }

        // ---------------------------------------------------------- 鏁屼汉

        /// <summary>
        /// 敌人出生点校正：数据里的 b.y 本意是「该处高度」，但部分关卡地形后来改过，导致
        /// 甲虫直接出生在实心地面/山体内部（如 L2 的 (20,2)、(55,2)）。这里找出该列真实
        /// 可站的表面：优先取不高于数据高度的最高面（通常是地形或平台顶），否则取最近的上表面。
        /// </summary>
        static float EnemySurface(LevelDef lv, float gx, float authoredY)
        {
            var target = authoredY + 0.5f;
            var candidates = new List<float> { TerrainTop(lv, gx) };

            if (lv.platforms != null)
            {
                foreach (var p in lv.platforms)
                    if (gx >= p.x - 0.5f && gx <= p.x + p.z - 0.5f) candidates.Add(p.y + 0.5f);
            }

            var bestBelow = float.NegativeInfinity;
            var bestAbove = float.PositiveInfinity;
            foreach (var c in candidates)
            {
                if (c <= target + 0.05f) bestBelow = Mathf.Max(bestBelow, c);
                else bestAbove = Mathf.Min(bestAbove, c);
            }

            return bestBelow > float.NegativeInfinity ? bestBelow : bestAbove;
        }

        static void BuildEnemies(Transform parent, LevelDef lv, int levelIndex)
        {
            var beetleSprite = ArtBaker.Load("beetle_0");
            var beetleHalfH = beetleSprite != null ? beetleSprite.bounds.extents.y : 0.375f;

            foreach (var b in lv.beetles)
            {
                var go = new GameObject("Beetle");
                go.transform.SetParent(parent, false);

                // 贴合：按真实可站表面放置，避免出生在山体里被物理挤飞
                var surfaceY = EnemySurface(lv, b.x, b.y);
                go.transform.position = new Vector3(OriginX + b.x, surfaceY + beetleHalfH + 0.02f, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = beetleSprite;
                sr.sortingOrder = 5;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.gravityScale = 4f;
                rb.freezeRotation = true;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var col = go.AddComponent<BoxCollider2D>();
                // 与甲虫贴图同高（24px = 0.75 世界单位），落地时甲壳底边刚好贴地
                col.size = new Vector2(0.82f, 0.75f);

                var ec = go.AddComponent<EnemyContact>();
                ec.damage = 1;
                ec.knockX = 10f;
                ec.knockY = 7f;
                ec.stompBounce = 16f;
                var bt = go.AddComponent<BeetleEnemy>();
                bt.speed = 2.2f * DifficultyCurve.EnemySpeed(levelIndex);
                bt.patrolRange = b.z;
                bt.startRight = Mathf.RoundToInt(b.x) % 2 == 0;
                bt.health = 2;

                // 敌人 Animator：Crawl / Stunned
                var bAnim = go.AddComponent<Animator>();
                bAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    "Assets/LumenTrail/Animations/Enemies/Beetle.controller");
                bAnim.applyRootMotion = false;
                bAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            foreach (var m in lv.moths)
            {
                var go = new GameObject("Moth");
                go.transform.SetParent(parent, false);
                go.transform.position = Cell(m.x, m.y);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("moth_0");
                sr.sortingOrder = 5;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.gravityScale = 0f;
                rb.freezeRotation = true;
                rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                var col = go.AddComponent<BoxCollider2D>();
                col.size = new Vector2(0.8f, 0.55f);
                // 灯蛾是飞行敌人：碰撞体只做触发检测，不与静态平台发生实体碰撞。
                // 原来实体碰撞 + gravityScale 0，若出生点落在平台内部会被物理引擎弹飞/卡住。
                col.isTrigger = true;

                var ec = go.AddComponent<EnemyContact>();
                ec.damage = 1;
                ec.knockX = 9f;
                ec.knockY = 8f;
                ec.stompBounce = 15f;
                var mt = go.AddComponent<MothEnemy>();
                // 棰嗗湴澶熷ぇ鑳介璧锋潵锛屼絾缁濅笉瓒婄晫杩借釜
                mt.driftSpeed = 1.6f * DifficultyCurve.EnemySpeed(levelIndex);
                mt.verticalRange = 2.6f;
                mt.horizontalRange = 3.2f;
                mt.leashRadius = DifficultyCurve.MothLeash(levelIndex);
                mt.aggroRadius = 5.0f;

                // 敌人 Animator：Drift / Swoop / Rest
                var mAnim = go.AddComponent<Animator>();
                mAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                    "Assets/LumenTrail/Animations/Enemies/Moth.controller");
                mAnim.applyRootMotion = false;
                mAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }
        }

        // ---------------------------------------------------------- 守塔首领

        /// <summary>
        /// 每关灯塔前的守塔首领：地图主题造型、5 次踩踏击败；站在关卡数据给定的平整落脚面。
        /// 首领会随场景重建，不进入普通敌人的对象池（整关重开刷新，检查点复活不重置踩踏进度）。
        /// </summary>
        static void BuildBoss(Transform parent, LevelDef lv, int levelIndex)
        {
            var info = BossCatalog.Get(levelIndex);
            var sprite = ArtBaker.Load(info.spriteKey);
            if (sprite == null)
            {
                Debug.LogError("[Boss] 缺少首领贴图 " + info.spriteKey + "，第 " + (levelIndex + 1) + " 关无法生成守塔首领");
                return;
            }

            var go = new GameObject("BossEnemy");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one;
            var bottom = GetOpaqueBottomOffset(sprite);

            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            vis.transform.localPosition = Vector3.zero;
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 7;

            go.transform.position = new Vector3(LevelCatalog.OriginX + lv.bossPos.x, lv.bossPos.y - bottom, 0f);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            const float colW = 1.8f;
            const float colH = 1.42f;
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(colW, colH);
            // 碰撞体底边与贴图最低不透明像素对齐，顶边落在首领头顶（装饰性火焰/冠羽除外）
            col.offset = new Vector2(0f, bottom + colH * 0.5f);

            var ec = go.AddComponent<EnemyContact>();
            ec.stompBounce = 17.5f;
            ec.stompTolerance = 0.62f;
            ec.damage = 1;
            ec.knockX = 11f;
            ec.knockY = 8f;

            var boss = go.AddComponent<BossEnemy>();
            boss.themeIndex = levelIndex;
            boss.displayName = info.name;
            boss.accent = info.accent;
            boss.maxStomps = BossCatalog.HitsToDefeat;
            // 各首领巡逻中心范围（相对 OriginX 的关卡格坐标），已按碰撞体半宽避开地刺、门与灯塔。
            var patrolMin = new[] { 63.00f, 75.20f, 48.45f, 85.70f, 94.50f };
            var patrolMax = new[] { 66.00f, 78.60f, 49.95f, 87.40f, 96.45f };
            // 更快出招节奏：一次施法结束后约 1.1~1.35 秒就开始下一次蓄力。
            var intervals = new[] { 1.25f, 1.10f, 1.35f, 1.15f, 1.25f };
            boss.moveMinX = LevelCatalog.OriginX + patrolMin[Mathf.Clamp(levelIndex, 0, 4)];
            boss.moveMaxX = LevelCatalog.OriginX + patrolMax[Mathf.Clamp(levelIndex, 0, 4)];
            boss.attackInterval = intervals[Mathf.Clamp(levelIndex, 0, 4)];

            Debug.Log("[Boss] 第 " + (levelIndex + 1) + " 关 " + info.name + " @x=" + lv.bossPos.x + " surface=" + lv.bossPos.y +
                      " colliderBottom=" + (lv.bossPos.y) + " stomps=" + boss.maxStomps +
                      " patrol=" + patrolMin[levelIndex].ToString("0.00") + "~" + patrolMax[levelIndex].ToString("0.00"));
        }

        // ---------------------------------------------------------- 灏栧埡

        static void BuildHazards(Transform parent, LevelDef lv, List<Vector2> planned)
        {
            foreach (var foot in planned)
            {
                var go = new GameObject("Spike");
                go.transform.SetParent(parent, false);

                // 用精灵真实不透明底边贴地：底部像素落在 foot.y 上
                go.transform.position = StandCenter("spike", foot.x, foot.y);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("spike");
                sr.sortingOrder = 4;

                var rb = go.AddComponent<Rigidbody2D>();
                rb.bodyType = RigidbodyType2D.Static;

                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(0.9f, 0.6f);

                var sp2 = go.AddComponent<SpikeHazard>();
                sp2.damage = 1;
            }
        }

        /// <summary>
        /// 计算本关最终会摆出来的地刺位置（世界坐标，y = 地表顶面）。
        /// 纯函数：BuildHazards 用它落地，BuildCollect 用它避让。
        /// </summary>
        static List<Vector2> PlanSpikes(LevelDef lv)
        {
            var cpWorld = new List<Vector2>();
            var cpXs = CheckpointXs(lv);
            for (var i = 0; i < cpXs.Length; i++)
                cpWorld.Add(new Vector2(OriginX + cpXs[i], TerrainTop(lv, cpXs[i])));

            var springWorld = new List<Vector2>();
            var springXs = SpringXs(lv);
            for (var i = 0; i < springXs.Length; i++)
                if (!float.IsNaN(springXs[i]))
                    springWorld.Add(new Vector2(OriginX + springXs[i], TerrainTop(lv, springXs[i])));

            var placed = new List<Vector2>();
            var skipped = 0;
            var relocated = 0;
            // 就近 relocation：先小步后大步，尽量保住地刺数量（不改变关卡难度设计）
            var relocateSteps = new[] { 1f, -1f, 2f, -2f, 3f, -3f, 3.5f, -3.5f, 5f, -5f, 6.5f, -6.5f, 8f, -8f };

            foreach (var s in lv.spikes)
            {
                // 修复：以前 s.y > 0 时把它当成绝对高度用，但关卡地形早就改过，
                // 于是出现大量「悬空」或「半埋」的地刺。
                // 现在一律贴着该格真实的地表顶面摆放（spike 精灵底部的不透明像素 ≈ 0）。
                var gx = s.x;
                var foot = new Vector2(OriginX + gx, TerrainTop(lv, gx));
                float flatSurface;
                var flat = FlatSupport(lv, gx, 0.5f, out flatSurface);

                // 1) 检查点保护：冲突直接跳过
                if (ConflictWithAny(foot, cpWorld, true))
                {
                    skipped++;
                    Debug.Log("[SafeZone] 跳过地刺 (" + gx + "," + s.y + ")（与检查点冲突）");
                    continue;
                }

                // 2) 底座跨台阶（半悬空 / 半埋进墙）或压到弹簧 / 其他地刺：挪到附近一块平整干净的地面上
                if (!flat || ConflictWithAny(foot, springWorld, false) || NearPlaced(foot, placed))
                {
                    var moved = false;
                    foreach (var dx in relocateSteps)
                    {
                        var nx = gx + dx;
                        if (nx < 0f || nx > lv.length - 1f) continue;

                        float ns;
                        if (!FlatSupport(lv, nx, 0.5f, out ns)) continue;   // 底座必须整格平整
                        var nf = new Vector2(OriginX + nx, ns);
                        if (ConflictWithAny(nf, cpWorld, true)) continue;
                        if (ConflictWithAny(nf, springWorld, false)) continue;
                        if (NearPlaced(nf, placed)) continue;

                        gx = nx;
                        foot = nf;
                        moved = true;
                        relocated++;
                        break;
                    }

                    if (!moved)
                    {
                        skipped++;
                        Debug.Log("[SafeZone] 跳过地刺 (" + s.x + "," + s.y + ")（跨台阶/弹簧/其他地刺占位，附近找不到平整干净位置）");
                        continue;
                    }

                    Debug.Log("[SafeZone] 地刺 (" + s.x + "," + s.y + ") 移到 (" + gx + "," + foot.y + ")");
                }

                placed.Add(foot);
            }

            if (skipped > 0 || relocated > 0)
                Debug.Log("[SafeZone] 地刺处理：生成 " + placed.Count + " / 配置 " + lv.spikes.Length +
                          "，" + skipped + " 个跳过，" + relocated + " 个移位");

            return placed;
        }

        /// <summary>
        /// 某个收集品/道具的位置是否「危险」：玩家去拿它时会直接撞上或落在地刺上。
        /// 判定范围：水平 1.4 以内，且高度在地刺上方 0~4.2 格之间（玩家够得着、拿完会掉下来）。
        /// </summary>
        static bool IsSpikeTrap(Vector2 worldPos, List<Vector2> spikes)
        {
            foreach (var sp in spikes)
            {
                var dx = Mathf.Abs(worldPos.x - sp.x);
                if (dx > 1.4f) continue;

                var dy = worldPos.y - sp.y;
                if (dy > -1.0f && dy < 4.2f) return true;
            }
            return false;
        }

        /// <summary>
        /// 把一个会被地刺威胁的收集品挪到安全位置：
        /// 先左右找最近的空位（保持原高度），实在不行就抬到地刺够不到的高度。
        /// </summary>
        static Vector3 AvoidSpikes(Vector3 world, List<Vector2> spikes, float levelLen)
        {
            if (!IsSpikeTrap(world, spikes)) return world;

            var offsets = new[] { 1.6f, -1.6f, 2.4f, -2.4f, 3.2f, -3.2f, 4.5f, -4.5f, 6f, -6f };
            foreach (var dx in offsets)
            {
                var c = new Vector3(world.x + dx, world.y, 0f);
                var gx = c.x - OriginX;
                if (gx < 1f || gx > levelLen - 2f) continue;
                if (!IsSpikeTrap(c, spikes)) return c;
            }

            // 左右都躲不开：抬到地刺上方 4.5 格（玩家拿完落下来也砸不到）
            var raised = world;
            raised.y += 4.5f;
            if (!IsSpikeTrap(raised, spikes)) return raised;

            return world;
        }

        static bool ConflictWithAny(Vector2 foot, List<Vector2> others, bool checkpoint)
        {
            foreach (var o in others)
            {
                if (checkpoint)
                {
                    if (SafeZones.ConflictWithCheckpoint(foot, o)) return true;
                }
                else
                {
                    if (SafeZones.ConflictWithSpring(foot, o)) return true;
                }
            }
            return false;
        }

        static bool NearPlaced(Vector2 foot, List<Vector2> placed)
        {
            foreach (var p in placed)
                if (Mathf.Abs(p.x - foot.x) < 1.2f) return true;
            return false;
        }

        static void BuildMechanisms(Transform parent, LevelDef lv)
        {
            // 寮圭哀
            var springXs = SpringXs(lv);
            for (var si = 0; si < springXs.Length; si++)
            {
                if (float.IsNaN(springXs[si]))
                {
                    Debug.LogWarning("[SafeZone] 弹簧 " + lv.springs[si] + " 附近没有平整地面，已跳过");
                    continue;
                }
                {
                    var go = new GameObject("Spring");
                    go.transform.SetParent(parent, false);
                    // 贴合：弹簧精灵（32×20）不透明底边贴住地形顶面；落点已吸附到整格平整的地面
                    go.transform.position = StandCenter("spring_2", OriginX + springXs[si], TerrainTop(lv, springXs[si]));

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = ArtBaker.Load("spring_2");
                    sr.sortingOrder = 4;

                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = new Vector2(0.95f, 0.4f);

                    var sp = go.AddComponent<SpringPad>();
                    sp.power = 26f;
                }
            }

            // 鏈ㄧ
            if (lv.crates != null)
            {
                for (var ci = 0; ci < lv.crates.Length; ci++)
                {
                    var c = lv.crates[ci];
                    // 箱子宽 1.1：底座不能跨台阶（否则一半悬在崖边），也不能压在甲虫出生点上
                    var cx = SnapFlat(lv, c.x, 0.55f, 3f, x => BeetleOverlap(lv, x, 0.55f));
                    if (float.IsNaN(cx))
                    {
                        Debug.LogWarning("[SafeZone] 木箱 " + c + " 附近没有平整地面，已跳过");
                        continue;
                    }
                    var go = new GameObject("Crate");
                    go.transform.SetParent(parent, false);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = ArtBaker.Load("crate");
                    sr.sortingOrder = 4;

                    // 箱子做成 1.6 格高，必须踩上去才能跳到更高的平台
                    const float CrateW = 1.1f;
                    const float CrateH = 1.6f;

                    go.transform.localScale = new Vector3(CrateW, CrateH, 1f);
                    // 贴合：箱子底边落在地表顶面（之前少算了地表 +0.5，整只箱子陷进地里半格）
                    var crateSurface = TerrainTop(lv, cx);
                    go.transform.position = new Vector3(OriginX + cx, crateSurface + CrateH * 0.5f, 0f);

                    var rb = go.AddComponent<Rigidbody2D>();
                    rb.gravityScale = 4f;
                    rb.freezeRotation = true;
                    rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = Vector2.one;

                    var crate = go.AddComponent<Crate>();
                    crate.breakHits = 2;
                }
            }

            // 绉诲姩骞冲彴
            if (lv.movingPlatformA != null && lv.movingTravel != null)
            {
                for (var i = 0; i < lv.movingPlatformA.Length && i < lv.movingTravel.Length; i++)
                {
                    var start = lv.movingPlatformA[i];
                    var travel = lv.movingTravel[i];

                    var go = new GameObject("MovingPlatform");
                    go.transform.SetParent(parent, false);
                    go.transform.position = Cell(start.x, start.y);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = ArtBaker.Load("moving_platform_m");
                    sr.sortingOrder = 3;

                    var rb = go.AddComponent<Rigidbody2D>();
                    rb.bodyType = RigidbodyType2D.Kinematic;
                    rb.interpolation = RigidbodyInterpolation2D.Interpolate;

                    var col = go.AddComponent<BoxCollider2D>();
                    col.size = Vector2.one;

                    var mp = go.AddComponent<MovingPlatform>();
                    mp.travel = travel;
                    mp.speed = 1.8f;
                }
            }

            // ---- 杞戒汉鍙伴樁锛堜細绉诲姩銆佸甫鐜╁杩囧叧锛?
            if (lv.carriers != null)
            {
                foreach (var cd in lv.carriers)
                {
                    if (cd == null || cd.path == null || cd.path.Length == 0) continue;

                    var go = new GameObject("CarrierPlatform");
                    go.transform.SetParent(parent, false);
                    go.transform.position = Cell(cd.start.x, cd.start.y);
                    // 关键：本体保持 1:1 缩放，宽度靠子物体精灵和碰撞体实现，
                    // 避免任何挂载对象继承缩放
                    go.transform.localScale = Vector3.one;

                    var vis = new GameObject("Visual");
                    vis.transform.SetParent(go.transform, false);
                    vis.transform.localScale = new Vector3(1.9f, 1f, 1f);
                    var sr = vis.AddComponent<SpriteRenderer>();
                    sr.sprite = ArtBaker.Load("moving_platform_m");
                    sr.sortingOrder = 3;

                    var rb = go.AddComponent<Rigidbody2D>();
                    rb.bodyType = RigidbodyType2D.Kinematic;
                    rb.interpolation = RigidbodyInterpolation2D.Interpolate;

                    var col = go.AddComponent<BoxCollider2D>();
                    // 贴合：moving_platform_m 的不透明木板只占格子顶部 9px（0.28125 世界单位）。
                    // 碰撞体原来居中 0.45 高，顶面比画出来的板面低 0.275，角色会“陷进木板里”。
                    // 现在把碰撞体对齐到可见木板：底面 +0.21875，顶面 +0.5。
                    col.size = new Vector2(1.9f, 0.28125f);
                    col.offset = new Vector2(0f, 0.359375f);

                    var cp = go.AddComponent<CarrierPlatform>();
                    cp.waypoints = cd.path;
                    cp.speed = cd.speed;
                    cp.stopTime = cd.stopTime;
                    cp.loop = true;
                }
            }

            // ---- 閾佺悆锛堝彲鎺ㄥ姩 / 鍙珯绔?/ 鍙帇姝绘晫浜?/ 鍙Е鍙戝帇鍔涙澘锛?
            if (lv.ironBalls != null)
            {
                foreach (var ib in lv.ironBalls)
                {
                    var go = new GameObject("IronBall");
                    go.transform.SetParent(parent, false);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = ArtBaker.Load("rock_0");
                    sr.sortingOrder = 4;
                    go.transform.localScale = Vector3.one * 1.8f;

                    var rb = go.AddComponent<Rigidbody2D>();
                    rb.mass = 6f;
                    rb.gravityScale = 3.2f;
                    rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
                    rb.interpolation = RigidbodyInterpolation2D.Interpolate;

                    var col = go.AddComponent<CircleCollider2D>();
                    // 贴合：GO 被放大 1.8 倍，collider 半径也会跟着 ×1.8。
                    // 之前写 0.45 实际世界半径 0.81，比贴图半径 0.45 大半圈，铁球落地后悬空 0.36。
                    // 写 0.25 → 世界半径 0.45，与精灵底边一致，落地即贴合。
                    col.radius = 0.25f;

                    go.transform.position = Cell(ib.x, ib.y);

                    go.AddComponent<IronBall>();
                }
            }

            // ---- 压力板
            var spawnedPlates = new List<PressurePlate>();
            if (lv.plates != null)
            {
                for (var pi = 0; pi < lv.plates.Length; pi++)
                {
                    var pl = lv.plates[pi];
                    // 贴合：压力板落在该格地表上（旧数据 pl.y 是过期的绝对高度，会让整块板浮在空中）；
                    // 可见板宽 1.3、触发区宽 1.6，底座不能跨台阶
                    var px = SnapFlat(lv, pl.x, 0.8f, 3f, x => BeetleOverlap(lv, x, 0.8f));
                    if (float.IsNaN(px))
                    {
                        Debug.LogWarning("[SafeZone] 压力板 " + pl + " 附近没有平整地面，已跳过");
                        continue;
                    }
                    var surface = TerrainTop(lv, px);
                    var go = new GameObject("PressurePlate");
                    go.transform.SetParent(parent, false);
                    go.transform.position = new Vector3(OriginX + px, surface, 0f);

                    // 贴图缩放到 1.3×0.55 做成薄板，只作用于视觉子物体，避免把触发器也一起缩放
                    var vis = new GameObject("Visual");
                    vis.transform.SetParent(go.transform, false);
                    vis.transform.localScale = new Vector3(1.3f, 0.55f, 1f);
                    // 板贴图不透明部分在贴图顶部，底部下移 0.1203 后刚好贴住 world surface
                    vis.transform.localPosition = new Vector3(0f, -0.1203125f, 0f);

                    var sr = vis.AddComponent<SpriteRenderer>();
                    sr.sprite = ArtBaker.Load("platform_thin_m");
                    sr.sortingOrder = 3;
                    sr.color = new Color(1f, 0.82f, 0.45f, 1f);

                    // 触发区比可见板略高/略宽，滚过或落上的铁球都能稳定压到
                    var col = go.AddComponent<BoxCollider2D>();
                    col.isTrigger = true;
                    col.size = new Vector2(1.6f, 0.66f);
                    col.offset = new Vector2(0f, 0.31f);

                    var plate = go.AddComponent<PressurePlate>();
                    plate.needsIronBall = true;   // 需要铁球（或重物）压住，玩家自己站上去不算
                    spawnedPlates.Add(plate);
                }
            }

            // ---- 双人合作机关（每关一种：共鸣石台 / 踏板门 / 升降台 / 传送闸 / 同步锁）
            //      旧版 coopPlates（第二关）已由 CoopThemeBuilder 统一接管，这里不再生成。

            // 钥匙
            if (lv.hasKeyDoor)
            {
                var kgo = new GameObject("Key");
                kgo.transform.SetParent(parent, false);
                kgo.transform.position = Cell(lv.keyPos.x, lv.keyPos.y);

                var ksr = kgo.AddComponent<SpriteRenderer>();
                ksr.sprite = ArtBaker.Load("key");
                ksr.sortingOrder = 6;

                var kc = kgo.AddComponent<CircleCollider2D>();
                kc.isTrigger = true;
                kc.radius = 0.5f;

                kgo.AddComponent<KeyItem>();

                // 门
                var dgo = new GameObject("KeyDoor");
                dgo.transform.SetParent(parent, false);
                // 贴合：门精灵 1×1.5，底边贴住该格地表（原来直接放 doorPos.y，L2/L5 悬空、L4 只剩一截露头）
                var doorX = SnapFlat(lv, lv.doorPos.x, 0.5f, 3f, x => BeetleOverlap(lv, x, 0.5f));
                if (float.IsNaN(doorX)) doorX = lv.doorPos.x;
                dgo.transform.position = StandCenter("door_closed", OriginX + doorX, TerrainTop(lv, doorX));

                var dsr = dgo.AddComponent<SpriteRenderer>();
                dsr.sprite = ArtBaker.Load("door_closed");
                dsr.sortingOrder = 5;

                var dcol = dgo.AddComponent<BoxCollider2D>();
                dcol.size = new Vector2(1f, 1.5f);

                var keyDoor = dgo.AddComponent<KeyDoor>();

                // 压力板联动：铁球压住压力板即可开门（与钥匙开门是两条并行解法）
                foreach (var plate in spawnedPlates)
                    if (plate != null) plate.targetDoor = keyDoor;
            }
        }

        // ---------------------------------------------------------- 妫€鏌ョ偣 / 鐏

        static void BuildCheckpoint(Transform parent, Vector3 pos, int idx, bool pre, Transform respawn)
        {
            var go = new GameObject("Checkpoint_" + idx);
            go.transform.SetParent(parent, false);
            // 贴合：灯笼精灵（32×32，透明底边 5px）立在检查点格的地面上
            // pos.y 是格子高度 gh，地表 = gh + 0.5
            var lampKey = pre ? "lantern_1" : "lantern_0";
            // 灯笼贴图 32×32，最底部 5px 透明：不透明底边相对中心 = -0.5 + 5/32 = -0.34375。
            // （不要依赖 GetOpaqueBottomOffset：烘焙后的 PNG 默认不可读，GetPixels 会失败并退回 -0.5，导致灯笼离地 0.156）
            const float lampBottom = -0.5f + 5f / 32f;
            go.transform.position = new Vector3(pos.x, pos.y + 0.5f - lampBottom, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load(lampKey);
            sr.sortingOrder = 4;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.3f, 2f);

            var cp = go.AddComponent<Checkpoint>();
            cp.respawn = respawn;
            cp.index = idx;
            cp.preActivated = pre;

            var cpHalo = go.AddComponent<GlowAura>();
            cpHalo.color = new Color(1f, 0.82f, 0.48f, 0.36f);
            cpHalo.radius = 2.4f;
            cpHalo.sortingOrder = 3;
        }

        static void BuildBeacon(Transform parent, Vector3 pos, Transform goal)
        {
            var go = new GameObject("Beacon");
            go.transform.SetParent(parent, false);
            go.transform.position = pos + new Vector3(0f, 1.0f, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load("beacon_off");
            sr.sortingOrder = 4;

            var col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.2f, 2f);

            var b = go.AddComponent<Beacon>();
            b.goalPoint = goal;

            var halo = go.AddComponent<GlowAura>();
            halo.color = new Color(1f, 0.86f, 0.48f, 0.42f);
            halo.radius = 4.2f;
            halo.sortingOrder = 3;
        }

        // ---------------------------------------------------------- 鐜╁ / 鐩告満 / 绯荤粺

        static HeroController BuildHero(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Hero");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.tag = "Player";

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load(CharacterCatalog.Current.SpritePrefix + "idle_0");
            sr.sortingOrder = 10;

            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 4.4f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var col = go.AddComponent<CapsuleCollider2D>();
            col.size = new Vector2(0.55f, 1.35f);
            col.direction = CapsuleDirection2D.Vertical;

            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.22f;
            trail.startWidth = 0.35f;
            trail.endWidth = 0f;
            trail.material = new Material(Shader.Find("Sprites/Default"));
            trail.startColor = new Color(0.6f, 0.85f, 1f, 0.7f);
            trail.endColor = new Color(0.6f, 0.85f, 1f, 0f);
            trail.enabled = false;

            var hc = go.AddComponent<HeroController>();

            // Animator 状态机（Mecanim）：13 个状态 + 角色 Override，用于决定当前播放的 Sprite 帧
            var anim = go.AddComponent<Animator>();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(
                "Assets/LumenTrail/Resources/Animations/Hero_" + CharacterCatalog.Current.id + ".controller");
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;

            // 提灯少年的 2D 光晕（加色径向衰减，跟随角色）
            var halo = go.AddComponent<GlowAura>();
            halo.color = new Color(1f, 0.85f, 0.48f, 0.34f);
            halo.radius = 3.0f;
            halo.sortingOrder = 9;
            halo.pulseSpeed = 2.0f;

            return hc;
        }

        static void ApplyLevelPalette(Transform terrain, Transform oneWay, Transform deco, int idx)
        {
            var tint = LevelVisuals.TerrainTint(idx);
            foreach (var sr in terrain.GetComponentsInChildren<SpriteRenderer>(true))
                if (sr != null) sr.color = new Color(sr.color.r * tint.r, sr.color.g * tint.g, sr.color.b * tint.b, sr.color.a);
            foreach (var sr in oneWay.GetComponentsInChildren<SpriteRenderer>(true))
                if (sr != null) sr.color = new Color(sr.color.r * tint.r, sr.color.g * tint.g, sr.color.b * tint.b, sr.color.a);
            foreach (var sr in deco.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr == null) continue;
                if (sr.gameObject.name == "Cloud")
                {
                    var c = LevelVisuals.CloudFar(idx);
                    c.a = sr.color.a;
                    sr.color = c;
                }
                else
                {
                    sr.color = new Color(sr.color.r * tint.r, sr.color.g * tint.g, sr.color.b * tint.b, sr.color.a);
                }
            }
        }

        static void BuildCamera(Transform parent, Vector3 start, LevelDef lv, Transform hero, int idx)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(start.x + 2f, start.y + 2.4f, -10f);

            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 7.5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = LevelVisuals.CameraBg(idx);
            cam.nearClipPlane = -30f;
            cam.farClipPlane = 30f;

            go.AddComponent<AudioListener>();
            var backdrop = go.AddComponent<StarfieldBackdrop>();
            backdrop.levelIndex = idx;
            var parallax = go.AddComponent<ParallaxBackground>();
            parallax.levelIndex = idx;

            // ---- Cinemachine：Main Camera 只留一个 Brain，实际镜头由 Virtual Camera 驱动
            var brain = go.AddComponent<CinemachineBrain>();
            brain.m_UpdateMethod = CinemachineBrain.UpdateMethod.LateUpdate;
            brain.m_BlendUpdateMethod = CinemachineBrain.BrainUpdateMethod.LateUpdate;
            brain.m_DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Style.Cut, 0f);
            brain.m_ShowDebugText = false;

            // ---- Built-in 后处理：Bloom 泛光 + Vignette 暗角 + ColorGrading 色调映射
            PostFxSetup.AttachToCamera(go, PostFxSetup.EnsureProfile());

            var vcamGo = new GameObject("CM Virtual Camera");
            vcamGo.transform.SetParent(parent, false);
            vcamGo.transform.position = new Vector3(start.x + 2f, start.y + 2.4f, 0f);

            var vcam = vcamGo.AddComponent<CinemachineVirtualCamera>();
            vcam.Follow = hero;
            vcam.m_Priority = 10;
            vcam.m_Lens.Orthographic = true;
            vcam.m_Lens.OrthographicSize = 7.5f;
            vcam.m_Lens.NearClipPlane = -30f;
            vcam.m_Lens.FarClipPlane = 30f;

            // Body：FramingTransposer（对应原 CameraRig 的 offset / lookahead / 阻尼 / 垂直死区）
            var ft = vcam.AddCinemachineComponent<CinemachineFramingTransposer>();
            ft.m_TrackedObjectOffset = new Vector3(2f, 2.4f, 0f);   // 原 offset = (2, 2.4)
            ft.m_LookaheadTime = 0.25f;                              // 原 lookAhead 2.2 / 速度 9 ≈ 0.24s
            ft.m_LookaheadSmoothing = 5f;                            // 原 lookSmooth = 3 的手感近似
            ft.m_LookaheadIgnoreY = true;
            ft.m_XDamping = 0.16f;                                   // 原 smooth = 7 的指数平滑近似
            ft.m_YDamping = 0.24f;
            ft.m_ZDamping = 0f;
            ft.m_ScreenX = 0.5f;
            ft.m_ScreenY = 0.5f;
            ft.m_CameraDistance = 10f;                               // 相机 z = -10
            ft.m_DeadZoneWidth = 0f;                                 // 水平无死区
            ft.m_DeadZoneHeight = 0.1067f;                           // 15 世界单位 ×0.1067 ≈ 原 verticalDeadZone 1.6
            ft.m_SoftZoneWidth = 0.8f;
            ft.m_SoftZoneHeight = 0.8f;
            ft.m_CenterOnActivate = true;

            // 边界：用 CinemachineExtension 复刻原 CameraRig 的 min/max（Body 后、Noise 前钳制）
            var bounds = vcamGo.AddComponent<CinemachineCameraBounds>();
            bounds.minX = OriginX + lv.camMinX;
            bounds.maxX = OriginX + lv.camMaxX;
            bounds.minY = lv.camMinY;
            bounds.maxY = lv.camMaxY;

            // 震屏：Cinemachine Noise 阶段（替代直接改 transform 的旧 CameraShake）
            var noise = vcam.AddCinemachineComponent<CinemachineBasicMultiChannelPerlin>();
            noise.m_NoiseProfile = AssetDatabase.LoadAssetAtPath<NoiseSettings>(CinematicSetup.NoisePath);
            noise.m_AmplitudeGain = 0f;    // 平时不抖，CameraShake.Shake 时临时拉高
            noise.m_FrequencyGain = 1f;

            var shake = go.AddComponent<CameraShake>();
            shake.noise = noise;
        }

        static void BuildSystems(Transform parent, HeroController hero, Transform respawn,
            int idx, LevelDef lv, Transform collectibles)
        {
            // UGUI 需要?EventSystem 才能响应点击
            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            var go = new GameObject("Systems");
            go.transform.SetParent(parent, false);

            var gm = go.AddComponent<GameManager>();
            gm.hero = hero;
            gm.defaultRespawn = respawn;
            gm.levelIndex = idx;
            gm.levelName = lv.displayName;
            gm.unlockCharacter = lv.unlockCharacter;   // 修复：之前没赋给 GameManager，通关解锁新角色的提示永远不出现
            gm.totalWicks = lv.wicks != null ? lv.wicks.Length : 3;
            gm.DustTotal = lv.dust != null ? lv.dust.Length : 0;

            go.AddComponent<ParticleFx>();
        }

        static void AddBuild(string path, bool first)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in list) if (s.path == path) return;
            if (first) list.Insert(0, new EditorBuildSettingsScene(path, true));
            else list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ---------------------------------------------------------- 涓昏彍鍗?
        [MenuItem("Tools/LumenTrail/生成主菜单")]
        public static void BuildMenu()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            go.transform.position = new Vector3(0f, 0f, -10f);

            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 6f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.12f);
            go.AddComponent<AudioListener>();
            go.AddComponent<StarfieldBackdrop>();

            var m = new GameObject("MainMenu");
            m.AddComponent<MainMenu>();

            // UGUI 鐐瑰嚮蹇呴渶
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");

            // 涓昏彍鍗曞繀椤荤疆椤?
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == "Assets/Scenes/MainMenu.unity");
            list.Insert(0, new EditorBuildSettingsScene("Assets/Scenes/MainMenu.unity", true));
            EditorBuildSettings.scenes = list.ToArray();

            Debug.Log("[LumenTrail] 涓昏彍鍗曞凡鐢熸垚");
        }
    }
}
