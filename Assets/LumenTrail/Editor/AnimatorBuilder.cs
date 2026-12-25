using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 生成主角的 Animator 状态机资产：
    ///   Clips/     每个角色 13 组动画（原 8 组 + 蹲伏/蹲行/滑铲/落地/招牌动作）
    ///   HeroBase   公共 AnimatorController：13 个状态 + 参数 + 转换条件
    ///   Resources/Animations/Hero_&lt;id&gt;.controller  各角色的 AnimatorOverrideController
    ///
    /// 设计：逻辑状态仍由 HeroController 计算（物理手感不变），Animator 只负责表现层。
    /// 参数由 HeroController 每帧写入，状态之间的转换全部在 Controller 里用条件表达。
    /// </summary>
    public static class AnimatorBuilder
    {
        const string Root = "Assets/LumenTrail/Animations";
        const string ClipDir = Root + "/Clips";
        const string OverDir = "Assets/LumenTrail/Resources/Animations";
        const string BasePath = Root + "/HeroBase.controller";
        const string ResFolder = "Assets/LumenTrail/Resources/LumenTrail";

        static readonly string[] StateNames = { "Idle", "Run", "Jump", "Fall", "WallSlide", "Dash", "Hurt", "Dead",
            "Crouch", "CrouchWalk", "Slide", "Landing", "Signature" };
        static readonly string[] PoseKeys = { "idle", "run", "jump", "fall", "wall", "dash", "hurt", "dead",
            "crouch", "crouchwalk", "slide", "landing", "signature" };

        // 参数名（与 HeroController 里 SetBool/SetFloat 保持一致）
        const string P_Speed = "Speed";
        const string P_Grounded = "IsGrounded";
        const string P_Vy = "Vy";
        const string P_Running = "IsRunning";
        const string P_Wall = "IsWallSliding";
        const string P_Dash = "IsDashing";
        const string P_Hurt = "IsHurt";
        const string P_Dead = "IsDead";
        const string P_Crouching = "IsCrouching";
        const string P_CrouchWalking = "IsCrouchWalking";
        const string P_Sliding = "IsSliding";
        const string P_LandingState = "IsLanding";
        const string P_Signing = "IsSigning";

        [MenuItem("Tools/LumenTrail/生成主角 Animator 状态机")]
        public static void Run()
        {
            Build();
        }

        /// <summary>
        /// 只给后加的月相角色烘焙动画 clip 与 OverrideController，不重建公共 controller / 旧角色，
        /// 因而不改变既有场景对敌人/主角 Animator 资产的 GUID 引用。
        /// </summary>
        public static void BuildPremiumOverrides()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BasePath);
            if (controller == null) { Build(); return; }
            var stateMap = new Dictionary<string, AnimationClip>();
            foreach (var st in controller.layers[0].stateMachine.states)
                if (st.state != null && st.state.motion is AnimationClip) stateMap[st.state.name] = (AnimationClip)st.state.motion;
            var chars = CharacterCatalog.All();
            var made = 0;
            for (var c = 0; c < chars.Length; c++)
            {
                if (!chars[c].premium) continue;
                var clips = BuildClipsForCharacter(chars[c]);
                var ovr = new AnimatorOverrideController();
                ovr.runtimeAnimatorController = controller;
                ovr.name = "Hero_" + chars[c].id;
                for (var i = 0; i < StateNames.Length; i++)
                {
                    AnimationClip orig;
                    if (!stateMap.TryGetValue(StateNames[i], out orig) || orig == null) continue;
                    var repl = clips.ContainsKey(PoseKeys[i]) ? clips[PoseKeys[i]] : null;
                    if (repl != null && repl != orig) ovr[orig.name] = repl;
                }
                var path = OverDir + "/Hero_" + chars[c].id + ".controller";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(ovr, path);
                made++;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Animator] 月相角色 Override 生成：" + made + " 个（公共/旧角色控制器未动）");
        }

        public static void Build()
        {
            // 每次重建，保证 clip 引用最新烘焙的 sprite
            if (AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
            if (AssetDatabase.IsValidFolder(OverDir)) AssetDatabase.DeleteAsset(OverDir);

            EnsureFolder("Assets/LumenTrail", "Animations");
            AssetDatabase.CreateFolder(Root, "Clips");
            EnsureFolder("Assets/LumenTrail/Resources", "Animations");

            var chars = CharacterCatalog.All();
            var clipsByChar = new Dictionary<string, AnimationClip>[chars.Length];

            for (var c = 0; c < chars.Length; c++)
            {
                clipsByChar[c] = BuildClipsForCharacter(chars[c]);
            }

            // ---- 公共 Controller（状态 motion 用阿跃的 clip 作为占位，角色切换时由 Override 替换）
            var controller = AnimatorController.CreateAnimatorControllerAtPath(BasePath);
            AddParams(controller);

            var sm = controller.layers[0].stateMachine;
            sm.name = "HeroLocomotion";

            var states = new Dictionary<string, AnimatorState>();
            for (var i = 0; i < StateNames.Length; i++)
            {
                var st = sm.AddState(StateNames[i]);
                st.motion = clipsByChar[0][PoseKeys[i]];
                st.writeDefaultValues = true;
                st.speed = 1f;
                states[StateNames[i]] = st;
            }
            sm.defaultState = states["Idle"];

            BuildTransitions(sm, states);

            EditorUtility.SetDirty(controller);

            // ---- 敌人状态机（苔甲虫 / 灯蛾）
            BuildEnemyAnimators();

            // ---- 每个角色一个 AnimatorOverrideController
            for (var c = 0; c < chars.Length; c++)
            {
                var ovr = new AnimatorOverrideController();
                ovr.runtimeAnimatorController = controller;
                ovr.name = "Hero_" + chars[c].id;

                for (var i = 0; i < PoseKeys.Length; i++)
                {
                    var orig = clipsByChar[0][PoseKeys[i]];
                    var repl = clipsByChar[c][PoseKeys[i]];
                    if (orig != repl && orig != null && repl != null) ovr[orig.name] = repl;
                }

                AssetDatabase.CreateAsset(ovr, OverDir + "/Hero_" + chars[c].id + ".controller");
                EditorUtility.SetDirty(ovr);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Animator] 状态机生成完成: " + StateNames.Length + " 状态, " +
                      (chars.Length * PoseKeys.Length) + " 个 Clip, " + chars.Length + " 个角色 Override");
        }

        // ============================================================ 敌人状态机

        /// <summary>苔甲虫：Crawl（4 帧爬行循环）↔ Stunned（受击停顿）。</summary>
        /// <summary>灯蛾：Drift / Swoop / Rest 三态，同一组 4 帧按不同播放速度呈现。</summary>
        static void BuildEnemyAnimators()
        {
            EnsureFolder(Root, "Enemies");
            var dir = Root + "/Enemies";

            var beetleFrames = new Sprite[4];
            var mothFrames = new Sprite[4];
            for (var i = 0; i < 4; i++)
            {
                beetleFrames[i] = Spr("beetle_" + i);
                mothFrames[i] = Spr("moth_" + i);
            }

            // ---- 苔甲虫
            var crawl = MakeClipAt(dir, "beetle_crawl", beetleFrames, 8f, true, false);
            var stunned = MakeClipAt(dir, "beetle_stunned", new[] { Spr("beetle_1") }, 12f, true, false);

            var bc = AnimatorController.CreateAnimatorControllerAtPath(dir + "/Beetle.controller");
            bc.AddParameter("IsStunned", AnimatorControllerParameterType.Bool);
            var bsm = bc.layers[0].stateMachine;
            bsm.name = "BeetleStates";
            var bCrawl = bsm.AddState("Crawl"); bCrawl.motion = crawl;
            var bStunned = bsm.AddState("Stunned"); bStunned.motion = stunned;
            bStunned.speed = 1f;
            bsm.defaultState = bCrawl;
            var t = Link(bCrawl, bStunned); Is(t, "IsStunned");
            t = Link(bStunned, bCrawl); Not(t, "IsStunned");
            EditorUtility.SetDirty(bc);

            // ---- 灯蛾
            var drift = MakeClipAt(dir, "moth_drift", mothFrames, 9f, true, false);
            var swoop = MakeClipAt(dir, "moth_swoop", mothFrames, 16f, true, false);
            var rest = MakeClipAt(dir, "moth_rest", mothFrames, 4f, true, false);

            var mc = AnimatorController.CreateAnimatorControllerAtPath(dir + "/Moth.controller");
            mc.AddParameter("Mode", AnimatorControllerParameterType.Int);
            var msm = mc.layers[0].stateMachine;
            msm.name = "MothStates";
            var mDrift = msm.AddState("Drift"); mDrift.motion = drift;
            var mSwoop = msm.AddState("Swoop"); mSwoop.motion = swoop;
            var mRest = msm.AddState("Rest"); mRest.motion = rest;
            msm.defaultState = mDrift;

            t = Link(mDrift, mSwoop); t.AddCondition(AnimatorConditionMode.Equals, 1f, "Mode");
            t = Link(mDrift, mRest); t.AddCondition(AnimatorConditionMode.Equals, 2f, "Mode");
            t = Link(mSwoop, mDrift); t.AddCondition(AnimatorConditionMode.Equals, 0f, "Mode");
            t = Link(mSwoop, mRest); t.AddCondition(AnimatorConditionMode.Equals, 2f, "Mode");
            t = Link(mRest, mDrift); t.AddCondition(AnimatorConditionMode.Equals, 0f, "Mode");
            t = Link(mRest, mSwoop); t.AddCondition(AnimatorConditionMode.Equals, 1f, "Mode");
            EditorUtility.SetDirty(mc);

            AssetDatabase.SaveAssets();
            Debug.Log("[Animator] 敌人状态机生成完成: Beetle(2 状态) / Moth(3 状态)");
        }

        // ============================================================ 参数

        static void AddParams(AnimatorController c)
        {
            c.AddParameter(P_Speed, AnimatorControllerParameterType.Float);
            c.AddParameter(P_Grounded, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_Vy, AnimatorControllerParameterType.Float);
            c.AddParameter(P_Running, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_Wall, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_Dash, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_Hurt, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_Dead, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_Crouching, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_CrouchWalking, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_Sliding, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_LandingState, AnimatorControllerParameterType.Bool);
            c.AddParameter(P_Signing, AnimatorControllerParameterType.Bool);
        }

        // ============================================================ 状态转换图

        static AnimatorStateTransition Link(AnimatorState from, AnimatorState to)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = false;
            t.exitTime = 0f;
            t.hasFixedDuration = true;
            t.duration = 0f;
            t.offset = 0f;
            t.interruptionSource = TransitionInterruptionSource.None;
            return t;
        }

        static AnimatorStateTransition AnyLink(AnimatorStateMachine sm, AnimatorState to)
        {
            var t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.exitTime = 0f;
            t.hasFixedDuration = true;
            t.duration = 0f;
            t.offset = 0f;
            t.interruptionSource = TransitionInterruptionSource.None;
            t.canTransitionToSelf = false;
            return t;
        }

        static void Is(AnimatorStateTransition t, string param)
        {
            t.AddCondition(AnimatorConditionMode.If, 0f, param);
        }

        static void Not(AnimatorStateTransition t, string param)
        {
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, param);
        }

        static void Gt(AnimatorStateTransition t, string param, float v)
        {
            t.AddCondition(AnimatorConditionMode.Greater, v, param);
        }

        static void Lt(AnimatorStateTransition t, string param, float v)
        {
            t.AddCondition(AnimatorConditionMode.Less, v, param);
        }

        /// <summary>常规位移状态之间的转换，先排除「正在特殊动作」的状态。</summary>
        static void Gate(AnimatorStateTransition t)
        {
            Not(t, P_Dash);
            Not(t, P_Hurt);
            Not(t, P_Dead);
            Not(t, P_Wall);
            Not(t, P_Crouching);
            Not(t, P_CrouchWalking);
            Not(t, P_Sliding);
            Not(t, P_LandingState);
            Not(t, P_Signing);
        }

        static void GateDashExit(AnimatorStateTransition t)
        {
            Not(t, P_Hurt);
            Not(t, P_Dead);
        }

        static void GateHurtExit(AnimatorStateTransition t)
        {
            Not(t, P_Dash);
            Not(t, P_Dead);
        }

        static void BuildTransitions(AnimatorStateMachine sm, Dictionary<string, AnimatorState> s)
        {
            var idle = s["Idle"]; var run = s["Run"]; var jump = s["Jump"]; var fall = s["Fall"];
            var wall = s["WallSlide"]; var dash = s["Dash"]; var hurt = s["Hurt"]; var dead = s["Dead"];
            var crouch = s["Crouch"]; var crouchWalk = s["CrouchWalk"]; var slide = s["Slide"];
            var landing = s["Landing"]; var sign = s["Signature"];

            // ---- 地面 Idle <-> Run
            var t = Link(idle, run); Gate(t); Is(t, P_Running);
            t = Link(run, idle); Gate(t); Not(t, P_Running);

            // ---- 地面 -> 空中
            t = Link(idle, jump); Gate(t); Not(t, P_Grounded); Gt(t, P_Vy, 0.5f);
            t = Link(idle, fall); Gate(t); Not(t, P_Grounded); Lt(t, P_Vy, 0.5f);
            t = Link(run, jump); Gate(t); Not(t, P_Grounded); Gt(t, P_Vy, 0.5f);
            t = Link(run, fall); Gate(t); Not(t, P_Grounded); Lt(t, P_Vy, 0.5f);

            // ---- Jump
            t = Link(jump, fall); Gate(t); Lt(t, P_Vy, 0.5f);
            t = Link(jump, idle); Gate(t); Is(t, P_Grounded); Not(t, P_Running);
            t = Link(jump, run); Gate(t); Is(t, P_Grounded); Is(t, P_Running);

            // ---- Fall
            t = Link(fall, jump); Gate(t); Gt(t, P_Vy, 0.5f);
            t = Link(fall, idle); Gate(t); Is(t, P_Grounded); Not(t, P_Running);
            t = Link(fall, run); Gate(t); Is(t, P_Grounded); Is(t, P_Running);

            // ---- 进入 WallSlide（来自四个常规状态）
            foreach (var src in new[] { idle, run, jump, fall })
            {
                t = Link(src, wall); Is(t, P_Wall);
            }

            // ---- WallSlide 退出
            t = Link(wall, jump); Gate(t); Gt(t, P_Vy, 0.5f);
            t = Link(wall, fall); Gate(t); Lt(t, P_Vy, 0.5f);
            t = Link(wall, idle); Gate(t); Is(t, P_Grounded); Not(t, P_Running);
            t = Link(wall, run); Gate(t); Is(t, P_Grounded); Is(t, P_Running);

            // ---- Dash 退出（Dash 期间 IsDashing=true，其他常规转换全部被 Gate 挡掉）
            t = Link(dash, wall); GateDashExit(t); Is(t, P_Wall);
            t = Link(dash, jump); GateDashExit(t); Not(t, P_Dash); Not(t, P_Grounded); Gt(t, P_Vy, 0.5f);
            t = Link(dash, fall); GateDashExit(t); Not(t, P_Dash); Not(t, P_Grounded); Lt(t, P_Vy, 0.5f);
            t = Link(dash, idle); GateDashExit(t); Not(t, P_Dash); Is(t, P_Grounded); Not(t, P_Running);
            t = Link(dash, run); GateDashExit(t); Not(t, P_Dash); Is(t, P_Grounded); Is(t, P_Running);

            // ---- Hurt 退出
            t = Link(hurt, wall); GateHurtExit(t); Is(t, P_Wall);
            t = Link(hurt, jump); GateHurtExit(t); Not(t, P_Hurt); Not(t, P_Grounded); Gt(t, P_Vy, 0.5f);
            t = Link(hurt, fall); GateHurtExit(t); Not(t, P_Hurt); Not(t, P_Grounded); Lt(t, P_Vy, 0.5f);
            t = Link(hurt, idle); GateHurtExit(t); Not(t, P_Hurt); Is(t, P_Grounded); Not(t, P_Running);
            t = Link(hurt, run); GateHurtExit(t); Not(t, P_Hurt); Is(t, P_Grounded); Is(t, P_Running);

            // ---- 新增动作模组：蹲伏 ↔ 蹲行
            t = Link(crouch, crouchWalk); Is(t, P_CrouchWalking);
            t = Link(crouchWalk, crouch); Not(t, P_CrouchWalking);

            // ---- 蹲伏/蹲行/滑铲/落地/招牌动作的常规退出（特殊动作期间由 Gate 挡住）
            foreach (var src in new[] { crouch, crouchWalk, slide, landing, sign })
            {
                t = Link(src, wall); Is(t, P_Wall);
                t = Link(src, jump); Gate(t); Not(t, P_Grounded); Gt(t, P_Vy, 0.5f);
                t = Link(src, fall); Gate(t); Not(t, P_Grounded); Lt(t, P_Vy, 0.5f);
                t = Link(src, idle); Gate(t); Is(t, P_Grounded); Not(t, P_Running);
                t = Link(src, run); Gate(t); Is(t, P_Grounded); Is(t, P_Running);
            }

            // ---- AnyState：打断型状态（互斥，因为 HeroController 按 State 赋值）
            t = AnyLink(sm, hurt); Is(t, P_Hurt);
            t = AnyLink(sm, dash); Is(t, P_Dash);
            t = AnyLink(sm, dead); Is(t, P_Dead);
            // 新动作：落地缓冲 > 滑铲 > 招牌动作 > 蹲伏/蹲行（游戏逻辑保证这些标志互斥或按优先级清掉其它标志）
            t = AnyLink(sm, landing); Is(t, P_LandingState);
            t = AnyLink(sm, slide); Is(t, P_Sliding);
            t = AnyLink(sm, sign); Is(t, P_Signing);
            t = AnyLink(sm, crouch); Is(t, P_Crouching); Not(t, P_CrouchWalking);
            t = AnyLink(sm, crouchWalk); Is(t, P_Crouching); Is(t, P_CrouchWalking);
        }

        // ============================================================ Clip 生成

        static Dictionary<string, AnimationClip> BuildClipsForCharacter(CharacterDef def)
        {
            var p = def.SpritePrefix;
            var result = new Dictionary<string, AnimationClip>();

            // 待机：2 帧，2.2 帧/秒
            var idleFrames = new[] { Spr(p + "idle_0"), Spr(p + "idle_1") };
            result["idle"] = MakeClip(p + "idle", idleFrames, 2.2f, true, false);

            // 奔跑：6 帧，13 帧/秒；带脚步动画事件
            var runFrames = new Sprite[6];
            for (var i = 0; i < 6; i++) runFrames[i] = Spr(p + "run_" + i);
            result["run"] = MakeClip(p + "run", runFrames, 13f, true, true);

            // 单帧姿势
            result["jump"] = MakeClip(p + "jump", new[] { Spr(p + "jump") }, 12f, true, false);
            result["fall"] = MakeClip(p + "fall", new[] { Spr(p + "fall") }, 12f, true, false);
            result["wall"] = MakeClip(p + "wall", new[] { Spr(p + "wall") }, 12f, true, false);
            result["dash"] = MakeClip(p + "dash", new[] { Spr(p + "dash") }, 12f, true, false);
            result["hurt"] = MakeClip(p + "hurt", new[] { Spr(p + "hurt") }, 12f, true, false);
            result["dead"] = MakeClip(p + "dead", new[] { Spr(p + "dead") }, 12f, true, false);

            // 新增动作模组（每个角色独立贴图/动画片段）
            result["crouch"] = MakeClip(p + "crouch", new[] { Spr(p + "crouch_0"), Spr(p + "crouch_1") }, 3.5f, true, false);
            var cw = new Sprite[4];
            for (var i = 0; i < 4; i++) cw[i] = Spr(p + "crouchwalk_" + i);
            result["crouchwalk"] = MakeClip(p + "crouchwalk", cw, 8f, true, false);
            result["slide"] = MakeClip(p + "slide", new[] { Spr(p + "slide_0"), Spr(p + "slide_1") }, 14f, true, false);
            result["landing"] = MakeClip(p + "landing", new[] { Spr(p + "landing_0"), Spr(p + "landing_1") }, 12f, false, false);
            var sig = new Sprite[4];
            for (var i = 0; i < 4; i++) sig[i] = Spr(p + "signature_" + i);
            result["signature"] = MakeClip(p + "signature", sig, 6f, false, false);

            return result;
        }

        static Sprite Spr(string key)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(ResFolder + "/" + key + ".png");
            if (s == null) Debug.LogWarning("[Animator] 找不到精灵: " + key);
            return s;
        }

        static AnimationClip MakeClip(string assetName, Sprite[] frames, float fps, bool loop, bool footstepEvents)
        {
            return MakeClipAt(ClipDir, assetName, frames, fps, loop, footstepEvents);
        }

        static AnimationClip MakeClipAt(string dir, string assetName, Sprite[] frames, float fps, bool loop, bool footstepEvents)
        {
            var clip = new AnimationClip();
            clip.name = assetName;
            clip.frameRate = fps;
            clip.wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever;

            var keys = new ObjectReferenceKeyframe[frames.Length];
            for (var i = 0; i < frames.Length; i++)
            {
                keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
            }

            var binding = new EditorCurveBinding
            {
                path = "",
                type = typeof(SpriteRenderer),
                propertyName = "m_Sprite"
            };
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.startTime = 0f;
            settings.stopTime = frames.Length / fps;
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (footstepEvents)
            {
                // 奔跑循环里两脚各踩一次：第 1 帧和第 4 帧触发脚步音效
                var events = new[]
                {
                    new AnimationEvent { time = 1f / fps, functionName = "OnAnimFootstep" },
                    new AnimationEvent { time = 4f / fps, functionName = "OnAnimFootstep" }
                };
                AnimationUtility.SetAnimationEvents(clip, events);
            }

            AssetDatabase.CreateAsset(clip, dir + "/" + assetName + ".anim");
            return clip;
        }

        static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
