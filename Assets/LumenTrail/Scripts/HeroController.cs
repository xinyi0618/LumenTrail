using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    public enum HeroState
    {
        Idle, Run, Jump, Fall, WallSlide, Dash, Hurt, Dead,
        Crouch, CrouchWalk, Slide, Landing, Signature, AirTuck
    }

    /// <summary>
    /// 角色控制器。
    /// 跳跃设计要点（修复"卡手"问题）：
    /// 1. 地面检测用多射线 + 宽松距离，避免落地瞬间失效
    /// 2. jumpsUsed 只在真正离地时递增，不会被 FixedUpdate 覆盖
    /// 3. 跳跃在 Update 立即响应，且同一次按键只消费一次
    /// 4. 土狼时间 + 跳跃缓冲同时生效
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class HeroController : MonoBehaviour
    {
        [Header("移动")]
        public float maxSpeed = 9f;
        public float accel = 140f;
        public float airAccel = 100f;
        public float decel = 160f;
        public float airDecel = 70f;

        [Header("跳跃")]
        public float jumpVelocity = 17f;
        public float doubleJumpVelocity = 15.5f;
        public float tripleJumpVelocity = 14f;
        public float wallJumpVelocity = 16f;
        public float wallJumpPush = 11f;
        public float coyoteTime = 0.14f;
        public float jumpBuffer = 0.18f;
        public float fallMultiplier = 2.6f;
        public float lowJumpMultiplier = 4.2f;
        public float maxFallSpeed = 30f;

        [Header("冲刺")]
        public float dashSpeed = 24f;
        public float dashDuration = 0.14f;
        public float dashCooldown = 1.0f;

        [Header("蹬墙")]
        public float wallSlideSpeed = 4f;
        public float wallCheckDistance = 0.3f;

        [Header("表现")]
        public float squashRecovery = 10f;

        public HeroState State { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsTouchingWall { get; private set; }
        public int WallDir { get; private set; }
        public bool FacingRight { get; private set; } = true;
        public int FacingSign { get { return FacingRight ? 1 : -1; } }
        public float VerticalVelocity { get { return body != null ? body.velocity.y : 0f; } }
        public float Speed01 { get { return Mathf.Abs(body.velocity.x) / Mathf.Max(0.01f, maxSpeed); } }
        public int JumpsLeft { get { return InfiniteJumpMode ? 99 : Mathf.Max(0, EffectiveJumpCount - jumpsUsed); } }
        public float DashCooldown01 { get { return dashCooldown <= 0f ? 0f : Mathf.Clamp01(dashTimer / dashCooldown); } }
        public CharacterDef Character { get; private set; }
        public int PlayerIndex { get; set; }
        public int JumpCount { get { return jumpCount; } }
        public bool InfiniteJumpMode { get; set; }
        /// <summary>无尽跑酷的随距离提速倍率。普通关卡保持 1，不改变任何既有数值。</summary>
        public float RunSpeedScale { get; private set; } = 1f;

        // ---- 临时跳跃加成（跳跃鞋）
        int bonusJumps;
        float bonusJumpUntil;

        /// <summary>额外跳跃次数（含临时加成）。</summary>
        public int EffectiveJumpCount
        {
            get
            {
                var bonus = Time.time < bonusJumpUntil ? bonusJumps : 0;
                return jumpCount + bonus;
            }
        }

        /// <summary>跳跃鞋剩余时间（0 表示没有）。</summary>
        public float BonusJumpRemaining
        {
            get { return Mathf.Max(0f, bonusJumpUntil - Time.time); }
        }

        /// <summary>获得临时的额外跳跃次数。</summary>
        public void AddTemporaryJump(int extraJumps, float duration)
        {
            bonusJumps = Mathf.Max(bonusJumps, extraJumps);
            bonusJumpUntil = Time.time + duration;
        }

        // 攀爬（已停用，保留接口）
        public bool IsClimbingEnabled = false;
        public bool IsClimbing { get; private set; }
        public float ClimbInput { get { return 0f; } }
        public void MarkClimbing(VineRope vine) { }

        /// <summary>外部输入注入。</summary>
        public class InputState
        {
            public bool enabled;
            public float move;
            public bool jumpHeld;
            public bool jumpPressed;
            public bool dashPressed;
            public bool crouchHeld;
            public bool slidePressed;
            public bool signaturePressed;

            public void ClearPressed() { jumpPressed = false; dashPressed = false; slidePressed = false; signaturePressed = false; }
        }

        public InputState Sim = new InputState();
        public static InputState SharedInput = new InputState();

        Rigidbody2D body;
        SpriteRenderer sr;
        CapsuleCollider2D col;
        Animator anim;

        // ---- 姿态过渡帧 / 通用动作（代码驱动，不改 Animator 资产）
        HeroState lastAnimState = HeroState.Idle;
        string poseOverride = "";
        float poseOverrideTimer;
        float poseOverrideClock;
        int lastMoveSign;

        /// <summary>联机同步用的姿势名：空中抱膝/急停会同步；几十毫秒的过渡帧不同步，避免远端闪烁。</summary>
        public string NetPose
        {
            get { return (poseOverride == "airtuck" || poseOverride == "skid") ? poseOverride : State.ToString().ToLower(); }
        }
        GlowAura aura;

        float coyoteTimer;
        float jumpBufferTimer;
        float dashActive;
        float dashTimer;
        float hurtTimer;
        float knockbackLock;
        float animTime;
        float slideActive;
        float slideCooldown;
        float slideBoostSpeedUntil;
        float slideBoostSpeed;
        float slideBoostClearY;
        int slideDir = 1;
        float signatureTimer;
        float signatureCooldown;
        float landingTimer;
        float signatureBuffUntil;
        float signatureBuffDuration;
        bool signatureBuffUsed;
        string signatureBuffName = "";
        string signatureBuffDesc = "";
        Vector2 baseColSize = new Vector2(0.55f, 1.35f);
        Vector2 baseColOffset = Vector2.zero;
        bool lowProfile;
        float trialManeuverBlockedUntil;
        float trialNonSlideBlockedUntil;
        float trialWindX;
        float trialWindUntil;
        float trialSlideWindX;
        float trialSlideWindUntil;
        public const float SlideDuration = 0.40f;
        public const float SlideCooldown = 0.85f;
        public const float SlideSpeedMultiplier = 1.75f;
        public const float SlideLowHeight = 0.72f;
        public const float SignatureDuration = 0.72f;
        public const float SignatureCooldown = 1.35f;
        public const float LandingDuration = 0.17f;
        public bool IsCrouching { get; private set; }
        /// <summary>玩家这一帧是否按着下蹲键（不受落地硬直影响；影桥等机关用它维持低姿态）。</summary>
        public bool CrouchInputHeld { get; private set; }
        /// <summary>鞋底/胶囊底边世界 Y。蹲/滑时保持脚底不变，用于机关只判定贴地的真实低姿区。</summary>
        public float FeetY
        {
            get
            {
                if (col != null) return col.bounds.min.y;
                return transform.position.y + baseColOffset.y - baseColSize.y * 0.5f;
            }
        }
        /// <summary>滑行中；裂隙滑索弹射出的滑铲允许短暂离地贴着滑索飞过，也算滑铲姿态。</summary>
        public bool IsSliding { get { return slideActive > 0f && (IsGrounded || Time.time < slideBoostSpeedUntil); } }
        /// <summary>无尽模式等外部玩法查询：是否正处在冲刺位移段。</summary>
        public bool IsDashing { get { return dashActive > 0f; } }
        public bool IsSigning { get { return signatureTimer > 0f && IsGrounded; } }
        public bool IsLanding { get { return landingTimer > 0f && IsGrounded; } }
        public float SlideCooldown01 { get { return slideCooldown <= 0f ? 0f : Mathf.Clamp01(slideCooldown / SlideCooldown); } }
        public float SignatureCooldown01 { get { return signatureCooldown <= 0f ? 0f : Mathf.Clamp01(signatureCooldown / SignatureCooldown); } }
        /// <summary>本局（本次进入关卡）是否已经用掉招牌动作的首次增益；回检查点不重置，重开关卡/换角色会重置。</summary>
        public bool SignatureBuffUsed { get { return signatureBuffUsed; } }
        public bool HasSignatureBuff { get { return Time.time < signatureBuffUntil; } }
        public float SignatureBuffRemaining { get { return Mathf.Max(0f, signatureBuffUntil - Time.time); } }
        public float SignatureBuffDuration { get { return signatureBuffDuration; } }
        public string SignatureBuffName { get { return signatureBuffName; } }
        public string SignatureBuffDescription { get { return signatureBuffDesc; } }

        string ActiveBuffId { get { return HasSignatureBuff && Character != null ? Character.id : ""; } }
        // 招牌 Buff 只给独立规则，不再附带跑速 / 跳高 / 冲刺冷却等数值倍率。
        sealed class WindScar
        {
            public Vector2 pos;
            public float fuse = 0.24f;
            public float life = 0.52f;
            public GameObject go;
            public SpriteRenderer sr;
            public bool burst;
        }
        readonly List<WindScar> windScars = new List<WindScar>();
        GameObject wispObject;
        SpriteRenderer wispSr;
        float wispPulseTimer;
        float shuangfeiPulseTimer;
        // 付费角色各自独立的常驻特性触发计时/计数（不是数值倍率）。
        float shuangfeiButterflyReadyAt;
        // 琳奈：三原色取样 bitmask（黄=空中跳 / 青=冲刺 / 粉=滑铲），三色齐备自动射出折光弹。
        int linnaColorMask, linnaPrismShots, linnaMarkCount, foxShadowSpawnCount, foxShadowBurstCount, foxShadowReturnCount;
        int qingxiaoSwordLayers, qingxiaoSwordBlockCount, qingxiaoCounterCount;
        int shuangfeiButterflyCount;
        public int LinnaColorStacks { get { return ((linnaColorMask & 1) != 0 ? 1 : 0) + ((linnaColorMask & 2) != 0 ? 1 : 0) + ((linnaColorMask & 4) != 0 ? 1 : 0); } }
        public int LinnaColorMask { get { return linnaColorMask; } }
        public int LinnaPrismShots { get { return linnaPrismShots; } }
        public int LinnaMarkCount { get { return linnaMarkCount; } }
        public int FoxShadowSpawnCount { get { return foxShadowSpawnCount; } }
        public int FoxShadowBurstCount { get { return foxShadowBurstCount; } }
        public int FoxShadowReturnCount { get { return foxShadowReturnCount; } }
        public int QingxiaoSwordLayers { get { return qingxiaoSwordLayers; } }
        public int QingxiaoSwordMax { get { return ActiveBuffId == "feiye" ? 5 : 3; } }
        public int QingxiaoSwordBlockCount { get { return qingxiaoSwordBlockCount; } }
        public int QingxiaoCounterCount { get { return qingxiaoCounterCount; } }
        public int ShuangfeiButterflyCount { get { return shuangfeiButterflyCount; } }
        public int PaidTraitProcCount { get { return linnaMarkCount + foxShadowBurstCount + foxShadowReturnCount + qingxiaoSwordBlockCount + shuangfeiButterflyCount; } }
        int wispPulseCount;
        int afterimageBurstCount;
        int cloudStepsCreated;
        bool deathWardUsed;
        int deathWardTriggerCount;
        public int WispPulseCount { get { return wispPulseCount; } }
        public int AfterimageBurstCount { get { return afterimageBurstCount; } }
        public int CloudStepsCreated { get { return cloudStepsCreated; } }
        public int DeathWardTriggerCount { get { return deathWardTriggerCount; } }
        public bool DeathWardReady { get { return ActiveBuffId == "aying" && !deathWardUsed; } }
        Vector2 squash = Vector2.one;
        Transform visual;
        TrailRenderer trail;
        ParticleFx fx;
        float inputX;

        int jumpsUsed;
        int jumpCount = 2;
        int airDashUsed;
        int airDashCount = 1;
        int baseAirDashCount = 1;

        /// <summary>冲刺水晶带来的额外空中冲刺次数（本关有效，最多 +2）。</summary>
        public int BonusAirDashes { get; private set; }

        public const int MaxBonusAirDashes = 2;

        /// <summary>当前空中冲刺总次数（角色基础值 + 冲刺水晶加成）。</summary>
        public int AirDashCount { get { return airDashCount; } }

        /// <summary>拾取冲刺水晶：本关空中冲刺次数 +1（最多 +2）。</summary>
        public void AddAirDash(int n)
        {
            BonusAirDashes = Mathf.Clamp(BonusAirDashes + Mathf.Max(1, n), 0, MaxBonusAirDashes);
            airDashCount = baseAirDashCount + BonusAirDashes;
        }

        /// <summary>记录上一次真正离地的时刻，用于稳定判定。</summary>
        float lastGroundedTime;

        /// <summary>记录上一次起跳时刻，防止同一帧重复触发地面跳。</summary>
        float lastJumpTime;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            sr = GetComponent<SpriteRenderer>();
            col = GetComponent<CapsuleCollider2D>();
            if (col != null) { baseColSize = col.size; baseColOffset = col.offset; }
            anim = GetComponent<Animator>();
            aura = GetComponent<GlowAura>();
            visual = sr.transform;
            fx = FindObjectOfType<ParticleFx>();
            trail = GetComponent<TrailRenderer>();
            if (trail != null) trail.enabled = false;

            ApplyTuning();
            var chosen = CharacterCatalog.Current;
            // 局域网客人的外观由房主选定的“玩家2角色”统一分配；所有技能/动画/提灯颜色都跟随同一个 CharacterDef。
            var lan = LanNetwork.Instance;
            if (GameManager.TwoPlayerMode && lan != null && lan.CurrentRole == LanNetwork.Role.Client && lan.GuestCharacterIndex >= 0)
            {
                var all = CharacterCatalog.All();
                chosen = all[Mathf.Clamp(lan.GuestCharacterIndex, 0, all.Length - 1)];
            }
            ApplyCharacter(chosen);
        }

        /// <summary>读取 ScriptableObject 的全局手感参数（GameTuning.asset）。</summary>
        void ApplyTuning()
        {
            var t = GameTuning.Current;
            if (t == null) return;

            accel = t.accel;
            airAccel = t.airAccel;
            decel = t.decel;
            airDecel = t.airDecel;
            wallJumpPush = t.wallJumpPush;
            coyoteTime = t.coyoteTime;
            jumpBuffer = t.jumpBuffer;
            fallMultiplier = t.fallMultiplier;
            lowJumpMultiplier = t.lowJumpMultiplier;
            maxFallSpeed = t.maxFallSpeed;
            dashDuration = t.dashDuration;
            wallSlideSpeed = t.wallSlideSpeed;
            wallCheckDistance = t.wallCheckDistance;
            squashRecovery = t.squashRecovery;
            featherFallSpeed = t.featherFallSpeed;
            if (body != null && t.gravityScale > 0f) body.gravityScale = t.gravityScale;
        }

        /// <summary>给当前角色换上对应的 AnimatorOverrideController（共用 Controller，只换动画片段）。</summary>
        void ApplyAnimator(CharacterDef def)
        {
            if (anim == null) return;
            var id = def != null ? def.id : "ayue";
            var ctrl = Resources.Load<RuntimeAnimatorController>("Animations/Hero_" + id);
            if (ctrl == null) return;
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        public void ApplyCharacter(CharacterDef def)
        {
            Character = def ?? CharacterCatalog.Current;

            // 局内提灯光晕跟随角色光色：阿跃蓝、阿闪红、阿翔绿；阿萤保留原先的暖金光晕，不改。
            if (aura != null)
            {
                if (Character.id == "aying")
                {
                    aura.color = new Color(1f, 0.85f, 0.48f, aura.color.a);
                }
                else
                {
                    var lc = Character.lampLight;
                    aura.color = new Color(lc.r / 255f, lc.g / 255f, lc.b / 255f, aura.color.a);
                }
            }

            var t = GameTuning.Current;
            maxSpeed = (t != null ? t.maxSpeed : 9f) * Character.speedMultiplier * RunSpeedScale;
            jumpVelocity = (t != null ? t.jumpVelocity : 17f) * Character.jumpMultiplier;
            doubleJumpVelocity = (t != null ? t.doubleJumpVelocity : 15.5f) * Character.jumpMultiplier;
            tripleJumpVelocity = (t != null ? t.tripleJumpVelocity : 14f) * Character.jumpMultiplier;
            wallJumpVelocity = (t != null ? t.wallJumpVelocity : 16f) * Character.jumpMultiplier;
            dashSpeed = (t != null ? t.dashSpeed : 24f) * Character.dashMultiplier;
            dashCooldown = (t != null ? t.dashCooldown : 1.0f) * Character.dashCooldownMultiplier;
            jumpCount = Mathf.Max(1, Character.jumpCount);
            baseAirDashCount = Mathf.Max(0, Character.airDashCount);
            BonusAirDashes = 0;                 // 换关 / 换角色时清掉冲刺水晶加成
            airDashCount = baseAirDashCount;
            // 换角色/重开时清掉旧角色的动作状态与冷却，避免跨角色串动作。
            StopSlide();
            slideCooldown = 0f;
            signatureTimer = 0f;
            signatureCooldown = 0f;
            landingTimer = 0f;
            IsCrouching = false;
            trialManeuverBlockedUntil = 0f;
            trialNonSlideBlockedUntil = 0f;
            trialWindUntil = 0f;
            trialSlideWindUntil = 0f;
            signatureBuffUsed = false;
            signatureBuffUntil = 0f;
            signatureBuffDuration = 0f;
            signatureBuffName = "";
            signatureBuffDesc = "";
            ResetSignatureEffects();
            shuangfeiButterflyReadyAt = 0f;
            linnaColorMask = linnaPrismShots = linnaMarkCount = foxShadowSpawnCount = foxShadowBurstCount = foxShadowReturnCount = 0;
            qingxiaoSwordLayers = 0; qingxiaoSwordBlockCount = qingxiaoCounterCount = 0;
            shuangfeiButterflyCount = 0;

            ApplyAnimator(Character);
            RefreshSprite();
        }

        /// <summary>只由无尽跑酷调用：随距离温和提速，不改基础角色数值。</summary>
        public void SetRunSpeedScale(float scale)
        {
            RunSpeedScale = Mathf.Clamp(scale, 0.25f, 4f);
            if (Character == null) return;
            var t = GameTuning.Current;
            maxSpeed = (t != null ? t.maxSpeed : 9f) * Character.speedMultiplier * RunSpeedScale;
        }

        public string SpriteKey(string pose, int frame)
        {
            var p = Character != null ? Character.SpritePrefix : "hero_ayue_";
            if (pose == "run" || pose == "idle" || pose == "crouch" || pose == "crouchwalk" || pose == "slide" ||
                pose == "landing" || pose == "signature" || pose == "airtuck" || pose == "skid") return p + pose + "_" + frame;
            // crouchin / slidein / standup 是单帧过渡姿势
            return p + pose;
        }

        void RefreshSprite()
        {
            if (sr == null) return;
            var s = Art.Get(SpriteKey("idle", 0));
            if (s != null) sr.sprite = s;
        }

        void Update()
        {
            if (IsDead) { UpdateAnimation(0f); return; }

            // ---- 输入采集
            float move;
            bool pressed, held, dashPressed;
            bool crouchHeld = false, slidePressed = false, signaturePressed = false;

            if (Sim.enabled)
            {
                move = Sim.move; pressed = Sim.jumpPressed; held = Sim.jumpHeld; dashPressed = Sim.dashPressed;
                crouchHeld = Sim.crouchHeld; slidePressed = Sim.slidePressed; signaturePressed = Sim.signaturePressed;
                Sim.ClearPressed();
            }
            else if (SharedInput.enabled)
            {
                move = SharedInput.move; pressed = SharedInput.jumpPressed; held = SharedInput.jumpHeld;
                dashPressed = SharedInput.dashPressed;
                crouchHeld = SharedInput.crouchHeld; slidePressed = SharedInput.slidePressed; signaturePressed = SharedInput.signaturePressed;
                SharedInput.ClearPressed();
            }
            else
            {
                move = ReadKeyboard();
                pressed = KeyBindings.Pressed(GameAction.Jump);
                held = KeyBindings.Down(GameAction.Jump);
                dashPressed = KeyBindings.Pressed(GameAction.Dash);
                crouchHeld = KeyBindings.Down(GameAction.Crouch);
                slidePressed = KeyBindings.Pressed(GameAction.Slide);
                signaturePressed = KeyBindings.Pressed(GameAction.Signature);
            }

            inputX = move;
            CrouchInputHeld = crouchHeld;

            // ---- 跳跃：按下立即执行，不依赖 FixedUpdate
            if (pressed)
            {
                jumpBufferTimer = jumpBuffer;
                TryJump();
            }
            else
            {
                jumpBufferTimer -= Time.deltaTime;
            }

            // ---- 缓冲：落地瞬间如果还有缓冲，补一次跳跃
            if (jumpBufferTimer > 0f && (IsGrounded || coyoteTimer > 0f))
            {
                TryJump();
            }

            if (dashPressed) TryDash();
            if (slidePressed) TryStartSlide();
            if (signaturePressed) TryStartSignature();

            UpdateTimers();
            // 招牌动作期间把移动输入锁住，动作结束后自动恢复玩家原有输入；跳跃/冲刺可提前取消。
            if (signatureTimer > 0f) { inputX = 0f; move = 0f; }
            var canCrouch = IsGrounded && dashActive <= 0f && slideActive <= 0f
                            && signatureTimer <= 0f && hurtTimer <= 0f && landingTimer <= 0f;
            if (crouchHeld && canCrouch) IsCrouching = true;
            else if (lowProfile && slideActive <= 0f && !CanStandUp()) IsCrouching = true; // 头顶有矮檐：松键也不能站起
            else IsCrouching = false;
            if (slideActive <= 0f)
            {
                if (IsCrouching) SetSlideProfile(true);
                else if (lowProfile && CanStandUp()) SetSlideProfile(false);
            }
            ApplyGravityTuning(held);
            UpdateFacing(move);
            UpdateSquash();
            UpdateState(move);
            UpdateAnimation(move);
            UpdateSignatureEffects(Time.deltaTime);
        }

        void FixedUpdate()
        {
            if (IsDead) return;

            ProbeGround();
            ProbeWalls();

            if (dashActive > 0f)
            {
                body.velocity = new Vector2(FacingSign * dashSpeed, 0f);
                return;
            }
            if (slideActive > 0f)
            {
                var boosted = Time.time < slideBoostSpeedUntil;
                if (IsGrounded || boosted)
                {
                    var slideSpeed = boosted ? slideBoostSpeed : maxSpeed * SlideSpeedMultiplier;
                    // 弹射滑过裂隙时锁住高度（不让重力在飞越途中把人坠下去）；落地后恢复正常滑行。
                    if (boosted && !IsGrounded)
                    {
                        // 出发时给滑行者一个固定的“贴檐高度”，避免擦到对岸地形的直角边被挡住。
                        if (body.position.y < slideBoostClearY) body.position = new Vector2(body.position.x, slideBoostClearY);
                        body.velocity = new Vector2(slideDir * slideSpeed, 0f);
                    }
                    else body.velocity = new Vector2(slideDir * slideSpeed, Mathf.Max(body.velocity.y, -maxFallSpeed));
                    return;
                }
                StopSlide();
            }

            ApplyHorizontal();
        }

        bool IsDead { get { return GameManager.Instance != null && GameManager.Instance.IsGameOver; } }

        /// <summary>供外部（联机模块）查询角色是否已死亡。</summary>
        public bool IsDeadOrOver { get { return IsDead; } }

        static float ReadKeyboard()
        {
            if (KeyBindings.Down(GameAction.MoveLeft)) return -1f;
            if (KeyBindings.Down(GameAction.MoveRight)) return 1f;
            return 0f;
        }

        /// <summary>
        /// 地面检测：多射线覆盖面更广，避免落地瞬间漏判。
        /// 只在这里更新 IsGrounded 和土狼计时，不动 jumpsUsed。
        /// </summary>
        void ProbeGround()
        {
            if (col == null) return;

            var b = col.bounds;
            var wasGrounded = IsGrounded;

            // 三条射线：左中右，距离放宽到 0.18
            var y = b.min.y - 0.02f;
            var xs = new[] { b.min.x + 0.08f, b.center.x, b.max.x - 0.08f };

            var grounded = false;
            foreach (var x in xs)
            {
                var hits = Physics2D.RaycastAll(new Vector2(x, y), Vector2.down, 0.18f);
                foreach (var h in hits)
                {
                    if (h.collider == null || h.collider == col || h.collider.isTrigger) continue;
                    if (h.collider.GetComponent<HeroController>() != null) continue;
                    grounded = true;
                    break;
                }
                if (grounded) break;
            }

            IsGrounded = grounded;

            if (IsGrounded)
            {
                coyoteTimer = coyoteTime;
                lastGroundedTime = Time.time;

                // 关键修复：只有在"从空中回到地面"时才重置跳跃次数。
                // 且必须距离上次起跳超过 0.1 秒，避免起跳瞬间被重新判定为落地。
                var canResetJumps = !wasGrounded && (Time.time - lastJumpTime > 0.1f);

                if (canResetJumps)
                {
                    jumpsUsed = 0;
                    airDashUsed = 0;
                    if (body.velocity.y <= 0.5f) OnLanded();
                }
            }
            else
            {
                coyoteTimer -= Time.fixedDeltaTime;
            }
        }

        void ProbeWalls()
        {
            if (col == null) return;
            var b = col.bounds;

            var rightHits = Physics2D.RaycastAll(new Vector2(b.max.x - 0.02f, b.center.y), Vector2.right, wallCheckDistance);
            var leftHits = Physics2D.RaycastAll(new Vector2(b.min.x + 0.02f, b.center.y), Vector2.left, wallCheckDistance);

            var hitR = HasWall(rightHits);
            var hitL = HasWall(leftHits);

            if (hitR && !IsGrounded) { IsTouchingWall = true; WallDir = 1; }
            else if (hitL && !IsGrounded) { IsTouchingWall = true; WallDir = -1; }
            else { IsTouchingWall = false; WallDir = 0; }
        }

        bool HasWall(RaycastHit2D[] hits)
        {
            foreach (var h in hits)
            {
                if (h.collider == null || h.collider == col || h.collider.isTrigger) continue;
                if (h.collider.GetComponent<HeroController>() != null) continue;
                return true;
            }
            return false;
        }

        void UpdateTimers()
        {
            if (dashActive > 0f)
            {
                dashActive -= Time.deltaTime;
            }
            if (dashTimer > 0f) dashTimer -= Time.deltaTime;
            if (hurtTimer > 0f) hurtTimer -= Time.deltaTime;
            if (knockbackLock > 0f) knockbackLock -= Time.deltaTime;
            if (slideActive > 0f)
            {
                slideActive -= Time.deltaTime;
                if (slideActive <= 0f || hurtTimer > 0f || (!IsGrounded && Time.time >= slideBoostSpeedUntil)) StopSlide();
            }
            if (slideCooldown > 0f) slideCooldown -= Time.deltaTime;
            if (signatureTimer > 0f)
            {
                signatureTimer -= Time.deltaTime;
                if (!IsGrounded || hurtTimer > 0f) signatureTimer = 0f;
            }
            if (signatureCooldown > 0f) signatureCooldown -= Time.deltaTime;
            if (landingTimer > 0f) landingTimer -= Time.deltaTime;
            if (trail != null && dashActive <= 0f && slideActive <= 0f) trail.enabled = false;
        }

        void ApplyHorizontal()
        {
            if (knockbackLock > 0f) return;

            var target = inputX * maxSpeed * (IsCrouching ? 0.48f : 1f);
            if (Time.time < trialWindUntil && !IsCrouching) target = trialWindX;
            if (Time.time < trialSlideWindUntil && !IsSliding) target = trialSlideWindX;
            var cur = body.velocity.x;
            var rate = Mathf.Abs(target) > 0.01f
                ? (IsGrounded ? accel : airAccel)
                : (IsGrounded ? decel : airDecel);

            var next = Mathf.MoveTowards(cur, target, rate * Time.fixedDeltaTime);
            body.velocity = new Vector2(next, Mathf.Max(body.velocity.y, -maxFallSpeed));
        }

        void ApplyGravityTuning(bool holdingJump)
        {
            var vy = body.velocity.y;

            if (vy < 0f)
            {
                // ---- 优先级 1：贴墙下滑（最慢，4 单位/秒）
                if (IsTouchingWall && vy < -wallSlideSpeed && !IsGrounded)
                {
                    body.velocity = new Vector2(body.velocity.x, -wallSlideSpeed);
                    return;
                }

                // ---- 优先级 2：缓冲护符（限速 8 单位/秒）
                if (HasFeather)
                {
                    var slowCap = -featherFallSpeed;
                    if (vy < slowCap)
                        body.velocity = new Vector2(body.velocity.x, slowCap);
                    return;
                }

                // ---- 优先级 3：正常下落（带机型乘子）
                body.velocity += Vector2.up * Physics2D.gravity.y * (fallMultiplier - 1f) * Time.deltaTime;
            }
            else if (vy > 0f && !holdingJump)
            {
                body.velocity += Vector2.up * Physics2D.gravity.y * (lowJumpMultiplier - 1f) * Time.deltaTime;
            }
        }

        // ---- 缓冲护符（限时缓降 + 免疫坠落伤害）
        float featherUntil;

        [Tooltip("护符生效时的最大下落速度（应小于 wallSlideSpeed 才更有意义）")]
        public float featherFallSpeed = 2.5f;

        /// <summary>获得限时缓冲护符。</summary>
        public void GrantFeather(float duration)
        {
            featherUntil = Mathf.Max(featherUntil, Time.time + duration);
        }

        /// <summary>护符剩余时间。</summary>
        public float FeatherRemaining { get { return Mathf.Max(0f, featherUntil - Time.time); } }

        /// <summary>是否处于缓冲护符状态。</summary>
        public bool HasFeather { get { return Time.time < featherUntil; } }

        void UpdateFacing(float move)
        {
            if (knockbackLock > 0f) return;
            if (slideActive > 0f || signatureTimer > 0f) return;
            if (move > 0.01f) FacingRight = true;
            else if (move < -0.01f) FacingRight = false;
        }

        /// <summary>
        /// 尝试跳跃。判定顺序：地面 → 蹬墙 → 空中多段。
        /// 每次成功跳跃后清空缓冲，避免连续触发。
        /// </summary>
        void TryJump()
        {
            if (Time.time < trialManeuverBlockedUntil || Time.time < trialNonSlideBlockedUntil) return;
            // 跳跃可随时取消滑铲/招牌动作；即使跳跃次数用完，也允许用来脱离动作展示。
            StopSlide();
            if (signatureTimer > 0f) signatureTimer = 0f;
            if (landingTimer > 0f) landingTimer = 0f;

            // 刚起跳的短暂时间内不再判定地面跳，避免同一帧重复触发
            var justJumped = Time.time - lastJumpTime < 0.08f;
            var canGroundJump = !justJumped && (IsGrounded || coyoteTimer > 0f);

            // ---- 地面跳
            if (canGroundJump)
            {
                body.velocity = new Vector2(body.velocity.x, jumpVelocity);
                jumpsUsed = 1;
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                lastJumpTime = Time.time;
                IsGrounded = false;
                squash = new Vector2(0.8f, 1.25f);
                if (fx != null) fx.Dust(transform.position + Vector3.down * 0.7f, 7);
                Sound.Play("jump");
                return;
            }

            // ---- 蹬墙跳
            if (IsTouchingWall && !IsGrounded)
            {
                body.velocity = new Vector2(-WallDir * wallJumpPush, wallJumpVelocity);
                FacingRight = WallDir < 0;
                jumpsUsed = 1;
                jumpBufferTimer = 0f;
                squash = new Vector2(0.82f, 1.2f);
                if (fx != null) fx.Dust(transform.position + Vector3.down * 0.6f, 6);
                Sound.Play("walljump");
                return;
            }

            // ---- 空中多段跳
            if (InfiniteJumpMode)
            {
                body.velocity = new Vector2(body.velocity.x, doubleJumpVelocity);
                jumpsUsed = 1;
                jumpBufferTimer = 0f;
                squash = new Vector2(0.85f, 1.18f);
                if (fx != null) fx.Ring(transform.position);
                Sound.Play("doublejump");
                return;
            }

            if (jumpsUsed < 1) jumpsUsed = 1;   // 保险：空中至少算用过 1 次

            if (jumpsUsed < EffectiveJumpCount)
            {
                var which = jumpsUsed;
                var vy = which == 1 ? doubleJumpVelocity : tripleJumpVelocity;

                body.velocity = new Vector2(body.velocity.x, vy);
                jumpsUsed++;
                jumpBufferTimer = 0f;
                squash = new Vector2(0.85f, 1.18f);
                if (fx != null) fx.Ring(transform.position);
                SpawnCloudStepIfBuff();
                TriggerAirJumpTrait();
                Sound.Play(which == 1 ? "doublejump" : "walljump");
                return;
            }
        }

        void OnLanded()
        {
            landingTimer = LandingDuration;
            // 裂隙滑索的弹射滑行落地后继续滑完，不能一碰右岸边缘就被普通落地逻辑截停。
            if (Time.time >= slideBoostSpeedUntil) StopSlide();
            squash = new Vector2(1.18f, 0.84f);
            if (fx != null) fx.Dust(transform.position + Vector3.down * 0.7f, 6);
            Sound.Play("land");
                TriggerShuangfeiLandingButterfly();
        }

        void TryDash()
        {
            if (Time.time < trialManeuverBlockedUntil || Time.time < trialNonSlideBlockedUntil) return;
            if (signatureTimer > 0f) signatureTimer = 0f;
            StopSlide();
            if (dashTimer > 0f) return;

            if (!IsGrounded)
            {
                if (airDashUsed >= AirDashCount) return;
                airDashUsed++;
            }

            dashActive = dashDuration;
            dashTimer = dashCooldown;
            body.velocity = new Vector2(FacingSign * dashSpeed, 0f);
            SpawnWindScarIfBuff();
            SpawnXinyuehuFoxShadow();
            // 琳奈：青色取自「冲刺」。跳=黄、冲=青、滑=粉，三色是三种不同动作而不是同一动作叠层。
            LinnaSampleColor(2);

            if (trail != null) trail.enabled = true;
            if (fx != null) fx.Trail(transform.position, FacingSign);
            Sound.Play("dash");
        }

        /// <summary>滑铲低姿态：只缩碰撞体，保持脚底位置不变；结束/取消时恢复原始胶囊。</summary>
        void SetSlideProfile(bool low)
        {
            if (col == null) return;
            if (low)
            {
                var lowH = Mathf.Min(SlideLowHeight, baseColSize.y);
                col.size = new Vector2(baseColSize.x, lowH);
                col.offset = new Vector2(baseColOffset.x, baseColOffset.y - (baseColSize.y - lowH) * 0.5f);
            }
            else
            {
                col.size = baseColSize;
                col.offset = baseColOffset;
            }
            lowProfile = low;
        }

        void StopSlide()
        {
            slideActive = 0f;
            slideBoostSpeedUntil = 0f;
            // 矮檐下面不能把碰撞体弹回站姿；否则会强行卡进天花板。
            if (lowProfile && !IsCrouching && CanStandUp()) SetSlideProfile(false);
        }

        /// <summary>站姿胶囊是否会撞到实体（单向平台不算天花板；忽略自己/队友/触发器）。</summary>
        bool CanStandUp()
        {
            if (col == null) return true;
            var standingCenter = (Vector2)transform.position + baseColOffset;
            var size = new Vector2(Mathf.Max(0.05f, baseColSize.x - 0.06f), Mathf.Max(0.05f, baseColSize.y - 0.06f));
            var overlaps = Physics2D.OverlapBoxAll(standingCenter, size, 0f);
            foreach (var h in overlaps)
            {
                if (h == null || h == col || h.isTrigger) continue;
                if (h.GetComponent<HeroController>() != null) continue;
                if (h.usedByEffector || h.GetComponent<PlatformEffector2D>() != null) continue;
                return false;
            }
            return true;
        }

        /// <summary>
        /// 必蹲机关专用：在机关范围内禁止跳跃/冲刺/滑铲/招牌动作（已经起跳或冲刺的也会被压下）。
        /// 蹲着慢走不受影响；防止用低姿态滑铲或高频冲刺绕过“只能下蹲”的设计。
        /// </summary>
        public void SuppressManeuversFor(float seconds)
        {
            trialManeuverBlockedUntil = Mathf.Max(trialManeuverBlockedUntil, Time.time + seconds);
            if (dashActive > 0f) dashActive = 0f;
            if (signatureTimer > 0f) signatureTimer = 0f;
            if (slideActive > 0f) StopSlide();
            jumpBufferTimer = 0f;
            if (body != null && !IsCrouching && body.velocity.y > 0f)
                body.velocity = new Vector2(body.velocity.x, 0f);
        }

        /// <summary>风匣低膛的外加逆风：只作用于没低伏（IsCrouching=false）的站姿。</summary>
        public void ApplyCrouchTrialWind(float velocityX, float until)
        {
            if (IsCrouching) return;
            trialWindX = velocityX;
            trialWindUntil = until;
        }

        /// <summary>脚离开风匣贴地判定带（例如从上方跳着经过）后立刻停掉余风。</summary>
        public void ClearCrouchTrialWind()
        {
            trialWindUntil = 0f;
            trialWindX = 0f;
        }

        /// <summary>必滑铲机关专用：禁跳跃/冲刺/招牌，但保留滑铲；不阻止普通行走或下蹲（它们会被机关规则淘汰）。</summary>
        public void SuppressNonSlideFor(float seconds)
        {
            trialNonSlideBlockedUntil = Mathf.Max(trialNonSlideBlockedUntil, Time.time + seconds);
            if (dashActive > 0f) dashActive = 0f;
            if (signatureTimer > 0f) signatureTimer = 0f;
            jumpBufferTimer = 0f;
            if (body != null && !IsSliding && body.velocity.y > 0f)
                body.velocity = new Vector2(body.velocity.x, 0f);
        }

        /// <summary>风轨切线：只有滑铲姿态能无视的风压。</summary>
        public void ApplySlideTrialWind(float velocityX, float until)
        {
            if (IsSliding) return;
            trialSlideWindX = velocityX;
            trialSlideWindUntil = until;
        }

        /// <summary>离开风轨范围立刻停掉残留风压，避免刚滑出右边界又被余风拖回去。</summary>
        public void ClearSlideTrialWind()
        {
            trialSlideWindUntil = 0f;
        }

        /// <summary>裂隙滑索：只有滑铲中才接受弹射加速，并延长本次滑行到足够越过裂隙。</summary>
        public void BoostSlide(float speed, float minimumDuration)
        {
            if (slideActive <= 0f || !IsGrounded) return;
            slideActive = Mathf.Max(slideActive, minimumDuration);
            slideCooldown = Mathf.Max(slideCooldown, minimumDuration + SlideCooldown);
            slideBoostSpeed = speed;
            slideBoostSpeedUntil = Time.time + minimumDuration;
            if (slideBoostClearY < -100f) slideBoostClearY = transform.position.y + 0.5f;
            body.velocity = new Vector2(slideDir * speed, body.velocity.y);
            if (trail != null) trail.enabled = true;
        }

        /// <summary>
        /// 地面滑铲：按下滑铲即向当前朝向滑出；按住左右则向该方向滑。
        /// 低姿缩短碰撞体可钻矮缝/降低受击面，滑行中免疫地刺、熔岩与敌我接触伤害；可被跳跃/冲刺/受伤取消。
        /// </summary>
        void TryStartSlide()
        {
            if (Time.time < trialManeuverBlockedUntil) return;
            if (!IsGrounded || hurtTimer > 0f || dashActive > 0f || slideActive > 0f || signatureTimer > 0f) return;
            if (slideCooldown > 0f) return;

            // 不按方向也能发动：默认向角色当前朝向滑铲（修掉“单按 C 没反应”）。
            slideDir = inputX > 0.1f ? 1 : (inputX < -0.1f ? -1 : (FacingRight ? 1 : -1));
            FacingRight = slideDir > 0;
            slideActive = SlideDuration;
            slideCooldown = SlideCooldown;
            slideBoostSpeedUntil = 0f;
            slideBoostClearY = -999f;
            landingTimer = 0f;
            SetSlideProfile(true);
            body.velocity = new Vector2(slideDir * maxSpeed * SlideSpeedMultiplier, body.velocity.y);
            if (trail != null) trail.enabled = true;
            if (fx != null)
            {
                fx.Trail(transform.position, slideDir);
                fx.Dust(transform.position + Vector3.down * 0.65f, 6);
            }
            // 琳奈：粉色取自「滑铲」。
            LinnaSampleColor(4);
            Sound.Play("dash");
        }

        /// <summary>角色专属招牌动作：短暂站定展示 + 专属光效，动作期间锁住水平输入；跳跃/冲刺/受伤可取消。</summary>
        void TryStartSignature()
        {
            if (Time.time < trialManeuverBlockedUntil || Time.time < trialNonSlideBlockedUntil) return;
            if (!IsGrounded || hurtTimer > 0f || dashActive > 0f || slideActive > 0f || signatureTimer > 0f) return;
            if (signatureCooldown > 0f) return;

            signatureTimer = SignatureDuration;
            signatureCooldown = SignatureCooldown;
            landingTimer = 0f;
            body.velocity = new Vector2(0f, body.velocity.y);
            // 每局（每次进入关卡）只有第一次招牌动作给 buff、专属光效与提示；
            // 之后仍可做招牌动作，但不再重复加 buff/刷新时间，也不再触发首次光效。
            if (!signatureBuffUsed)
            {
                signatureBuffUsed = true;
                ActivateSignatureBuff();
                PlaySignatureFx();
            }
        }

        void ActivateSignatureBuff()
        {
            var id = Character != null ? Character.id : "ayue";
            deathWardUsed = false;
            wispPulseTimer = 0.35f;
            switch (id)
            {
                case "ashan":
                    signatureBuffName = "追风残像";
                    signatureBuffDuration = 10f;
                    signatureBuffDesc = "10秒 每次冲刺在起点留下残像，0.25秒后爆风伤害附近敌人（不伤首领）";
                    break;
                case "axiang":
                    signatureBuffName = "云端栈道";
                    signatureBuffDuration = 12f;
                    signatureBuffDesc = "12秒 每次空中二段/三段跳，在起跳点留下一块可站立3秒的云台";
                    break;
                case "aying":
                    signatureBuffName = "灯灵代偿";
                    signatureBuffDuration = 10f;
                    signatureBuffDesc = "10秒 灯灵替你挡下一次致命伤：保留1心并释放净焰，击败附近普通敌人";
                    break;
                case "xingrong":
                    signatureBuffName = "本色协奏";
                    signatureBuffDuration = 10f;
                    signatureBuffDesc = "10秒 立刻集齐黄/青/粉三色；期间每次集齐三色，折光弹自动命中最远8格的最近至多3名普通敌人：各造成1点并附加【折光】8秒（每次受伤+2，不直接绕过实际受击）";
                    // 本色协奏：直接把调色盘补满，下一次更新立刻发射（有目标时）。
                    linnaColorMask = 7;
                    break;
                case "luxi":
                    signatureBuffName = "照心";
                    signatureBuffDuration = 10f;
                    signatureBuffDesc = "10秒 由「归心」转入「照心」：冲刺狐影不再归位减冷却，而是0.40秒即化分形金雷，命中5.2格内普通敌人各2点，0.7秒后再追击同一批目标各2点（共2道）；入照心立即重置冲刺冷却";
                    dashTimer = 0f;
                    break;
                case "feiye":
                    signatureBuffName = "心剑归宗";
                    signatureBuffDuration = 10f;
                    signatureBuffDesc = "10秒 立即凝3道护体剑光，上限升5层；期间每次踩中敌人添2层；护体剑光挡伤破碎时飞剑反击7格内最近普通敌人2点";
                    qingxiaoSwordLayers = Mathf.Min(5, qingxiaoSwordLayers + 3);
                    break;
                case "shuangfei":
                    signatureBuffName = "霜华蝶引";
                    signatureBuffDuration = 10f;
                    signatureBuffDesc = "10秒 落地唤3只霜蝶寻宝（12格）；蝶群每1.4秒自行再寻1件光屑/灯芯";
                    shuangfeiPulseTimer = 0.4f;
                    shuangfeiButterflyReadyAt = Time.time;
                    break;
                default:
                    signatureBuffName = "灯灵引路";
                    signatureBuffDuration = 12f;
                    signatureBuffDesc = "12秒 提灯光灵环绕：每1.1秒自动灼击附近一只普通敌人（不攻击首领）";
                    break;
            }
            signatureBuffUntil = Time.time + signatureBuffDuration;
            if (id == "ayue") EnsureWispObject();
            var gm = GameManager.Instance;
            if (gm != null)
                gm.Toast("本局首次「" + SignatureName + "」已使用：" + signatureBuffDesc);
        }

        void UpdateSignatureEffects(float dt)
        {
            // 琳奈「本色取样」：三色齐全时自动射出一发折光弹；没有目标就保持满色待发，不浪费取样。
            if (Character != null && Character.id == "xingrong" && linnaColorMask == 7) TryReleaseLinnaPrismVolley();

            if (ActiveBuffId == "ayue")
            {
                if (wispObject == null) EnsureWispObject();
                if (wispObject != null)
                {
                    if (!wispObject.activeSelf) wispObject.SetActive(true);
                    var t = Time.time;
                    wispObject.transform.localPosition = new Vector3(Mathf.Cos(t * 3.3f) * 1.35f, 1.05f + Mathf.Sin(t * 4.2f) * 0.42f, 0f);
                    var sc = 0.85f + Mathf.Sin(t * 6.2f) * 0.16f;
                    wispObject.transform.localScale = new Vector3(sc, sc, 1f);
                    wispPulseTimer -= dt;
                    if (wispPulseTimer <= 0f)
                    {
                        var target = FindNearestNormalEnemy(7f);
                        if (target == null) wispPulseTimer = 0.2f;
                        else
                        {
                            var dir = target.transform.position.x >= transform.position.x ? 1 : -1;
                            var beetle = target.GetComponent<BeetleEnemy>();
                            if (beetle != null) beetle.TakeDamage(1, dir);
                            else
                            {
                                var moth = target.GetComponent<MothEnemy>();
                                if (moth != null) moth.TakeDamage(1, dir);
                            }
                            wispPulseCount++;
                            wispPulseTimer = 1.1f;
                            if (fx != null) fx.Hit(target.transform.position, dir);
                        }
                    }
                }
            }
            else if (wispObject != null && wispObject.activeSelf)
            {
                wispObject.SetActive(false);
            }

            // 霜绯 · 霜华蝶引：不借灯光/不伤害。剑舞余韵化成霜蝶，自动替她拾取附近光屑或灯芯。
            if (ActiveBuffId == "shuangfei")
            {
                shuangfeiPulseTimer -= dt;
                if (shuangfeiPulseTimer <= 0f)
                {
                    shuangfeiPulseTimer = 1.4f;
                    SendShuangfeiFrostButterflies(1, 12f);
                }
            }

            // 残像在冲刺结束后才爆开；Buff 过期后已经留下的残像仍会正常结算。
            for (var i = windScars.Count - 1; i >= 0; i--)
            {
                var scar = windScars[i];
                scar.fuse -= dt;
                if (!scar.burst && scar.fuse <= 0f)
                {
                    scar.burst = true;
                    BuffAreaDamage(scar.pos, 2.2f, 1);
                    afterimageBurstCount++;
                    if (fx != null) fx.Ring(scar.pos);
                }
                scar.life -= dt;
                if (scar.sr != null)
                {
                    var c = scar.sr.color;
                    c.a = Mathf.Clamp01(scar.life / 0.4f) * 0.72f;
                    scar.sr.color = c;
                }
                if (scar.life <= 0f)
                {
                    if (scar.go != null) Destroy(scar.go);
                    windScars.RemoveAt(i);
                }
            }
        }

        List<GameObject> FindNormalEnemiesInRadius(Vector3 center, float range)
        {
            var found = new List<GameObject>();
            var r2 = range * range;
            foreach (var e in FindObjectsOfType<BeetleEnemy>())
            {
                if (e == null) continue;
                if (((Vector2)e.transform.position - (Vector2)center).sqrMagnitude <= r2) found.Add(e.gameObject);
            }
            foreach (var e in FindObjectsOfType<MothEnemy>())
            {
                if (e == null) continue;
                if (((Vector2)e.transform.position - (Vector2)center).sqrMagnitude <= r2) found.Add(e.gameObject);
            }
            return found;
        }

        GameObject FindNearestNormalEnemy(float range, HashSet<GameObject> exclude = null, Vector3? from = null)
        {
            GameObject best = null;
            var bestD = range * range;
            var origin = from ?? transform.position;
            foreach (var e in FindObjectsOfType<BeetleEnemy>())
            {
                if (e == null) continue;
                if (exclude != null && exclude.Contains(e.gameObject)) continue;
                var d = ((Vector2)e.transform.position - (Vector2)origin).sqrMagnitude;
                if (d < bestD) { bestD = d; best = e.gameObject; }
            }
            foreach (var e in FindObjectsOfType<MothEnemy>())
            {
                if (e == null) continue;
                if (exclude != null && exclude.Contains(e.gameObject)) continue;
                var d = ((Vector2)e.transform.position - (Vector2)origin).sqrMagnitude;
                if (d < bestD) { bestD = d; best = e.gameObject; }
            }
            return best;
        }

        /// <summary>对中心的普通敌人（不含守塔首领）造成一次伤害；Buff 的范围招式共用。</summary>
        void BuffAreaDamage(Vector2 center, float radius, int amount)
        {
            var r2 = radius * radius;
            foreach (var e in FindObjectsOfType<BeetleEnemy>())
            {
                if (e == null) continue;
                if (((Vector2)e.transform.position - center).sqrMagnitude > r2) continue;
                e.TakeDamage(amount, e.transform.position.x >= center.x ? 1 : -1);
            }
            foreach (var e in FindObjectsOfType<MothEnemy>())
            {
                if (e == null) continue;
                if (((Vector2)e.transform.position - center).sqrMagnitude > r2) continue;
                e.TakeDamage(amount, e.transform.position.x >= center.x ? 1 : -1);
            }
        }

        void DamageNormalTarget(GameObject target, int amount, int dir)
        {
            if (target == null) return;
            var beetle = target.GetComponent<BeetleEnemy>();
            if (beetle != null) { beetle.TakeDamage(amount, dir); return; }
            var moth = target.GetComponent<MothEnemy>();
            if (moth != null) moth.TakeDamage(amount, dir);
        }

        // ============================================================
        // 付费角色常驻特性（各自独立触发规则，不是移速/跳高数值加点）
        // ============================================================

        /// <summary>
        /// 琳奈「折光取样」：二/三段跳积【本色】；满3层或照心 Buff 中把最近普通敌人标记【折光】。
        /// 折光只增加该目标后续受到的伤害（mark），不直接造成伤害。
        /// </summary>
        void MarkNormalTarget(GameObject target, float seconds, int bonus)
        {
            if (target == null) return;
            var beetle = target.GetComponent<BeetleEnemy>();
            if (beetle != null) beetle.MarkFracture(seconds, bonus);
            else { var moth = target.GetComponent<MothEnemy>(); if (moth != null) moth.MarkFracture(seconds, bonus); }
            linnaMarkCount++;
            var pos = target.transform.position + Vector3.up * 0.35f;
            if (fx != null) fx.Sparkle(pos);
            BossFx.Spawn("ring", pos, new Vector2(0.28f, 0.20f), new Vector2(1.15f, 0.66f), 0.42f,
                new Color(1f, 0.86f, 0.52f, 0.9f), 0f, 120f, 1f);
            BossFx.Spawn("sparkle", pos + Vector3.up * 0.25f, new Vector2(0.32f, 0.32f), new Vector2(0.95f, 0.95f), 0.48f,
                new Color(0.48f, 0.92f, 1f, 0.92f), 0.03f, 0f, 1f);
        }

        void TriggerAirJumpTrait()
        {
            if (Character == null) return;
            // 琳奈：黄色取自「空中二/三段跳」。清宵的剑光改由踩中敌人凝聚（不再由空中跳白给）。
            if (Character.id == "xingrong") LinnaSampleColor(1);
        }

        /// <summary>
        /// 琳奈「本色取样」：空中多段跳取黄(1)、冲刺取青(2)、滑铲取粉(4)。
        /// 三种不同动作各取一色；三种齐全后自动装填/射出折光弹，不靠同一动作叠层。
        /// </summary>
        void LinnaSampleColor(int bit)
        {
            if (Character == null || Character.id != "xingrong") return;
            if ((linnaColorMask & bit) != 0) return;
            linnaColorMask |= bit;
            var p = transform.position + Vector3.up * 0.45f;
            Color c = bit == 1 ? new Color(1f, 0.84f, 0.36f, 0.96f)
                : bit == 2 ? new Color(0.30f, 0.92f, 1f, 0.96f)
                : new Color(1f, 0.48f, 0.76f, 0.96f);
            if (fx != null) fx.Sparkle(p);
            BossFx.Spawn("sparkle", p, new Vector2(0.32f, 0.32f), new Vector2(1.05f, 1.05f), 0.42f, c, 0.02f, 70f, 1f);
            BossFx.Spawn("ring", p, new Vector2(0.28f, 0.18f), new Vector2(0.82f, 0.46f), 0.34f, c, 0f, 110f, 1f);
            if (linnaColorMask == 7) TryReleaseLinnaPrismVolley();
        }

        /// <summary>
        /// 折光弹：取最近普通敌人（常态1名；本色协奏期间最多3名，皆在8格内）各造成1点，再附加折光。
        /// 先结算命中伤害、后贴标记：同一发不会吃自己的易伤；后续实际伤害才增加（常态+1 / 协奏+2）。
        /// </summary>
        bool TryReleaseLinnaPrismVolley()
        {
            if (Character == null || Character.id != "xingrong" || linnaColorMask != 7) return false;
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return false;
            var buffed = ActiveBuffId == "xingrong";
            var targets = new List<GameObject>();
            var exclude = new HashSet<GameObject>();
            var maxTargets = buffed ? 3 : 1;
            for (var i = 0; i < maxTargets; i++)
            {
                var t = FindNearestNormalEnemy(8f, exclude);
                if (t == null) break;
                targets.Add(t);
                exclude.Add(t);
            }
            if (targets.Count == 0) return false;   // 留满三色，等敌人进入8格自动射击
            linnaColorMask = 0;
            linnaPrismShots++;
            var origin = transform.position + Vector3.up * 0.42f;
            var shotColor = buffed ? new Color(1f, 0.76f, 0.38f, 0.96f) : new Color(0.55f, 0.92f, 1f, 0.94f);
            BossFx.Spawn("ring", origin, new Vector2(0.34f, 0.26f), new Vector2(buffed ? 1.9f : 1.35f, buffed ? 1.05f : 0.72f), 0.42f,
                shotColor, 0f, 140f, 1f);
            if (fx != null) { fx.Sparkle(origin); fx.Ring(origin); }
            foreach (var target in targets)
            {
                var dir = target.transform.position.x >= transform.position.x ? 1 : -1;
                var tp = target.transform.position + Vector3.up * 0.22f;
                BossFx.Spawn("sparkle", tp, new Vector2(0.34f, 0.34f), new Vector2(1.12f, 1.12f), 0.40f, shotColor, 0.02f, 90f, 1f);
                DamageNormalTarget(target, 1, dir);
                MarkNormalTarget(target, buffed ? 8f : 6f, buffed ? 2 : 1);
            }
            return true;
        }

        /// <summary>心月狐「万相分形」：冲刺起点留一道狐影；常态归心剪冷却，照心状态化为金雷。</summary>
        void SpawnXinyuehuFoxShadow()
        {
            if (Character == null || Character.id != "luxi") return;
            var buff = ActiveBuffId == "luxi";
            var pos = (Vector2)transform.position + Vector2.up * 0.42f;
            FoxShadow.Create(this, pos, buff);
            foxShadowSpawnCount++;
            BossFx.Spawn("ring", pos, new Vector2(0.32f, 0.24f), new Vector2(buff ? 1.55f : 1.1f, buff ? 0.85f : 0.6f), 0.38f,
                buff ? new Color(1f, 0.86f, 0.45f, 0.9f) : new Color(0.62f, 0.82f, 1f, 0.86f), 0f, 150f, 1f);
        }

        /// <summary>
        /// 心月狐常态「归心」：小狐影0.30秒后归位，只追最近一名普通敌人1点（5.5格），并令冲刺冷却缩短0.28秒。
        /// 不在原地爆范围；这是移动/追击形态，和照心形态的延迟双雷区分开。
        /// </summary>
        public void ApplyFoxShadowStrike(Vector3 pos)
        {
            if (Character == null || Character.id != "luxi") return;
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return;
            foxShadowReturnCount++;
            dashTimer = Mathf.Max(0f, dashTimer - 0.28f);
            var target = FindNearestNormalEnemy(5.5f, null, pos);
            if (target != null)
            {
                var dir = target.transform.position.x >= pos.x ? 1 : -1;
                var tp = target.transform.position + Vector3.up * 0.25f;
                BossFx.Spawn("sparkle", tp, new Vector2(0.32f, 0.32f), new Vector2(1.05f, 1.05f), 0.40f,
                    new Color(0.62f, 0.86f, 1f, 0.96f), 0.02f, 90f, 1f);
                DamageNormalTarget(target, 1, dir);
            }
            BossFx.Spawn("ring", pos, new Vector2(0.30f, 0.22f), new Vector2(1.35f, 0.74f), 0.42f,
                new Color(0.64f, 0.86f, 1f, 0.9f), 0f, -170f, 1f);
            BossFx.Spawn("sparkle", pos + Vector3.up * 0.18f, new Vector2(0.30f, 0.30f), new Vector2(0.95f, 0.95f), 0.40f,
                new Color(1f, 0.9f, 0.64f, 0.9f), 0.02f, 0f, 1f);
        }

        /// <summary>
        /// 照心第1道金雷：在落点5.2格内选普通敌人（不伤首领）各打2点，返回命中名单。
        /// 名单交给 FoxShadow 在0.7秒后追补第二道，追踪同一批仍存活目标，避免首道击退把目标推到范围外而丢第二段。
        /// </summary>
        public List<GameObject> ApplyFoxShadowBurst(Vector3 pos, float radius, int damage)
        {
            var hit = new List<GameObject>();
            if (Character == null || Character.id != "luxi") return hit;
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return hit;
            foxShadowBurstCount++;
            hit = FindNormalEnemiesInRadius(pos, radius);
            foreach (var target in hit)
            {
                if (target == null) continue;
                var dir = target.transform.position.x >= pos.x ? 1 : -1;
                DamageNormalTarget(target, damage, dir);
            }
            BossFx.Spawn("ring", pos, new Vector2(0.40f, 0.24f), new Vector2(radius * 0.50f, radius * 0.30f), 0.44f,
                new Color(1f, 0.80f, 0.34f, 0.92f), 0f, 155f, 1f);
            BossFx.Spawn("ring", pos + Vector3.up * 0.16f, new Vector2(0.27f, 0.18f), new Vector2(radius * 0.35f, radius * 0.20f), 0.48f,
                new Color(0.76f, 0.55f, 1f, 0.86f), 0.04f, -180f, 1f);
            for (var i = 0; i < 5; i++)
            {
                var a = (i * 72f + 24f) * Mathf.Deg2Rad;
                BossFx.Spawn("sparkle", pos + new Vector3(Mathf.Cos(a) * radius * 0.40f, Mathf.Sin(a) * radius * 0.28f, 0f),
                    new Vector2(0.36f, 0.36f), new Vector2(0.08f, 0.08f), 0.42f,
                    i % 2 == 0 ? new Color(1f, 0.84f, 0.42f, 0.95f) : new Color(0.95f, 0.55f, 0.92f, 0.92f), 0.03f * i, 0f, 1f);
            }
            if (fx != null) fx.Ring(pos);
            return hit;
        }

        /// <summary>照心第2道金雷：0.7秒后对第1道锁定的同一批目标各再打2点（目标已死/离场则跳过），再次命中不再重新选范围。</summary>
        public void ApplyFoxShadowEcho(Vector3 pos, List<GameObject> lockedTargets, int damage)
        {
            if (Character == null || Character.id != "luxi") return;
            if (GameManager.Instance == null || GameManager.Instance.IsGameOver) return;
            foxShadowBurstCount++;
            if (lockedTargets != null)
            {
                foreach (var target in lockedTargets)
                {
                    if (target == null || !target.activeInHierarchy) continue;
                    var dir = target.transform.position.x >= pos.x ? 1 : -1;
                    var tp = target.transform.position + Vector3.up * 0.25f;
                    BossFx.Spawn("sparkle", tp, new Vector2(0.36f, 0.36f), new Vector2(1.18f, 1.18f), 0.44f,
                        new Color(1f, 0.80f, 0.36f, 0.96f), 0.02f, 105f, 1f);
                    DamageNormalTarget(target, damage, dir);
                }
            }
            BossFx.Spawn("ring", pos, new Vector2(0.38f, 0.24f), new Vector2(2.55f, 1.45f), 0.48f,
                new Color(1f, 0.76f, 0.32f, 0.94f), 0f, -170f, 1f);
            BossFx.Spawn("sparkle", pos + Vector3.up * 0.22f, new Vector2(0.40f, 0.40f), new Vector2(1.25f, 1.25f), 0.46f,
                new Color(1f, 0.93f, 0.68f, 0.96f), 0.02f, 45f, 1f);
        }

        /// <summary>清宵「护体剑光」：每次踩中敌人凝聚剑光；心剑归宗时每次踩敌添2层、上限5。</summary>
        public void OnStompedEnemy()
        {
            if (Character == null || Character.id != "feiye") return;
            AddQingxiaoSwordLight(ActiveBuffId == "feiye" ? 2 : 1);
        }

        void AddQingxiaoSwordLight(int amount)
        {
            if (Character == null || Character.id != "feiye") return;
            var max = ActiveBuffId == "feiye" ? 5 : 3;
            var before = qingxiaoSwordLayers;
            qingxiaoSwordLayers = Mathf.Min(max, qingxiaoSwordLayers + Mathf.Max(1, amount));
            if (qingxiaoSwordLayers <= before) return;
            var pos = transform.position + Vector3.up * 0.45f;
            if (fx != null) fx.Sparkle(pos);
            BossFx.Spawn("sparkle", pos, new Vector2(0.34f, 0.34f), new Vector2(1.0f, 1.0f), 0.44f,
                new Color(0.70f, 0.97f, 1f, 0.92f), 0f, 45f, 1f);
            BossFx.Spawn("ring", pos, new Vector2(0.30f, 0.22f), new Vector2(0.95f, 0.58f), 0.38f,
                new Color(0.80f, 1f, 0.99f, 0.84f), 0f, 135f, 1f);
        }

        /// <summary>清宵心剑护体：消耗1道剑光完全挡伤不扣心；心剑归宗期间破光会飞剑反击最近普通敌人2点。</summary>
        public bool TryAbsorbPaidHit()
        {
            if (Character == null || Character.id != "feiye") return false;
            if (qingxiaoSwordLayers <= 0) return false;
            qingxiaoSwordLayers--;
            qingxiaoSwordBlockCount++;
            var p = transform.position + Vector3.up * 0.35f;
            if (fx != null) { fx.Ring(p); fx.Sparkle(p + Vector3.up * 0.35f); }
            BossFx.Spawn("ring", p, new Vector2(0.32f, 0.24f), new Vector2(1.75f, 0.98f), 0.46f,
                new Color(0.72f, 0.97f, 1f, 0.9f), 0f, 145f, 1f);
            BossFx.Spawn("sparkle", p + Vector3.up * 0.2f, new Vector2(0.34f, 0.34f), new Vector2(1.2f, 1.2f), 0.46f,
                new Color(0.9f, 1f, 1f, 0.95f), 0.02f, 20f, 1f);
            if (ActiveBuffId == "feiye")
            {
                qingxiaoCounterCount++;
                var target = FindNearestNormalEnemy(7f);
                if (target != null)
                {
                    var dir = target.transform.position.x >= transform.position.x ? 1 : -1;
                    var tp = target.transform.position + Vector3.up * 0.25f;
                    BossFx.Spawn("sparkle", tp, new Vector2(0.36f, 0.36f), new Vector2(1.25f, 1.25f), 0.42f,
                        new Color(0.68f, 0.96f, 1f, 0.95f), 0.02f, 120f, 1f);
                    DamageNormalTarget(target, 2, dir);
                }
            }
            return true;
        }

        bool SendShuangfeiFrostButterflies(int count, float range)
        {
            var any = false;
            for (var i = 0; i < count; i++)
                if (CollectNearestWithButterfly(range)) any = true;
            return any;
        }

        /// <summary>选最近的可拾取光屑/灯芯，用霜蝶代拾；只计收集品，绝不攻击敌人。</summary>
        bool CollectNearestWithButterfly(float range)
        {
            GameObject best = null; LumenDust bestDust = null; Wick bestWick = null;
            var bestSqr = range * range;
            foreach (var d in FindObjectsOfType<LumenDust>())
            {
                if (d == null || !d.IsAvailable) continue;
                var ds = ((Vector2)d.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (ds < bestSqr) { bestSqr = ds; best = d.gameObject; bestDust = d; bestWick = null; }
            }
            foreach (var w in FindObjectsOfType<Wick>())
            {
                if (w == null || !w.IsAvailable) continue;
                var ds = ((Vector2)w.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (ds < bestSqr) { bestSqr = ds; best = w.gameObject; bestWick = w; bestDust = null; }
            }
            if (best == null) return false;
            var start = transform.position + Vector3.up * 0.75f;
            var end = best.transform.position;
            var midpoint = (start + end) * 0.5f + Vector3.up * 0.22f;
            BossFx.Spawn("sparkle", start, new Vector2(0.32f, 0.32f), new Vector2(0.82f, 0.82f), 0.30f,
                new Color(0.86f, 0.97f, 1f, 0.95f), 0f, 20f, 1f);
            BossFx.Spawn("sparkle", midpoint, new Vector2(0.42f, 0.42f), new Vector2(1.05f, 1.05f), 0.34f,
                new Color(1f, 0.91f, 0.94f, 0.95f), 0.04f, -35f, 1f);
            BossFx.Spawn("sparkle", end, new Vector2(0.22f, 0.22f), new Vector2(0.72f, 0.72f), 0.36f,
                new Color(1f, 0.72f, 0.80f, 0.95f), 0.08f, 60f, 1f);
            var got = bestDust != null ? bestDust.CollectBySkill() : (bestWick != null && bestWick.CollectBySkill());
            if (got)
            {
                shuangfeiButterflyCount++;
                Sound.Play("wick");
            }
            return got;
        }

        /// <summary>霜绯「踏雪寻珍」：从空中落地唤霜蝶，寻找附近光屑/灯芯并自动拾取；不伤害敌人。</summary>
        void TriggerShuangfeiLandingButterfly()
        {
            if (Character == null || Character.id != "shuangfei" || Time.time < shuangfeiButterflyReadyAt) return;
            var buff = ActiveBuffId == "shuangfei";
            shuangfeiButterflyReadyAt = Time.time + (buff ? 0.55f : 2.4f);
            var count = buff ? 3 : 1;
            var range = buff ? 12f : 6.5f;
            if (fx != null) { fx.Dust(transform.position + Vector3.down * 0.55f, 4); fx.Ring(transform.position + Vector3.up * 0.35f); }
            BossFx.Spawn("ring", transform.position + Vector3.up * 0.18f, new Vector2(0.30f, 0.20f), new Vector2(buff ? 1.45f : 0.9f, buff ? 0.82f : 0.58f), 0.40f,
                buff ? new Color(0.92f, 0.99f, 1f, 0.90f) : new Color(1f, 0.82f, 0.88f, 0.82f), 0f, 150f, 1f);
            SendShuangfeiFrostButterflies(count, range);
        }

        void EnsureWispObject()
        {
            if (wispObject != null) return;
            var sp = Art.Get("dust_0");
            if (sp == null) sp = Art.Get("particle");
            wispObject = new GameObject("SignatureWisp_Light");
            wispObject.transform.SetParent(transform, false);
            wispSr = wispObject.AddComponent<SpriteRenderer>();
            wispSr.sprite = sp;
            wispSr.color = new Color(1f, 0.82f, 0.32f, 1f);
            wispSr.sortingOrder = 12;
            wispObject.transform.localScale = Vector3.one * 0.9f;
        }

        void SpawnWindScarIfBuff()
        {
            if (ActiveBuffId != "ashan") return;
            var go = new GameObject("WindAfterimage");
            go.transform.position = transform.position;
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = sr != null ? sr.sprite : Art.Get("particle");
            r.flipX = sr != null && sr.flipX;
            r.sortingOrder = 9;
            r.color = new Color(1f, 0.46f, 0.26f, 0.72f);
            windScars.Add(new WindScar { pos = transform.position, go = go, sr = r });
        }

        void SpawnCloudStepIfBuff()
        {
            if (ActiveBuffId != "axiang") return;
            var footY = transform.position.y + baseColOffset.y - baseColSize.y * 0.5f;
            SignatureCloudStep.Create(new Vector2(transform.position.x, footY - 0.12f), 3f);
            cloudStepsCreated++;
        }

        /// <summary>灯灵代偿：致命一击被吞没，保留1心并净化附近普通敌人。由 GameManager.DamageHero 调用。</summary>
        public bool TryInterceptLethalDamage()
        {
            if (!DeathWardReady) return false;
            deathWardUsed = true;
            deathWardTriggerCount++;
            signatureBuffUntil = 0f;
            BuffAreaDamage(transform.position, 5.0f, 99);
            if (fx != null)
            {
                fx.Ring(transform.position + Vector3.up * 0.3f);
                fx.Sparkle(transform.position + Vector3.up * 0.4f);
            }
            return true;
        }

        void ResetSignatureEffects()
        {
            if (wispObject != null) Destroy(wispObject);
            wispObject = null;
            wispSr = null;
            foreach (var scar in windScars) if (scar.go != null) Destroy(scar.go);
            windScars.Clear();
            wispPulseCount = afterimageBurstCount = cloudStepsCreated = deathWardTriggerCount = 0;
            linnaColorMask = linnaPrismShots = linnaMarkCount = foxShadowSpawnCount = foxShadowBurstCount = foxShadowReturnCount = 0;
            qingxiaoSwordLayers = qingxiaoSwordBlockCount = qingxiaoCounterCount = 0;
            deathWardUsed = false;
            wispPulseTimer = 0f;
            shuangfeiPulseTimer = 0f;
            signatureBuffUntil = 0f;
        }

        public string SignatureName
        {
            get
            {
                var id = Character != null ? Character.id : "ayue";
                switch (id)
                {
                    case "ashan": return "追风旋身";
                    case "axiang": return "云端礼步";
                    case "aying": return "萤火守夜";
                    case "xingrong": return "折光溢彩";
                    case "luxi": return "万相照心";
                    case "feiye": return "天地弦心剑";
                    case "shuangfei": return "霜华祓舞";
                    default: return "提灯问好";
                }
            }
        }

        void PlaySignatureFx()
        {
            var id = Character != null ? Character.id : "ayue";
            var p = transform.position + Vector3.up * 0.35f;
            // 四位月相角色不再套用公共的「光环 + 星屑」：她们各有专属形状（光束/狐影落雷/竖剑琴弦/霜蝶地霜）。
            var paid = id == "xingrong" || id == "luxi" || id == "feiye" || id == "shuangfei";
            if (fx != null && !paid)
            {
                fx.Ring(p);
                fx.Sparkle(p + Vector3.up * 0.4f);
            }
            // 每个角色的光效形态/配色/运动方向都不同，不是同一套粒子换个颜色。
            switch (id)
            {
                case "ayue": // 提灯问好：向斜上方点亮三枚暖蓝星芒
                    for (var i = 0; i < 3; i++)
                        BossFx.Spawn("sparkle", p + new Vector3(0.55f + i * 0.22f, 0.45f + i * 0.22f, 0f),
                            new Vector2(0.5f, 0.5f), new Vector2(1.45f, 1.45f), 0.55f + i * 0.08f,
                            new Color(0.78f, 0.9f, 1f, 0.95f), 0.5f, 110f, 1f);
                    BossFx.Spawn("ring", p, new Vector2(0.35f, 0.2f), new Vector2(1.7f, 0.9f), 0.48f, new Color(0.78f, 0.9f, 1f, 0.65f), 0f, 0f, 1f);
                    break;
                case "ashan": // 追风旋身：赤橙双向风环 + 四散风屑
                    BossFx.Spawn("ring", p, new Vector2(0.45f, 0.28f), new Vector2(2.1f, 0.8f), 0.42f, new Color(1f, 0.55f, 0.4f, 0.8f), 0f, 260f, 1f);
                    BossFx.Spawn("ring", p + Vector3.up * 0.2f, new Vector2(0.3f, 0.2f), new Vector2(1.45f, 0.55f), 0.46f, new Color(1f, 0.82f, 0.5f, 0.8f), 0.15f, -320f, 1f);
                    for (var i = 0; i < 4; i++)
                        BossFx.Spawn("particle", p + new Vector3((i % 2 == 0 ? -1 : 1) * (0.55f + i * 0.08f), (i - 1.5f) * 0.22f, 0f),
                            new Vector2(0.42f, 0.42f), new Vector2(0.06f, 0.06f), 0.42f, new Color(1f, 0.62f, 0.42f, 0.9f), 0.38f, 0f, 1f);
                    break;
                case "axiang": // 云端礼步：薄荷云环托着角色上浮 + 蓝白云星
                    BossFx.Spawn("ring", transform.position + Vector3.down * 0.45f, new Vector2(0.5f, 0.22f), new Vector2(1.9f, 0.42f), 0.56f, new Color(0.7f, 1f, 0.86f, 0.72f), 0.28f, 0f, 1f);
                    BossFx.Spawn("ring", transform.position + Vector3.down * 0.3f, new Vector2(0.3f, 0.16f), new Vector2(1.3f, 0.3f), 0.6f, new Color(0.84f, 0.96f, 1f, 0.75f), 0.5f, 0f, 1f);
                    for (var i = 0; i < 4; i++)
                        BossFx.Spawn("sparkle", p + new Vector3((i - 1.5f) * 0.36f, 0.35f + i % 2 * 0.32f, 0f),
                            new Vector2(0.55f, 0.55f), new Vector2(1.2f, 1.2f), 0.62f, new Color(0.82f, 1f, 0.92f, 0.92f), 0.45f, 80f, 1f);
                    break;
                case "xingrong": // 折光溢彩：枪口向右平射黄/青/粉三道光束，脚下溅开喷漆（没有光环）
                    BossFx.Spawn("sigfx_beam", p + new Vector3(0.95f, 0.16f, 0f), new Vector2(0.3f, 0.8f), new Vector2(2.7f, 1.0f), 0.42f, new Color(0.30f, 0.92f, 1f, 0.96f), 0f, 0f, 1f);
                    BossFx.Spawn("sigfx_beam", p + new Vector3(0.95f, 0.32f, 0f), new Vector2(0.3f, 0.8f), new Vector2(2.7f, 1.0f), 0.46f, new Color(1f, 0.84f, 0.36f, 0.96f), 0f, 0f, 1f);
                    BossFx.Spawn("sigfx_beam", p + new Vector3(0.95f, 0.00f, 0f), new Vector2(0.3f, 0.8f), new Vector2(2.7f, 1.0f), 0.50f, new Color(1f, 0.48f, 0.76f, 0.96f), 0f, 0f, 1f);
                    BossFx.Spawn("sigfx_paint", transform.position + new Vector3(0.55f, -0.5f, 0f), new Vector2(0.6f, 0.6f), new Vector2(1.6f, 1.6f), 0.62f, new Color(1f, 0.48f, 0.76f, 0.95f), 0.08f, 0f, 1f);
                    BossFx.Spawn("sigfx_paint", transform.position + new Vector3(-0.45f, -0.52f, 0f), new Vector2(0.5f, 0.5f), new Vector2(1.3f, 1.3f), 0.56f, new Color(1f, 0.84f, 0.36f, 0.95f), 0.08f, 0f, 1f);
                    break;
                case "luxi": // 万相照心：左右各一只狐影升起，两道竖直落雷自天而降，身后满月（没有光环）
                    BossFx.Spawn("sigfx_moon", p + new Vector3(0f, 0.35f, 0f), new Vector2(0.5f, 0.5f), new Vector2(1.5f, 1.5f), 0.70f, new Color(1f, 0.94f, 0.72f, 0.72f), 0.10f, 0f, 1f);
                    BossFx.Spawn("sigfx_fox", p + new Vector3(1.05f, 0.25f, 0f), new Vector2(0.7f, 0.7f), new Vector2(1.35f, 1.35f), 0.62f, new Color(1f, 0.84f, 0.42f, 0.95f), 0.45f, 0f, 1f);
                    BossFx.Spawn("sigfx_fox", p + new Vector3(-1.05f, 0.25f, 0f), new Vector2(-0.7f, 0.7f), new Vector2(-1.35f, 1.35f), 0.62f, new Color(0.48f, 0.94f, 0.90f, 0.95f), 0.45f, 0f, 1f);
                    BossFx.Spawn("sigfx_bolt", p + new Vector3(1.25f, 1.05f, 0f), new Vector2(1f, 0.35f), new Vector2(1f, 1.5f), 0.36f, new Color(1f, 0.90f, 0.50f, 0.98f), -1.9f, 0f, 1f);
                    BossFx.Spawn("sigfx_bolt", p + new Vector3(-1.25f, 1.05f, 0f), new Vector2(1f, 0.35f), new Vector2(1f, 1.5f), 0.40f, new Color(1f, 0.90f, 0.50f, 0.98f), -1.9f, 0f, 1f);
                    break;
                case "feiye": // 天地弦心剑：五层竖立剑光在身周升起，胸口凝出心剑，琴弦横贯（没有光环）
                    for (var i = 0; i < 5; i++)
                        BossFx.Spawn("sigfx_sword", p + new Vector3(-1.2f + i * 0.6f, -0.25f + (i % 2) * 0.28f, 0f),
                            new Vector2(0.8f, 0.25f), new Vector2(1f, 1.35f), 0.55f + i * 0.03f,
                            i % 2 == 0 ? new Color(0.72f, 1f, 0.96f, 0.96f) : new Color(0.32f, 0.87f, 0.84f, 0.92f), 0.32f, 0f, 1f);
                    BossFx.Spawn("sigfx_heart", p + new Vector3(0f, 0.15f, 0f), new Vector2(0.5f, 0.5f), new Vector2(1.35f, 1.35f), 0.50f, new Color(0.72f, 1f, 0.96f, 0.97f), 0.22f, 0f, 1f);
                    BossFx.Spawn("sigfx_string", p + new Vector3(0f, 0.30f, 0f), new Vector2(0.6f, 1f), new Vector2(2.3f, 1f), 0.46f, new Color(0.32f, 0.87f, 0.84f, 0.85f), 0f, 0f, 1f);
                    BossFx.Spawn("sigfx_string", p + new Vector3(0f, 0.02f, 0f), new Vector2(0.6f, 1f), new Vector2(2.3f, 1f), 0.50f, new Color(0.72f, 1f, 0.96f, 0.80f), 0f, 0f, 1f);
                    break;
                case "shuangfei": // 霜华祓舞：三只霜蝶向上飞散，脚下一圈地霜，头顶六出雪（没有光环）
                    for (var i = 0; i < 3; i++)
                        BossFx.Spawn("sigfx_butterfly", p + new Vector3(-0.85f + i * 0.85f, 0.10f + (i == 1 ? 0.45f : 0f), 0f),
                            new Vector2(0.5f, 0.5f), new Vector2(1.45f, 1.45f), 0.80f + i * 0.05f,
                            i == 0 ? new Color(1f, 0.56f, 0.66f, 0.96f) : i == 1 ? new Color(1f, 0.88f, 0.90f, 0.96f) : new Color(0.72f, 0.95f, 1f, 0.96f),
                            0.95f, (i - 1) * 45f, 1f);
                    BossFx.Spawn("sigfx_frost", transform.position + new Vector3(0f, -0.46f, 0f), new Vector2(0.6f, 0.6f), new Vector2(1.7f, 1.0f), 0.62f, new Color(0.72f, 0.95f, 1f, 0.90f), 0f, 0f, 1f);
                    BossFx.Spawn("sigfx_snow", p + new Vector3(0f, 0.85f, 0f), new Vector2(0.4f, 0.4f), new Vector2(1.15f, 1.15f), 0.72f, new Color(1f, 1f, 1f, 0.92f), 0.18f, 30f, 1f);
                    break;
                default: // 阿萤 · 萤火守夜：一圈暖金萤火由近及远
                    BossFx.Spawn("ring", p, new Vector2(0.35f, 0.2f), new Vector2(1.85f, 0.9f), 0.55f, new Color(1f, 0.88f, 0.45f, 0.7f), 0f, 0f, 1f);
                    for (var i = 0; i < 8; i++)
                    {
                        var a = i * 45f * Mathf.Deg2Rad;
                        BossFx.Spawn("particle", p + new Vector3(Mathf.Cos(a) * 0.55f, Mathf.Sin(a) * 0.45f, 0f),
                            new Vector2(i % 2 == 0 ? 0.5f : 0.35f, i % 2 == 0 ? 0.5f : 0.35f), new Vector2(0.06f, 0.06f), 0.65f + i * 0.035f,
                            new Color(1f, 0.86f + i * 0.01f, 0.42f, 0.95f), 0.55f + i * 0.04f, 0f, 1f);
                    }
                    break;
            }
        }

        public void ApplyKnockback(float forceX, float forceY)
        {
            StopSlide();
            signatureTimer = 0f;
            landingTimer = 0f;
            IsCrouching = false;
            body.velocity = new Vector2(forceX, forceY);
            knockbackLock = 0.25f;
            hurtTimer = 0.3f;
            squash = new Vector2(1.18f, 0.84f);
            if (fx != null) fx.Hit(transform.position, forceX > 0f ? 1 : -1);
            Sound.Play("hurt");
        }

        public void DoStompBounce(float force)
        {
            body.velocity = new Vector2(body.velocity.x * 0.5f, force);
            jumpsUsed = 1;
            knockbackLock = 0f;
            squash = new Vector2(0.78f, 1.3f);
            if (fx != null) fx.Dust(transform.position + Vector3.down * 0.5f, 7);
        }

        public void PlayDeath()
        {
            StartCoroutine(DeathRoutine());
        }

        IEnumerator DeathRoutine()
        {
            State = HeroState.Dead;

            // ---- 死亡表现：向上弹起后落下，途中闪烁红光
            body.velocity = new Vector2(0f, 9f);
            body.gravityScale = 3.2f;

            if (sr != null)
            {
                var s = Art.Get(SpriteKey("dead", 0));
                if (s != null) sr.sprite = s;
            }

            // 粒子爆发
            var fx = ParticleFx.Instance;
            if (fx != null)
            {
                fx.Hit(transform.position, 1);
                fx.Hit(transform.position, -1);
                fx.Ring(transform.position);
            }

            // 红白闪烁 1.2 秒
            var t = 0f;
            while (t < 1.2f)
            {
                t += Time.deltaTime;

                if (sr != null)
                {
                    var blink = Mathf.FloorToInt(t * 14f) % 2 == 0;
                    sr.color = blink ? new Color(1f, 0.35f, 0.35f) : new Color(1f, 1f, 1f, 0.55f);
                }

                // 每 0.3 秒补一次粒子
                if (fx != null && Mathf.FloorToInt(t * 3f) != Mathf.FloorToInt((t - Time.deltaTime) * 3f))
                    fx.Dust(transform.position, 4);

                yield return null;
            }

            if (sr != null) sr.color = new Color(1f, 1f, 1f, 0.4f);
        }

        void UpdateState(float move)
        {
            if (hurtTimer > 0f) { State = HeroState.Hurt; return; }
            if (dashActive > 0f) { State = HeroState.Dash; return; }
            if (slideActive > 0f && IsGrounded) { State = HeroState.Slide; return; }
            if (signatureTimer > 0f && IsGrounded) { State = HeroState.Signature; return; }
            if (landingTimer > 0f && IsGrounded) { State = HeroState.Landing; return; }
            if (IsCrouching)
            {
                State = Mathf.Abs(inputX) > 0.1f ? HeroState.CrouchWalk : HeroState.Crouch;
                return;
            }

            if (IsTouchingWall && !IsGrounded && body.velocity.y < 0f)
                State = HeroState.WallSlide;
            else if (!IsGrounded)
                // 空中按住蹲键：抱膝收腿（纯表现，不改物理）；落地后直接接蹲伏
                State = CrouchInputHeld ? HeroState.AirTuck : (body.velocity.y > 0.5f ? HeroState.Jump : HeroState.Fall);
            else if (Mathf.Abs(move) > 0.01f)
                State = HeroState.Run;
            else
                State = HeroState.Idle;
        }

        void UpdateSquash()
        {
            squash = Vector2.Lerp(squash, Vector2.one, 1f - Mathf.Exp(-squashRecovery * Time.deltaTime));
            if (visual == null) return;
            visual.localScale = new Vector3(squash.x, squash.y, 1f);
        }

        void UpdateAnimation(float move)
        {
            if (sr == null) return;

            animTime += Time.deltaTime;

            if (GameManager.Instance != null && GameManager.Instance.IsInvulnerable)
            {
                var blink = Mathf.FloorToInt(Time.time * 18f) % 2 == 0;
                sr.color = blink ? new Color(1f, 0.55f, 0.55f, 0.6f) : Color.white;
            }
            else
            {
                sr.color = Color.white;
            }

            sr.flipX = State == HeroState.WallSlide ? (WallDir > 0) : !FacingRight;

            // ---- 姿态过渡帧 + 两个通用动作（代码驱动，不改 Animator 资产）
            if (State != lastAnimState)
            {
                var prev = lastAnimState; lastAnimState = State;
                poseOverride = ""; poseOverrideTimer = 0f; poseOverrideClock = 0f;
                var wasLow = prev == HeroState.Crouch || prev == HeroState.CrouchWalk || prev == HeroState.Slide || prev == HeroState.AirTuck;
                var isLow = State == HeroState.Crouch || State == HeroState.CrouchWalk || State == HeroState.Slide;
                if (State == HeroState.AirTuck) { poseOverride = "airtuck"; }
                else if (State == HeroState.Slide && prev != HeroState.Slide) { poseOverride = "slidein"; poseOverrideTimer = 0.06f; }
                else if ((State == HeroState.Crouch || State == HeroState.CrouchWalk) && !wasLow) { poseOverride = "crouchin"; poseOverrideTimer = 0.07f; }
                else if (prev == HeroState.Slide && isLow) { poseOverride = "standup"; poseOverrideTimer = 0.06f; }
                else if (wasLow && !isLow && State != HeroState.Hurt && State != HeroState.Dead && State != HeroState.Dash)
                { poseOverride = "standup"; poseOverrideTimer = 0.07f; }
            }

            // 急停转身：地面高速奔跑时反向输入，身体后仰、前脚撑地扬尘（约 0.24 秒，纯表现）
            var moveSign = move > 0.1f ? 1 : (move < -0.1f ? -1 : 0);
            if (moveSign != 0)
            {
                if (lastMoveSign != 0 && moveSign != lastMoveSign && IsGrounded && body != null
                    && Mathf.Abs(body.velocity.x) > maxSpeed * 0.55f
                    && slideActive <= 0f && dashActive <= 0f && hurtTimer <= 0f && signatureTimer <= 0f
                    && !IsCrouching && string.IsNullOrEmpty(poseOverride))
                { poseOverride = "skid"; poseOverrideTimer = 0.24f; poseOverrideClock = 0f; }
                lastMoveSign = moveSign;
            }

            if (poseOverride == "airtuck") poseOverrideClock += Time.deltaTime;
            else if (poseOverrideTimer > 0f)
            {
                poseOverrideClock += Time.deltaTime;
                poseOverrideTimer -= Time.deltaTime;
                if (poseOverrideTimer <= 0f) poseOverride = "";
            }

            // ---- Animator 状态机负责选状态和播放帧：这里只把游戏逻辑状态翻译成参数
            if (anim != null && anim.runtimeAnimatorController != null)
            {
                anim.SetFloat("Speed", Speed01);
                anim.SetBool("IsGrounded", IsGrounded);
                anim.SetFloat("Vy", body != null ? body.velocity.y : 0f);
                anim.SetBool("IsRunning", State == HeroState.Run);
                anim.SetBool("IsWallSliding", State == HeroState.WallSlide);
                anim.SetBool("IsDashing", State == HeroState.Dash);
                anim.SetBool("IsHurt", State == HeroState.Hurt);
                anim.SetBool("IsDead", State == HeroState.Dead);
                anim.SetBool("IsCrouching", State == HeroState.Crouch || State == HeroState.CrouchWalk);
                anim.SetBool("IsCrouchWalking", State == HeroState.CrouchWalk);
                anim.SetBool("IsSliding", State == HeroState.Slide);
                anim.SetBool("IsLanding", State == HeroState.Landing);
                anim.SetBool("IsSigning", State == HeroState.Signature);
                if (!string.IsNullOrEmpty(poseOverride))
                {
                    // 过渡帧/抱膝/急停期间由代码直接换帧：暂时停掉 Animator，避免它每帧把贴图改回去
                    if (anim.enabled) anim.enabled = false;
                    ApplyOverrideSprite();
                    return;
                }
                if (!anim.enabled) anim.enabled = true;
                return;
            }

            if (!string.IsNullOrEmpty(poseOverride)) { ApplyOverrideSprite(); return; }

            // ---- 回退：动画资产缺失时仍用旧的代码切帧
            string key;
            switch (State)
            {
                case HeroState.Run: key = SpriteKey("run", Mathf.FloorToInt(animTime * 13f) % 6); break;
                case HeroState.Jump: key = SpriteKey("jump", 0); break;
                case HeroState.Fall: key = SpriteKey("fall", 0); break;
                case HeroState.WallSlide: key = SpriteKey("wall", 0); break;
                case HeroState.Dash: key = SpriteKey("dash", 0); break;
                case HeroState.Hurt: key = SpriteKey("hurt", 0); break;
                case HeroState.Dead: key = SpriteKey("dead", 0); break;
                case HeroState.Crouch: key = SpriteKey("crouch", Mathf.FloorToInt(animTime * 3.5f) % 2); break;
                case HeroState.CrouchWalk: key = SpriteKey("crouchwalk", Mathf.FloorToInt(animTime * 8f) % 4); break;
                case HeroState.Slide: key = SpriteKey("slide", Mathf.FloorToInt(animTime * 14f) % 2); break;
                case HeroState.Landing: key = SpriteKey("landing", Mathf.FloorToInt(animTime * 12f) % 2); break;
                case HeroState.Signature: key = SpriteKey("signature", Mathf.FloorToInt(animTime * 6f) % 4); break;
                default: key = SpriteKey("idle", Mathf.FloorToInt(animTime * 2.2f) % 2); break;
            }

            var sprite = Art.Get(key);
            if (sprite != null) sr.sprite = sprite;
        }

        void ApplyOverrideSprite()
        {
            var frames = 1; var fps = 12f;
            if (poseOverride == "airtuck") { frames = 2; fps = 8f; }
            else if (poseOverride == "skid") { frames = 3; fps = 12.5f; }
            var f = poseOverride == "airtuck"
                ? Mathf.FloorToInt(poseOverrideClock * fps) % frames
                : Mathf.Min(frames - 1, Mathf.FloorToInt(poseOverrideClock * fps));
            var s = Art.Get(SpriteKey(poseOverride, f));
            if (s != null) sr.sprite = s;
        }

        /// <summary>Animation Event：奔跑循环第 1、4 帧发出脚步声（只有真正在地面奔跑时才响，防止过渡帧误触）。</summary>
        public void OnAnimFootstep()
        {
            if (!IsGrounded || State != HeroState.Run) return;
            Sound.Play("step");
        }

        void OnDrawGizmosSelected()
        {
            if (col == null) return;
            var b = col.bounds;
            Gizmos.color = Color.green;
            Gizmos.DrawLine(new Vector2(b.min.x + 0.08f, b.min.y - 0.02f), new Vector2(b.min.x + 0.08f, b.min.y - 0.2f));
            Gizmos.DrawLine(new Vector2(b.center.x, b.min.y - 0.02f), new Vector2(b.center.x, b.min.y - 0.2f));
            Gizmos.DrawLine(new Vector2(b.max.x - 0.08f, b.min.y - 0.02f), new Vector2(b.max.x - 0.08f, b.min.y - 0.2f));
        }
    }
}
