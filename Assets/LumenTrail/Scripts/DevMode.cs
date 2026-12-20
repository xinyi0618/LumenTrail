using System.Collections.Generic;
using UnityEngine;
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

        float fps;
        float fpsTimer;
        int fpsFrames;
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
            // F1 开关
            if (Input.GetKeyDown(KeyCode.F1))
            {
                enabled = !enabled;
                Toast(enabled ? "开发者模式：开" : "开发者模式：关");
            }

            // F2 无敌
            if (Input.GetKeyDown(KeyCode.F2))
            {
                godMode = !godMode;
                Toast("无敌：" + (godMode ? "开" : "关"));
            }

            // F3 无限跳
            if (Input.GetKeyDown(KeyCode.F3))
            {
                infiniteJumps = !infiniteJumps;
                Toast("无限跳：" + (infiniteJumps ? "开" : "关"));
            }

            // F4 穿墙
            if (Input.GetKeyDown(KeyCode.F4))
            {
                noClip = !noClip;
                ApplyNoClip();
                Toast("穿墙：" + (noClip ? "开" : "关"));
            }

            // F5 直接通关本关
            if (Input.GetKeyDown(KeyCode.F5))
            {
                var gm = GameManager.Instance;
                if (gm != null) { gm.ReachGoal(); Toast("已强制通关"); }
            }

            // F6 下一关
            if (Input.GetKeyDown(KeyCode.F6))
            {
                var gm = GameManager.Instance;
                var next = (gm != null ? gm.levelIndex : 0) + 1;
                if (next >= LevelCatalog.LevelCount) next = 0;
                Time.timeScale = 1f;
                SceneManager.LoadScene("LumenTrail_Level0" + (next + 1));
            }

            // F7 加满血
            if (Input.GetKeyDown(KeyCode.F7))
            {
                var gm = GameManager.Instance;
                if (gm != null) { gm.HealFull(); Toast("已回满血"); }
            }

            // F8 解锁全部关卡和角色
            if (Input.GetKeyDown(KeyCode.F8))
            {
                for (var i = 0; i < LevelCatalog.LevelCount; i++)
                    LevelCatalog.StoreGrade(i, 3);

                // 立即同步到运行时（否则要重进关卡才生效）
                SyncProgressToRuntime();
                Toast("已解锁全部关卡与角色");
            }

            // F9 清空存档
            if (Input.GetKeyDown(KeyCode.F9))
            {
                for (var i = 0; i < LevelCatalog.LevelCount; i++)
                {
                    Account.SetInt("Grade" + i, 0);
                    Account.SetInt("Time" + i, 0);
                }
                SyncProgressToRuntime();
                Toast("已清空本账号进度");
            }

            // F10 返回主菜单
            if (Input.GetKeyDown(KeyCode.F10))
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(MainMenu.SceneName);
            }

            // ---- 状态同步：每帧把开关的真实状态同步到游戏对象
            // 注意：必须是双向的，否则关了也关不掉
            var gmNow = GameManager.Instance;
            var heroNow = gmNow != null ? gmNow.hero : null;

            if (gmNow != null)
            {
                gmNow.SetInvulnerableForever(godMode);
            }

            if (heroNow != null)
            {
                heroNow.InfiniteJumpMode = infiniteJumps;
            }

            // 帧率
            fpsTimer += Time.unscaledDeltaTime;
            fpsFrames++;
            if (fpsTimer >= 0.5f)
            {
                fps = fpsFrames / fpsTimer;
                fpsTimer = 0f;
                fpsFrames = 0;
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
            if (!enabled && statusTimer <= 0f) return;

            Styles();

            var x = Screen.width - 330f;
            var y = 12f;

            if (enabled)
            {
                var w = 318f;
                var h = 400f;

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
                    ("F10 返回菜单", false)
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
                GUI.Label(new Rect(x + 12f, cy, w - 24f, 20f), "FPS  " + fps.ToString("0"), styleItem);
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
