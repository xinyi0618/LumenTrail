using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 五关各一个的“必须滑铲”机关。每种关卡的胜负规则都不同：
    /// 棘苔(无敌低姿免疫) / 风轨(风压只推非滑铲) / 回声落闸(限时速度) / 裂谷弹射(滑铲蓄速跨壑) / 熔潮追袭(速度逃逸)。
    /// </summary>
    [DefaultExecutionOrder(-45)]
    public class SlideChallenge : MonoBehaviour
    {
        public SlideTrialDef def;

        HeroController[] heroes = new HeroController[0];
        BoxCollider2D gateCollider;
        SpriteRenderer gateFill;
        SpriteRenderer lavaFront;
        TextMesh stateLabel;
        readonly List<SpriteRenderer> fxSprites = new List<SpriteRenderer>();
        readonly List<Vector3> fxBasePos = new List<Vector3>();

        float worldX;
        float leftX, rightX;
        float failTimer;
        float pulse;
        float nextHintTime;
        float nextHazardClear;
        float chaseElapsed;
        float chaseX;
        bool chaseActive;

        public const float ThornGrace = 0.16f;
        public const float BellTimeLimit = 0.42f;
        public const float SlideWindVelocity = -12f;
        public const float LaunchSpeed = 30f;
        public const float ChaseSpeed = 12f;
        /// <summary>机关只作用于贴地滑道：脚底高出所属地面超过 0.18 格即为从上方跳越。</summary>
        public const float GroundFootBand = 0.18f;

        public float WorldCenterX { get { return worldX; } }
        public float LeftWorldX { get { return leftX; } }
        public float RightWorldX { get { return rightX; } }
        /// <summary>机关左右各清出的原危险物安全距离（世界格）。</summary>
        public float ClearMargin { get; private set; }
        public bool ChaseActive { get { return chaseActive; } }
        public float ChaseX { get { return chaseX; } }
        public int BoostCount { get; private set; }

        public static SlideChallenge Build(LevelDef lv, Transform parent)
        {
            if (lv == null || lv.slideTrial == null) return null;
            var go = new GameObject("SlideTrial_" + lv.slideTrial.kind);
            go.transform.SetParent(parent, false);
            var trial = go.AddComponent<SlideChallenge>();
            trial.def = lv.slideTrial;
            trial.worldX = LevelCatalog.OriginX + trial.def.x;
            trial.leftX = trial.worldX - trial.def.width * 0.5f;
            trial.rightX = trial.worldX + trial.def.width * 0.5f;
            trial.transform.position = new Vector3(trial.worldX, trial.def.floorY, 0f);
            trial.Setup();
            return trial;
        }

        void Setup()
        {
            heroes = FindObjectsOfType<HeroController>();
            ClearLocalHazards();
            switch (def.kind)
            {
                case SlideTrialKind.ThornStrip: BuildThornStrip(); break;
                case SlideTrialKind.WindRail: BuildWindRail(); break;
                case SlideTrialKind.BellTimer: BuildBellTimer(); break;
                case SlideTrialKind.Launch: BuildLaunch(); break;
                case SlideTrialKind.LavaChase: BuildLavaChase(); break;
            }
        }

        void ClearLocalHazards()
        {
            // 所有必滑机关统一保留“进场助跑 + 机关 + 出门落地/起跳”的完整安全走廊：
            // 走廊里的旧弹簧/甲虫/灯蛾/地刺全部移除。第二关旧弹簧和出口敌人最多，留 4.2 格；滑索落点后紧接高台，留 4 格。
            switch (def.kind)
            {
                case SlideTrialKind.ThornStrip: ClearMargin = 3.0f; break;
                case SlideTrialKind.WindRail: ClearMargin = 4.2f; break;
                case SlideTrialKind.BellTimer: ClearMargin = 3.0f; break;
                case SlideTrialKind.Launch: ClearMargin = 4.0f; break;
                case SlideTrialKind.LavaChase: ClearMargin = 3.2f; break;
                default: ClearMargin = 3.0f; break;
            }
            var margin = ClearMargin;
            foreach (var h in FindObjectsOfType<SpikeHazard>())
            {
                if (h == null) continue;
                var p = h.transform.position;
                if (p.x >= leftX - margin && p.x <= rightX + margin)
                    Destroy(h.gameObject);
            }
            foreach (var e in FindObjectsOfType<BeetleEnemy>())
            {
                if (e == null) continue;
                var p = e.transform.position;
                if (p.x >= leftX - margin && p.x <= rightX + margin)
                    Destroy(e.gameObject);
            }
            foreach (var e in FindObjectsOfType<MothEnemy>())
            {
                if (e == null) continue;
                var p = e.transform.position;
                if (p.x >= leftX - margin && p.x <= rightX + margin) Destroy(e.gameObject);
            }
            foreach (var e in FindObjectsOfType<SpringPad>())
            {
                if (e == null) continue;
                var p = e.transform.position;
                if (p.x >= leftX - margin && p.x <= rightX + margin)
                    Destroy(e.gameObject);
            }
        }

        // ------------------------------------------------------------ 五种独立机关的场景搭建
        void BuildThornStrip()
        {
            FlattenThornApproach();
            MakeSprite(transform, "ThornSlickBand", Art.Get("particle"), new Vector3(0f, 0.06f, 0f),
                new Vector2(def.width, 0.14f), new Color(0.28f, 0.7f, 0.5f, 0.42f), 3);
            var count = Mathf.CeilToInt(def.width / 0.58f);
            for (var i = 0; i < count; i++)
            {
                var x = -def.width * 0.5f + (i + 0.5f) * def.width / count;
                MakeSprite(transform, "Thorn_" + i, Art.Get("spike"), new Vector3(x, 0.24f, 0f),
                    new Vector2(0.54f, 0.54f), i % 2 == 0 ? new Color(0.5f, 0.95f, 0.66f, 1f) : new Color(0.82f, 0.55f, 0.95f, 1f), 4);
            }
            AddWorldLabel(def.name + "\n按住 C 滑铲滑过去", new Vector3(0f, 2.65f, 0f), 0.055f, new Color(0.72f, 1f, 0.78f));
        }

        /// <summary>
        /// 第一关滑道起点原来贴着 34~37 列的一格高台：从台上走下来会先落到 x≈39，
        /// 而棘苔从 38.1 就开始了，几乎一落地就踩刺。这里把 34~37 列的顶层地块 +
        /// 高台上的装饰去掉，给滑道前留出连续的平地站立/助跑区（不再需要先掉一个台阶）。
        /// </summary>
        void FlattenThornApproach()
        {
            var terrain = GameObject.Find("Level/Terrain");
            if (terrain != null)
            {
                foreach (Transform child in terrain.transform)
                {
                    var parts = child.name.Split('_');
                    int c, r;
                    if (parts.Length < 3 || !int.TryParse(parts[1], out c) || !int.TryParse(parts[2], out r)) continue;
                    if (c >= 34 && c <= 37 && r == 1) child.gameObject.SetActive(false);
                }
            }

            // 高台顶上的小树/草等会悬在新地面之上，一并隐藏；收集品/灯芯在别的分组，不受影响。
            var decor = GameObject.Find("Level/Decorations");
            if (decor != null)
            {
                var leftGrid = def.x - def.width * 0.5f;
                foreach (var sr0 in decor.GetComponentsInChildren<SpriteRenderer>())
                {
                    var gridX = sr0.transform.position.x - LevelCatalog.OriginX;
                    if (gridX >= 33.5f && gridX <= leftGrid - 0.05f && sr0.transform.position.y <= def.floorY + 4f)
                        sr0.gameObject.SetActive(false);
                }
            }
            Physics2D.SyncTransforms();
        }

        void BuildWindRail()
        {
            var count = 6;
            for (var i = 0; i < count; i++)
            {
                var fx = MakeSprite(transform, "WindRail_" + i, Art.Get("cloud_0"),
                    new Vector3(-def.width * 0.5f + (i + 0.5f) * def.width / count, 0.85f + (i % 2) * 0.25f, 0f),
                    new Vector2(0.55f, 1.55f + (i % 2) * 0.25f), new Color(0.42f, 0.92f, 1f, 0.30f), 5);
                if (fx != null) { fxSprites.Add(fx); fxBasePos.Add(fx.transform.localPosition); }
            }
            AddWorldLabel(def.name + "\n按住 C 滑铲切线", new Vector3(0f, 2.75f, 0f), 0.055f, new Color(0.68f, 0.95f, 1f));
        }

        void BuildBellTimer()
        {
            var gate = new GameObject("EchoFallGate");
            gate.transform.SetParent(transform, false);
            gate.transform.localPosition = new Vector3(def.width * 0.5f, 2.6f, 0f);
            gateCollider = gate.AddComponent<BoxCollider2D>();
            gateCollider.size = new Vector2(0.32f, 5.2f);
            gateCollider.enabled = false;
            gateFill = MakeSprite(gate.transform, "GateFill", Art.Get("particle"), Vector3.zero,
                new Vector2(0.26f, 5.2f), new Color(1f, 0.8f, 0.36f, 0.78f), 6);
            MakeSprite(gate.transform, "EchoBell", Art.Get("deco_lantern"), new Vector3(0f, 2.45f, 0f),
                Vector2.one * 1.4f, new Color(1f, 0.86f, 0.45f, 1f), 11);
            AddWorldLabel(def.name + "\n按住 C 滑铲 0.42 秒内冲出去", new Vector3(-0.65f, 2.85f, 0f), 0.052f, new Color(1f, 0.86f, 0.48f));
            stateLabel = MakeWorldLabel("回声落闸 · 等滑铲挑战者", new Vector3(0f, 1.8f, 0f), 0.06f, new Color(1f, 0.88f, 0.52f));
        }

        void BuildLaunch()
        {
            // 挖出真实裂谷，右侧地形消失；垫子与地面保留在裂隙左侧。
            var terrain = GameObject.Find("Level/Terrain");
            if (terrain != null)
            {
                var children = new List<Transform>();
                foreach (Transform child in terrain.transform) children.Add(child);
                foreach (var child in children)
                {
                    var parts = child.name.Split('_');
                    int c;
                    if (parts.Length < 3 || !int.TryParse(parts[1], out c)) continue;
                    var tileWorldX = LevelCatalog.OriginX + c;
                    if (tileWorldX >= leftX - 0.1f && tileWorldX <= rightX + 0.1f) child.gameObject.SetActive(false);
                }
            }
            var decor = GameObject.Find("Level/Decorations");
            if (decor != null)
            {
                foreach (var sr0 in decor.GetComponentsInChildren<SpriteRenderer>())
                {
                    var p = sr0.transform.position;
                    if (p.x >= leftX - 0.2f && p.x <= rightX + 0.2f && p.y < def.floorY + 4f)
                        sr0.gameObject.SetActive(false);
                }
            }
            var padLocalX = def.padX - def.x;
            MakeSprite(transform, "SlidePadGlow", Art.Get("particle"), new Vector3(padLocalX, 0.07f, 0f),
                new Vector2(1.1f, 0.18f), new Color(0.38f, 1f, 0.82f, 0.72f), 5);
            MakeSprite(transform, "SlidePadArrow", Art.Get("dust_1"), new Vector3(padLocalX, 0.36f, 0f),
                new Vector2(0.78f, 0.78f), new Color(0.68f, 1f, 0.9f, 1f), 6);
            AddWorldLabel(def.name + "\n在发光檐上按 C 滑铲弹射", new Vector3(-1.0f, 2.85f, 0f), 0.052f, new Color(0.68f, 1f, 0.9f));
            Physics2D.SyncTransforms();
        }

        void BuildLavaChase()
        {
            var count = 5;
            for (var i = 0; i < count; i++)
            {
                var fx = MakeSprite(transform, "ChaseEmber_" + i, Art.Get("particle"),
                    new Vector3(-def.width * 0.5f + (i + 0.5f) * def.width / count, 0.9f + (i % 2) * 0.2f, 0f),
                    new Vector2(0.45f, 1.8f), new Color(1f, 0.38f, 0.12f, 0.17f), 4);
                if (fx != null) { fxSprites.Add(fx); fxBasePos.Add(fx.transform.localPosition); }
            }
            lavaFront = MakeSprite(transform, "ChaseLavaFront", Art.Get("particle"), new Vector3(-def.width * 0.5f, 1.35f, 0f),
                new Vector2(0.58f, 3.1f), new Color(1f, 0.24f, 0.07f, 0.92f), 8);
            if (lavaFront != null) lavaFront.enabled = false;
            AddWorldLabel(def.name + "\n踏入后按住 C 滑铲冲出熔潮", new Vector3(0f, 2.95f, 0f), 0.055f, new Color(1f, 0.78f, 0.48f));
            stateLabel = MakeWorldLabel("追焰滑道 · 踏入即开始追赶", new Vector3(0f, 1.75f, 0f), 0.06f, new Color(1f, 0.72f, 0.42f));
        }

        // ------------------------------------------------------------ 运行时判定
        void Update()
        {
            if (heroes == null || heroes.Length == 0) heroes = FindObjectsOfType<HeroController>();
            // 巡逻中的甲虫也可能从走廊外走进安全区；持续清理，避免过一会又出现“刚出机关撞怪”。
            if (Time.time >= nextHazardClear)
            {
                nextHazardClear = Time.time + 0.25f;
                ClearLocalHazards();
            }
            pulse += Time.deltaTime;
            if (fxSprites.Count > 0)
            {
                for (var i = 0; i < fxSprites.Count; i++)
                {
                    if (fxSprites[i] == null) continue;
                    var p = fxBasePos[i];
                    p.x += Mathf.Sin(pulse * 3f + i) * 0.12f;
                    p.y += Mathf.Sin(pulse * 2.1f + i * 0.6f) * 0.1f;
                    fxSprites[i].transform.localPosition = p;
                    var c = fxSprites[i].color;
                    c.a = 0.15f + Mathf.Sin(pulse * 2.6f + i) * 0.05f;
                    fxSprites[i].color = c;
                }
            }
            if (def.kind == SlideTrialKind.ThornStrip) UpdateThornStrip();
            else if (def.kind == SlideTrialKind.WindRail) UpdateWindRail();
            else if (def.kind == SlideTrialKind.BellTimer) UpdateBellTimer();
            else if (def.kind == SlideTrialKind.Launch) UpdateLaunch();
            else if (def.kind == SlideTrialKind.LavaChase) UpdateLavaChase(Time.deltaTime);
        }

        void Hint()
        {
            if (Time.time < nextHintTime) return;
            nextHintTime = Time.time + 8f;
            if (GameManager.Instance != null) GameManager.Instance.Toast("【" + def.name + "】" + def.hint);
        }

        HeroController[] HeroesInX(float extraLeft, float extraRight)
        {
            var list = new List<HeroController>();
            foreach (var h in heroes)
            {
                if (h == null) continue;
                if (h.FeetY > def.floorY + GroundFootBand) continue;
                var x = h.transform.position.x;
                if (x >= leftX - extraLeft && x <= rightX + extraRight) list.Add(h);
            }
            return list.ToArray();
        }

        void FailMessage(string msg)
        {
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return;
            if (GameManager.Instance.IsInvulnerable)
            {
                GameManager.Instance.RespawnToCheckpoint();
                GameManager.Instance.Toast(msg);
            }
            else GameManager.Instance.DamageHero(1, msg);
        }

        void UpdateThornStrip()
        {
            var inside = HeroesInX(0f, 0f);
            var allSliding = inside.Length > 0;
            foreach (var h in inside)
            {
                h.SuppressNonSlideFor(0.12f);
                if (!h.IsSliding) allSliding = false;
            }
            if (inside.Length > 0) Hint();
            if (inside.Length == 0 || allSliding) failTimer = 0f;
            else
            {
                failTimer += Time.deltaTime;
                if (failTimer >= ThornGrace)
                {
                    failTimer = 0f;
                    FailMessage("被棘苔刺到：棘苔滑道要按住 C 滑铲；只有滑行的无敌低姿能穿过");
                }
            }
        }

        void UpdateWindRail()
        {
            var inside = HeroesInX(0f, 0f);
            foreach (var h in heroes)
                if (h != null && System.Array.IndexOf(inside, h) < 0) h.ClearSlideTrialWind();
            foreach (var h in inside)
            {
                h.SuppressNonSlideFor(0.12f);
                if (!h.IsSliding) h.ApplySlideTrialWind(SlideWindVelocity, Time.time + 0.15f);
            }
            if (inside.Length > 0) Hint();
        }

        void UpdateBellTimer()
        {
            var inside = HeroesInX(0.02f, 0.02f);
            foreach (var h in inside) h.SuppressNonSlideFor(0.12f);
            if (inside.Length > 0) Hint();
            if (inside.Length == 0)
            {
                failTimer = 0f;
                if (gateCollider != null) gateCollider.enabled = false;
                if (gateFill != null) gateFill.color = new Color(1f, 0.8f, 0.36f, 0.25f);
            }
            else
            {
                failTimer += Time.deltaTime;
                var warn = Mathf.Clamp01(failTimer / BellTimeLimit);
                if (gateFill != null) gateFill.color = new Color(1f, Mathf.Lerp(0.8f, 0.25f, warn), 0.26f, 0.3f + warn * 0.65f);
                if (stateLabel != null)
                {
                    stateLabel.text = "回声落闸 " + Mathf.Max(0f, BellTimeLimit - failTimer).ToString("0.00") + "s · 按住 C！";
                    stateLabel.color = new Color(1f, Mathf.Lerp(0.86f, 0.25f, warn), 0.32f);
                }
                if (failTimer >= BellTimeLimit)
                {
                    failTimer = 0f;
                    if (gateCollider != null) gateCollider.enabled = true;
                    if (GameManager.Instance != null && !GameManager.Instance.IsGameOver)
                    {
                        GameManager.Instance.RespawnToCheckpoint();
                        GameManager.Instance.Toast("回声落闸！在廊内超过 0.42 秒——必须按住 C 滑铲一口气冲过去");
                    }
                }
            }
        }

        void UpdateLaunch()
        {
            var padWorld = LevelCatalog.OriginX + def.padX;
            var inside = new List<HeroController>();
            foreach (var h in heroes)
            {
                if (h == null) continue;
                var x = h.transform.position.x;
                if (h.FeetY > def.floorY + GroundFootBand) continue;
                // 裂隙右岸只有一格落脚地，右岸后紧接高台；出口外只保留 0.35 格禁跳区，落地后要能立即起跳。
                if (x >= padWorld - 0.7f && x <= rightX + 0.35f) inside.Add(h);
            }
            foreach (var h in inside)
            {
                h.SuppressNonSlideFor(0.12f);
                if (h.IsSliding && Mathf.Abs(h.transform.position.x - padWorld) <= 0.64f)
                {
                    h.BoostSlide(LaunchSpeed, 0.9f);
                    BoostCount++;
                }
            }
            if (inside.Count > 0) Hint();
        }

        void UpdateLavaChase(float dt)
        {
            var inside = HeroesInX(0f, 0f);
            foreach (var h in inside) h.SuppressNonSlideFor(0.12f);
            if (inside.Length > 0) Hint();
            if (!chaseActive)
            {
                if (inside.Length > 0)
                {
                    chaseActive = true;
                    chaseElapsed = 0f;
                    chaseX = leftX;
                }
            }
            else if (inside.Length == 0)
            {
                chaseActive = false;
            }
            else
            {
                chaseElapsed += dt;
                chaseX = leftX + ChaseSpeed * chaseElapsed;
                var caught = false;
                foreach (var h in inside)
                {
                    if (h.transform.position.x < chaseX - 0.05f) { caught = true; break; }
                }
                if (caught)
                {
                    chaseActive = false;
                    FailMessage("被熔心追潮吞没：追焰滑道要按住 C 滑铲，站跑和蹲行都跑不过熔潮");
                }
            }
            if (lavaFront != null)
            {
                lavaFront.enabled = chaseActive;
                if (chaseActive)
                {
                    var lx = Mathf.Clamp(chaseX - worldX, -def.width * 0.5f - 0.1f, def.width * 0.5f + 0.5f);
                    lavaFront.transform.localPosition = new Vector3(lx, 1.35f, 0f);
                }
            }
            if (stateLabel != null)
                stateLabel.text = chaseActive ? "熔潮追来了！按住 C 滑铲别停" : "追焰滑道 · 踏入即开始追赶";
        }

        // ------------------------------------------------------------ 视觉工具
        static SpriteRenderer MakeSprite(Transform parent, string name, Sprite sprite, Vector3 localPos, Vector2 scale, Color color, int order)
        {
            if (sprite == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        static Font BuiltInFont()
        {
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (f == null) { try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            return f;
        }

        TextMesh MakeWorldLabel(string text, Vector3 localPos, float charSize, Color color)
        {
            var go = new GameObject("WorldLabel");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 44;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var f = BuiltInFont();
            if (f != null)
            {
                tm.font = f;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null) { mr.sharedMaterial = f.material; mr.sortingOrder = 12; }
            }
            return tm;
        }

        void AddWorldLabel(string text, Vector3 localPos, float charSize, Color color)
        {
            MakeWorldLabel(text, localPos, charSize, color);
        }
    }
}
