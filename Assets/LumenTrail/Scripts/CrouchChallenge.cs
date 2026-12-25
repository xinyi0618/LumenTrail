using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 五关各一个的“必须下蹲”机关。
    /// 运行时根据 LevelDef.crouchTrial 搭建，不改动旧场景里已有的敌人/地形引用。
    /// 每个机关都有不同的交互规则；不只是视觉换皮。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class CrouchChallenge : MonoBehaviour
    {
        public CrouchTrialDef def;

        HeroController[] heroes = new HeroController[0];
        BoxCollider2D barrier;
        BoxCollider2D bridgeCollider;
        SpriteRenderer barrierFill;
        SpriteRenderer barrierOutline;
        SpriteRenderer bridgeGhost;
        SpriteRenderer bridgeSolid;
        TextMesh mainLabel;
        TextMesh stateLabel;
        SpriteRenderer runeRing;
        readonly List<SpriteRenderer> fxSprites = new List<SpriteRenderer>();
        readonly List<Vector3> fxBasePos = new List<Vector3>();

        float charge;
        float burnTimer;
        float nextHintTime;
        float nextHazardClear;
        float pulse;
        float worldX;
        float leftX, rightX;
        bool bridgeSolidState;

        public const float EchoChargeSeconds = 1.2f;
        public const float EmberStandLimit = 0.35f;
        public const float CrouchWindVelocity = -12f;
        /// <summary>机关只作用于贴地低姿带：脚底高出所属地面超过 0.18 格即为从上方跳越。</summary>
        public const float GroundFootBand = 0.18f;

        public bool BarrierOpen { get; private set; }
        public bool BridgeSolid { get { return bridgeSolidState; } }
        public float Charge01 { get { return Mathf.Clamp01(charge / EchoChargeSeconds); } }
        public float Burn01 { get { return Mathf.Clamp01(burnTimer / EmberStandLimit); } }
        public float WorldCenterX { get { return worldX; } }
        public float LeftWorldX { get { return leftX; } }
        public float RightWorldX { get { return rightX; } }
        /// <summary>机关左右各清出的原危险物安全距离（世界格）。</summary>
        public float ClearMargin { get; private set; }

        public static CrouchChallenge Build(LevelDef lv, Transform parent)
        {
            if (lv == null || lv.crouchTrial == null) return null;
            var go = new GameObject("CrouchTrial_" + lv.crouchTrial.kind);
            go.transform.SetParent(parent, false);
            var trial = go.AddComponent<CrouchChallenge>();
            trial.def = lv.crouchTrial;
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
                case CrouchTrialKind.LowTunnel: BuildLowTunnel(); break;
                case CrouchTrialKind.WindSweep: BuildWindSweep(); break;
                case CrouchTrialKind.EchoSeal: BuildEchoSeal(); break;
                case CrouchTrialKind.ShadowBridge: BuildShadowBridge(); break;
                case CrouchTrialKind.EmberHaze: BuildEmberHaze(); break;
            }
        }

        void ClearLocalHazards()
        {
            // 所有必蹲机关统一保留“进场助跑 + 机关 + 出门落地”的完整安全走廊：
            // 走廊里的旧弹簧/甲虫/灯蛾/地刺全部移除，避免任何一关出口紧贴旧危险物导致跳不起来或刚出门就挨打。
            switch (def.kind)
            {
                case CrouchTrialKind.LowTunnel: ClearMargin = 3.0f; break;
                case CrouchTrialKind.WindSweep: ClearMargin = 4.2f; break;
                case CrouchTrialKind.EchoSeal: ClearMargin = 3.0f; break;
                case CrouchTrialKind.ShadowBridge: ClearMargin = 4.5f; break;
                case CrouchTrialKind.EmberHaze: ClearMargin = 3.0f; break;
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
                if (p.x >= leftX - margin && p.x <= rightX + margin) Destroy(e.gameObject);
            }
        }

        // ------------------------------------------------------------ 场景搭建
        void BuildLowTunnel()
        {
            // 上方是一整面矮崖：站立(碰撞高1.35)撞头，蹲下(碰撞高0.72)可通过；跳不过悬崖。
            var solidBottom = 1.10f;
            var solidHeight = 8.0f;
            var wall = new GameObject("MossOverhang");
            wall.transform.SetParent(transform, false);
            wall.transform.localPosition = new Vector3(0f, solidBottom + solidHeight * 0.5f, 0f);
            var col = wall.AddComponent<BoxCollider2D>();
            col.size = new Vector2(def.width, solidHeight);

            var cols = Mathf.Max(1, Mathf.RoundToInt(def.width));
            for (var cx = 0; cx < cols; cx++)
            {
                var tx = -def.width * 0.5f + (cx + 0.5f);
                for (var row = 0; row < 8; row++)
                {
                    var key = row == 7 ? "ground_top" : "ground_fill";
                    var sr = MakeSprite(wall.transform, "MossT" + cx + "_" + row, Art.Get(key),
                        new Vector3(tx, -solidHeight * 0.5f + 0.5f + row, 0f), Vector2.one,
                        row == 7 ? new Color(0.58f, 0.85f, 0.56f, 1f) : new Color(0.34f, 0.55f, 0.48f, 1f), 4);
                    if (sr != null) sr.flipY = row == 0;
                }
                // 洞口上沿垂下的苔须（纯视觉，不挡路）
                for (var k = 0; k < 2; k++)
                {
                    var gx = tx + (k == 0 ? -0.22f : 0.27f);
                    var grass = MakeSprite(transform, "MossDrip", Art.Get("grass"),
                        new Vector3(gx, solidBottom + 0.15f - 0.32f * k, 0f),
                        new Vector2(0.55f, 0.72f + 0.25f * k), new Color(0.36f, 0.85f, 0.46f, 0.92f), 5);
                    if (grass != null) grass.transform.localRotation = Quaternion.Euler(0f, 0f, 180f);
                }
            }
            AddWorldLabel(def.name + "\n按住 S 下蹲", new Vector3(-def.width * 0.5f - 1.55f, 2.2f, 0f), 0.055f, new Color(0.82f, 1f, 0.72f));
        }

        void BuildWindSweep()
        {
            // 逆风只卷站姿：地标是青色风纹；蹲下后风压判定被跳过。
            var count = 6;
            for (var i = 0; i < count; i++)
            {
                var fx = MakeSprite(transform, "GaleStreak_" + i, Art.Get("cloud_0"),
                    new Vector3(-def.width * 0.5f + (i + 0.5f) * def.width / count, 2.7f + (i % 3) * 0.55f, 0f),
                    new Vector2(0.42f, 4.8f + (i % 3) * 0.4f), new Color(0.45f, 0.9f, 1f, 0.18f), 5);
                if (fx != null) { fxSprites.Add(fx); fxBasePos.Add(fx.transform.localPosition); }
            }
            AddWorldLabel(def.name + "\n按住 S 低伏顶风", new Vector3(0f, 3.35f, 0f), 0.055f, new Color(0.7f, 0.94f, 1f));
        }

        void BuildEchoSeal()
        {
            // 钟印：蹲下在印上蓄能 1.2 秒 → 高屏障永久升起。屏障足够高，无法跳过。
            var gateLocalX = def.gateX - def.x;
            runeRing = MakeSprite(transform, "EchoRune", Art.Get("ring"),
                new Vector3(0f, 0.42f, 0f), new Vector2(0.82f, 0.26f), new Color(1f, 0.78f, 0.3f, 0.85f), 4);
            var runeBase = MakeSprite(transform, "EchoRuneGlow", Art.Get("particle"),
                new Vector3(0f, 0.08f, 0f), new Vector2(def.width, 0.12f), new Color(1f, 0.72f, 0.26f, 0.32f), 3);
            if (runeBase != null) runeBase.name = "EchoRuneBase";

            var gate = new GameObject("EchoBarrier");
            gate.transform.SetParent(transform, false);
            gate.transform.localPosition = new Vector3(gateLocalX, 6f, 0f);
            barrier = gate.AddComponent<BoxCollider2D>();
            barrier.size = new Vector2(0.52f, 12f);
            barrierFill = MakeSprite(gate.transform, "Fill", Art.Get("particle"),
                new Vector3(0f, 0f, 0f), new Vector2(0.48f, 12f), new Color(1f, 0.78f, 0.28f, 0.28f), 5);
            barrierOutline = MakeSprite(gate.transform, "Outline", Art.Get("particle"),
                new Vector3(0f, 0f, 0f), new Vector2(0.12f, 12f), new Color(1f, 0.94f, 0.6f, 0.85f), 6);
            MakeSprite(gate.transform, "Bell", Art.Get("deco_lantern"),
                new Vector3(0f, 4.8f, 0f), new Vector2(1.6f, 1.6f), new Color(1f, 0.82f, 0.35f, 1f), 11);

            AddWorldLabel(def.name + "\n按住 S 蹲下蓄能", new Vector3(gateLocalX - 1.75f, 2.8f, 0f), 0.055f, new Color(1f, 0.86f, 0.48f));
            stateLabel = MakeWorldLabel("钟印 0%", new Vector3(0f, 1.75f, 0f), 0.06f, new Color(1f, 0.88f, 0.52f));
        }

        void BuildShadowBridge()
        {
            // 把本段原本的地面瓦片拿掉，留下真实裂隙；桥碰撞体只在玩家按住下蹲时启用。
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

            var span = new GameObject("MoonShadowSpan");
            span.transform.SetParent(transform, false);
            span.transform.localPosition = new Vector3(0f, -0.15f, 0f);
            bridgeCollider = span.AddComponent<BoxCollider2D>();
            bridgeCollider.size = new Vector2(def.width + 0.35f, 0.30f);
            bridgeCollider.enabled = false;
            bridgeGhost = MakeSprite(span.transform, "Ghost", Art.Get("particle"),
                Vector3.zero, new Vector2(def.width + 0.35f, 0.30f), new Color(0.45f, 0.72f, 1f, 0.20f), 3);
            bridgeSolid = MakeSprite(span.transform, "Solid", Art.Get("platform_thin_m"),
                Vector3.zero, new Vector2(def.width / 1f, 1f), new Color(0.55f, 0.86f, 1f, 0.95f), 4);
            // platform_thin_m 的可见顶面在其中心上方 +0.5 格。此前它放在本机关中心上方
            // 0.15 格（世界 y=.5 的中心）→ 可见顶面竟在 y=1.0，比两侧地面(.5)和碰撞顶(.5)高半格。
            // 放到相对 span 的 -0.35 格：中心落在世界 y=0，可见顶面正好 y=.5，与两侧地形顶面/桥碰撞体齐平。
            bridgeSolid.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            bridgeSolid.enabled = false;

            AddWorldLabel(def.name + "\n按住 S 蹲行渡影", new Vector3(0f, 2.7f, 0f), 0.055f, new Color(0.72f, 0.9f, 1f));
            Physics2D.SyncTransforms();
        }

        void BuildEmberHaze()
        {
            // 热浪悬在站姿高度；热值累积 0.35 秒灼伤。蹲下就降温，不能冲刺/滑铲/跳过。
            var count = 7;
            for (var i = 0; i < count; i++)
            {
                var fx = MakeSprite(transform, "EmberVeil_" + i, Art.Get("particle"),
                    new Vector3(-def.width * 0.5f + (i + 0.5f) * def.width / count, 2.2f + (i % 3) * 0.28f, 0f),
                    new Vector2(0.38f, 4.0f + (i % 2) * 0.8f), new Color(1f, 0.34f, 0.13f, 0.16f), 5);
                if (fx != null) { fxSprites.Add(fx); fxBasePos.Add(fx.transform.localPosition); }
            }
            AddWorldLabel(def.name + "\n全程按住 S 下蹲", new Vector3(0f, 3.35f, 0f), 0.055f, new Color(1f, 0.76f, 0.42f));
            stateLabel = MakeWorldLabel("余烬热浪 · 蹲行降温", new Vector3(0f, 1.8f, 0f), 0.06f, new Color(1f, 0.65f, 0.32f));
        }

        // ------------------------------------------------------------ 运行时判定
        void Update()
        {
            if (heroes == null || heroes.Length == 0) heroes = FindObjectsOfType<HeroController>();
            // 甲虫会巡逻：起始点刚好在安全走廊外的怪也可能走进来。持续清扫，保证入口/出口安全区始终有效。
            if (Time.time >= nextHazardClear)
            {
                nextHazardClear = Time.time + 0.25f;
                ClearLocalHazards();
            }
            pulse += Time.deltaTime;
            var dt = Time.deltaTime;
            if (def.kind == CrouchTrialKind.WindSweep || def.kind == CrouchTrialKind.EmberHaze)
            {
                for (var i = 0; i < fxSprites.Count; i++)
                {
                    if (fxSprites[i] == null) continue;
                    var p = fxBasePos[i];
                    p.x += Mathf.Sin(pulse * (def.kind == CrouchTrialKind.WindSweep ? 2.8f : 1.7f) + i) * 0.12f;
                    p.y += Mathf.Sin(pulse * 1.6f + i * 0.7f) * 0.12f;
                    fxSprites[i].transform.localPosition = p;
                    var c = fxSprites[i].color;
                    c.a = (def.kind == CrouchTrialKind.WindSweep ? 0.15f : 0.13f) + Mathf.Sin(pulse * 2.2f + i) * 0.04f;
                    fxSprites[i].color = c;
                }
            }
            if (def.kind == CrouchTrialKind.LowTunnel) UpdateLowTunnel();
            else if (def.kind == CrouchTrialKind.WindSweep) UpdateWindSweep();
            else if (def.kind == CrouchTrialKind.EchoSeal) UpdateEchoSeal(dt);
            else if (def.kind == CrouchTrialKind.ShadowBridge) UpdateShadowBridge();
            else if (def.kind == CrouchTrialKind.EmberHaze) UpdateEmberHaze(dt);
        }

        void Hint()
        {
            if (Time.time < nextHintTime) return;
            nextHintTime = Time.time + 8f;
            if (GameManager.Instance != null) GameManager.Instance.Toast("【" + def.name + "】" + def.hint);
        }

        HeroController[] HeroesInZone(float extra, float minLocalY = -0.8f, float maxLocalY = 9f)
        {
            return HeroesInZone(extra, extra, minLocalY, maxLocalY);
        }

        HeroController[] HeroesInZone(float extraLeft, float extraRight, float minLocalY, float maxLocalY)
        {
            var list = new List<HeroController>();
            foreach (var h in heroes)
            {
                if (h == null) continue;
                if (h.FeetY > def.floorY + GroundFootBand) continue;
                var p = h.transform.position;
                var localX = p.x - worldX;
                var localY = p.y - def.floorY;
                if (localX >= -def.width * 0.5f - extraLeft && localX <= def.width * 0.5f + extraRight &&
                    localY >= minLocalY && localY <= maxLocalY)
                    list.Add(h);
            }
            return list.ToArray();
        }

        void UpdateLowTunnel()
        {
            // 左侧多留禁动作区拦截滑铲偷入；出口右侧只多留 0.35 格，让她刚钻出苔帘就能起跳离开。
            var inside = HeroesInZone(1.05f, 0.35f, -0.8f, 2.2f);
            foreach (var h in inside) h.SuppressManeuversFor(0.12f);
            if (inside.Length > 0) Hint();
        }

        void UpdateWindSweep()
        {
            var inside = HeroesInZone(0.15f, -0.8f, 20f);
            foreach (var h in heroes)
                if (h != null && Array.IndexOf(inside, h) < 0) h.ClearCrouchTrialWind();
            foreach (var h in inside)
            {
                h.SuppressManeuversFor(0.12f);
                if (!h.IsCrouching) h.ApplyCrouchTrialWind(CrouchWindVelocity, Time.time + 0.15f);
            }
            if (inside.Length > 0) Hint();
        }

        void UpdateEchoSeal(float dt)
        {
            if (BarrierOpen) return;
            var anyNear = false;
            foreach (var h in HeroesInZone(0.55f, -0.8f, 1.7f))
            {
                // 靠近钟印/屏障的区域一律禁止借冲刺或滑铲从侧面/上方绕过。
                h.SuppressManeuversFor(0.12f);
                anyNear = true;
                if (Mathf.Abs(h.transform.position.x - worldX) <= def.width * 0.5f &&
                    h.IsGrounded && h.IsCrouching)
                    charge += dt;
            }
            if (anyNear) Hint();
            if (!anyNear || charge <= 0f) charge = Mathf.Max(0f, charge - dt * 0.8f);
            if (charge >= EchoChargeSeconds)
            {
                BarrierOpen = true;
                if (barrier != null) barrier.enabled = false;
                if (barrierFill != null) barrierFill.color = new Color(1f, 0.82f, 0.35f, 0.10f);
                if (barrierOutline != null) barrierOutline.color = new Color(1f, 0.95f, 0.65f, 0.40f);
                if (runeRing != null) runeRing.color = new Color(0.6f, 1f, 0.66f, 0.95f);
                if (GameManager.Instance != null) GameManager.Instance.Toast("钟声蓄满：回声屏障升起，前方通路打开！");
                Sound.Play("checkpoint");
            }
            if (runeRing != null)
                runeRing.transform.localScale = new Vector3(0.82f + Charge01 * 0.15f, 0.26f + Charge01 * 0.12f, 1f);
            if (stateLabel != null)
                stateLabel.text = BarrierOpen ? "钟声已满 · 屏障已开" : "钟印 " + Mathf.RoundToInt(Charge01 * 100f) + "%";
        }

        void UpdateShadowBridge()
        {
            // 入口左侧足够长（覆盖检查点一带），出口右侧只留 0.6 格，过桥后立刻能跳，不会撞上 x=44 的旧地刺。
            var inside = HeroesInZone(2.6f, 0.6f, -2.5f, 7f);
            var anyCrouching = false;
            foreach (var h in inside)
            {
                h.SuppressManeuversFor(0.12f);
                // 落地后的 0.17 秒内 IsCrouching 会因 Landing 动画暂时为 false；
                // 只要还按着下蹲键并且已经站稳，影桥就必须继续承托，不能把玩家“吃掉”。
                if (h.CrouchInputHeld && h.IsGrounded) anyCrouching = true;
            }
            bridgeSolidState = anyCrouching;
            if (bridgeCollider != null) bridgeCollider.enabled = anyCrouching;
            if (bridgeSolid != null) bridgeSolid.enabled = anyCrouching;
            if (bridgeGhost != null)
                bridgeGhost.color = new Color(0.45f, 0.72f, 1f, anyCrouching ? 0.34f : 0.16f);
            if (inside.Length > 0) Hint();
        }

        void UpdateEmberHaze(float dt)
        {
            var inside = HeroesInZone(0.05f, -0.8f, 8f);
            var safe = false;
            foreach (var h in inside)
            {
                h.SuppressManeuversFor(0.12f);
                if (!h.IsCrouching) { burnTimer += dt; }
                else safe = true;
            }
            if (inside.Length > 0 && safe) burnTimer = Mathf.Max(0f, burnTimer - dt * 2f);
            if (inside.Length == 0) burnTimer = 0f;
            if (burnTimer >= EmberStandLimit)
            {
                burnTimer = 0f;
                if (GameManager.Instance != null && !GameManager.Instance.IsGameOver)
                {
                    if (GameManager.Instance.IsInvulnerable)
                    {
                        // 护盾/受伤无敌不能用来“站着硬闯”：不扣心，但热浪会把站姿直接逼回检查点。
                        GameManager.Instance.RespawnToCheckpoint();
                        GameManager.Instance.Toast("被余烬热浪逼退：在余烬低语廊必须持续按住下蹲");
                    }
                    else GameManager.Instance.DamageHero(1, "被余烬热浪灼伤：在余烬低语廊要持续按住下蹲");
                }
            }
            if (inside.Length > 0) Hint();
            if (stateLabel != null)
            {
                if (inside.Length == 0) stateLabel.text = "余烬热浪 · 蹲行降温";
                else if (safe) stateLabel.text = "余烬热浪 · 正在降温";
                else stateLabel.text = "过热 " + Mathf.RoundToInt(Burn01 * 100f) + "% · 快蹲下！";
                stateLabel.color = safe ? new Color(0.72f, 1f, 0.72f) : new Color(1f, Mathf.Lerp(0.78f, 0.25f, Burn01), 0.22f);
            }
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

        TextMesh AddWorldLabel(string text, Vector3 localPos, float charSize, Color color)
        {
            var tm = MakeWorldLabel(text, localPos, charSize, color);
            mainLabel = tm;
            return tm;
        }
    }
}
