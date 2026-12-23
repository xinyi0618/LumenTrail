using System.Collections;
using UnityEngine;

namespace LumenTrail
{
    public enum HeroState
    {
        Idle, Run, Jump, Fall, WallSlide, Dash, Hurt, Dead,
        Crouch, CrouchWalk, Slide, Landing, Signature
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

        // ---- 临时跳跃加成（跳跃鞋）
        int bonusJumps;
        float bonusJumpUntil;

        /// <summary>额外跳跃次数（含临时加成）。</summary>
        public int EffectiveJumpCount
        {
            get
            {
                var bonus = Time.time < bonusJumpUntil ? bonusJumps : 0;
                return jumpCount + bonus + BuffExtraJumps;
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
        float trialWindX;
        float trialWindUntil;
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
        public bool IsSliding { get { return slideActive > 0f && IsGrounded; } }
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
        public float BuffMoveMultiplier
        {
            get
            {
                switch (ActiveBuffId)
                {
                    case "ayue": return 1.15f;
                    case "ashan": return 1.18f;
                    case "axiang": return 1.06f;
                    default: return 1f;
                }
            }
        }
        public float BuffJumpMultiplier
        {
            get
            {
                switch (ActiveBuffId)
                {
                    case "ayue": return 1.08f;
                    case "axiang": return 1.12f;
                    default: return 1f;
                }
            }
        }
        public float BuffDashCooldownMultiplier { get { return ActiveBuffId == "ayue" ? 0.75f : (ActiveBuffId == "ashan" ? 0.40f : 1f); } }
        public int BuffExtraAirDashes { get { return ActiveBuffId == "ashan" ? 2 : 0; } }
        public int BuffExtraJumps { get { return ActiveBuffId == "axiang" ? 1 : 0; } }
        public bool BuffLightFall { get { return ActiveBuffId == "axiang"; } }
        public float BuffFallMultiplier { get { return BuffLightFall ? 0.72f : 1f; } }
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
        public int AirDashCount { get { return airDashCount + BuffExtraAirDashes; } }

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
            ApplyCharacter(CharacterCatalog.Current);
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
            maxSpeed = (t != null ? t.maxSpeed : 9f) * Character.speedMultiplier;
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
            trialWindUntil = 0f;
            signatureBuffUsed = false;
            signatureBuffUntil = 0f;
            signatureBuffDuration = 0f;
            signatureBuffName = "";
            signatureBuffDesc = "";

            ApplyAnimator(Character);
            RefreshSprite();
        }

        public string SpriteKey(string pose, int frame)
        {
            var p = Character != null ? Character.SpritePrefix : "hero_ayue_";
            if (pose == "run") return p + "run_" + frame;
            if (pose == "idle") return p + "idle_" + frame;
            if (pose == "crouch" || pose == "crouchwalk" || pose == "slide" ||
                pose == "landing" || pose == "signature") return p + pose + "_" + frame;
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
                if (IsGrounded)
                {
                    body.velocity = new Vector2(slideDir * maxSpeed * SlideSpeedMultiplier, Mathf.Max(body.velocity.y, -maxFallSpeed));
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
                if (slideActive <= 0f || !IsGrounded || hurtTimer > 0f) StopSlide();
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

            var target = inputX * maxSpeed * (IsCrouching ? 0.48f : 1f) * BuffMoveMultiplier;
            if (Time.time < trialWindUntil && !IsCrouching) target = trialWindX;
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
            // 阿翔「云端舞步」：下落最大速度收束到 72%，真正落得更轻、更好控。
            if (BuffLightFall)
            {
                var cap = -maxFallSpeed * BuffFallMultiplier;
                if (body.velocity.y < cap) body.velocity = new Vector2(body.velocity.x, cap);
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
            if (Time.time < trialManeuverBlockedUntil) return;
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
                body.velocity = new Vector2(body.velocity.x, jumpVelocity * BuffJumpMultiplier);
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
                body.velocity = new Vector2(-WallDir * wallJumpPush, wallJumpVelocity * BuffJumpMultiplier);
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
                body.velocity = new Vector2(body.velocity.x, doubleJumpVelocity * BuffJumpMultiplier);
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

                body.velocity = new Vector2(body.velocity.x, vy * BuffJumpMultiplier);
                jumpsUsed++;
                jumpBufferTimer = 0f;
                squash = new Vector2(0.85f, 1.18f);
                if (fx != null) fx.Ring(transform.position);
                Sound.Play(which == 1 ? "doublejump" : "walljump");
                return;
            }
        }

        void OnLanded()
        {
            landingTimer = LandingDuration;
            StopSlide();
            squash = new Vector2(1.18f, 0.84f);
            if (fx != null) fx.Dust(transform.position + Vector3.down * 0.7f, 6);
            Sound.Play("land");
        }

        void TryDash()
        {
            if (Time.time < trialManeuverBlockedUntil) return;
            if (signatureTimer > 0f) signatureTimer = 0f;
            StopSlide();
            if (dashTimer > 0f) return;

            if (!IsGrounded)
            {
                if (airDashUsed >= AirDashCount) return;
                airDashUsed++;
            }

            dashActive = dashDuration;
            dashTimer = dashCooldown * BuffDashCooldownMultiplier;
            body.velocity = new Vector2(FacingSign * dashSpeed, 0f);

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
            landingTimer = 0f;
            SetSlideProfile(true);
            body.velocity = new Vector2(slideDir * maxSpeed * SlideSpeedMultiplier, body.velocity.y);
            if (trail != null) trail.enabled = true;
            if (fx != null)
            {
                fx.Trail(transform.position, slideDir);
                fx.Dust(transform.position + Vector3.down * 0.65f, 6);
            }
            Sound.Play("dash");
        }

        /// <summary>角色专属招牌动作：短暂站定展示 + 专属光效，动作期间锁住水平输入；跳跃/冲刺/受伤可取消。</summary>
        void TryStartSignature()
        {
            if (Time.time < trialManeuverBlockedUntil) return;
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
            switch (id)
            {
                case "ashan":
                    signatureBuffName = "追风连闪";
                    signatureBuffDuration = 10f;
                    signatureBuffDesc = "10秒 移速+18% 额外空中冲刺+2 冲刺冷却-60%";
                    break;
                case "axiang":
                    signatureBuffName = "云端舞步";
                    signatureBuffDuration = 12f;
                    signatureBuffDesc = "12秒 额外跳跃+1 跳跃高度+12% 下落速度上限-28%";
                    break;
                case "aying":
                    signatureBuffName = "守灯回春";
                    signatureBuffDuration = 10f;
                    signatureBuffDesc = "回复1心并获得10秒护盾（满血时按红心规则生命上限+1）";
                    break;
                default:
                    signatureBuffName = "提灯稳行";
                    signatureBuffDuration = 12f;
                    signatureBuffDesc = "12秒 移速+15% 跳跃高度+8% 冲刺冷却-25%";
                    break;
            }
            signatureBuffUntil = Time.time + signatureBuffDuration;
            var gm = GameManager.Instance;
            if (id == "aying" && gm != null)
            {
                gm.Heal(1);
                gm.GrantShield(signatureBuffDuration);
            }
            if (gm != null)
                gm.Toast("本局首次「" + SignatureName + "」已使用：" + signatureBuffDesc);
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
                    default: return "提灯问好";
                }
            }
        }

        void PlaySignatureFx()
        {
            var id = Character != null ? Character.id : "ayue";
            var p = transform.position + Vector3.up * 0.35f;
            if (fx != null)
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
                State = body.velocity.y > 0.5f ? HeroState.Jump : HeroState.Fall;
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
                return;
            }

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
