using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 无尽星轨 · 地铁跑酷式 2D 自动跑酷：
    /// 自动向右奔跑、越跑越快；与五关同一套像素世界：草皮泥土地块、可跳上去的木块平台、树丛云朵、地刺/荆棘丛/低拱土崖/叠木箱。
    /// 只能用原游戏按键跳、滑铲、下蹲、冲刺；四颗心（付费角色4，其余3），撞一次扣1心并短暂无敌，
    /// 直到生命归零才结束。拾取光屑(+10分)与光点(+50分)，积分=距离+光屑×10+光点×50。
    /// 成绩提交到同一个 LumenTrailPayServer 的全服排行榜（服务端持久化、服务端算分、每人保留最高分）。
    /// </summary>
    public class EndlessRunner : MonoBehaviour
    {
        public const string SceneName = "LumenTrail_Endless";
        public const int DustScore = 10;
        public const int LightPointScore = 50;
        const string BestScoreKey = "Endless.BestScore";
        const string BestDistanceKey = "Endless.BestDistance";

        enum ObstacleKind { Spikes, Thorns, LowTunnel, Crates, Beetle, Moth }
        enum PickupKind { Dust, LightPoint }

        class Obstacle
        {
            public ObstacleKind kind; public Rect rect; public GameObject go; public float x; public bool gone;
            public float homeX, baseY, phase, w, h; public Sprite[] anim; public SpriteRenderer view;
        }

        class Pickup
        {
            public PickupKind kind; public GameObject go; public Vector3 home; public float phase; public float x; public bool taken; public bool missed; public SpriteRenderer sr; public SpriteRenderer glow; public FloorChunk chunk;
        }

        class FloorChunk
        {
            public GameObject go; public float endX; public int pickupTotal; public int pickupTaken; public int pickupMissed; public bool rewarded;
        }

        HeroController hero;
        Rigidbody2D heroBody;
        CapsuleCollider2D heroCol;
        SpriteRenderer heroSr;
        Camera cam;
        Sprite whiteSprite;
        Sprite dustSprite;
        Sprite lightSprite;
        Sprite sparkleSprite;
        Sprite[] dustFrames = new Sprite[3];
        Sprite[] lightFrames = new Sprite[3];
        Sprite halo32Sprite, halo64Sprite;
        const float DustPickupScale = 0.86f;
        const float LightPickupScale = 0.94f;
        // 长跑提速更克制：1800m 才到满速，最高约为起速的1.42倍（原2.18倍太难在高速中全收集）。
        const float MaxRunBonus = 0.42f;
        const float SpeedRampDistance = 1800f;
        Texture2D whiteTex;
        Transform starRoot;

        readonly List<FloorChunk> chunks = new List<FloorChunk>();
        readonly List<Obstacle> obstacles = new List<Obstacle>();
        readonly List<Pickup> pickups = new List<Pickup>();
        readonly List<Transform> stars = new List<Transform>();
        readonly List<float> starSpeeds = new List<float>();
        readonly List<Transform> clouds = new List<Transform>();
        readonly List<float> cloudSpeeds = new List<float>();
        readonly List<Transform> farForest = new List<Transform>();
        readonly List<float> farForestSpeeds = new List<float>();
        readonly List<Transform> motes = new List<Transform>();
        readonly List<Vector3> moteHome = new List<Vector3>();
        readonly List<float> motePhases = new List<float>();

        System.Random rng;
        float cursorX = 14f;
        int chunkIndex;
        int pendingKind = -1;
        int missedDust, missedLight, perfectChunks;
        int slainCount;
        bool hintBeetle, hintMoth;
        FloorChunk spawningChunk;
        CharacterGuideHud charGuide;
        // 仅测试/自动演示用：外部可指定下一段类型（-2 自动；0 地面收集、1 木板平台、2 地刺、3 荆棘丛需滑铲、4 低拱土崖需蹲行/滑铲、5 叠木箱需冲刺、6 苔甲虫、7 雾灯蛾）
        [NonSerialized] public int debugNextPattern = -2;

        bool running, paused, gameOver, boardHeldRun;
        float countdown;
        float invulnUntil;
        float flashUntil;
        float toastUntil;
        float distance, maxDistance;
        float runSpeed = 1f;
        float bgTime;
        int maxHearts, hearts, dust, lightPoints, hitCount, brokenCount, obstaclesSpawned;
        int best;
        int serverRank = -1, serverTotal;
        string user = "";

        Canvas canvas;
        RectTransform rootRt;
        Text scoreLabel, distanceLabel, dustLabel, lightLabel, speedLabel, bestLabel, heartLabel;
        Image speedFill, speedBarFill;
        string statusDefault = "";
        Text countdownLabel, countdownTip, toastLabel;
        Text rankInlineLabel;
        RectTransform toastBgRt;
        readonly List<Image> heartIcons = new List<Image>();
        RectTransform countdownBox, pauseOverlay, gameOverOverlay, boardOverlay;
        Text gameOverTitle, gameOverScore, gameOverStats, gameOverBest, gameOverRank;
        Text boardStatus, boardMyRank;
        readonly Text[] boardRanks = new Text[10];
        readonly Text[] boardUsers = new Text[10];
        readonly Text[] boardScores = new Text[10];
        readonly Text[] boardDetails = new Text[10];
        readonly bool[] boardRowAssigned = new bool[10];

        public int Hearts { get { return hearts; } }
        public int MaxHearts { get { return maxHearts; } }
        public int Dust { get { return dust; } }
        public int LightPoints { get { return lightPoints; } }
        public int Score { get { return CurrentScore(); } }
        public int Best { get { return best; } }
        public int TotalHits { get { return hitCount; } }
        public int BrokenCount { get { return brokenCount; } }
        public int ObstaclesSpawned { get { return obstaclesSpawned; } }
        public float Distance { get { return distance; } }
        public bool IsRunning { get { return running && !paused && !gameOver; } }
        public bool IsGameOver { get { return gameOver; } }
        public int ServerRank { get { return serverRank; } }
        public int ServerTotal { get { return serverTotal; } }
        public int ObstaclesAlive { get { return obstacles.Count; } }
        public int PickupsAlive { get { return pickups.Count; } }
        public int ChunkCount { get { return chunks.Count; } }
        public HUDTuning HUD = new HUDTuning();
        [NonSerialized] public float debugSpeedBoost;

        public class HUDTuning { public float autoStartDelay = 2.3f; }

        int CurrentScore()
        {
            return Mathf.FloorToInt(maxDistance) + dust * DustScore + lightPoints * LightPointScore;
        }

        void Awake()
        {
            rng = new System.Random(unchecked(Environment.TickCount * 397 ^ 0x51A7));
            Application.targetFrameRate = 60;
            Time.timeScale = 1f;
        }

        void Start()
        {
            BuildSprites();
            BuildCamera();
            BuildBackdrop();
            CreateFloor(-12f, 14f);
            SpawnHero();
            BuildUi();
            StartFresh();
        }

        void OnDestroy() { Time.timeScale = 1f; }

        // ============================================================ 世界/角色搭建
        void BuildSprites()
        {
            whiteTex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            whiteTex.SetPixel(0, 0, Color.white); whiteTex.Apply();
            whiteTex.wrapMode = TextureWrapMode.Clamp; whiteTex.filterMode = FilterMode.Bilinear;
            whiteSprite = Sprite.Create(whiteTex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
            whiteSprite.name = "EndlessWhitePixel";
            sparkleSprite = Art.Get("sparkle");
            for (var i = 0; i < 3; i++) { dustFrames[i] = Art.Get("endless_dust_" + i); lightFrames[i] = Art.Get("endless_light_" + i); }
            if (dustFrames[0] == null) { dustFrames[0] = dustFrames[1] = dustFrames[2] = Art.Get("dust_0"); }
            if (lightFrames[0] == null) { lightFrames[0] = lightFrames[1] = lightFrames[2] = Art.Get("dust_1"); if (lightFrames[0] == null) lightFrames[0] = lightFrames[1] = lightFrames[2] = sparkleSprite; }
            dustSprite = dustFrames[0]; lightSprite = lightFrames[0];
            halo32Sprite = Art.Get("endless_halo_32"); halo64Sprite = Art.Get("endless_halo_64");
        }

        void BuildCamera()
        {
            var cg = new GameObject("EndlessCamera");
            cam = cg.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 6.7f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            // 与五关夜空同族：深靛蓝底（不是纯黑霓虹）。
            cam.backgroundColor = new Color(0.048f, 0.060f, 0.165f, 1f);
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 100f;
            cg.transform.position = new Vector3(5.2f, 2.9f, -10f);
            cg.AddComponent<AudioListener>();
            cg.tag = "MainCamera";
            EnsureAudio();
        }

        void EnsureAudio()
        {
            var audio = new GameObject("EndlessAudio");
            var src = audio.AddComponent<AudioSource>();
            src.playOnAwake = false;
            Sound.Init(src);
            var bgm = audio.AddComponent<AudioSource>();
            bgm.playOnAwake = false; bgm.loop = true; bgm.volume = 0.22f;
            bgm.clip = Sound.LoadBgm(0);
            if (bgm.clip != null) bgm.Play();
        }

        SpriteRenderer RectVisual(Transform parent, string label, float x, float y, float w, float h, Color color, int order, float rot = 0f)
        {
            var go = new GameObject(label);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rot);
            go.transform.localScale = new Vector3(w, h, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = whiteSprite; sr.color = color; sr.sortingOrder = order;
            return sr;
        }

        void BuildBackdrop()
        {
            starRoot = new GameObject("EndlessStarfield").transform;
            starRoot.SetParent(cam.transform, false);
            var palette = new[] {
                new Color(0.86f, 0.92f, 1f, 0.68f), new Color(1f, 0.90f, 0.68f, 0.58f),
                new Color(0.76f, 0.86f, 1f, 0.58f), new Color(0.85f, 0.92f, 1f, 0.50f)
            };
            for (var i = 0; i < 72; i++)
            {
                var go = new GameObject("Star"); go.transform.SetParent(starRoot, false);
                float x = UnityEngine.Random.Range(-16f, 16f), y = UnityEngine.Random.Range(-7f, 8f);
                float size = i % 11 == 0 ? UnityEngine.Random.Range(0.11f, 0.19f) : UnityEngine.Random.Range(0.035f, 0.085f);
                go.transform.localPosition = new Vector3(x, y, 10f);
                go.transform.localScale = i % 13 == 0 ? new Vector3(size * 2.6f, size * 0.7f, 1f) : new Vector3(size, size, 1f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = whiteSprite; sr.color = palette[i % palette.Length]; sr.sortingOrder = -900;
                stars.Add(go.transform); starSpeeds.Add(UnityEngine.Random.Range(0.10f, 0.42f));
            }
            // 五关同款像素云：三层大小不一的蓝云铺满夜空，缓慢漂移；纯背景装饰，不参与碰撞/判定。
            var cloudKeys = new[] { "cloud_0", "cloud_1" };
            for (var i = 0; i < 15; i++)
            {
                var sprite = Art.Get(cloudKeys[i % cloudKeys.Length]);
                if (sprite == null) continue;
                var go = new GameObject("EndlessCloud"); go.transform.SetParent(starRoot, false);
                go.transform.localPosition = new Vector3(-21f + i * 3.1f + UnityEngine.Random.Range(-0.8f, 0.8f), UnityEngine.Random.Range(-1.0f, 6.2f), 10f);
                float sc = UnityEngine.Random.Range(1.15f, 3.15f);
                go.transform.localScale = new Vector3(sc, sc, 1f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sortingOrder = -890;
                sr.color = new Color(0.56f, 0.68f, 0.96f, UnityEngine.Random.Range(0.20f, 0.44f));
                clouds.Add(go.transform); cloudSpeeds.Add(UnityEngine.Random.Range(0.12f, 0.42f));
            }
            // 远景雾林：淡蓝色的大树剪影贴着地平线，和漂云/星星一起构成有纵深的三层夜空背景。
            for (var i = 0; i < 13; i++)
            {
                var sprite = Art.Get(i % 2 == 0 ? "tree_0" : "tree_1");
                if (sprite == null) continue;
                var go = new GameObject("FarForestSilhouette"); go.transform.SetParent(starRoot, false);
                float sc = UnityEngine.Random.Range(1.35f, 2.35f);
                go.transform.localPosition = new Vector3(-22f + i * 3.5f + UnityEngine.Random.Range(-0.8f, 0.8f), -2.92f + 1.25f * sc, 10f);
                go.transform.localScale = new Vector3(sc, sc, 1f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sprite;
                sr.color = new Color(0.22f, 0.34f, 0.52f, UnityEngine.Random.Range(0.38f, 0.60f));
                sr.sortingOrder = -885;
                farForest.Add(go.transform); farForestSpeeds.Add(UnityEngine.Random.Range(0.12f, 0.27f));
            }
        }

        void SpawnHero()
        {
            var def = CharacterCatalog.SafeCurrent;
            var go = new GameObject("EndlessHero");
            go.transform.position = new Vector3(0f, 1.05f, 0f);
            heroSr = go.AddComponent<SpriteRenderer>(); heroSr.sortingOrder = 4;
            go.AddComponent<Animator>();
            heroBody = go.AddComponent<Rigidbody2D>();
            heroBody.gravityScale = 4.4f; heroBody.freezeRotation = true; heroBody.interpolation = RigidbodyInterpolation2D.Interpolate;
            heroBody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            heroCol = go.AddComponent<CapsuleCollider2D>();
            heroCol.direction = CapsuleDirection2D.Vertical; heroCol.size = new Vector2(0.55f, 1.35f); heroCol.offset = Vector2.zero;
            hero = go.AddComponent<HeroController>();
            hero.ApplyCharacter(def);
            hero.Sim.enabled = true; hero.Sim.ClearPressed(); hero.Sim.move = 0f;
        }

        void CreateFloor(float start, float end)
        {
            var len = Mathf.Max(1f, end - start);
            var mid = (start + end) * 0.5f;
            var root = new GameObject("EndlessGround_" + start.ToString("0") + "_" + end.ToString("0"));
            root.transform.position = new Vector3(mid, 0f, -1f);
            var bc = root.AddComponent<BoxCollider2D>();
            bc.size = new Vector2(len + 0.04f, 1f); bc.offset = new Vector2(0f, -0.5f);
            // 五关同款 32×32 地面像素块：草皮顶块交替 + 下方4行泥土填充块（可见底约-3.75格）。
            var topKeys = new[] { "ground_top", "ground_top_b" };
            var fillKeys = new[] { "ground_fill", "ground_fill_b" };
            for (var col = Mathf.FloorToInt(start); col < Mathf.CeilToInt(end); col++)
            {
                for (var row = 0; row < 4; row++)
                {
                    var s = Art.Get(row == 0 ? topKeys[(col & 1)] : fillKeys[((col + row) & 1)]);
                    if (s == null) { if (row == 0) RectVisual(root.transform, "GroundFallback", col + 0.5f - mid, -0.5f, 1f, 1f, new Color(0.18f, 0.30f, 0.20f, 1f), -10); continue; }
                    var tile = new GameObject("Tile_" + col + "_" + row); tile.transform.SetParent(root.transform, false);
                    tile.transform.localPosition = new Vector3(col + 0.5f - mid, -row - 0.5f, 0.1f);
                    var sr = tile.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingOrder = -10;
                }
            }
            // 底部土层补一条暗色兜底，摄像机最下沿不留穿帮空洞。
            if (root != null) RectVisual(root.transform, "EarthDeep", 0f, -4.25f, len, 0.6f, new Color(0.075f, 0.052f, 0.095f, 1f), -11);
            var chunk = new FloorChunk { go = root, endX = end };
            chunks.Add(chunk);
        }

        /// <summary>五关同款木块平台（platform_l/m/r）：由实心 1×1 木块拼成，可从下方跑过，提前起跳即可落到木板上捡光点。</summary>
        void CreateWoodPlatform(Transform chunkRoot, float chunkMid, int startCol, int width, float topY, bool solid = true, float visualAlpha = 1f)
        {
            var root = new GameObject("WoodPlatform_" + startCol + "_" + width);
            root.transform.SetParent(chunkRoot, false);
            root.transform.localPosition = new Vector3(startCol + width * 0.5f - chunkMid, topY - 0.5f, 0f);
            if (solid) { var bc = root.AddComponent<BoxCollider2D>(); bc.size = new Vector2(width, 1f); bc.offset = Vector2.zero; }
            for (var i = 0; i < width; i++)
            {
                var key = i == 0 ? "platform_l" : i == width - 1 ? "platform_r" : "platform_m";
                var s = Art.Get(key);
                var tile = new GameObject(key + "_" + i); tile.transform.SetParent(root.transform, false);
                tile.transform.localPosition = new Vector3(-width * 0.5f + i + 0.5f, 0f, 0.1f);
                var sr = tile.AddComponent<SpriteRenderer>();
                if (s != null) sr.sprite = s;
                else { sr.sprite = whiteSprite; sr.color = new Color(0.46f, 0.30f, 0.20f, 1f); sr.transform.localScale = new Vector3(0.98f, 0.98f, 1f); }
                sr.sortingOrder = solid ? -4 : -6;
                if (visualAlpha < 0.999f) sr.color = new Color(0.78f, 0.84f, 1f, visualAlpha);
            }
            // 木台左端挂一盏暖色像素灯（五关同款 lantern），只作装饰，不参与碰撞。
            var lamp = Art.Get("lantern_" + Mathf.Abs(startCol + width) % 3);
            if (lamp != null)
            {
                var lgo = new GameObject("PlatformLantern"); lgo.transform.SetParent(root.transform, false);
                lgo.transform.localPosition = new Vector3(-width * 0.5f + 0.32f, 0.80f, 0.1f); lgo.transform.localScale = Vector3.one * 0.62f;
                var lsr = lgo.AddComponent<SpriteRenderer>(); lsr.sprite = lamp; lsr.color = new Color(1f, 0.92f, 0.72f, 0.96f * visualAlpha); lsr.sortingOrder = solid ? 2 : -2;
                if (sparkleSprite != null)
                {
                    var glow = new GameObject("LanternGlow"); glow.transform.SetParent(lgo.transform, false); glow.transform.localPosition = new Vector3(0f, 0f, 0.02f); glow.transform.localScale = Vector3.one * 2.3f;
                    var gsr = glow.AddComponent<SpriteRenderer>(); gsr.sprite = sparkleSprite; gsr.color = new Color(1f, 0.78f, 0.38f, 0.25f); gsr.sortingOrder = 1;
                }
            }
        }

        void AddDecorSprite(Transform chunkRoot, float chunkMid, string key, float worldColX, float y, int order, Color? tint = null, float scale = 1f, bool flip = false)
        {
            var s = Art.Get(key); if (s == null) return;
            var go = new GameObject("Decor_" + key); go.transform.SetParent(chunkRoot, false);
            go.transform.localPosition = new Vector3(worldColX - chunkMid, y, 0.15f);
            go.transform.localScale = new Vector3(scale * (flip ? -1f : 1f), scale, 1f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.color = tint ?? Color.white; sr.sortingOrder = order;
        }

        void AddGlowSpot(Transform parent, Vector3 localPos, Color color, float scale, int order)
        {
            if (sparkleSprite == null) return;
            var go = new GameObject("Glow"); go.transform.SetParent(parent, false); go.transform.localPosition = localPos; go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sparkleSprite; sr.color = color; sr.sortingOrder = order;
        }

        void AddLanternDecor(Transform root, float mid, float worldX, float y = 0.58f, float scale = 0.86f)
        {
            var s = Art.Get("lantern_" + ((int)Mathf.Round(worldX)) % 3);
            if (s == null) return;
            var go = new GameObject("Decor_Lantern"); go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(worldX - mid, y, 0.17f); go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.color = new Color(1f, 0.93f, 0.76f, 0.96f); sr.sortingOrder = -5;
            AddGlowSpot(go.transform, new Vector3(0f, 0f, 0.03f), new Color(1f, 0.78f, 0.38f, 0.20f), 2.6f, -6);
        }

        void AddStoneBlock(Transform root, float mid, int col, int row, Color tint)
        {
            var s = Art.Get(((col + row) & 1) == 0 ? "stone" : "stone_b");
            if (s == null) return;
            var go = new GameObject("RuinBlock"); go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(col + 0.5f - mid, row + 0.5f, 0.12f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.color = tint; sr.sortingOrder = -9;
        }

        /// <summary>远景石质遗迹（纯装饰、排序在树与玩法元素之后）：每段不同——残拱/断塔/断柱，让中景不再是空夜空。</summary>
        void BuildRuinDecor(Transform root, float mid, int start, int len, int variant)
        {
            var tint = new Color(0.43f, 0.55f, 0.82f, 0.62f);
            if (variant % 3 == 0)
            {
                int bx = start + len - 16;
                for (var r = 0; r < 3; r++) { AddStoneBlock(root, mid, bx, r, tint); AddStoneBlock(root, mid, bx + 4, r, tint); }
                for (var c = 0; c <= 3; c++) AddStoneBlock(root, mid, bx + c, 3, tint);
                AddStoneBlock(root, mid, bx, 4, tint);
                AddStoneBlock(root, mid, bx + 1, 4, tint);
                AddDecorSprite(root, mid, "grass", bx + 5f, 0.16f, -6, new Color(0.76f, 1f, 0.86f, 0.96f));
                AddLanternDecor(root, mid, bx + 2.1f, 0.55f, 0.75f);
            }
            else if (variant % 3 == 1)
            {
                int bx = start + 3;
                int[] heights = { 5, 4, 3 };
                for (var c = 0; c < 3; c++) for (var r = 0; r < heights[c]; r++) AddStoneBlock(root, mid, bx + c, r, tint);
                AddStoneBlock(root, mid, bx + 3, 0, tint);
                AddDecorSprite(root, mid, "bush", bx + 4.0f, 0.31f, -7);
                AddDecorSprite(root, mid, "glowflower", bx + 2.5f, 0.34f, -6, new Color(0.62f, 1f, 0.92f, 1f));
            }
            else
            {
                int bx = start + len - 11;
                for (var r = 0; r < 4; r++) AddStoneBlock(root, mid, bx, r, tint);
                for (var r = 0; r < 2; r++) AddStoneBlock(root, mid, bx + 3, r, tint);
                AddStoneBlock(root, mid, bx + 1, 3, tint);
                AddStoneBlock(root, mid, bx + 2, 3, tint);
                AddDecorSprite(root, mid, "grass", bx + 4f, 0.16f, -6, new Color(0.76f, 1f, 0.86f, 0.96f));
            }
        }

        void AddMote(Transform root, float mid, float worldX, float y, Color color, float scale)
        {
            if (sparkleSprite == null) return;
            var go = new GameObject("Firefly"); go.transform.SetParent(root, false);
            var home = new Vector3(worldX - mid, y, 0.18f); go.transform.localPosition = home;
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sparkleSprite; sr.color = color; sr.sortingOrder = -4;
            motes.Add(go.transform); moteHome.Add(home); motePhases.Add((float)rng.NextDouble() * 6.28f);
        }

        /// <summary>每段都铺满可读的中景：雾林、远景遗迹、三层树/灌木、花草蘑菇石灯、12只明暗萤火，关卡画面不再只有一块板。</summary>
        void DecorateChunk(Transform root, float mid, int start, int len)
        {
            int variant = chunkIndex;
            BuildRuinDecor(root, mid, start, len, variant);
            // 三层前后错落的树：近树清晰，后层树稍小偏蓝，形成雾林纵深。
            AddDecorSprite(root, mid, variant % 3 == 1 ? "tree_1" : "tree_0", start + 2.2f, 1.25f, -7, null, 1.0f, variant % 2 == 1);
            AddDecorSprite(root, mid, variant % 3 == 0 ? "tree_1" : "tree_0", start + len * 0.40f, 1.12f, -8, new Color(0.72f, 0.84f, 0.96f, 0.96f), 0.87f, variant % 2 == 0);
            AddDecorSprite(root, mid, variant % 3 == 2 ? "tree_0" : "tree_1", start + len - 2.4f, 1.25f, -7, null, 0.94f, variant % 2 == 1);
            // 连续花草带 + 偶尔的路牌/石灯；全部在玩法元素后面，不挡金币、障碍和角色。
            var gardenKeys = new[] { "bush", "glowflower", "grass", "mushroom", "bush", "rock_0", "grass", "glowflower", "sign", "bush", "rock_1", "mushroom" };
            for (var i = 0; i < 12; i++)
            {
                float x = start + 1.1f + i * (len - 2.2f) / 11f;
                string key = gardenKeys[(variant * 5 + i * 7) % gardenKeys.Length];
                Color? tint = null; float y = 0.31f, sc = 0.90f;
                if (key == "grass") { y = 0.16f; sc = 0.9f + ((variant + i) % 3) * 0.10f; tint = new Color(0.78f, 1f, 0.84f, 0.97f); }
                else if (key == "glowflower") { y = 0.34f; tint = new Color(0.62f, 1f, 0.92f, 1f); }
                else if (key == "sign") { y = 0.50f; }
                else if (key == "rock_0" || key == "rock_1") { y = 0.25f; sc = 1.05f; }
                else if (key == "mushroom") { sc = 0.95f; }
                else { sc = 0.86f + ((i + variant) % 3) * 0.08f; }
                AddDecorSprite(root, mid, key, x, y, key == "bush" ? -7 : -6, tint, sc, ((i + variant) % 2) == 1);
            }
            AddLanternDecor(root, mid, start + 6.6f, 0.57f, 0.80f);
            AddLanternDecor(root, mid, start + len - 6.4f, 0.57f, 0.78f);
            // 暖金与青绿萤火，填亮空中留白并有轻微呼吸漂浮。
            for (var i = 0; i < 12; i++)
            {
                float mx = start + 0.8f + (float)rng.NextDouble() * (len - 1.6f);
                float my = 1.0f + (float)rng.NextDouble() * 4.7f;
                bool warm = i % 3 != 1;
                var col = warm ? new Color(1f, 0.86f, 0.52f, 0.30f + (float)rng.NextDouble() * 0.25f) : new Color(0.55f, 1f, 0.88f, 0.22f + (float)rng.NextDouble() * 0.22f);
                AddMote(root, mid, mx, my, col, 0.16f + (float)rng.NextDouble() * 0.23f);
            }
        }

        // ============================================================ 关卡生成（连续轨道，不再有坠落；靠障碍和提速形成难度）
        void SpawnChunk()
        {
            var diff = Mathf.Clamp01(distance / 1500f);
            // 更紧凑的节拍：段落从27~22格收紧到25~20格，主机关也提前到段首+7格，不再先跑一大段空地才看到挑战。
            var len = Mathf.RoundToInt(Mathf.Lerp(25f, 20f, diff)) + rng.Next(0, 3);
            int start = Mathf.RoundToInt(cursorX), end = start + len;
            CreateFloor(start, end);
            var root = chunks[chunks.Count - 1].go.transform;
            var mid = (start + end) * 0.5f;
            // 每段铺满雾林/遗迹/树丛/花草/石灯/萤火；全部是装饰层，不参与碰撞/判定。
            DecorateChunk(root, mid, start, len);
            var center = start + 7f;
            int kind;
            if (chunkIndex == 0) kind = 0;
            else if (debugNextPattern >= 0) { kind = debugNextPattern; debugNextPattern = -2; }
            else if (chunkIndex == 1) kind = 1;
            else if (chunkIndex == 2) kind = 2;
            else if (chunkIndex == 3) kind = 3;
            else if (chunkIndex == 4) kind = 4;
            else if (chunkIndex == 5) kind = 5;
            else if (chunkIndex == 6) kind = 6; // 固定让玩家尽早遇到第一只苔甲虫
            else if (chunkIndex == 7) kind = 7; // 再学会低身躲雾灯蛾
            else if (pendingKind >= 0) { kind = pendingKind; pendingKind = -1; }
            else
            {
                // 权重：木板平台/地刺/荆棘/低拱/木箱/苔甲虫/雾灯蛾混合；攻击机关占比提高，六种解法轮换。不连续同种。
                var r = rng.Next(0, 100);
                if (r < 4) kind = 0; else if (r < 16) kind = 1; else if (r < 30) kind = 2; else if (r < 44) kind = 3;
                else if (r < 57) kind = 4; else if (r < 68) kind = 5; else if (r < 84) kind = 6; else kind = 7;
                if (kind >= 2 && kind == lastPattern) kind = kind == 7 ? 2 : kind + 1;
            }
            spawningChunk = chunks[chunks.Count - 1];
            SpawnPattern(kind, start, len, center);
            spawningChunk = null;
            lastPattern = kind;
            chunkIndex++; cursorX = end;
        }
        int lastPattern = -1;

        void AddDust(float x, float y) { SpawnPickup(PickupKind.Dust, x, y); }
        void AddLightPoint(float x, float y) { SpawnPickup(PickupKind.LightPoint, x, y); }

        void SpawnPickup(PickupKind kind, float x, float y)
        {
            var isDust = kind == PickupKind.Dust;
            var go = new GameObject(isDust ? "EndlessDustShard" : "EndlessLightCore");
            go.transform.position = new Vector3(x, y, 0f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = isDust ? dustFrames[0] : lightFrames[0];
            if (sr.sprite == null) sr.sprite = whiteSprite;
            sr.sortingOrder = 2; sr.color = Color.white; // 新像素画自带暖金/青蓝配色，不再用整张贴图染色。
            go.transform.localScale = Vector3.one * (isDust ? DustPickupScale : LightPickupScale);
            // 柔光用径向alpha的独立光晕贴图，按尘/点分别染色；它负责发光感，不再用生硬的X形大星芒。
            var haloSp = isDust ? halo32Sprite : halo64Sprite;
            SpriteRenderer glowSr = null;
            if (haloSp != null)
            {
                var halo = new GameObject("PickupGlow"); halo.transform.SetParent(go.transform, false);
                halo.transform.localPosition = new Vector3(0f, 0f, 0.03f);
                halo.transform.localScale = Vector3.one * (isDust ? 0.90f : 1.34f);
                glowSr = halo.AddComponent<SpriteRenderer>(); glowSr.sprite = haloSp; glowSr.sortingOrder = 0;
                bool themedHalo = HotUpdateRuntime.GetSprite(isDust ? "endless_halo_32" : "endless_halo_64") != null;
                glowSr.color = themedHalo ? new Color(1f, 1f, 1f, isDust ? 0.64f : 0.86f)
                    : (isDust ? new Color(1f, 0.72f, 0.28f, 0.36f) : new Color(1f, 0.78f, 0.38f, 0.64f));
            }
            var pc = new Pickup { kind = kind, go = go, home = new Vector3(x, y, 0f), phase = x * 0.31f, x = x, sr = sr, glow = glowSr, chunk = spawningChunk };
            if (spawningChunk != null) spawningChunk.pickupTotal++;
            pickups.Add(pc);
        }

        void AddObstacle(ObstacleKind kind, float x)
        {
            var root = new GameObject("Obstacle_" + kind);
            root.transform.position = new Vector3(x, 0f, 0f);
            Rect r;
            if (kind == ObstacleKind.Spikes)
            {
                // 地刺：五关同款 spike 像素图，一簇一格宽，跳过去。
                r = new Rect(x - 0.50f, 0f, 1.00f, 0.70f);
                var s = Art.Get("spike");
                if (s != null)
                {
                    var go = new GameObject("Spike"); go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(0f, 0.375f, 0.1f);
                    var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.color = new Color(1f, 0.88f, 0.82f, 1f); sr.sortingOrder = 4;
                }
                else { RectVisual(root.transform, "SpikesFallback", 0f, 0.35f, 0.95f, 0.70f, new Color(0.85f, 0.55f, 0.60f, 1f), 4); }
            }
            else if (kind == ObstacleKind.Thorns)
            {
                // 第一关同款「棘苔带」：贴地长条荆棘，滑铲（C）可无伤滑过；只蹲不滑仍会碰伤。
                r = new Rect(x - 1.75f, 0f, 3.50f, 0.48f);
                var s = Art.Get("spike");
                for (var i = 0; i < 8; i++)
                {
                    var px = -1.52f + i * 0.435f;
                    if (s != null)
                    {
                        var go = new GameObject("Thorn_" + i); go.transform.SetParent(root.transform, false);
                        go.transform.localPosition = new Vector3(px, 0.23f, 0.1f); go.transform.localScale = new Vector3(0.62f, 0.50f, 1f);
                        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingOrder = 3;
                        sr.color = i % 2 == 0 ? new Color(0.62f, 1f, 0.76f, 1f) : new Color(0.84f, 0.68f, 1f, 1f);
                    }
                }
                RectVisual(root.transform, "ThornGround", 0f, 0.055f, 3.46f, 0.11f, new Color(0.25f, 0.62f, 0.38f, 0.75f), 2);
            }
            else if (kind == ObstacleKind.LowTunnel)
            {
                // 五关同款必蹲低拱：3列×8行悬顶土块，底层草皮翻转朝下；站着必撞，下蹲或滑铲可从下方钻过。
                var bottom = 1.06f; var cols = 3; var rows = 8; var width = cols * 1f;
                r = new Rect(x - 1.5f, bottom, width, rows * 1f);
                for (var i = 0; i < cols; i++)
                {
                    for (var row = 0; row < rows; row++)
                    {
                        var key = row == 0 ? "ground_top" : (((i + row) & 1) == 0 ? "ground_fill" : "ground_fill_b");
                        var sp = Art.Get(key);
                        var go = new GameObject("TunnelTile_" + i + "_" + row); go.transform.SetParent(root.transform, false);
                        go.transform.localPosition = new Vector3(-1f + i, bottom + 0.5f + row, 0.1f);
                        var sr = go.AddComponent<SpriteRenderer>();
                        if (sp != null) sr.sprite = sp; else { sr.sprite = whiteSprite; sr.color = new Color(0.24f, 0.19f, 0.25f, 1f); sr.transform.localScale = new Vector3(0.98f, 0.98f, 1f); }
                        sr.sortingOrder = 5; sr.flipY = row == 0;
                    }
                    // 草沿和垂落藤蔓，明确“是从下方钻过去的土拱”。
                    var grass = Art.Get("grass");
                    if (grass != null)
                    {
                        var gg = new GameObject("TunnelGrass_" + i); gg.transform.SetParent(root.transform, false);
                        gg.transform.localPosition = new Vector3(-1f + i, bottom - 0.03f, 0.15f);
                        var gsr = gg.AddComponent<SpriteRenderer>(); gsr.sprite = grass; gsr.color = new Color(0.70f, 1f, 0.80f, 0.94f); gsr.sortingOrder = 6; gsr.flipY = true;
                    }
                }
            }
            else if (kind == ObstacleKind.Crates)
            {
                // 叠放两只五关木箱：冲刺（Shift）直接撞碎不扣心；不冲刺硬撞扣1心；也可高跳越过。
                r = new Rect(x - 0.52f, 0f, 1.04f, 1.98f);
                var crate = Art.Get("crate");
                for (var i = 0; i < 2; i++)
                {
                    var go = new GameObject("Crate_" + i); go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(0f, 0.5f + i, 0.1f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    if (crate != null) sr.sprite = crate; else { sr.sprite = whiteSprite; sr.color = new Color(0.48f, 0.31f, 0.17f, 1f); sr.transform.localScale = new Vector3(0.98f, 0.98f, 1f); }
                    sr.sortingOrder = 5;
                }
            }
            else if (kind == ObstacleKind.Beetle)
            {
                // 五关同款苔甲虫：个头小但会来回巡逻；Shift冲刺可撞碎，从上方踩也会碎并弹起，侧面碰到扣心。
                r = new Rect(x - 0.54f, 0f, 1.08f, 0.72f);
                var anim = new Sprite[4];
                for (var i = 0; i < 4; i++) anim[i] = Art.Get("beetle_" + i);
                var go = new GameObject("EndlessBeetle_苔甲虫"); go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0f, 0.36f, 0.1f); go.transform.localScale = new Vector3(1.08f, 1.04f, 1f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = 6;
                if (anim[0] != null) sr.sprite = anim[0]; else sr.sprite = whiteSprite;
                obstacles.Add(new Obstacle { kind = kind, rect = r, go = root, x = x, homeX = x, w = 1.08f, h = 0.72f, baseY = 0f, anim = anim, view = sr, phase = x * 0.21f });
                obstaclesSpawned++; return;
            }
            else
            {
                // 五关同款雾灯蛾：在低空扇翅来回巡飞，比站立角色胸口略高；按住S蹲行或C滑铲从下方穿过，Shift冲刺可击落。
                r = new Rect(x - 0.54f, 1.10f, 1.08f, 0.76f);
                var anim = new Sprite[4];
                for (var i = 0; i < 4; i++) anim[i] = Art.Get("moth_" + i);
                var go = new GameObject("EndlessMoth_雾灯蛾"); go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0f, 1.48f, 0.1f); go.transform.localScale = new Vector3(1.12f, 1.08f, 1f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = 6; sr.color = new Color(0.88f, 1f, 0.98f, 1f);
                if (anim[0] != null) sr.sprite = anim[0]; else sr.sprite = whiteSprite;
                obstacles.Add(new Obstacle { kind = kind, rect = r, go = root, x = x, homeX = x, w = 1.08f, h = 0.76f, baseY = 1.48f, anim = anim, view = sr, phase = x * 0.17f });
                obstaclesSpawned++; return;
            }
            obstacles.Add(new Obstacle { kind = kind, rect = r, go = root, x = x });
            obstaclesSpawned++;
        }

        /// <summary>一块带奖励的木平台：木块+暖灯+顶部光屑线+右端光点。所有平台都走真实 BoxCollider2D，可落脚。</summary>
        void CreateRewardDeck(Transform root, float mid, int startCol, int width, float topY)
        {
            CreateWoodPlatform(root, mid, startCol, width, topY);
            for (var i = 0; i < width; i++)
                AddDust(startCol + 0.55f + i * (width - 1.1f) / Mathf.Max(1, width - 1), topY + 0.78f + Mathf.Sin(i * 1.25f) * 0.07f);
            AddLightPoint(startCol + width - 1.0f, topY + 1.02f);
        }

        void GroundTrail(float fromX, int count, float y = 1.05f, float step = 0.82f)
        {
            for (var i = 0; i < count; i++) AddDust(fromX + i * step, y + Mathf.Sin(i * 0.9f) * 0.10f);
        }

        void SpawnPattern(int kind, float start, float len, float ox)
        {
            var root = chunks[chunks.Count - 1].go.transform;
            var mid = start + len * 0.5f;
            int si = Mathf.RoundToInt(start), ei = Mathf.RoundToInt(start + len);
            if (kind == 0 || kind == 1)
            {
                // 每个平台段只有一块真实可落脚木板、且只有这板上一条光屑线+1枚光点。
                // 其它木板是远景架空栈道（半透明/不碰撞/不放积分），让画面仍然热闹但绝不制造“拿不到的分支”。
                int width = kind == 0 ? 4 : 5;
                int pStart = si + (kind == 0 ? 8 : 9);
                CreateRewardDeck(root, mid, pStart, width, 2.65f);
                CreateWoodPlatform(root, mid, pStart - 4, 3, 4.65f, false, 0.58f);
                CreateWoodPlatform(root, mid, pStart + width + 2, 3, 4.95f, false, 0.58f);
                // 跳完奖励台落地后，若段落还有余量，就在落地缓冲之后补一组地刺，避免平台后出现长空路。
                if (chunkIndex >= 4)
                {
                    int ex = pStart + width + 9;
                    if (ex <= ei - 3) AddObstacle(ObstacleKind.Spikes, ex);
                }
                return;
            }
            // 机关段同样只有一条正确操作路线上的积分：无额外高台分、无出口台分、无前后诱饵。
            // 三块远景木板仅作氛围（不可站立、没有光点），不会让玩家误以为必须全跳。
            var sx = Mathf.RoundToInt(ox);
            CreateWoodPlatform(root, mid, si + 4, 3, 4.45f, false, 0.52f);
            CreateWoodPlatform(root, mid, Mathf.RoundToInt(si + len * 0.50f - 1), 4, 5.05f, false, 0.46f);
            CreateWoodPlatform(root, mid, ei - 8, 4, 4.70f, false, 0.56f);
            if (kind == 2)
            {
                // 地刺：跳过去，光屑/唯一光点全在跳跃弧线上（抬到正常满跳能到的高度，短跳也能凭吸附拿到）。
                AddObstacle(ObstacleKind.Spikes, sx);
                for (var i = -2; i <= 2; i++) AddDust(sx + i * 0.92f, 4.28f - i * i * 0.13f);
                AddLightPoint(sx, 4.32f);
            }
            else if (kind == 3)
            {
                // 棘苔丛：滑铲穿过，5枚光屑沿低位滑行线、1枚光点在滑行中心。滑行有充分时间吃到整条。
                AddObstacle(ObstacleKind.Thorns, sx);
                for (var i = -2; i <= 2; i++) AddDust(sx + i * 0.78f, 0.48f);
                AddLightPoint(sx, 0.56f);
            }
            else if (kind == 4)
            {
                // 低拱土崖：S/↓蹲或C滑铲钻过；光屑沿低位走线，光点在拱心。蹲行/滑行都能完整吃到。
                AddObstacle(ObstacleKind.LowTunnel, sx);
                for (var i = -2; i <= 2; i++) AddDust(sx + i * 0.80f, 0.48f);
                AddLightPoint(sx, 0.56f);
            }
            else if (kind == 5)
            {
                // 叠木箱：Shift冲刺撞碎；7枚光屑排成贯穿木箱的水平线，1枚光点在木箱中心。
                AddObstacle(ObstacleKind.Crates, sx);
                for (var i = -3; i <= 3; i++) AddDust(sx + i * 0.88f, 1.12f);
                AddLightPoint(sx, 1.02f);
            }
            else if (kind == 6)
            {
                // 苔甲虫：沿地面来回巡逻的活体敌怪。Shift冲刺撞碎（主收集路线：贯穿它的7枚光屑线+中心光点），
                // 也可从上方踩碎弹起；侧面/正面硬碰会扣1心。和静止木箱不同，它会动、会咬人，也会反击出星火。
                AddObstacle(ObstacleKind.Beetle, sx);
                for (var i = -3; i <= 3; i++) AddDust(sx + i * 0.88f, 1.08f + Mathf.Sin(i * 0.9f) * 0.05f);
                AddLightPoint(sx, 1.03f);
            }
            else
            {
                // 雾灯蛾：低空巡飞+波浪振翅。主路线是按住S蹲行或C滑铲从下方穿过（低位5光屑+1光点），
                // Shift冲刺可把它击落；站立跳进它的航线会扣1心。它的位置不再只在一个固定踏板，而是真的在飞。
                AddObstacle(ObstacleKind.Moth, sx);
                for (var i = -2; i <= 2; i++) AddDust(sx + i * 0.80f, 0.48f + Mathf.Sin(i * 0.8f) * 0.025f);
                AddLightPoint(sx, 0.56f);
            }
            // 第5段起进入「连拍」难度：每个机关段在无积分追加区再放1~2个攻击点，填补长空路。
            // 低身路线（棘苔/低拱/雾蛾）补雾灯蛾——继续按住S或保持滑铲就能从翼下过，不会在滑铲不可取消时塞地刺；
            // 跳跃/冲刺路线（地刺/木箱/苔甲虫）补地刺——完成原动作后还有足够落脚时间再起跳。追加威胁不带积分，仍每段1光点。
            if (chunkIndex >= 4 && kind >= 2)
            {
                bool lowRoute = kind == 3 || kind == 4 || kind == 7;
                var extraKind = lowRoute ? ObstacleKind.Moth : ObstacleKind.Spikes;
                for (float ex = sx + 8.5f; ex <= ei - 1f; ex += 8.5f) AddObstacle(extraKind, Mathf.RoundToInt(ex));
            }
        }

        void EnsureAhead()
        {
            var guard = 0;
            while (cursorX < hero.transform.position.x + 68f && guard++ < 12) SpawnChunk();
        }

        void CleanupBehind()
        {
            var line = hero.transform.position.x - 17f;
            for (var i = chunks.Count - 1; i >= 0; i--) if (chunks[i].endX < line) { if (chunks[i].go != null) Destroy(chunks[i].go); chunks.RemoveAt(i); }
            for (var i = obstacles.Count - 1; i >= 0; i--) if (obstacles[i].gone || obstacles[i].x < line) { if (obstacles[i].go != null) Destroy(obstacles[i].go); obstacles.RemoveAt(i); }
            for (var i = pickups.Count - 1; i >= 0; i--) if (pickups[i].taken || pickups[i].x < line) { if (pickups[i].go != null) Destroy(pickups[i].go); pickups.RemoveAt(i); }
            if (motes.Count > 260)
            {
                for (var i = motes.Count - 1; i >= 0; i--) if (motes[i] == null) { motes.RemoveAt(i); moteHome.RemoveAt(i); motePhases.RemoveAt(i); }
            }
        }

        // ============================================================ 运行状态
        void StartFresh()
        {
            running = false; paused = false; gameOver = false; boardHeldRun = false;
            countdown = Mathf.Max(0.2f, HUD.autoStartDelay);
            invulnUntil = 0f; flashUntil = 0f; toastUntil = 0f;
            distance = 0f; maxDistance = 0f; dust = 0; lightPoints = 0; hitCount = 0; brokenCount = 0; obstaclesSpawned = 0; serverRank = -1; serverTotal = 0;
            missedDust = 0; missedLight = 0; perfectChunks = 0; spawningChunk = null;
            slainCount = 0; hintBeetle = false; hintMoth = false;
            maxHearts = 3 + Mathf.Clamp(hero.Character != null ? hero.Character.bonusHearts : 0, 0, 2);
            hearts = maxHearts;
            user = Account.IsLoggedIn ? (Account.CurrentUser ?? "") : (Account.CurrentUser ?? "");
            best = Mathf.Max(0, Account.GetInt(BestScoreKey, 0));
            ResetHeroAtStart();
            chunkIndex = 0; cursorX = 14f; pendingKind = -1; lastPattern = -1;
            foreach (var p in pickups) if (p.go != null) Destroy(p.go); pickups.Clear();
            foreach (var o in obstacles) if (o.go != null) Destroy(o.go); obstacles.Clear();
            for (var i = chunks.Count - 1; i >= 0; i--) { if (chunks[i].endX > 14.01f) { if (chunks[i].go != null) Destroy(chunks[i].go); chunks.RemoveAt(i); } }
            EnsureAhead();
            if (countdownBox != null) countdownBox.gameObject.SetActive(true);
            if (pauseOverlay != null) pauseOverlay.gameObject.SetActive(false);
            if (gameOverOverlay != null) gameOverOverlay.gameObject.SetActive(false);
            if (boardOverlay != null) boardOverlay.gameObject.SetActive(false);
            if (scoreLabel != null) scoreLabel.text = "000000";
            UpdateHeartsUi();
        }

        void ResetHeroAtStart()
        {
            hero.enabled = true;
            heroBody.simulated = true; heroCol.enabled = true;
            heroBody.velocity = Vector2.zero; heroBody.angularVelocity = 0f;
            heroBody.position = new Vector3(0f, 1.05f, 0f); hero.transform.position = new Vector3(0f, 1.05f, 0f);
            hero.ApplyCharacter(CharacterCatalog.SafeCurrent);
            hero.SetRunSpeedScale(1f); runSpeed = 1f;
            hero.Sim.enabled = true; hero.Sim.ClearPressed(); hero.Sim.move = 0f; hero.Sim.jumpHeld = false; hero.Sim.crouchHeld = false;
        }

        void PauseRun()
        {
            if (paused || gameOver || !running) return;
            paused = true; Time.timeScale = 0f;
            ZeroSim();
            if (pauseOverlay != null) pauseOverlay.gameObject.SetActive(true);
            Sound.Play("ui");
        }

        void ResumeRun()
        {
            if (!paused) return;
            paused = false; Time.timeScale = 1f;
            if (pauseOverlay != null) pauseOverlay.gameObject.SetActive(false);
            Sound.Play("ui");
        }

        void RestartRun()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneName);
        }

        void GoMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }

        void ZeroSim()
        {
            if (hero == null || hero.Sim == null) return;
            hero.Sim.move = 0f; hero.Sim.jumpPressed = false; hero.Sim.dashPressed = false; hero.Sim.slidePressed = false;
            hero.Sim.crouchHeld = false; hero.Sim.jumpHeld = false;
        }

        void ShowToast(string msg, Color? color = null)
        {
            if (toastLabel == null) return;
            toastLabel.text = msg; toastLabel.color = color ?? new Color(1f, 0.88f, 0.54f, 1f);
            toastUntil = Time.unscaledTime + 1.65f;
            var c = toastLabel.color; c.a = 1f; toastLabel.color = c;
        }

        void UpdateHeartsUi()
        {
            if (heartLabel != null) heartLabel.text = "生命 " + Mathf.Max(0, hearts) + " / " + maxHearts;
            for (var i = 0; i < heartIcons.Count; i++)
                if (heartIcons[i] != null)
                {
                    heartIcons[i].enabled = i < maxHearts;
                    heartIcons[i].sprite = Art.Get(i < hearts ? "heart_on" : "heart_off");
                }
        }

        void FinishRun(string reason)
        {
            if (gameOver) return;
            gameOver = true; running = false; paused = false; boardHeldRun = false;
            Time.timeScale = 1f;
            ZeroSim();
            if (hero != null) hero.enabled = false;
            if (heroBody != null) { heroBody.velocity = Vector2.zero; heroBody.simulated = false; }
            if (heroCol != null) heroCol.enabled = false;
            if (pauseOverlay != null) pauseOverlay.gameObject.SetActive(false);
            int finalScore = CurrentScore();
            int finalDistance = Mathf.FloorToInt(maxDistance);
            var wasBest = finalScore > best;
            if (wasBest) { best = finalScore; Account.SetInt(BestScoreKey, best); }
            Account.SetInt(BestDistanceKey, Mathf.Max(Account.GetInt(BestDistanceKey, 0), finalDistance));
            Sound.Play("die");
            if (gameOverTitle != null)
            {
                gameOverTitle.text = reason == "stars_zero" ? "生命归零 · 星轨终止" : "星轨终止";
                gameOverTitle.color = UiKit.Gold;
            }
            if (gameOverScore != null) gameOverScore.text = "本局积分  " + finalScore.ToString("N0");
            if (gameOverStats != null)
            gameOverStats.text = "奔跑距离 " + finalDistance + " m     光屑 " + dust + "/" + (dust + missedDust) + "（+" + (dust * DustScore) + "）     光点 " + lightPoints + "/" + (lightPoints + missedLight) + "（+" + (lightPoints * LightPointScore) + "）\n" +
                "承受伤害 " + hitCount + " 次    冲刺碎箱 " + brokenCount + " 次    击破敌怪 " + slainCount + " 只    完美段落 " + perfectChunks + "    漏接 " + (missedDust + missedLight) + " 枚\n" +
                "历史最高 " + best.ToString("N0") + "　·　每段只有1枚光点，沿木板/弧线/滑铲/低头/冲刺路线可以全部收入";
            if (gameOverBest != null) gameOverBest.text = wasBest ? "★ 新纪录！已保存到本账号" : "历史最佳 " + best.ToString("N0");
            if (gameOverRank != null) gameOverRank.text = "正在向全服榜提交成绩…";
            if (gameOverOverlay != null) gameOverOverlay.gameObject.SetActive(true);
            StartCoroutine(SubmitScore(finalScore, finalDistance));
        }

        IEnumerator SubmitScore(int finalScore, int finalDistance)
        {
            if (string.IsNullOrEmpty(user) || user.Trim().Length < 2)
            {
                serverRank = -1;
                if (gameOverRank != null) gameOverRank.text = "未识别账号：本次仅保存本机最高分，未提交全服榜";
                yield break;
            }
            var done = false; string err = "";
            EndlessBoardSubmitReply reply = null;
            yield return EndlessLeaderboard.SubmitRun(user.Trim(), finalDistance, dust, lightPoints, hero != null && hero.Character != null ? hero.Character.id : "",
                delegate(EndlessBoardSubmitReply r) { reply = r; done = true; },
                delegate(string e) { err = e; done = true; });
            yield return null;
            if (reply != null && reply.ok)
            {
                serverRank = reply.rank; serverTotal = reply.total;
                if (gameOverRank != null)
                {
                    var names = reply.entry != null && reply.entry.user == user.Trim() ? "（" + user.Trim() + "）" : "";
                    gameOverRank.text = "全服排行榜：第 " + reply.rank + " / " + reply.total + " 名" + names + "　" + (reply.improved ? "已刷新你的全服最佳" : "保留你的历史最高分");
                }
            }
            else
            {
                serverRank = -1;
                if (gameOverRank != null) gameOverRank.text = "全服榜暂不可用：" + (string.IsNullOrEmpty(err) ? "请确认 LumenTrailPayServer 已启动" : err);
            }
        }

        // ============================================================ 输入/计时/计分/碰撞
        void Update()
        {
            bgTime += Time.unscaledDeltaTime;
            UpdateStars(Time.unscaledDeltaTime * (paused ? 0f : 1f));
            UpdateToast();
            if (charGuide != null) charGuide.SetBlocked(gameOver || paused || !running || (boardOverlay != null && boardOverlay.gameObject.activeSelf));

            if (boardOverlay != null && boardOverlay.gameObject.activeSelf && (KeyBindings.Pressed(GameAction.Pause) || Input.GetKeyDown(KeyCode.Escape)))
            {
                CloseLeaderboard();
                return;
            }
            if (gameOver)
            {
                ZeroSim();
                if (KeyBindings.Pressed(GameAction.Restart)) RestartRun();
                RefreshHud();
                return;
            }
            if (paused)
            {
                ZeroSim();
                if (KeyBindings.Pressed(GameAction.Pause) || Input.GetKeyDown(KeyCode.Escape)) ResumeRun();
                RefreshHud();
                return;
            }
            if (boardOverlay != null && boardOverlay.gameObject.activeSelf)
            {
                ZeroSim();
                return;
            }
            if (!running)
            {
                ZeroSim();
                countdown -= Time.deltaTime;
                if (countdownLabel != null) countdownLabel.text = countdown > 1.0f ? Mathf.CeilToInt(countdown).ToString() : "跑！";
                if (countdown <= 0f)
                {
                    running = true;
                    if (countdownBox != null) countdownBox.gameObject.SetActive(false);
                    ShowToast("开跑！S按住蹲行钻土拱 · C滑铲高速过棘苔/低拱 · Shift冲刺碎箱·击破苔甲虫·击落雾灯蛾", new Color(0.72f, 0.95f, 1f, 1f));
                    hero.Sim.move = 1f;
                }
                RefreshHud();
                return;
            }

            if (KeyBindings.Pressed(GameAction.Pause) || Input.GetKeyDown(KeyCode.Escape)) { PauseRun(); return; }

            if (hero != null && hero.Sim != null)
            {
                hero.Sim.enabled = true;
                hero.Sim.move = 1f;
                hero.Sim.jumpPressed = KeyBindings.Pressed(GameAction.Jump);
                hero.Sim.jumpHeld = KeyBindings.Down(GameAction.Jump);
                hero.Sim.dashPressed = KeyBindings.Pressed(GameAction.Dash);
                hero.Sim.crouchHeld = KeyBindings.Down(GameAction.Crouch);
                // S/↓ 与 C 明确分工：S 只负责持续蹲行（减速48%、能钻低拱、不会自动滑铲）；
                // C 才触发短促高速滑铲（1.75倍、能过棘苔和低拱，有滑铲硬直/冷却）。以前两者都塞进 slidePressed，手感当然一样。
                hero.Sim.slidePressed = KeyBindings.Pressed(GameAction.Slide);
            }

            // 提速只影响奔跑上限，最高约2.18倍；不改跳跃/冲刺距离，所以任何障碍组合始终有解。
            distance = Mathf.Max(distance, hero.transform.position.x);
            maxDistance = Mathf.Max(maxDistance, hero.transform.position.x);
            float targetScale = 1f + Mathf.Min(MaxRunBonus, maxDistance / SpeedRampDistance * MaxRunBonus) + Mathf.Max(0f, debugSpeedBoost);
            if (Mathf.Abs(targetScale - runSpeed) > 0.003f) { runSpeed = targetScale; hero.SetRunSpeedScale(runSpeed); }
            EnsureAhead();
            UpdatePickups();
            CleanupBehind();
            RefreshHud();
        }

        void LateUpdate()
        {
            if (gameOver || !running || paused || hero == null) { UpdateCamera(); return; }
            UpdateHazards();
            MovePickups(Time.deltaTime);
            CheckPerfectChunks();
            CheckCollisions();
            UpdateCamera();
        }

        void UpdatePickups()
        {
            for (var i = pickups.Count - 1; i >= 0; i--)
            {
                var p = pickups[i];
                if (p.taken || p.missed || p.go == null) continue;
                var dx = Mathf.Abs(hero.transform.position.x - p.x);
                if (dx > 14f) continue; // 只让进视野的收集物浮动/发光
                var b = p.home; b.y += Mathf.Sin(Time.time * 4.2f + p.phase) * 0.11f;
                p.go.transform.position = b;
                if (p.kind == PickupKind.Dust)
                {
                    int f = ((int)(Time.time * 8.5f + p.phase * 1.7f)) % 3; if (f < 0) f += 3;
                    if (p.sr != null && dustFrames[f] != null) p.sr.sprite = dustFrames[f];
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f + p.phase);
                    var k = DustPickupScale * (0.965f + pulse * 0.065f);
                    p.go.transform.localScale = new Vector3(k, k, 1f);
                    p.go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2.3f + p.phase) * 8f);
                    if (p.glow != null) { var c = p.glow.color; c.a = 0.25f + pulse * 0.22f; p.glow.color = c; var gs = 0.86f + pulse * 0.14f; p.glow.transform.localScale = new Vector3(gs, gs, 1f); }
                }
                else
                {
                    int f = ((int)(Time.time * 5.2f + p.phase * 0.9f)) % 3; if (f < 0) f += 3;
                    if (p.sr != null && lightFrames[f] != null) p.sr.sprite = lightFrames[f];
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 4.6f + p.phase);
                    var k = LightPickupScale * (0.96f + pulse * 0.085f);
                    p.go.transform.localScale = new Vector3(k, k, 1f);
                    p.go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 1.7f + p.phase) * 5f);
                    if (p.glow != null) { var c = p.glow.color; c.a = 0.50f + pulse * 0.24f; p.glow.color = c; var gs = 1.31f + pulse * 0.16f; p.glow.transform.localScale = new Vector3(gs, gs, 1f); }
                }
            }
        }

        void MovePickups(float dt)
        {
            for (var i = pickups.Count - 1; i >= 0; i--)
            {
                var p = pickups[i];
                if (p == null || p.taken || p.missed || p.go == null) continue;
                // 跑过 1.55 格仍没吃到才算漏接。贴地/低柱/高台点都留在各自的跑酷路线上，漏了会如实显示在分子/分母里。
                if (p.x < hero.transform.position.x - 1.55f)
                {
                    p.missed = true;
                    if (p.kind == PickupKind.Dust) missedDust++; else missedLight++;
                    if (p.chunk != null) p.chunk.pickupMissed++;
                    if (p.go != null) { p.go.SetActive(false); Destroy(p.go); }
                    continue;
                }
                var delta = (Vector2)(p.go.transform.position - hero.transform.position);
                // 更宽容的吸光手感；Dust=1.05、Light=1.50。仍需走到光点所在路线/平台上才能吸到。
                float radius = p.kind == PickupKind.LightPoint ? 1.50f : 1.05f;
                if (delta.sqrMagnitude <= radius * radius)
                {
                    p.taken = true; p.go.SetActive(false); Destroy(p.go);
                    if (p.chunk != null) p.chunk.pickupTaken++;
                    if (p.kind == PickupKind.Dust) { dust++; if (dust % 10 == 0) ShowToast("光屑 ×" + dust + "　积分 +" + (DustScore * 10), new Color(0.82f, 1f, 0.95f, 1f)); }
                    else { lightPoints++; ShowToast("光点 +" + LightPointScore, new Color(1f, 0.88f, 0.48f, 1f)); Sound.Play("checkpoint"); }
                }
            }
        }

        void CheckCollisions()
        {
            if (heroCol == null || hero == null) return;
            var hb = heroCol.bounds;
            var hx0 = hb.min.x + 0.05f; var hx1 = hb.max.x - 0.05f; var hy0 = hb.min.y + 0.03f; var hy1 = hb.max.y - 0.03f;
            for (var i = 0; i < obstacles.Count; i++)
            {
                var o = obstacles[i]; if (o.gone || o.go == null) continue;
                if (o.x > hero.transform.position.x + 4f) break; // 按生成顺序排序近似
                if (o.x < hero.transform.position.x - 4f) continue;
                // 荆棘丛：滑铲有低姿短暂无敌，直接从棘苔上滑过去（不跳过、不消掉荆棘）。
                if (o.kind == ObstacleKind.Thorns && hero.IsSliding) continue;
                // 雾灯蛾贴地低飞时，滑铲的完整低姿态可从翼下钻过（S蹲到足够低也能靠碰撞盒自然避开）。
                if (o.kind == ObstacleKind.Moth && hero.IsSliding) continue;
                var r = o.rect;
                if (hx1 < r.xMin || hx0 > r.xMax || hy1 < r.yMin || hy0 > r.yMax) continue;
                if (o.kind == ObstacleKind.Beetle || o.kind == ObstacleKind.Moth)
                {
                    if (hero.IsDashing) { SlayEnemy(o, "冲刺击破"); continue; }
                    if (o.kind == ObstacleKind.Beetle && heroBody != null && heroBody.velocity.y < -0.8f && hy0 > r.y + r.height * 0.52f)
                    {
                        SlayEnemy(o, "踩头击碎");
                        heroBody.velocity = new Vector2(heroBody.velocity.x, Mathf.Max(heroBody.velocity.y, 14.5f));
                        continue;
                    }
                }
                if (o.kind == ObstacleKind.Crates && hero.IsDashing)
                {
                    brokenCount++;
                    o.gone = true;
                    SpawnSpark(o.x, 1.05f, new Color(1f, 0.82f, 0.48f, 1f), 0.9f);
                    if (o.go != null) Destroy(o.go);
                    ShowToast("冲刺撞碎木箱！", new Color(1f, 0.88f, 0.54f, 1f));
                    Sound.Play("walljump");
                    continue;
                }
                if (Time.time < invulnUntil) continue;
                o.gone = true;
                if (o.go != null) Destroy(o.go);
                var src = o.kind == ObstacleKind.Spikes ? "地刺（要跳过去）"
                    : o.kind == ObstacleKind.Thorns ? "棘苔丛（要滑铲穿过）"
                    : o.kind == ObstacleKind.LowTunnel ? "低拱土崖（按住S蹲行或C滑铲钻过）"
                    : o.kind == ObstacleKind.Beetle ? "苔甲虫（Shift冲刺击破，或从上方跳踩）"
                    : o.kind == ObstacleKind.Moth ? "雾灯蛾（按住S蹲行或C滑铲从下方穿过，Shift冲刺可击落）"
                    : "叠木箱（未冲刺硬撞）";
                TakeHit(src);
            }
        }

        void UpdateHazards()
        {
            if (hero == null) return;
            float tt = Time.time;
            for (var i = 0; i < obstacles.Count; i++)
            {
                var o = obstacles[i]; if (o == null || o.gone || o.go == null) continue;
                if (o.kind != ObstacleKind.Beetle && o.kind != ObstacleKind.Moth) continue;
                if (o.kind == ObstacleKind.Beetle)
                {
                    o.x = o.homeX + Mathf.Sin(tt * 1.75f + o.phase) * 0.42f;
                    o.go.transform.position = new Vector3(o.x, 0f, 0f);
                    o.rect = new Rect(o.x - o.w * 0.5f, 0f, o.w, o.h);
                    if (o.view != null && o.anim != null && o.anim.Length == 4)
                    {
                        var fr = ((int)(tt * 10f + o.phase * 2f) % 4 + 4) % 4;
                        if (o.anim[fr] != null) o.view.sprite = o.anim[fr];
                        // 巡逻小跳/顿步的反向倾斜：不是木箱的静止贴图。
                        o.view.transform.localScale = new Vector3(Mathf.Sin(tt * 8.5f + o.phase) * 0.045f < 0f ? -1.08f : 1.08f, 1.04f + 0.035f * Mathf.Sin(tt * 8.5f + o.phase), 1f);
                    }
                    if (!hintBeetle && o.x - hero.transform.position.x < 8.5f && o.x > hero.transform.position.x - 1f)
                    {
                        hintBeetle = true; ShowToast("新敌·苔甲虫：Shift 冲刺撞碎，或从上方踩碎弹起；侧面硬碰会扣心", new Color(1f, 0.80f, 0.52f, 1f));
                    }
                }
                else
                {
                    float cy = o.baseY + Mathf.Sin(tt * 2.45f + o.phase) * 0.19f;
                    o.x = o.homeX + Mathf.Sin(tt * 1.3f + o.phase) * 0.30f;
                    o.go.transform.position = new Vector3(o.x, cy - o.baseY, 0f);
                    o.rect = new Rect(o.x - o.w * 0.5f, cy - o.h * 0.5f, o.w, o.h);
                    if (o.view != null && o.anim != null && o.anim.Length == 4)
                    {
                        var fr = ((int)(tt * 9f + o.phase * 2f) % 4 + 4) % 4;
                        if (o.anim[fr] != null) o.view.sprite = o.anim[fr];
                        o.view.transform.localScale = new Vector3(1.12f + 0.05f * Mathf.Sin(tt * 8f + o.phase), 1.08f, 1f);
                    }
                    if (!hintMoth && o.x - hero.transform.position.x < 8.5f && o.x > hero.transform.position.x - 1f)
                    {
                        hintMoth = true; ShowToast("新敌·雾灯蛾：按住 S 蹲行 或 C 滑铲 从翼下穿过；Shift 冲刺也可击落", new Color(0.68f, 1f, 0.92f, 1f));
                    }
                }
            }
        }

        void SlayEnemy(Obstacle o, string how)
        {
            if (o == null || o.gone) return;
            o.gone = true; slainCount++;
            var px = o.x; var py = o.kind == ObstacleKind.Moth ? o.rect.center.y : 0.42f;
            SpawnSpark(px, py, o.kind == ObstacleKind.Beetle ? new Color(0.65f, 1f, 0.55f, 1f) : new Color(0.68f, 0.95f, 1f, 1f), 1.15f);
            SpawnSpark(px + 0.35f, py + 0.22f, Color.white, 0.72f);
            if (o.go != null) Destroy(o.go);
            Sound.Play("walljump");
            ShowToast(how + " " + (o.kind == ObstacleKind.Beetle ? "苔甲虫" : "雾灯蛾") + "！累计击破 " + slainCount, new Color(1f, 0.88f, 0.52f, 1f));
        }

        /// <summary>一个段落的全部光屑/光点都被吃掉时立即正反馈；漏接则分子小于分母，绝不可能满分假象。</summary>
        void CheckPerfectChunks()
        {
            if (hero == null) return;
            for (var i = 0; i < chunks.Count; i++)
            {
                var c = chunks[i];
                if (c == null || c.rewarded || c.pickupTotal <= 0 || c.endX > hero.transform.position.x - 0.6f) continue;
                c.rewarded = true;
                if (c.pickupMissed == 0 && c.pickupTaken >= c.pickupTotal)
                {
                    perfectChunks++;
                    ShowToast("完美段落！本段 " + c.pickupTotal + " 枚光屑/光点全部收入，累计完美 ×" + perfectChunks, new Color(1f, 0.9f, 0.55f, 1f));
                }
            }
        }

        void TakeHit(string source)
        {
            if (Time.time < invulnUntil || gameOver) return;
            hearts = Mathf.Max(0, hearts - 1);
            hitCount++;
            invulnUntil = Time.time + 1.35f;
            flashUntil = Time.time + 0.22f;
            UpdateHeartsUi();
            SpawnSpark(hero.transform.position.x, hero.transform.position.y, new Color(1f, 0.36f, 0.42f, 1f), 1.2f);
            Sound.Play("hurt");
            if (hearts <= 0) { FinishRun("stars_zero"); return; }
            ShowToast("被" + source + "撞到！生命 -1（剩 " + hearts + " 心，短暂无敌）", new Color(1f, 0.56f, 0.58f, 1f));
        }

        void SpawnSpark(float x, float y, Color c, float life)
        {
            if (sparkleSprite == null) return;
            var go = new GameObject("EndlessSpark");
            go.transform.position = new Vector3(x, y, 0f);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sparkleSprite; sr.color = c; sr.sortingOrder = 8;
            go.transform.localScale = Vector3.one * 1.6f;
            StartCoroutine(FadeSpark(go, sr, life));
        }

        IEnumerator FadeSpark(GameObject go, SpriteRenderer sr, float life)
        {
            var t = 0f; var baseScale = go != null ? go.transform.localScale.x : 1f;
            while (t < 0.34f && go != null && sr != null)
            {
                t += Time.unscaledDeltaTime;
                var k = Mathf.Clamp01(t / 0.34f);
                sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, (1f - k) * 0.95f);
                go.transform.localScale = Vector3.one * Mathf.Lerp(baseScale, baseScale * 1.8f, k);
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        void UpdateCamera()
        {
            if (cam == null || hero == null) return;
            var target = new Vector3(hero.transform.position.x + 5.0f, 2.95f + Mathf.Clamp((hero.transform.position.y - 1.0f) * 0.14f, -0.5f, 1.2f), -10f);
            cam.transform.position = Vector3.Lerp(cam.transform.position, target, 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime));
            if (heroSr != null) heroSr.enabled = !(Time.time < invulnUntil && Mathf.FloorToInt(Time.time * 22f) % 2 == 0);
            if (heroSr != null) heroSr.enabled = !(Time.time < flashUntil && Mathf.FloorToInt(Time.time * 36f) % 2 == 0);
        }

        void UpdateStars(float dt)
        {
            for (var i = 0; i < stars.Count; i++)
            {
                var tr = stars[i]; if (tr == null) continue;
                var p = tr.localPosition; p.x -= starSpeeds[i] * dt; if (p.x < -16f) p.x += 32f; tr.localPosition = p;
            }
            for (var i = 0; i < clouds.Count; i++)
            {
                var tr = clouds[i]; if (tr == null) continue;
                var p = tr.localPosition; p.x -= cloudSpeeds[i] * dt; if (p.x < -20f) p.x += 40f; tr.localPosition = p;
            }
            for (var i = 0; i < farForest.Count; i++)
            {
                var tr = farForest[i]; if (tr == null) continue;
                var p = tr.localPosition; p.x -= farForestSpeeds[i] * dt; if (p.x < -24f) p.x += 48f; tr.localPosition = p;
            }
            for (var i = 0; i < motes.Count; i++)
            {
                var tr = motes[i]; if (tr == null) continue;
                var b = moteHome[i];
                tr.localPosition = new Vector3(b.x + Mathf.Sin(Time.time * 0.8f + motePhases[i]) * 0.16f, b.y + Mathf.Sin(Time.time * 1.7f + motePhases[i]) * 0.20f, b.z);
            }
        }

        void UpdateToast()
        {
            if (toastLabel == null) return;
            float remain = toastUntil - Time.unscaledTime;
            if (remain <= 0f && toastUntil > 0f)
            {
                toastUntil = 0f;
                toastLabel.text = statusDefault;
                toastLabel.color = new Color(0.92f, 0.95f, 1f, 1f);
            }
        }

        void RefreshHud()
        {
            if (scoreLabel != null) scoreLabel.text = "积分 " + CurrentScore().ToString("N0");
            if (dustLabel != null) dustLabel.text = "光屑 " + dust + "/" + (dust + missedDust);
            if (lightLabel != null) lightLabel.text = "光点 " + lightPoints + "/" + (lightPoints + missedLight);
            if (speedLabel != null) { var v = Mathf.Abs(heroBody != null ? heroBody.velocity.x : 0f); speedLabel.text = "距离 " + Mathf.FloorToInt(maxDistance) + " m · " + Mathf.RoundToInt(v * 3.6f) + " km/h"; }
            if (bestLabel != null) bestLabel.text = "历史最佳 " + Mathf.Max(best, CurrentScore()).ToString("N0");
            if (rankInlineLabel != null) rankInlineLabel.text = serverRank > 0 ? "全服最高排名 #" + serverRank : "全服榜待提交";
            if (speedFill != null) speedFill.fillAmount = Mathf.Clamp01((runSpeed - 1f) / MaxRunBonus);
            if (speedBarFill != null) speedBarFill.fillAmount = Mathf.Clamp01((runSpeed - 1f) / MaxRunBonus);
        }

        // ============================================================ UI
        RectTransform UiRect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, anchor, pivot, pos, size);
            return rt;
        }

        Text UiLabel(Transform parent, string name, string text, int size, Color col, TextAnchor align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, FontStyle style = FontStyle.Bold)
        {
            var rt = UiRect(parent, name, anchor, pivot, pos, box);
            var t = UiKit.Label(rt, text, size, col, align, style);
            return t;
        }

        /// <summary>沿用五关 GameHud 的面板皮肤：深蓝圆角底 (.05,.07,.14,.88) + 圆角描边 + 顶部细高光。</summary>
        void SkinHudPanel(RectTransform rt, Color stroke, Color topLine, float alpha = 0.88f)
        {
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = UiSkins.RoundedPanel; bg.type = Image.Type.Sliced;
            bg.color = new Color(0.05f, 0.07f, 0.14f, alpha); bg.raycastTarget = false;
            var strokeRt = UiKit.Rect(rt, "Stroke"); UiKit.Stretch(strokeRt);
            var si = strokeRt.gameObject.AddComponent<Image>(); si.sprite = UiSkins.RoundedOutline; si.type = Image.Type.Sliced; si.color = stroke; si.raycastTarget = false;
            var tl = UiKit.Rect(rt, "TopLine");
            tl.anchorMin = new Vector2(0.06f, 1f); tl.anchorMax = new Vector2(0.94f, 1f); tl.pivot = new Vector2(0.5f, 1f);
            tl.anchoredPosition = new Vector2(0f, -1f); tl.sizeDelta = new Vector2(0f, 2f);
            var tli = tl.gameObject.AddComponent<Image>(); tli.sprite = UiSkins.RoundedSolid; tli.type = Image.Type.Sliced; tli.color = topLine; tli.raycastTarget = false;
        }

        void MakeBar(RectTransform parent, string name, Vector2 pos, Vector2 size, Color bgColor, Color fillColor, out Image fill)
        {
            var bg = UiRect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            var bi = bg.gameObject.AddComponent<Image>(); bi.color = bgColor; bi.raycastTarget = false;
            var st = UiKit.Rect(bg, "Stroke"); UiKit.Stretch(st);
            var si = st.gameObject.AddComponent<Image>(); si.sprite = UiSkins.RoundedOutline; si.type = Image.Type.Sliced; si.color = new Color(0.3f, 0.4f, 0.6f, 0.35f); si.raycastTarget = false;
            var fr = UiKit.Rect(bg, "Fill"); UiKit.Stretch(fr, 2, 2, 2, 2);
            fill = UiKit.Image(fr, fillColor, UiSkins.RoundedSolid); fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillAmount = 0f; fill.raycastTarget = false;
        }

        static string EndlessControlsLine()
        {
            return KeyBindings.PrimaryName(GameAction.Jump) + " 跳跃（可连按）　" +
                   KeyBindings.PrimaryName(GameAction.Dash) + " 冲刺破障　" +
                   KeyBindings.PrimaryName(GameAction.Slide) + " 滑铲(高速过棘苔)　" +
                   KeyBindings.PrimaryName(GameAction.Crouch) + "/↓ 蹲行(钻低拱)　" +
                   KeyBindings.PrimaryName(GameAction.Pause) + " 暂停";
        }

        /// <summary>与五关 GameHud 同一套视觉语言：左上状态条（心/金计数/青蓝条）、右上金名关卡条、顶部居中目标胶囊、底部圆角提示条。</summary>
        void BuildUi()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EndlessEventSystem");
                es.AddComponent<EventSystem>(); es.AddComponent<StandaloneInputModule>();
            }
            canvas = UiKit.CreateCanvas("EndlessCanvas", 100);
            canvas.transform.SetParent(transform, false);
            rootRt = (RectTransform)canvas.transform;
            charGuide = gameObject.AddComponent<CharacterGuideHud>();
            charGuide.Build(rootRt, 24f, 72f, 440f);

            // ---------------- 左上状态条：位置/尺寸/底色/描边/高光与 GameHud.BuildTopLeft 一致
            var bar = UiRect(rootRt, "StatusBar", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -26f), new Vector2(300f, 178f));
            SkinHudPanel(bar, new Color(0.35f, 0.55f, 0.9f, 0.42f), new Color(0.6f, 0.85f, 1f, 0.28f));
            for (var i = 0; i < 5; i++)
            {
                var rt = UiRect(bar, "Heart" + i, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f + i * 44f, -14f), new Vector2(40f, 40f));
                var img = rt.gameObject.AddComponent<Image>(); img.sprite = Art.Get("heart_on"); img.preserveAspect = true; img.raycastTarget = false;
                heartIcons.Add(img);
            }
            var dustIconRt = UiRect(bar, "DustIcon", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -66f), new Vector2(28f, 28f));
            var dustIconSp = Art.Get("endless_dust_0"); if (dustIconSp == null) dustIconSp = Art.Get("dust_1");
            if (dustIconSp != null) UiKit.SpriteImage(dustIconRt, dustIconSp);
            else UiKit.Image(dustIconRt, UiKit.GoldSoft);
            scoreLabel = UiLabel(bar, "Score", "积分 0", 27, UiKit.GoldSoft, TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -63f), new Vector2(226f, 34f));
            UiKit.AddShadow(scoreLabel, new Color(0f, 0f, 0f, 0.65f), 2f);
            dustLabel = UiLabel(bar, "Dust", "光屑 0/0", 18, new Color(0.78f, 0.87f, 1f, 1f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(60f, -98f), new Vector2(126f, 26f), FontStyle.Normal);
            UiKit.AddShadow(dustLabel, new Color(0f, 0f, 0f, 0.6f), 1.5f);
            lightLabel = UiLabel(bar, "LightPoint", "光点 0/0", 18, new Color(0.78f, 0.87f, 1f, 1f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(190f, -98f), new Vector2(112f, 26f), FontStyle.Normal);
            UiKit.AddShadow(lightLabel, new Color(0f, 0f, 0f, 0.6f), 1.5f);
            var runLbl = UiLabel(bar, "RunLabel", "跑速", 17, new Color(0.72f, 0.82f, 0.95f, 1f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -136f), new Vector2(54f, 24f), FontStyle.Normal);
            UiKit.AddShadow(runLbl, new Color(0f, 0f, 0f, 0.6f), 1.5f);
            Image spFill; MakeBar(bar, "RunBar", new Vector2(78f, -141f), new Vector2(194f, 16f), new Color(0.10f, 0.13f, 0.20f, 1f), new Color(0.45f, 0.75f, 1f, 1f), out spFill); speedFill = spFill;

            // ---------------- 右上关卡条：金名/速度/进度条，与五关 TopRight 同酒店? 同款 Gold 描边与金色进度
            var right = UiRect(rootRt, "TopRight", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -26f), new Vector2(350f, 158f));
            SkinHudPanel(right, new Color(1f, 0.85f, 0.4f, 0.35f), new Color(1f, 0.9f, 0.6f, 0.30f), 0.90f);
            var title = UiLabel(right, "ModeTitle", "星轨疾行 · 无尽", 26, UiKit.Gold, TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -12f), new Vector2(310f, 34f));
            UiKit.AddShadow(title, new Color(0f, 0f, 0f, 0.75f), 2.5f);
            speedLabel = UiLabel(right, "Speed", "距离 0 m · 速度 0 km/h", 22, new Color(0.82f, 0.88f, 0.98f, 1f), TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -48f), new Vector2(310f, 28f), FontStyle.Normal);
            UiKit.AddShadow(speedLabel, new Color(0f, 0f, 0f, 0.6f), 2f);
            var pLabel = UiLabel(right, "ProgLabel", "跑速", 17, new Color(0.72f, 0.82f, 0.95f, 1f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -88f), new Vector2(60f, 24f), FontStyle.Normal);
            UiKit.AddShadow(pLabel, new Color(0f, 0f, 0f, 0.6f), 1.5f);
            Image spdFill; MakeBar(right, "ProgBg", new Vector2(74f, -93f), new Vector2(256f, 14f), new Color(0.18f, 0.23f, 0.34f, 1f), UiKit.Gold, out spdFill); speedBarFill = spdFill;
            bestLabel = UiLabel(right, "Best", "历史最佳 0", 18, new Color(0.72f, 0.82f, 0.95f, 1f), TextAnchor.MiddleLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -120f), new Vector2(170f, 26f), FontStyle.Normal);
            UiKit.AddShadow(bestLabel, new Color(0f, 0f, 0f, 0.6f), 1.5f);
            rankInlineLabel = UiLabel(right, "RankInline", "全服榜待提交", 18, new Color(0.84f, 0.80f, 1f, 1f), TextAnchor.MiddleRight, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -120f), new Vector2(180f, 26f), FontStyle.Normal);
            UiKit.AddShadow(rankInlineLabel, new Color(0f, 0f, 0f, 0.6f), 1.5f);
            var boardBtnRt = UiRect(rootRt, "OpenBoardBtn", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -196f), new Vector2(200f, 46f));
            var boardBtn = UiKit.Button(boardBtnRt, "全 服 排 行 榜", 19, UiKit.PanelHi, UiKit.TextMain);
            boardBtn.onClick.AddListener(delegate { OpenLeaderboard(); });

            // ---------------- 顶部居中目标胶囊（与五关 GoalBg 同位置/同色/同字重）
            var goalBg = UiRect(rootRt, "GoalBg", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(820f, 44f));
            var goalImg = goalBg.gameObject.AddComponent<Image>(); goalImg.sprite = UiSkins.RoundedPanel; goalImg.type = Image.Type.Sliced; goalImg.color = new Color(0.04f, 0.06f, 0.12f, 0.72f); goalImg.raycastTarget = false;
            toastBgRt = goalBg;
            statusDefault = "目标：每段全收 · S按住蹲行钻拱 · C滑铲高速过棘苔 · 甲虫可冲/踩 · 雾蛾低身过/冲落";
            toastLabel = UiLabel(goalBg, "GoalText", statusDefault, 20, new Color(0.92f, 0.95f, 1f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 38f), FontStyle.Normal);
            UiKit.AddShadow(toastLabel, new Color(0f, 0f, 0f, 0.7f), 2f);

            // ---------------- 底部操作提示条：与五关 ControlsBg 同款圆角底/蓝描边/17号字
            var ctrlBg = UiRect(rootRt, "ControlsBg", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1180f, 44f));
            SkinHudPanel(ctrlBg, new Color(0.35f, 0.55f, 0.9f, 0.28f), new Color(0.6f, 0.85f, 1f, 0.12f), 0.82f);
            var ctrl = UiLabel(ctrlBg, "Controls", EndlessControlsLine(), 17, new Color(0.86f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1150f, 32f), FontStyle.Normal);
            UiKit.AddShadow(ctrl, new Color(0f, 0f, 0f, 0.85f), 2f);

            // ---------------- 起跑倒计时：同款深蓝圆角面板+金描边
            countdownBox = UiKit.PanelBox(rootRt, new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(840f, 270f), new Color(0.09f, 0.12f, 0.21f, 0.97f), new Color(1f, 0.85f, 0.4f, 0.55f));
            var chosen = CharacterCatalog.SafeCurrent;
            var cTitle = UiLabel(countdownBox, "StartTitle", "准备开跑 · " + (chosen != null ? chosen.displayName : "提灯人"), 28, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(760f, 38f));
            UiKit.AddShadow(cTitle, new Color(0f, 0f, 0f, 0.8f), 3f);
            countdownLabel = UiLabel(countdownBox, "CountdownNum", "3", 108, UiKit.GoldSoft, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(600f, 122f));
            UiKit.AddShadow(countdownLabel, new Color(0f, 0f, 0f, 0.85f), 3.5f);
            countdownTip = UiLabel(countdownBox, "StartTip", "每段1枚光点：木台 / 地刺弧线 / C滑铲棘苔 / S蹲过低拱 / Shift冲碎木箱，沿正确路线全收\nS/↓ 按住=蹲行（减速但稳定，只钻低拱） · C=滑铲（1.75倍高速过棘苔，也能钻低拱，有冷却）\n新敌：苔甲虫=Shift冲刺撞碎或从上方踩碎 · 雾灯蛾=按住S或C低身从翼下穿过，Shift冲刺可击落", 17, new Color(0.86f, 0.92f, 1f, 0.96f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(900f, 90f), FontStyle.Normal);

            BuildPauseOverlay();
            BuildGameOverOverlay();
            BuildLeaderboardOverlay();
        }

        void BuildPauseOverlay()
        {
            pauseOverlay = UiRect(rootRt, "PauseOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 2400));
            UiKit.Image(pauseOverlay, new Color(0.01f, 0.02f, 0.05f, 0.82f));
            var box = UiKit.PanelBox(pauseOverlay, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(590f, 620f), new Color(0.09f, 0.12f, 0.21f, 0.97f), new Color(1f, 0.85f, 0.4f, 0.50f));
            var title = UiLabel(box, "T", "暂 停", 44, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(460f, 56f));
            UiKit.AddShadow(title, new Color(0f, 0f, 0f, 0.8f), 3f);
            var divider = UiRect(box, "Divider", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(340f, 2f));
            var dvImg = divider.gameObject.AddComponent<Image>(); dvImg.sprite = UiSkins.RoundedSolid; dvImg.type = Image.Type.Sliced; dvImg.color = new Color(1f, 0.85f, 0.4f, 0.28f); dvImg.raycastTarget = false;
            var desc = UiLabel(box, "Desc", "当前积分 " + CurrentScore().ToString("N0") + "　距离 " + Mathf.FloorToInt(maxDistance) + " m\n生命余 " + hearts + " / " + maxHearts + "　历史最佳 " + Mathf.Max(best, CurrentScore()).ToString("N0"), 21, new Color(0.88f, 0.92f, 1f, 0.98f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -112f), new Vector2(520f, 72f), FontStyle.Normal);
            UiKit.AddShadow(desc, new Color(0f, 0f, 0f, 0.55f), 1.5f);
            var labels = new[] { "继续奔跑", "放弃本局（重新开始）", "查看全服排行榜", "返回主菜单" };
            for (var i = 0; i < labels.Length; i++)
            {
                var rt = UiRect(box, "B" + i, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -198f - i * 70f), new Vector2(430f, 56f));
                var bg = i == 1 ? new Color(0.58f, 0.28f, 0.24f) : UiKit.PanelHi;
                var b = UiKit.Button(rt, labels[i], i == 1 ? 20 : 22, bg, UiKit.TextMain);
                if (i == 0) b.onClick.AddListener(ResumeRun); else if (i == 1) b.onClick.AddListener(RestartRun);
                else if (i == 2) b.onClick.AddListener(OpenLeaderboard); else b.onClick.AddListener(GoMenu);
            }
            var hint = UiLabel(box, "Hint", "快捷键：" + KeyBindings.PrimaryName(GameAction.Pause) + " 继续　按提示选择操作", 16, new Color(0.62f, 0.70f, 0.84f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(520f, 24f), FontStyle.Normal);
            pauseOverlay.gameObject.SetActive(false);
        }

        void BuildGameOverOverlay()
        {
            gameOverOverlay = UiRect(rootRt, "GameOverOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 2400));
            UiKit.Image(gameOverOverlay, new Color(0.01f, 0.02f, 0.05f, 0.85f));
            var box = UiKit.PanelBox(gameOverOverlay, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(920, 730), new Color(0.09f, 0.12f, 0.21f, 0.97f), new Color(1f, 0.85f, 0.4f, 0.55f));
            gameOverTitle = UiLabel(box, "Title", "星轨终止", 44, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -38), new Vector2(820, 62));
            UiKit.AddShadow(gameOverTitle, new Color(0f, 0f, 0f, 0.85f), 3.5f);
            gameOverScore = UiLabel(box, "Score", "本局积分  0", 48, new Color(0.88f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -112), new Vector2(820, 66));
            UiKit.AddShadow(gameOverScore, new Color(0f, 0f, 0f, 0.8f), 3f);
            gameOverStats = UiLabel(box, "Stats", "", 24, new Color(0.88f, 0.92f, 1f, 0.98f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -194), new Vector2(840, 104), FontStyle.Normal);
            gameOverBest = UiLabel(box, "Best", "", 25, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -308), new Vector2(820, 36));
            var rankBg = UiRect(box, "RankBg", new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -362), new Vector2(770, 74));
            var rankImg = rankBg.gameObject.AddComponent<Image>(); rankImg.sprite = UiSkins.RoundedPanel; rankImg.type = Image.Type.Sliced; rankImg.color = new Color(0.04f, 0.06f, 0.12f, 0.72f); rankImg.raycastTarget = false;
            gameOverRank = UiLabel(rankBg, "ServerRank", "全服排行榜提交中…", 24, new Color(0.88f, 0.82f, 1f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(750, 60));
            var againRt = UiRect(box, "AgainBtn", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-185, 42), new Vector2(340, 64));
            var again = UiKit.Button(againRt, "再 来 一 次", 25, UiKit.Green, new Color(0.05f, 0.12f, 0.07f, 1f)); again.onClick.AddListener(RestartRun);
            var menuRt = UiRect(box, "MenuBtn", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(185, 42), new Vector2(340, 64));
            var menu = UiKit.Button(menuRt, "返 回 主 菜 单", 24, UiKit.PanelHi, UiKit.TextMain); menu.onClick.AddListener(GoMenu);
            var boardRt = UiRect(box, "BoardBtn", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 116), new Vector2(520, 48));
            var board = UiKit.Button(boardRt, "查 看 全 服 排 行 榜", 21, UiKit.PanelHi, UiKit.TextMain); board.onClick.AddListener(OpenLeaderboard);
            gameOverOverlay.gameObject.SetActive(false);
        }

        void BuildLeaderboardOverlay()
        {
            boardOverlay = UiRect(rootRt, "LeaderboardOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4000, 2400));
            UiKit.Image(boardOverlay, new Color(0.01f, 0.02f, 0.05f, 0.85f));
            var box = UiKit.PanelBox(boardOverlay, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1210, 900), new Color(0.09f, 0.12f, 0.21f, 0.97f), new Color(1f, 0.85f, 0.4f, 0.55f));
            UiLabel(box, "Title", "全服排行榜 · 星轨疾行", 42, new Color(1f, 0.86f, 0.52f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(1080, 56));
            UiLabel(box, "Sub", "同一 LumenTrailPayServer 的全部玩家共享 · 每人只保留最高积分 · 积分 = 距离 + 光屑×10 + 光点×50", 21, new Color(0.76f, 0.88f, 1f, 0.92f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -86), new Vector2(1120, 34), FontStyle.Normal);
            boardStatus = UiLabel(box, "Status", "", 22, new Color(0.85f, 0.93f, 1f, 0.95f), TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -130), new Vector2(1100, 34), FontStyle.Normal);
            boardMyRank = UiLabel(box, "MyRank", "", 22, new Color(1f, 0.86f, 0.52f, 1f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -330), new Vector2(1100, 34), FontStyle.Normal);

            // 表头（box 内部坐标：中心(0.5,0.5) → 绝对相对中心偏移）
            var bx = -600f;
            var header = UiLabel(box, "Header", "排名", 21, new Color(0.62f, 0.74f, 0.92f, 0.94f), TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-546, 245), new Vector2(1060, 32), FontStyle.Bold);
            UiLabel(box, "HeaderUser", "玩家", 21, new Color(0.62f, 0.74f, 0.92f, 0.94f), TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(bx + 162, 245), new Vector2(250, 32), FontStyle.Bold);
            UiLabel(box, "HeaderScore", "最高积分", 21, new Color(0.62f, 0.74f, 0.92f, 0.94f), TextAnchor.MiddleRight, new Vector2(0.5f, 0.5f), new Vector2(1, 0.5f), new Vector2(bx + 570, 245), new Vector2(190, 32), FontStyle.Bold);
            UiLabel(box, "HeaderDetail", "最佳纪录", 21, new Color(0.62f, 0.74f, 0.92f, 0.94f), TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(bx + 614, 245), new Vector2(450, 32), FontStyle.Bold);
            var line = UiRect(box, "LineTop", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(1080, 2));
            UiKit.Image(line, new Color(0.38f, 0.64f, 0.92f, 0.55f));
            for (var i = 0; i < 10; i++)
            {
                var y = 186f - i * 50f;
                var rowBg = UiRect(box, "Row" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(1092, 43));
                UiKit.Image(rowBg, i % 2 == 0 ? new Color(0.10f, 0.14f, 0.27f, 0.75f) : new Color(0.066f, 0.095f, 0.20f, 0.55f));
                boardRanks[i] = UiLabel(box, "Rank" + i, "", 27, new Color(1f, 0.87f, 0.54f, 1f), TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(bx + 12, y), new Vector2(100, 36));
                boardUsers[i] = UiLabel(box, "User" + i, "", 25, new Color(0.93f, 0.97f, 1f, 1f), TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(bx + 162, y), new Vector2(280, 36), FontStyle.Normal);
                boardScores[i] = UiLabel(box, "Score" + i, "", 27, new Color(1f, 0.95f, 0.80f, 1f), TextAnchor.MiddleRight, new Vector2(0.5f, 0.5f), new Vector2(1, 0.5f), new Vector2(bx + 570, y), new Vector2(190, 36));
                boardDetails[i] = UiLabel(box, "Detail" + i, "", 20, new Color(0.70f, 0.84f, 1f, 0.92f), TextAnchor.MiddleLeft, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(bx + 614, y), new Vector2(450, 32), FontStyle.Normal);
                boardRowAssigned[i] = false;
            }
            var refreshRt = UiRect(box, "RefreshBtn", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-190, 16), new Vector2(340, 52));
            var refresh = UiKit.Button(refreshRt, "刷 新 排 行 榜", 22, UiKit.Blue, Color.white); refresh.onClick.AddListener(delegate { if (!boardRefreshBusy) StartCoroutine(FetchBoard()); });
            var closeRt = UiRect(box, "CloseBtn", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(190, 16), new Vector2(340, 52));
            var close = UiKit.Button(closeRt, "返 回 星 轨", 22, UiKit.PanelHi, UiKit.TextMain); close.onClick.AddListener(CloseLeaderboard);
            boardOverlay.gameObject.SetActive(false);
        }
        bool boardRefreshBusy;

        void OpenLeaderboard()
        {
            if (boardOverlay == null) return;
            if (!gameOver && !paused && running && !boardHeldRun) { boardHeldRun = true; Time.timeScale = 0f; }
            ZeroSim();
            boardOverlay.gameObject.SetActive(true);
            if (!boardRefreshBusy) StartCoroutine(FetchBoard());
        }

        void CloseLeaderboard()
        {
            if (boardOverlay == null) return;
            boardOverlay.gameObject.SetActive(false);
            if (boardHeldRun) { boardHeldRun = false; Time.timeScale = paused ? 0f : 1f; }
            Sound.Play("ui");
        }

        IEnumerator FetchBoard()
        {
            boardRefreshBusy = true;
            if (boardStatus != null) { boardStatus.text = "正在连接全服排行榜…（" + ShopApi.Endpoint + "）"; boardStatus.color = new Color(0.82f, 0.9f, 1f, 0.95f); }
            for (var i = 0; i < 10; i++) { if (boardRanks != null) boardRanks[i].text = ""; boardUsers[i].text = ""; boardScores[i].text = ""; boardDetails[i].text = ""; boardRowAssigned[i] = false; }
            if (boardMyRank != null) boardMyRank.text = "";
            EndlessBoardTop top = null; string err = "";
            yield return EndlessLeaderboard.FetchTop(string.IsNullOrEmpty(user) ? "" : user.Trim(), 10,
                delegate(EndlessBoardTop r) { top = r; }, delegate(string e) { err = e; });
            yield return null;
            boardRefreshBusy = false;
            if (top == null)
            {
                if (boardStatus != null) { boardStatus.text = string.IsNullOrEmpty(err) ? "全服榜连接失败：请先启动同端的 LumenTrailPayServer" : err; boardStatus.color = new Color(1f, 0.65f, 0.62f, 0.96f); }
                yield break;
            }
            var entries = top.entries ?? new EndlessBoardEntry[0];
            for (var i = 0; i < entries.Length && i < 10; i++)
            {
                var e = entries[i]; if (e == null) continue;
                boardRanks[i].text = (e.rank > 0 ? "#" + e.rank : "#" + (i + 1));
                boardUsers[i].text = ShortUser(e.user, 12);
                boardScores[i].text = e.score.ToString("N0");
                boardDetails[i].text = "距离 " + e.distance + "m · 光屑 " + e.dust + " · 光点 " + e.lightPoints;
                var mine = !string.IsNullOrEmpty(user) && e.user == user.Trim();
                boardUsers[i].color = mine ? new Color(1f, 0.88f, 0.48f, 1f) : new Color(0.93f, 0.97f, 1f, 1f);
                boardScores[i].color = mine ? new Color(1f, 0.88f, 0.48f, 1f) : new Color(1f, 0.95f, 0.80f, 1f);
                boardRowAssigned[i] = true;
            }
            if (boardStatus != null)
            {
                boardStatus.text = top.total <= 0 ? "全服榜还没有成绩，完成一局星轨疾行即可成为第一名！" : "全服共 " + top.total + " 位玩家上榜 · 仅显示前 10 名 · 服务端时间 " + (top.serverTime ?? "");
                boardStatus.color = new Color(0.80f, 0.94f, 1f, 0.96f);
            }
            if (boardMyRank != null)
            {
                if (!string.IsNullOrEmpty(user) && top.myRank > 0) boardMyRank.text = "我的全服排名：第 " + top.myRank + " 名 / 共 " + top.total + " 人";
                else if (!string.IsNullOrEmpty(user)) boardMyRank.text = "我的账号尚未上榜：跑一局并提交成绩后出现";
                else boardMyRank.text = "未识别登录账号，无法提交或定位我的排名";
            }
        }

        static string ShortUser(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "—";
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }
    }
}
