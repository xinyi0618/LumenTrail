using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace LumenTrail
{
    /// <summary>
    /// 开发者模式：按 F1 开关。
    /// 提供无敌、穿墙、超级跳、秒杀、跳关、显示坐标/帧率等调试能力。
    /// </summary>
    public class DevMode : MonoBehaviour
    {
        public static DevMode Instance { get; private set; }

        [Header("开关")]
        public bool enabled;

        [Header("功能")]
        public bool godMode;
        public bool infiniteJumps;
        public bool noClip;
        public bool showStats = true;
        [Tooltip("F12 独立性能 HUD（FPS / 帧时间 / 内存 / GC / 对象数）")]
        public bool showPerfHud;
        [Tooltip("F11 独立 UniTask 异步任务面板（最近一次并行加载的耗时/音频预热/取消超时统计）")]
        public bool showUniTaskHud;

        float fps;
        float avgFrameMs;
        float worstFrameMs;
        float worstFrameAccum;
        float fpsTimer;
        int fpsFrames;
        float memAllocMb, memReservedMb, memMonoMb;
        int gcCount, objectCount;
        string statusMessage = "";
        float statusTimer;

        GUIStyle stylePanel;
        GUIStyle styleTitle;
        GUIStyle styleItem;
        GUIStyle styleItemOn;
        GUIStyle styleHint;

        readonly List<GameObject> debugPanelObjs = new List<GameObject>();

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            // F1：普通账号只显示拒绝提示，开发者面板不会开启。
            if (Input.GetKeyDown(KeyCode.F1)) ToggleAdminPanel();

            // F12 独立性能 HUD（不需要打开 F1 面板；发布版也能用）
            if (Input.GetKeyDown(KeyCode.F12))
            {
                showPerfHud = !showPerfHud;
                Toast(showPerfHud ? "性能 HUD：开" : "性能 HUD：关");
            }

            // F11 独立 UniTask 异步任务面板（发布版也可用，答辩时按 F11 展示真实遥测）
            if (Input.GetKeyDown(KeyCode.F11))
            {
                showUniTaskHud = !showUniTaskHud;
                Toast(showUniTaskHud ? "UniTask 异步任务面板：开（F11 关闭）" : "UniTask 异步任务面板：关");
            }

            // F2~F10 全部走同一个权限入口：只有管理员账号能执行。
            var isAdmin = AdminAccess.IsCurrentUserAdmin;
            if (isAdmin)
            {
                if (Input.GetKeyDown(KeyCode.F2)) RunAdminCommand(KeyCode.F2);
                if (Input.GetKeyDown(KeyCode.F3)) RunAdminCommand(KeyCode.F3);
                if (Input.GetKeyDown(KeyCode.F4)) RunAdminCommand(KeyCode.F4);
                if (Input.GetKeyDown(KeyCode.F5)) RunAdminCommand(KeyCode.F5);
                if (Input.GetKeyDown(KeyCode.F6)) RunAdminCommand(KeyCode.F6);
                if (Input.GetKeyDown(KeyCode.F7)) RunAdminCommand(KeyCode.F7);
                if (Input.GetKeyDown(KeyCode.F8)) RunAdminCommand(KeyCode.F8);
                if (Input.GetKeyDown(KeyCode.F9)) RunAdminCommand(KeyCode.F9);
                if (Input.GetKeyDown(KeyCode.F10)) RunAdminCommand(KeyCode.F10);
            }
            else
            {
                // 退出管理员/切到普通账号时立即收回所有调试效果（包括无敌与穿墙）。
                ForceDisableAdminCheats();
            }

            // ---- 状态同步：每帧把开关的真实状态同步到游戏对象
            // 普通账号永远强制 false，即使存档或内存里残留旧标志也无效。
            var gmNow = GameManager.Instance;
            var heroNow = gmNow != null ? gmNow.hero : null;
            if (gmNow != null) gmNow.SetInvulnerableForever(isAdmin && godMode);
            if (heroNow != null) heroNow.InfiniteJumpMode = isAdmin && infiniteJumps;

            UpdatePerfStats();
        }

        /// <summary>F1 面板开关。普通账号只看到提示，永远不会修改 enabled。</summary>
        public void ToggleAdminPanel()
        {
            if (!AdminAccess.IsCurrentUserAdmin)
            {
                Toast("开发者模式仅管理员账号可用");
                return;
            }
            enabled = !enabled;
            Toast(enabled ? "开发者模式：管理员已开启" : "开发者模式：关");
        }

        /// <summary>F2~F10 调试指令唯一入口；任何调用都会重新校验管理员权限，普通账号直接拒绝。</summary>
        public void RunAdminCommand(KeyCode key)
        {
            if (!AdminAccess.IsCurrentUserAdmin) return;
            switch (key)
            {
                case KeyCode.F2:
                    godMode = !godMode;
                    Toast("无敌：" + (godMode ? "开" : "关"));
                    break;
                case KeyCode.F3:
                    infiniteJumps = !infiniteJumps;
                    Toast("无限跳：" + (infiniteJumps ? "开" : "关"));
                    break;
                case KeyCode.F4:
                    noClip = !noClip;
                    ApplyNoClip();
                    Toast("穿墙：" + (noClip ? "开" : "关"));
                    break;
                case KeyCode.F5:
                    {
                        var gm = GameManager.Instance;
                        if (gm != null) { gm.ReachGoal(); Toast("已强制通关"); }
                        break;
                    }
                case KeyCode.F6:
                    {
                        var gm = GameManager.Instance;
                        var next = (gm != null ? gm.levelIndex : 0) + 1;
                        if (next >= LevelCatalog.LevelCount) next = 0;
                        Time.timeScale = 1f;
                        SceneFlow.Load("LumenTrail_Level0" + (next + 1));
                        break;
                    }
                case KeyCode.F7:
                    {
                        var gm = GameManager.Instance;
                        if (gm != null) { gm.HealFull(); Toast("已回满血"); }
                        break;
                    }
                case KeyCode.F8:
                    for (var i = 0; i < LevelCatalog.LevelCount; i++)
                        LevelCatalog.StoreGrade(i, 3);
                    // 立即同步到运行时（否则要重进关卡才生效）
                    SyncProgressToRuntime();
                    Toast("已解锁全部关卡与角色");
                    break;
                case KeyCode.F9:
                    for (var i = 0; i < LevelCatalog.LevelCount; i++)
                    {
                        Account.SetInt("Grade" + i, 0);
                        Account.SetInt("Time" + i, 0);
                    }
                    SyncProgressToRuntime();
                    Toast("已清空本账号进度");
                    break;
                case KeyCode.F10:
                    Time.timeScale = 1f;
                    SceneFlow.Load(MainMenu.SceneName);
                    break;
            }
        }

        /// <summary>非管理员或管理员退出后的兜底：关闭面板并复原无敌/跳/穿墙状态。</summary>
        void ForceDisableAdminCheats()
        {
            enabled = false;
            godMode = false;
            infiniteJumps = false;
            if (noClip)
            {
                noClip = false;
                ApplyNoClip();
            }
        }

        void UpdatePerfStats()
        {
            // 帧率
            var frameDt = Time.unscaledDeltaTime;
            fpsTimer += frameDt;
            fpsFrames++;
            if (frameDt > worstFrameAccum) worstFrameAccum = frameDt;
            if (fpsTimer >= 0.5f)
            {
                fps = fpsFrames / fpsTimer;
                avgFrameMs = fpsTimer / Mathf.Max(1, fpsFrames) * 1000f;
                worstFrameMs = worstFrameAccum * 1000f;
                memAllocMb = Profiler.GetTotalAllocatedMemoryLong() / 1048576f;
                memReservedMb = Profiler.GetTotalReservedMemoryLong() / 1048576f;
                memMonoMb = Profiler.GetMonoUsedSizeLong() / 1048576f;
                // 非 Development Build 里部分 Profiler 内存 API 可能返回 0，用进程工作集 / GC 托管堆兜底
                if (memAllocMb <= 0f)
                {
                    try { memAllocMb = System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / 1048576f; }
                    catch { memAllocMb = 0f; }
                }
                if (memReservedMb <= 0f) memReservedMb = memAllocMb;
                if (memMonoMb <= 0f) memMonoMb = System.GC.GetTotalMemory(false) / 1048576f;
                gcCount = System.GC.CollectionCount(0);
                objectCount = FindObjectsOfType<GameObject>().Length;
                fpsTimer = 0f;
                fpsFrames = 0;
                worstFrameAccum = 0f;
            }

            if (statusTimer > 0f) statusTimer -= Time.unscaledDeltaTime;
        }

        float savedGravity = -1f;
        bool savedColliderEnabled = true;

        void ApplyNoClip()
        {
            var hero = GameManager.Instance != null ? GameManager.Instance.hero : null;
            if (hero == null) return;

            var col = hero.GetComponent<Collider2D>();
            var rb = hero.GetComponent<Rigidbody2D>();

            if (noClip)
            {
                // 开启：先记住原始值
                if (rb != null && savedGravity < 0f) savedGravity = rb.gravityScale;
                if (col != null) savedColliderEnabled = col.enabled;

                if (col != null) col.enabled = false;
                if (rb != null) rb.gravityScale = 0f;
            }
            else
            {
                // 关闭：恢复原始值
                if (col != null) col.enabled = savedColliderEnabled;
                if (rb != null) rb.gravityScale = savedGravity >= 0f ? savedGravity : 4.4f;
                savedGravity = -1f;
            }
        }

        /// <summary>
        /// 把存档进度立即同步到运行时状态。
        /// 解锁/清空进度后调用，避免"要重进关卡才生效"。
        /// </summary>
        void SyncProgressToRuntime()
        {
            // 角色选择若未解锁则回退
            var idx = CharacterCatalog.CurrentIndex;
            if (!CharacterCatalog.IsUnlocked(idx)) CharacterCatalog.CurrentIndex = 0;

            // 未解锁的角色选择也回退
            var p2 = CharacterCatalog.Player2Index;
            if (!CharacterCatalog.IsUnlocked(p2)) CharacterCatalog.Player2Index = 0;

            // 刷新主菜单（如果当前在主菜单场景）
            var menu = FindObjectOfType<MainMenu>();
            if (menu != null) menu.RefreshAfterProgressChange();

            Debug.Log("[DevMode] 进度已同步到运行时");
        }

        void Toast(string msg)
        {
            statusMessage = msg;
            statusTimer = 2.0f;
        }

        void Styles()
        {
            if (stylePanel != null) return;

            stylePanel = new GUIStyle(GUI.skin.box);
            stylePanel.normal.background = MakeTex(new Color(0.05f, 0.05f, 0.08f, 0.92f));

            styleTitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
            styleTitle.normal.textColor = new Color(1f, 0.85f, 0.3f);

            styleItem = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            styleItem.normal.textColor = new Color(0.85f, 0.88f, 0.95f);

            styleItemOn = new GUIStyle(styleItem);
            styleItemOn.normal.textColor = new Color(0.4f, 1f, 0.5f);
            styleItemOn.fontStyle = FontStyle.Bold;

            styleHint = new GUIStyle(GUI.skin.label) { fontSize = 13 };
            styleHint.normal.textColor = new Color(0.6f, 0.65f, 0.75f);
        }

        static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void OnGUI()
        {
            if (!enabled && !showPerfHud && !showUniTaskHud && statusTimer <= 0f) return;

            Styles();

            var x = Screen.width - 330f;
            var y = 12f;

            var adminPanel = enabled && AdminAccess.IsCurrentUserAdmin;
            if (adminPanel)
            {
                var w = 318f;
                var h = 504f;

                GUI.Box(new Rect(x, y, w, h), "", stylePanel);

                var cy = y + 8f;
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 24f), "开发者模式", styleTitle);
                cy += 26f;

                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "F1 关闭面板", styleHint);
                cy += 20f;
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "──────────────────", styleHint);
                cy += 18f;

                var lines = new[]
                {
                    ("F2  无敌", godMode),
                    ("F3  无限跳", infiniteJumps),
                    ("F4  穿墙", noClip),
                    ("F5  强制通关", false),
                    ("F6  下一关", false),
                    ("F7  回满血", false),
                    ("F8  解锁全部", false),
                    ("F9  清空进度", false),
                    ("F10 返回菜单", false),
                    ("F12 性能 HUD", showPerfHud)
                };

                foreach (var it in lines)
                {
                    GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f),
                        it.Item1 + (it.Item2 ? "   ●" : ""),
                        it.Item2 ? styleItemOn : styleItem);
                    cy += 20f;
                }

                cy += 6f;
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "──────────────────", styleHint);
                cy += 20f;

                // 实时数据
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "FPS  " + fps.ToString("0.0") + "   平均帧 " + avgFrameMs.ToString("0.0") + " ms", styleItem);
                cy += 18f;
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "最慢帧  " + worstFrameMs.ToString("0.0") + " ms", styleItem);
                cy += 18f;
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "内存  已分配 " + memAllocMb.ToString("0.0") + " MB  保留 " + memReservedMb.ToString("0.0") + " MB", styleItem);
                cy += 18f;
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "托管堆 " + memMonoMb.ToString("0.0") + " MB  GC " + gcCount + " 次  对象 " + objectCount, styleItem);
                cy += 18f;

                var gm = GameManager.Instance;
                var hero = gm != null ? gm.hero : null;

                if (hero != null)
                {
                    var p = hero.transform.position;
                    GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f),
                        "坐标  " + p.x.ToString("0.0") + ", " + p.y.ToString("0.0"), styleItem);
                    cy += 18f;
                    GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "状态  " + hero.State, styleItem);
                    cy += 18f;
                    GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f),
                        "速度  " + hero.GetComponent<Rigidbody2D>().velocity.magnitude.ToString("0.0"), styleItem);
                    cy += 18f;
                }

                if (gm != null)
                {
                    GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f),
                        "生命  " + gm.Hearts + "/" + gm.MaxHearts, styleItem);
                    cy += 18f;
                    GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f),
                        "光屑 " + gm.Dust + "  灯芯 " + gm.Wicks + "/" + gm.totalWicks, styleItem);
                    cy += 18f;
                }

                // 场景信息
                var scene = SceneManager.GetActiveScene();
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "场景  " + scene.name, styleHint);
            }

            // ---- F12 独立性能 HUD（关闭 F1 面板时显示，答辩演示用）
            if (showPerfHud && !adminPanel)
            {
                const float pw = 330f, ph = 136f;
                // 放在右下角（底部操作栏右侧的空白区），不遮挡右上角关卡名/计时/进度
                var py = Screen.height - ph - 24f;
                GUI.Box(new Rect(x, py, pw, ph), "", stylePanel);
                GUI.Label(new Rect(x + 12f, py + 6f, pw - 24f, 24f), "性能 HUD   (F12 关闭)", styleTitle);
                GUI.Label(new Rect(x + 12f, py + 34f, pw - 24f, 20f),
                    "FPS " + fps.ToString("0.0") + "   帧 " + avgFrameMs.ToString("0.0") + " ms  最慢 " + worstFrameMs.ToString("0.0") + " ms", styleItem);
                GUI.Label(new Rect(x + 12f, py + 56f, pw - 24f, 20f),
                    "内存 已分配 " + memAllocMb.ToString("0.0") + " MB / 保留 " + memReservedMb.ToString("0.0") + " MB", styleItem);
                GUI.Label(new Rect(x + 12f, py + 78f, pw - 24f, 20f),
                    "托管 " + memMonoMb.ToString("0.0") + " MB   GC " + gcCount + " 次   对象 " + objectCount, styleItem);
                GUI.Label(new Rect(x + 12f, py + 100f, pw - 24f, 20f),
                    Screen.width + " × " + Screen.height + "   开发版 " + (Debug.isDebugBuild ? "是" : "否"), styleHint);
            }

            // ---- F11 UniTask 异步任务面板（真实遥测，由 SceneFlowRunner 的并行加载流水线写入）
            if (showUniTaskHud)
            {
                const float uw = 480f, uh = 266f;
                var ux = Screen.width - uw - 24f;
                var uy = Screen.height - uh - 24f - ((showPerfHud && !enabled) ? 150f : 0f);
                GUI.Box(new Rect(ux, uy, uw, uh), "", stylePanel);
                GUI.Label(new Rect(ux + 12f, uy + 6f, uw - 24f, 24f), "UniTask 异步任务面板   (F11 关闭)", styleTitle);
                GUI.Label(new Rect(ux + 12f, uy + 32f, uw - 24f, 20f), UniTaskLoadTelemetry.EngineLabel + " · MIT · OpenUPM 安装", styleHint);
                var last = UniTaskLoadTelemetry.Last;
                if (last == null)
                {
                    GUI.Label(new Rect(ux + 12f, uy + 62f, uw - 24f, 22f), "尚无加载记录：点击开始游戏，过场页会实时显示并行流水线。", styleItem);
                }
                else
                {
                    var result = last.completed ? (last.audioTimedOut ? "完成（音频预热超时，已回退）" : "完成") : (last.cancelled ? "已取消" : "失败");
                    GUI.Label(new Rect(ux + 12f, uy + 56f, uw - 24f, 22f), "最近场景  " + last.sceneName + "   ·   " + result, styleItemOn);
                    GUI.Label(new Rect(ux + 12f, uy + 78f, uw - 24f, 22f), "总耗时 " + last.totalMs.ToString("0") + " ms ｜ 场景 " + last.sceneMs.ToString("0") + " ms ｜ 音频 " + last.audioMs.ToString("0") + " ms", styleItem);
                    GUI.Label(new Rect(ux + 12f, uy + 100f, uw - 24f, 22f), "并行音频  " + last.AudioReady + " / " + last.audioTotal + "   新载 " + last.audioLoadedNew + " · 缓存命中 " + last.audioCachedBefore + " · 缺失 " + last.audioMissing, styleItem);
                    GUI.Label(new Rect(ux + 12f, uy + 122f, uw - 24f, 22f), "UniTask.WhenAll：24 路音频预热 + 0.18s 过场节拍并行收束", styleHint);
                    GUI.Label(new Rect(ux + 12f, uy + 142f, uw - 24f, 22f), "UniTask.Yield：逐帧刷新进度   ·   Delay：UnscaledDeltaTime 0.18s", styleHint);
                    GUI.Label(new Rect(ux + 12f, uy + 162f, uw - 24f, 22f), "CancellationTokenSource.CancelAfter：音频预热 3s 超时回退", styleHint);
                    if (!string.IsNullOrEmpty(last.error)) GUI.Label(new Rect(ux + 12f, uy + 182f, uw - 24f, 22f), "错误：" + last.error, styleHint);
                    else if (!string.IsNullOrEmpty(last.audioError)) GUI.Label(new Rect(ux + 12f, uy + 182f, uw - 24f, 22f), "音频错误：" + last.audioError, styleHint);
                }
                GUI.Label(new Rect(ux + 12f, uy + 202f, uw - 24f, 20f), "累计  完成 " + UniTaskLoadTelemetry.Completed + " · 取消 " + UniTaskLoadTelemetry.Cancelled + " · 超时回退 " + UniTaskLoadTelemetry.AudioTimedOut + " · 失败 " + UniTaskLoadTelemetry.Failed, styleHint);
                GUI.Label(new Rect(ux + 12f, uy + 222f, uw - 24f, 20f), "过场页同步显示此流水线；进入关卡后可按 F11 随时复查最近一次记录。", styleHint);
                GUI.Label(new Rect(ux + 12f, uy + 242f, uw - 24f, 20f), "音频缓存 " + Sound.CachedCount + " / 24  ·  源码：SceneFlow.cs / Sound.cs / UniTaskLoadTelemetry.cs", styleHint);
            }

            // 操作提示
            if (statusTimer > 0f && !string.IsNullOrEmpty(statusMessage))
            {
                var s = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 20,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                s.normal.textColor = new Color(1f, 0.9f, 0.4f, Mathf.Clamp01(statusTimer));
                GUI.Label(new Rect(0, Screen.height * 0.2f, Screen.width, 30f), statusMessage, s);
            }
        }
    }
}
