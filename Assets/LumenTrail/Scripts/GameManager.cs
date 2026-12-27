using UnityEngine;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;

namespace LumenTrail
{
    /// <summary>
    /// 游戏总管：生命、光屑、灯芯、S/A/B 评级、检查点、暂停。
    /// 支持单人 / 双人（局域网）。
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("生命")]
        public int baseHearts = 3;
        public float invulnTime = 1.5f;

        [Header("引用")]
        public HeroController hero;
        public Transform defaultRespawn;

        [Header("关卡")]
        public int levelIndex;
        public string levelName = "苔径";
        public int totalWicks = 3;
        public int unlockCharacter = -1;

        [Tooltip("本章光屑总数")]
        public int DustTotal;
        /// <summary>本关实际需要的光屑数。默认等于关卡内置 DustTotal；安装规则热更后由 HybridCLR 程序集决定（HUD 与通关共用同一规则源）。</summary>
        public int RequiredDust { get { return DustTotal <= 0 ? 0 : HotCodeRuntime.RequiredDust(levelIndex, DustTotal); } }

        public static bool TwoPlayerMode;

        public int Hearts { get; private set; }
        public int MaxHearts { get; private set; }
        public int Dust { get; private set; }
        public int Wicks { get; private set; }
        public int EnemiesKilled { get; private set; }
        public int Keys { get; private set; }
        public bool HasKey { get { return Keys > 0; } }

        public bool IsGameOver { get; private set; }
        public bool IsLevelComplete { get; private set; }
        public bool IsPaused { get; private set; }
        /// <summary>单人致命伤且背包有复活卡：暂停并等待玩家选择是否消耗。联机/无卡不走此弹框。</summary>
        public bool RevivePromptOpen { get; private set; }
        int revivePromptDamage;
        string revivePromptReason = "";
        public bool IsInvulnerable { get { return invulnForever || Time.time < invulnUntil || HasShield; } }
        public float Elapsed { get { return Time.time - startTime; } }

        BossEnemy levelBoss;
        /// <summary>本关守塔首领（场景里生成；旧场景没有时返回 null，不阻挡通关）。</summary>
        public BossEnemy LevelBoss
        {
            get
            {
                if (levelBoss == null) levelBoss = FindObjectOfType<BossEnemy>();
                return levelBoss;
            }
        }
        public bool HasLivingBoss { get { var b = LevelBoss; return b != null && !b.IsDefeated; } }

        bool invulnForever;

        /// <summary>开发者模式：永久无敌。</summary>
        /// <summary>开发者模式：设置/取消永久无敌（双向）。</summary>
        public void SetInvulnerableForever(bool on) { invulnForever = on; }

        /// <summary>兼容旧调用。</summary>
        public void SetInvulnerableForever() { invulnForever = true; }

        /// <summary>开发者模式：回满血。</summary>
        public void HealFull()
        {
            Hearts = MaxHearts;
            invulnUntil = Time.time + 0.5f;
            BroadcastSharedHearts(true);
        }

        /// <summary>生命上限的硬上限（HUD 也按这个数量准备心形图标）。</summary>
        public const int MaxHeartsCap = 8;

        /// <summary>
        /// 拾取回血道具。
        /// 满血时再吃到红心 → 生命上限 +1（否则红心在满血时完全没用）。
        /// </summary>
        public void Heal(int amount)
        {
            if (Hearts >= MaxHearts)
            {
                if (MaxHearts >= MaxHeartsCap) return;   // 已经顶格，不再增加
                MaxHearts++;
                Hearts = MaxHearts;
                Toast("生命上限 +1（现为 " + MaxHearts + " 格）");
                BroadcastSharedHearts(true);
                return;
            }

            Hearts = Mathf.Min(MaxHearts, Hearts + amount);
            BroadcastSharedHearts(true);
        }

        // ---- 护盾（限时无敌）
        float shieldUntil;

        /// <summary>获得限时护盾。</summary>
        public void GrantShield(float duration)
        {
            shieldUntil = Mathf.Max(shieldUntil, Time.time + duration);
        }

        /// <summary>护盾剩余时间。</summary>
        public float ShieldRemaining { get { return Mathf.Max(0f, shieldUntil - Time.time); } }

        /// <summary>是否处于护盾状态。</summary>
        public bool HasShield { get { return Time.time < shieldUntil; } }

        // ---- 光之磁铁（限时自动吸附收集物）
        float magnetUntil;

        /// <summary>获得限时磁铁。</summary>
        public void GrantMagnet(float duration)
        {
            magnetUntil = Mathf.Max(magnetUntil, Time.time + duration);
        }

        /// <summary>磁铁剩余时间。</summary>
        public float MagnetRemaining { get { return Mathf.Max(0f, magnetUntil - Time.time); } }

        /// <summary>是否处于磁铁状态。</summary>
        public bool HasMagnet { get { return Time.time < magnetUntil; } }

        /// <summary>磁铁吸附半径。</summary>
        public const float MagnetRadius = 6.0f;

        float invulnUntil;
        float startTime;
        Transform checkpoint;
        string toast;
        float toastUntil;
        AudioSource bgmSource;

        void Awake()
        {
            Instance = this;

            // 每次进入关卡清空合作机关的跨端状态，避免上一关的残留
            CoopNet.Reset();

            // 双人模式：共享的血量上限取两人所选角色的较高值（3心角色 + 4心角色 → 两人都按4心开局）。
            if (TwoPlayerMode)
            {
                var lan = LanNetwork.Instance;
                var allChars = CharacterCatalog.All();
                int hostIdx = lan != null && lan.HostCharacterIndex >= 0 ? lan.HostCharacterIndex : CharacterCatalog.CurrentIndex;
                int guestIdx = lan != null && lan.GuestCharacterIndex >= 0 ? lan.GuestCharacterIndex : CharacterCatalog.Player2Index;
                var hostDef = allChars[Mathf.Clamp(hostIdx, 0, allChars.Length - 1)];
                var guestDef = allChars[Mathf.Clamp(guestIdx, 0, allChars.Length - 1)];
                int hostMax = Mathf.Clamp(baseHearts + hostDef.bonusHearts, 2, MaxHeartsCap);
                int guestMax = Mathf.Clamp(baseHearts + guestDef.bonusHearts, 2, MaxHeartsCap);
                MaxHearts = Mathf.Max(hostMax, guestMax);
            }
            else
            {
                MaxHearts = Mathf.Clamp(baseHearts + CharacterCatalog.Current.bonusHearts, 2, 8);
            }

            Hearts = MaxHearts;

            startTime = Time.time;
            checkpoint = defaultRespawn;
        }

        void Start()
        {
            levelBoss = FindObjectOfType<BossEnemy>();
            BuildAudio();
            BuildRemoteHero();
            LanWorldSync.Initialize(this);

            var hudGo = new GameObject("HUD");
            hudGo.transform.SetParent(transform, false);
            var hud = hudGo.AddComponent<GameHud>();
            hud.ShowIntro(levelName);
            // 单人与联机闯关都启用：指向离本地角色最近的未收集光屑（不使用/不修改幸运方块外观）。
            gameObject.AddComponent<NearestDustGuide>();

            // 每关一个"必须下蹲"机关（苔帘低拱 / 风匣低膛 / 回声钟印 / 眠月影桥 / 余烬低语）。
            var allLevels = LevelCatalog.All();
            if (allLevels != null && allLevels.Length > 0)
            {
                CrouchChallenge.Build(allLevels[Mathf.Clamp(levelIndex, 0, allLevels.Length - 1)], transform);
                SlideChallenge.Build(allLevels[Mathf.Clamp(levelIndex, 0, allLevels.Length - 1)], transform);
            }

            // 第一关新手教学：按键提示气泡 + 方向箭头（纯 UI，不阻挡操作）
            if (levelIndex == 0)
            {
                var tutGo = new GameObject("TutorialGuide");
                tutGo.transform.SetParent(transform, false);
                tutGo.AddComponent<TutorialGuide>();
            }
            // 月相小物：只有外观变化，不碰碰撞体、速度、生命上限或机关规则。
            ShopPerks.OnLevelStart(hero);
            // 上局离线/断线时确认使用的复活卡：进关即重试提交到服务端账本，数量不会随重开回涨。
            ShopAccount.FlushPendingReviveConsumesAsync().Forget();
        }


        void BuildRemoteHero()
        {
            if (!TwoPlayerMode) return;
            if (LanNetwork.Instance == null || !LanNetwork.Instance.IsConnected) return;

            // 远端玩家镜像
            var go = new GameObject("RemoteHero");
            go.transform.SetParent(transform, false);
            go.transform.position = hero != null ? (Vector3)hero.transform.position + Vector3.right * 2f : Vector3.zero;

            var rh = go.AddComponent<RemoteHero>();
            var lan = LanNetwork.Instance;
            int remoteChar = lan.CurrentRole == LanNetwork.Role.Host
                ? (lan.GuestCharacterIndex >= 0 ? lan.GuestCharacterIndex : CharacterCatalog.Player2Index)
                : (lan.HostCharacterIndex >= 0 ? lan.HostCharacterIndex : CharacterCatalog.CurrentIndex);
            rh.SetCharacter(remoteChar);

            // 网络绑定本地玩家
            LanNetwork.Instance.BindHero(hero);

            // 关键修复：先解绑再绑定，避免多次进关导致重复订阅
            // （LanNetwork 是 DontDestroyOnLoad 常驻对象，事件会累积）
            LanNetwork.Instance.OnRemoteEvent -= OnNetEvent;
            LanNetwork.Instance.OnRemoteEvent += OnNetEvent;

            netHooked = true;

            Toast("双人模式已连接");
        }

        bool netHooked;

        void OnDestroy()
        {
            // 场景卸载时解绑，防止事件累积
            if (netHooked && LanNetwork.Instance != null)
            {
                LanNetwork.Instance.OnRemoteEvent -= OnNetEvent;
                netHooked = false;
            }

            if (Instance == this) Instance = null;
        }

        void OnNetEvent(string evt)
        {
            // 共享世界状态：光屑/灯芯单次收集、普通敌人击杀、Boss房主权威状态。
            if (LanWorldSync.HandleEvent(evt)) return;
            // 合作机关状态同步（cs:<id>:<0|1>）
            if (CoopNet.HandleEvent(evt)) return;

            // 共享生命：hurt:/heal:<hearts>:<maxHearts>，房主是权威。
            // hurt 只能让房主减血（避免迟到包把刚受的伤覆盖回满），heal 才允许加血；
            // 客人本地受伤/回血/吃心后上报；房主应用后再通过 S 状态包广播给客人。
            if (evt.StartsWith("hurt:") || evt.StartsWith("heal:"))
            {
                var healed = evt.StartsWith("heal:");
                var seg = evt.Split(':');
                int hp, mx;
                if (seg.Length >= 3 && int.TryParse(seg[1], out hp) && int.TryParse(seg[2], out mx))
                {
                    if (LanNetwork.Instance != null && LanNetwork.Instance.IsMasterClient)
                        ApplySharedHeartsFromGuest(hp, mx, healed);
                    else
                        SyncHeartsFromHost(hp, mx);
                }
                return;
            }

            switch (evt)
            {
                case "goal":
                    Toast("队友抵达了灯塔！");
                    break;

                case "hurt":
                    // 队友受伤：不再重复扣血（SharedHealth 统一管理），
                    // 只同步显示与提示
                    RefreshHeartsFromShared();
                    Toast("队友受伤了");
                    break;

                case "wick":
                    // 来自队友：只累加，不再广播（避免死循环）
                    AddWickInternal(false);
                    break;

                case "dust":
                    // 来自队友：只累加，不再广播（避免死循环）
                    AddDustInternal(1, false);
                    break;

                case "dead":
                    // 队友倒下了：共享血量归零，本地也判负
                    Toast("队友倒下了…");
                    if (!IsGameOver)
                    {
                        Hearts = 0;
                        IsGameOver = true;
                        Sound.Play("die");
                        if (hero != null) hero.PlayDeath();
                        PlayDeathEffect();
                    }
                    break;
            }
        }

        void BuildAudio()
        {
            var go = new GameObject("Audio");
            go.transform.SetParent(transform, false);

            LumenAudio.Ensure();

            var sfx = go.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            sfx.outputAudioMixerGroup = LumenAudio.SfxGroup;
            Sound.Init(sfx);

            bgmSource = go.AddComponent<AudioSource>();
            bgmSource.playOnAwake = false;
            bgmSource.loop = true;
            bgmSource.outputAudioMixerGroup = LumenAudio.BgmGroup;
            bgmSource.volume = 0.32f;
            bgmSource.clip = Sound.LoadBgm(Sound.BgmVariantForLevel(levelIndex));
            bgmSource.Play();
        }

        void Update()
        {
            // 致命伤决策弹框：必须先由玩家点“使用复活卡”或“不用”，期间不接受暂停/重开/移动输入。
            if (RevivePromptOpen) { Time.timeScale = 0f; return; }

            if (KeyBindings.Pressed(GameAction.Pause))
            {
                if (IsLevelComplete || IsGameOver)
                {
                    Time.timeScale = 1f;
                    SceneFlow.Load(MainMenu.SceneName);
                }
                else TogglePause();
            }

            // 放弃本局：随时可用，不用等死
            if (KeyBindings.Pressed(GameAction.Restart))
            {
                Time.timeScale = 1f;
                RestartLevel();
                return;
            }

            // 直接回主菜单
            if (KeyBindings.Pressed(GameAction.Menu))
            {
                Time.timeScale = 1f;
                SceneFlow.Load(MainMenu.SceneName);
                return;
            }

            if (IsPaused) { Time.timeScale = 0f; return; }
            Time.timeScale = 1f;

            if (IsGameOver || IsLevelComplete) return;

            if (hero != null && hero.transform.position.y < -16f)
            {
                // 缓冲护符生效时不受坠落伤害，把角色送回最近的检查点
                if (hero.HasFeather)
                {
                    RespawnToCheckpoint();
                    return;
                }
                DamageHero(1, "坠入深渊");
            }
        }

        /// <summary>把角色传送回最近的检查点（坠落保护用）。</summary>
        public void RespawnToCheckpoint()
        {
            if (hero == null) return;

            var pos = checkpoint != null
                ? (Vector2)checkpoint.position + new Vector2(0f, 1.2f)
                : new Vector2(0f, 3f);

            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.velocity = Vector2.zero;
                body.position = pos;
            }
            hero.transform.position = pos;

            var fx = ParticleFx.Instance;
            if (fx != null) fx.Beam(pos, new Color(0.9f, 0.95f, 1f));
        }

        /// <summary>重新开始本关（放弃当前进度）。</summary>
        public void RestartLevel()
        {
            Time.timeScale = 1f;
            SceneFlow.Load(SceneManager.GetActiveScene().name);
        }

        public void TogglePause()
        {
            IsPaused = !IsPaused;
            Time.timeScale = IsPaused ? 0f : 1f;
            if (bgmSource != null) bgmSource.pitch = IsPaused ? 0.85f : 1f;
            Sound.Play("ui");
        }

        // ============================================================ 事件

        /// <summary>本地累加光屑。联机时由 LanWorldSync 以物件 ID 做单次确认，不再发送旧的无 ID "dust" 重复计数。</summary>
        public void AddDust(int n)
        {
            AddDustInternal(n, true);
        }

        /// <summary>房主批准或客人收到房主确认时，对同一件光屑在两端各记一次。</summary>
        public void AddDustShared(int n) { AddDustInternal(n, false); }

        // ---- 共享血量同步

        /// <summary>
        /// 客人端：接收房主的权威血量。
        /// 只在数值确实变化时才刷新，避免每帧重绘。
        /// </summary>
        /// <summary>房主权威：客人本地改血后上报，房主应用。此时不再次广播 hp，下一帧 S 会自然带给客人。</summary>
        public void ApplySharedHeartsFromGuest(int guestHearts, int guestMax, bool healed = false)
        {
            if (!TwoPlayerMode) return;
            if (guestMax > 0) MaxHearts = Mathf.Clamp(guestMax, 2, MaxHeartsCap);
            var next = healed ? Mathf.Clamp(guestHearts, 0, MaxHearts) : Mathf.Min(Hearts, Mathf.Clamp(guestHearts, 0, MaxHearts));
            if (next == Hearts) return;
            Hearts = next;
            if (Hearts <= 0 && !IsGameOver)
            {
                IsGameOver = true;
                Sound.Play("die");
                if (hero != null) hero.PlayDeath();
                PlayDeathEffect();
            }
        }

        void BroadcastSharedHearts(bool healed = false)
        {
            if (!TwoPlayerMode || LanNetwork.Instance == null || !LanNetwork.Instance.IsConnected) return;
            try
            {
                LanNetwork.Instance.SendEvent((healed ? "heal:" : "hurt:") + Hearts + ":" + MaxHearts);
            }
            catch { }
        }

        public void SyncHeartsFromHost(int hostHearts, int hostMaxHearts = 0)
        {
            if (!TwoPlayerMode) return;
            if (hostMaxHearts > 0) MaxHearts = Mathf.Clamp(hostMaxHearts, 2, MaxHeartsCap);
            if (hostHearts == Hearts) return;

            Hearts = Mathf.Clamp(hostHearts, 0, MaxHearts);

            // 归零则判负
            if (Hearts <= 0 && !IsGameOver)
            {
                IsGameOver = true;
                Sound.Play("die");
                if (hero != null) hero.PlayDeath();
                PlayDeathEffect();
            }
        }

        /// <summary>刷新共享血量显示（HUD 会每帧读取，这里主要触发一次重绘）。</summary>
        public void RefreshHeartsFromShared()
        {
            // HUD 每帧读 gm.Hearts，无需额外处理；
            // 保留此方法供事件回调语义清晰
        }

        /// <summary>核心累加逻辑。broadcast=false 表示来自网络，不再转发。</summary>
        void AddDustInternal(int n, bool broadcast)
        {
            Dust += n;
            Account.AddInt("Stat.Dust", n);

            // 光屑的网络计数改由 LanWorldSync 对“物件 ID + 房主确认”逐件结算。
            // 旧的 broadcast 参数只为兼容调用签名保留；绝不发送无 ID 的累加事件，否则两端重复计分。
        }

        /// <summary>本地拾取灯芯（会广播给队友）。</summary>
        public void AddWick()
        {
            AddWickInternal(true);
        }

        /// <summary>共享灯芯逐件确认后的单次计数入口。</summary>
        public void AddWickShared() { AddWickInternal(false); }

        /// <summary>核心累加逻辑。broadcast=false 表示来自网络，不再转发。</summary>
        void AddWickInternal(bool broadcast)
        {
            Wicks++;
            Account.AddInt("Stat.Wicks", 1);
            Toast("拾得灯芯  " + Wicks + " / " + totalWicks);

            // 灯芯同样由 LanWorldSync 的物件 ID 确认；旧 "wick" 只是加一的通知无法去重，已停用。
        }

        public void AddKey() { Keys++; Toast("获得钥匙"); }
        public void ConsumeKey() { if (Keys > 0) Keys--; }

        public void OnEnemyDefeated() { EnemiesKilled++; Account.AddInt("Stat.Enemies", 1); }

        public void OnBossDefeated(BossEnemy boss)
        {
            Toast("守塔首领「" + (boss != null ? boss.displayName : "首领") + "」被踩倒了！通往灯塔的路已经放开");
        }

        public void SetCheckpoint(Transform t) { if (t != null) checkpoint = t; }

        public void Toast(string msg)
        {
            toast = msg;
            toastUntil = Time.time + 2f;
            if (GameHud.Instance != null) GameHud.Instance.ShowToast(msg);
        }

        public void ShowToast(string msg) { Toast(msg); }

        public void DamageHero(int amount, string reason)
        {
            if (IsInvulnerable || IsGameOver || RevivePromptOpen) return;

            // 清宵「护体剑光」：每层凝成的剑光替挡一次伤害（不扣心）；心剑归宗期间破光还会飞剑反击2点。
            if (hero != null && hero.TryAbsorbPaidHit())
            {
                invulnUntil = Time.time + invulnTime;
                Sound.Play("checkpoint");
                Toast(hero.HasSignatureBuff
                    ? "心剑归宗：护体剑光挡下此击，破光心剑反击附近普通敌人2点"
                    : "护体剑光：一道剑光替你挡下此击，不扣心");
                BroadcastSharedHearts();
                return;
            }

            // 阿萤「灯灵代偿」：致命伤由灯灵吞没，保留 1 心并净化附近普通敌人。
            if (Hearts - amount <= 0 && hero != null && hero.TryInterceptLethalDamage())
            {
                invulnUntil = Time.time + invulnTime;
                Sound.Play("checkpoint");
                Toast("灯灵代偿：致命伤害被灯焰吞没，生命保留 1 心");
                BroadcastSharedHearts();
                return;
            }

            // 月相小物·复活卡：仅单人致命伤且有库存时暂停并询问玩家；不再自动消耗。
            // 玩家点“使用”才扣1张并保留1心；点“不用”才结算致命伤。
            if (!TwoPlayerMode && Hearts - amount <= 0 && ShopAccount.ReviveCards > 0)
            {
                RevivePromptOpen = true;
                revivePromptDamage = amount;
                revivePromptReason = reason ?? "";
                Time.timeScale = 0f;
                Sound.Play("ui");
                return;
            }

            Hearts -= amount;
            invulnUntil = Time.time + invulnTime;

            if (Hearts <= 0)
            {
                Hearts = 0;
                IsGameOver = true;
                Sound.Play("die");

                // 角色死亡特效
                if (hero != null) hero.PlayDeath();
                PlayDeathEffect();

                if (TwoPlayerMode && LanNetwork.Instance != null)
                    LanNetwork.Instance.SendEvent("dead");
                BroadcastSharedHearts();

                return;
            }

            Sound.Play("hurt");
            Respawn();
            if (!string.IsNullOrEmpty(reason)) Toast(reason);

            if (TwoPlayerMode && LanNetwork.Instance != null)
                LanNetwork.Instance.SendEvent("hurt");
            BroadcastSharedHearts();
        }

        /// <summary>只回复现有生命，不超过本局上限；供星绒首次招牌与护心挡伤回血使用。</summary>
        public void RestoreHearts(int amount)
        {
            if (amount <= 0 || IsGameOver) return;
            Hearts = Mathf.Min(MaxHearts, Hearts + amount);
            BroadcastSharedHearts(true);
        }

        /// <summary>复活卡选择弹框的结果；只有玩家明确点“使用”才消耗一张。</summary>
        public void ResolveRevivePrompt(bool useCard)
        {
            if (!RevivePromptOpen) return;
            var amount = revivePromptDamage; revivePromptDamage = 0;
            var reason = revivePromptReason; revivePromptReason = "";
            bool used = false;
            if (useCard && !TwoPlayerMode && ShopAccount.ReviveCards > 0 && ShopAccount.ConsumeReviveCard())
            {
                used = true;
                Hearts = 1;
                invulnUntil = Time.time + 1.8f;
                Sound.Play("checkpoint");
                if (hero != null) hero.DoStompBounce(10.5f);
                var fx = ParticleFx.Instance;
                if (fx != null && hero != null) fx.Ring(hero.transform.position + Vector3.up * 0.2f);
                Toast("复活卡生效：选择续行，保留 1 心并弹起（剩余 " + ShopAccount.ReviveCards + " 张）");
                BroadcastSharedHearts();
            }
            RevivePromptOpen = false;
            if (!used)
            {
                // 玩家拒绝，或选择时卡已用尽：结算刚才推迟的致命伤。
                Hearts = Mathf.Max(0, Hearts - amount);
                invulnUntil = Time.time + invulnTime;
                if (Hearts <= 0)
                {
                    Hearts = 0;
                    IsGameOver = true;
                    Sound.Play("die");
                    if (hero != null) hero.PlayDeath();
                    PlayDeathEffect();
                    if (TwoPlayerMode && LanNetwork.Instance != null) LanNetwork.Instance.SendEvent("dead");
                    BroadcastSharedHearts();
                }
                else if (!string.IsNullOrEmpty(reason)) Toast(reason);
            }
            if (!IsPaused) Time.timeScale = 1f;
        }

        /// <summary>角色倒下的特效：粒子爆发 + 屏幕黑边。</summary>
        void PlayDeathEffect()
        {
            var fx = ParticleFx.Instance;
            if (fx != null && hero != null)
            {
                var pos = hero.transform.position;

                // 红色粒子四散
                fx.Hit(pos, 0);
                fx.Hit(pos, 1);
                fx.Hit(pos, -1);
                fx.Ring(pos);
            }

            // 屏幕震动
            var cam = Camera.main;
            if (cam != null)
            {
                var shake = cam.GetComponent<CameraShake>();
                if (shake == null) shake = cam.gameObject.AddComponent<CameraShake>();
                shake.Shake(0.35f, 0.28f);
            }
        }

        void Respawn()
        {
            if (hero == null) return;

            var p = checkpoint != null ? checkpoint : defaultRespawn;
            if (p == null) return;

            var body = hero.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.velocity = Vector2.zero;
                body.position = p.position;
            }
            hero.transform.position = p.position;
            // 注意：受伤回检查点只移动玩家，已经击败的敌人保持死亡，不在这里复活
        }

        // ---- 通关条件
        /// <summary>是否已集齐所有必需物品（灯芯全部 + 光屑全部）。</summary>
        public bool AllCollected
        {
            get
            {
                if (RequiredDust > 0 && Dust < RequiredDust) return false;
                if (Wicks < totalWicks) return false;
                return true;
            }
        }

        /// <summary>还需收集的描述，用于提示。</summary>
        public string MissingHint
        {
            get
            {
                if (RequiredDust > 0 && Dust < RequiredDust)
                    return "还差 " + (RequiredDust - Dust) + " 个光屑";
                if (Wicks < totalWicks)
                    return "还差 " + (totalWicks - Wicks) + " 枚灯芯";
                return "";
            }
        }

        public void ReachGoal()
        {
            if (IsLevelComplete) return;

            // 未集齐则不结算，只提示
            if (!AllCollected)
            {
                Toast("还没集齐！" + MissingHint);
                Sound.Play("hurt");
                return;
            }

            // 合作印记未点亮：本关的合作机关还没和队友一起完成
            if (CoopSeal.Instance != null && !CoopSeal.Instance.unlocked)
            {
                Toast("还没点亮合作印记：" + CoopSeal.Instance.CurrentHint);
                Sound.Play("hurt");
                return;
            }

            // 每关守塔首领：必须从上方踩满 5 下才能击败；没倒之前灯塔不接受点亮
            var boss = LevelBoss;
            if (boss != null && !boss.IsDefeated)
            {
                Toast("守塔首领「" + boss.displayName + "」还守着灯塔！从头顶再踩 " + boss.RemainingStomps + " 下");
                Sound.Play("hurt");
                return;
            }

            IsLevelComplete = true;
            Sound.Play("goal");

            LevelCatalog.StoreGrade(levelIndex, GradeValue);
            LevelCatalog.StoreBestTime(levelIndex, Elapsed);

            // 解锁角色：通关第 N 关解锁第 N+1 个角色
            if (unlockCharacter >= 0 && unlockCharacter < CharacterCatalog.All().Length)
            {
                var def = CharacterCatalog.All()[unlockCharacter];
                Toast("解锁新角色：" + def.displayName);
            }

            if (TwoPlayerMode && LanNetwork.Instance != null)
                LanNetwork.Instance.SendEvent("goal");
        }

        public string Grade()
        {
            var wickOK = Wicks >= totalWicks;
            var fullHP = Hearts >= MaxHearts;

            if (wickOK && fullHP) return "S";
            if (Wicks >= 2 || fullHP) return "A";
            return "B";
        }

        public int GradeValue
        {
            get
            {
                var g = Grade();
                return g == "S" ? 3 : (g == "A" ? 2 : 1);
            }
        }
    }
}
