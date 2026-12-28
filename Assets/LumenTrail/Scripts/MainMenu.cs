using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using PrimeTween;

namespace LumenTrail
{
    /// <summary>
    /// 主菜单（UGUI）：关卡选择、角色选择、局域网联机、图鉴成就、设置、制作人员。
    /// Canvas 按 1920x1080 设计，自动适配 16:9。
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public const string SceneName = "MainMenu";

    public enum Tab { Levels, Characters, Lan, Codex, Settings, Credits }

        Canvas canvas;
        Tab tab = Tab.Levels;
        int selLevel;

        RectTransform contentRoot;
        CanvasGroup menuRevealGroup;
        Tween menuRevealTween;
        readonly List<GameObject> spawned = new List<GameObject>();

        Button tabLevels, tabChars, tabLan, tabSettings, tabCodex, tabCredits;
        Button shopEntry;
        Text shopEntryLabel;
        ShopPanel shopPanel;
        RewardAdStation rewardAdStation;
        Text rewardAdEntryLabel;
        Text toastText;
        RectTransform toastRect;
        float toastTimer;
        Image bgImage;
        float t;

        // 联机相关
        Text lanStatusText;
        Text lanRoomText;
        InputField lanIpField;
        GameObject lanP2Panel;
        int lanP2CharIndex;
        Text lanP2CharText;
        Text lanP2HintText;

        void Awake()
        {
            selLevel = LevelCatalog.CurrentIndex;
        }

        void Start()
        {
            // 从暂停/结算/退出确认返回时不得把旧场景的 timeScale=0 带进主菜单。
            // 登录页的延时关闭另用不受 timeScale 影响的无缩放时钟，双重保证菜单可点击。
            Time.timeScale = 1f;
            // Ingame Debug Console：默认完全隐藏，只有主动按 F9 才显示；不占主界面、不抢 EventSystem。
            DiagnosticConsole.Install();
            // 回到主菜单时默认按单人处理；只有联机页的“开始双人游戏”/收到房主开局事件才会切到双人
            GameManager.TwoPlayerMode = false;
            // 热更新只在此处读本地已校验缓存（不联网阻塞）；Art.Get 命中热更精灵时覆盖同 key 素材。
            HotUpdateRuntime.Initialize();
            HotCodeRuntime.Initialize();
            // IL2CPP 后端：主菜单就预热随包 PayServer（全服榜/月相账本共用），避免首次打开排行榜时冷启动超时误报“未启动”。
            // EnsureRunning 仅对回环端点生效，并用 --exit-with-pid 随游戏退出；外部自定义端点完全不动。
            StartCoroutine(LocalPayServerHost.EnsureRunning());
            // 仅在显式设置诊断环境变量时执行：用最终 IL2CPP exe 实测真实收银台 URL 是否能被原生启动器送到 Edge。
            string browserSelfTestUrl = Environment.GetEnvironmentVariable("LT_EXTERNAL_BROWSER_SELFTEST_URL");
            if (!string.IsNullOrEmpty(browserSelfTestUrl))
            {
                string browserMethod;
                bool browserOk = ExternalBrowser.OpenPaymentUrl(browserSelfTestUrl, out browserMethod);
                Debug.Log("[ExternalBrowser] selftest ok=" + browserOk + " method=" + browserMethod + " urlLength=" + browserSelfTestUrl.Length);
            }
            // 每个主题包带自己的完整 UI 调色板 + 主页背景/副标题/局内氛围；未装热更时恢复原版 UiKit 配色。
            HotUpdateTheme.ApplyMenuPalette();
            BuildAll();
            HotUpdateTheme.ApplyMenuVisuals((RectTransform)canvas.transform);
            ApplyTab(Tab.Levels);
            EnsureMenuAudio();

            // 完全重启游戏后内存会话会丢失：先用本机保存的令牌恢复云会话；
            // 旧版留下的“已登录”没有有效令牌时必须重新登录，否则进度只写本机、不会上传。
            CloudAccount.RestoreSessionOnStartup();

            // 未登录则先弹出登录界面
            if (!Account.IsLoggedIn)
            {
                ShowLogin();
            }

            // 已从关卡返回时，恢复联机监听
            EnsureNetwork();
            HookNetworkEvents();
        }

        /// <summary>主菜单音频：菜单 BGM + UI 音效，接入 AudioMixer 的 BGM / SFX 组。</summary>
        void EnsureMenuAudio()
        {
            var old = GameObject.Find("MenuAudio");
            if (old != null) return;

            LumenAudio.Ensure();

            var go = new GameObject("MenuAudio");
            var ui = go.AddComponent<AudioSource>();
            ui.playOnAwake = false;
            ui.outputAudioMixerGroup = LumenAudio.SfxGroup;
            Sound.Init(ui);

            var bgm = go.AddComponent<AudioSource>();
            bgm.playOnAwake = false;
            bgm.loop = true;
            bgm.outputAudioMixerGroup = LumenAudio.BgmGroup;
            bgm.volume = 0.26f;
            bgm.clip = Sound.LoadBgm(0);
            bgm.Play();
        }

        bool networkHooked;

        /// <summary>挂联机事件监听。</summary>
        void HookNetworkEvents()
        {
            var net = LanNetwork.Instance;
            if (net == null || networkHooked) return;

            networkHooked = true;
            net.OnRemoteEvent += OnLanEvent;
        }

        /// <summary>处理来自队友的事件。</summary>
        void OnLanEvent(string evt)
        {
            if (string.IsNullOrEmpty(evt)) return;

            // 房主通知开局
            if (evt.StartsWith("start:"))
            {
                var lan = LanNetwork.Instance;
                if (lan != null && lan.HotVersionMismatch)
                {
                    ShowToast("双方热更新版本不一致，无法加入开局；请统一版本后由房主重新开始");
                    return;
                }
                int idx;
                if (int.TryParse(evt.Substring(6), out idx))
                {
                    idx = Mathf.Clamp(idx, 0, LevelCatalog.LevelCount - 1);

                    selLevel = idx;

                    Debug.Log("[LAN] 收到开局通知，进入第 " + (idx + 1) + " 关");
                    ShowToast("房主开始了第 " + (idx + 1) + " 关");
                    LaunchLan(idx);
                }
                return;
            }

            Debug.Log("[LAN] 收到队友事件: " + evt);
        }

        void OnDestroy()
        {
            var net = LanNetwork.Instance;
            if (net != null && networkHooked) net.OnRemoteEvent -= OnLanEvent;
        }

        void ShowLogin()
        {
            Debug.Log("[MainMenu] ShowLogin 被调用，创建登录面板");

            var go = new GameObject("LoginPanel");
            go.transform.SetParent(transform, false);
            var panel = go.AddComponent<LoginPanel>();
            Debug.Log("[MainMenu] LoginPanel 组件已添加: " + (panel != null));
            panel.OnLoggedIn = () =>
            {
                // 登录后刷新界面（解锁状态可能变了）
                CharacterCatalog.CurrentIndex = Mathf.Clamp(CharacterCatalog.CurrentIndex, 0, CharacterCatalog.All().Length - 1);
                selLevel = LevelCatalog.CurrentIndex;
                ApplyTab(tab);
                RefreshShopEntry();
                RefreshRewardAdEntry();
                ShowToast(AdminAccess.WelcomeText(Account.CurrentUser));
            };
            panel.Build();
        }

        void Update()
        {
            t += Time.deltaTime;

            // 星轨补给站是带视频与退出确认的模态层：打开时主菜单不处理底层页签/快捷键，防止穿透。
            if (rewardAdStation != null && rewardAdStation.IsOpen) return;
            if (tab == Tab.Lan) RefreshLanStatus();
            // 联机角色名单由房主统一：客人请求 / 房主改选都把远端权威索引同步到本地“玩家2角色”面板，避免显示与实际英雄不一致。
            var lanSync = LanNetwork.Instance;
            if (lanSync != null && lanSync.IsConnected && lanSync.GuestCharacterIndex >= 0 && lanP2CharIndex != lanSync.GuestCharacterIndex)
            {
                lanP2CharIndex = lanSync.GuestCharacterIndex;
                if (tab == Tab.Lan) UpdateP2Display();
            }

            if (toastTimer > 0f)
            {
                toastTimer -= Time.deltaTime;
                if (toastText != null)
                {
                    var c = toastText.color;
                    c.a = Mathf.Clamp01(toastTimer * 2f);
                    toastText.color = c;
                }
            }

            // 改键捕获优先：捕获期间不响应页签切换 / 退出 / 左右选择
            if (capturing)
            {
                HandleKeyCapture();
                return;
            }

            // 正在输入框里打字（登录 / 联机 IP）时不响应键盘导航与 ESC 退出，避免误触
            if (!IsTypingInInputField())
            {
                if (Input.GetKeyDown(KeyCode.Escape)) Application.Quit();
                if (Input.GetKeyDown(KeyCode.Tab))
                {
                    var next = (int)tab + 1;
                    if (next > (int)Tab.Credits) next = 0;
                    ApplyTab((Tab)next);
                }
                if (KeyBindings.Pressed(GameAction.MoveLeft)) Step(-1);
                if (KeyBindings.Pressed(GameAction.MoveRight)) Step(1);
            }

            if (bgImage != null)
            {
                var c = bgImage.color;
                c.a = 0.92f + Mathf.Sin(t * 0.7f) * 0.04f;
                bgImage.color = c;
            }
        }

        void Step(int d)
        {
            if (tab == Tab.Levels)
            {
                selLevel = Mathf.Clamp(selLevel + d, 0, LevelCatalog.LevelCount - 1);
                ApplyTab(Tab.Levels);
            }
            else if (tab == Tab.Characters)
            {
                // 只在已解锁角色间切换
                var n = CharacterCatalog.All().Length;
                var cur = CharacterCatalog.CurrentIndex;
                for (var step = 1; step <= n; step++)
                {
                    var idx = (cur + d * step + n * 4) % n;
                    if (CharacterCatalog.IsUnlocked(idx))
                    {
                        CharacterCatalog.CurrentIndex = idx;
                        break;
                    }
                }
                ApplyTab(Tab.Characters);
            }
        }

        /// <summary>当前是否有输入框处于选中并可输入状态（登录用户名/密码、联机主机 IP）。</summary>
        static bool IsTypingInInputField()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es == null) return false;
            var go = es.currentSelectedGameObject;
            if (go == null) return false;
            var f = go.GetComponent<InputField>();
            return f != null && f.isActiveAndEnabled;
        }

        // ============================================================ 构建

        void BuildAll()
        {
            canvas = UiKit.CreateCanvas("MenuCanvas");
            canvas.transform.SetParent(transform, false);
            var root = (RectTransform)canvas.transform;

            // ---- UI 管理器 + 面板（PPT 要求的面板基类架构）
            BuildUiManager(root);

            var bgRt = UiKit.Rect(root, "Background");
            UiKit.Stretch(bgRt);

            // 纯色底（不使用圆角，铺满全屏）
            var bgImg = bgRt.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0.05f, 0.07f, 0.15f, 1f);
            bgImg.raycastTarget = false;
            bgImage = bgImg;

            // 顶部径向渐变，增加空间感
            var gradRt = UiKit.Rect(root, "BgGradient");
            UiKit.Stretch(gradRt);
            UiKit.Gradient(gradRt, new Color(0.35f, 0.5f, 1f, 0.22f));
            gradRt.GetComponent<Image>().raycastTarget = false;

            // 中央柔光（径向，避免矩形边）
            var glowRt = UiKit.Rect(root, "BgGlow");
            UiKit.Place(glowRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 120f), new Vector2(1600f, 1000f));
            var glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = UiSkins.RadialGlow;
            glowImg.type = Image.Type.Simple;
            glowImg.color = new Color(0.4f, 0.62f, 1f, 0.16f);
            glowImg.raycastTarget = false;

            // ---- 装饰层（月亮、星芒、四角描边、光柱、灯笼、分隔线）
            UiDeco.BuildStatic(root);

            BuildSkyDecor(root);
            BuildTitle(root);
            BuildTabs(root);
            BuildShopEntry(root);
            HotUpdateCenter.Mount(root);
            BuildRewardAdEntry(root);

            // 内容区：顶部从导航栏下方开始，底部到页脚上方，
            // 这样任何页签的面板都不会与导航栏或页脚重叠。
            contentRoot = UiKit.Rect(root, "Content");
            contentRoot.anchorMin = new Vector2(0f, 0f);
            contentRoot.anchorMax = new Vector2(1f, 1f);
            contentRoot.offsetMin = new Vector2(0f, 92f);      // 底部避开页脚（68+24）
            contentRoot.offsetMax = new Vector2(0f, -300f);    // 顶部避开导航栏（228+56+16）

            toastRect = UiKit.Rect(root, "Toast");
            UiKit.Place(toastRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -300f), new Vector2(760f, 44f));
            toastText = UiKit.Label(toastRect, "", 26, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            toastText.color = new Color(1f, 1f, 1f, 0f);

            BuildFooter(root);
        }

        void BuildSkyDecor(RectTransform root)
        {
            var cloudA = Art.Get("cloud_0");
            var cloudB = Art.Get("cloud_1");

            for (var i = 0; i < 6; i++)
            {
                var rt = UiKit.Rect(root, "Cloud" + i);
                UiKit.Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                    new Vector2(-960f + i * 340f, -140f - i * 90f), new Vector2(300f, 150f));

                var sp = (i % 2 == 0 || cloudB == null) ? cloudA : cloudB;
                if (sp == null) continue;
                var img = UiKit.SpriteImage(rt, sp, new Color(1f, 1f, 1f, 0.07f));
                img.preserveAspect = true;
            }
        }

        void BuildTitle(RectTransform root)
        {
            // 标题背后的柔光
            var tglow = UiKit.Rect(root, "TitleGlow");
            UiKit.Place(tglow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(1200f, 420f));
            var tgImg = tglow.gameObject.AddComponent<Image>();
            tgImg.sprite = UiSkins.RadialGlow;
            tgImg.type = Image.Type.Simple;
            tgImg.color = new Color(1f, 0.82f, 0.35f, 0.18f);
            tgImg.raycastTarget = false;

            var titleRt = UiKit.Rect(root, "Title");
            UiKit.Place(titleRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(1200f, 110f));
            var title = UiKit.Label(titleRt, "跃 光 小 径", 88, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(title, new Color(0f, 0f, 0f, 0.85f), 5f);
            UiKit.AddOutline(title, new Color(0.28f, 0.17f, 0.02f, 0.9f), 2.5f);

            var subRt = UiKit.Rect(root, "Subtitle");
            UiKit.Place(subRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(1000f, 36f));
            var subTxt = UiKit.Label(subRt, "LUMEN TRAIL   ·   2D 横版跳跃闯关", 24,
                new Color(0.72f, 0.80f, 0.95f));
            UiKit.AddShadow(subTxt, new Color(0f, 0f, 0f, 0.7f), 2f);
        }

        void BuildTabs(RectTransform root)
        {
            // 页签背景条
            var barBg = UiKit.Rect(root, "TabBarBg");
            UiKit.Place(barBg, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -222f), new Vector2(1040f, 72f));
            var tbb = barBg.gameObject.AddComponent<Image>();
            tbb.sprite = UiSkins.RoundedPanel;
            tbb.type = Image.Type.Sliced;
            tbb.color = new Color(0.06f, 0.08f, 0.15f, 0.72f);
            tbb.raycastTarget = false;

            var bar = UiKit.Rect(root, "TabBar");
            UiKit.Place(bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(1020f, 56f));

            var labels = new[] { "关卡选择", "角色选择", "局域网联机", "图鉴成就", "设置", "制作人员" };
            var w = 150f;
            var gap = 10f;
            var startX = -(labels.Length * w + (labels.Length - 1) * gap) * 0.5f + w * 0.5f;

            Button[] btns = new Button[labels.Length];

            for (var i = 0; i < labels.Length; i++)
            {
                var rt = UiKit.Rect(bar, "Tab" + i);
                UiKit.Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(startX + i * (w + gap), 0f), new Vector2(w, 52f));

                var idx = i;
                var b = UiKit.Button(rt, labels[i], 20, UiKit.Panel, UiKit.TextDim);
                b.onClick.AddListener(() => { ApplyTab((Tab)idx); Sound.Play("ui"); });

                // ---- 页签专属反馈（“流光”而不是角色卡那种金框）
                // 蓝色柔光 → 选中时淡入并轻微呼吸；悬停/点击时短暂增强
                var auraCol = Color.Lerp(UiKit.Cyan, Color.white, 0.16f); auraCol.a = 0f;
                var aura = UiDeco.AddGlow(rt, "deco_glow_blue", new Vector2(0.5f, 0.5f), new Vector2(0f, 2f),
                    new Vector2(260f, 118f), auraCol);
                aura.transform.SetAsFirstSibling();

                // 青色光带：选中后由 24px 长到 86px，像点亮一条短灯路
                var uRt = UiKit.Rect(rt, "TabGlow");
                uRt.anchorMin = uRt.anchorMax = new Vector2(0.5f, 0f);
                uRt.pivot = new Vector2(0.5f, 0f);
                uRt.anchoredPosition = new Vector2(0f, 4f);
                uRt.sizeDelta = new Vector2(24f, 4f);
                var uImg = uRt.gameObject.AddComponent<Image>();
                uImg.sprite = UiSkins.RoundedSolid;
                uImg.type = Image.Type.Sliced;
                var tabGlowCol = Color.Lerp(UiKit.Cyan, Color.white, 0.25f); tabGlowCol.a = 0f; uImg.color = tabGlowCol;
                uImg.raycastTarget = false;
                uImg.enabled = false;

                // 金色光点：选中时沿青色光带来回滑动
                var beadRt = UiKit.Rect(rt, "TabBead");
                beadRt.anchorMin = beadRt.anchorMax = new Vector2(0.5f, 0f);
                beadRt.pivot = new Vector2(0.5f, 0.5f);
                beadRt.anchoredPosition = new Vector2(0f, 6f);
                beadRt.sizeDelta = new Vector2(11f, 11f);
                var beadImg = beadRt.gameObject.AddComponent<Image>();
                beadImg.sprite = UiSkins.CircleSolid;
                var beadCol = UiKit.GoldSoft; beadCol.a = 0f; beadImg.color = beadCol;
                beadImg.raycastTarget = false;
                beadImg.enabled = false;

                // 点击瞬间：一圈细光环向外扩散后消失
                var rippleRt = UiKit.Rect(rt, "TabRipple");
                rippleRt.anchorMin = rippleRt.anchorMax = rippleRt.pivot = new Vector2(0.5f, 0.5f);
                rippleRt.anchoredPosition = Vector2.zero;
                rippleRt.sizeDelta = new Vector2(150f, 52f);
                var rippleImg = rippleRt.gameObject.AddComponent<Image>();
                rippleImg.sprite = UiSkins.RoundedOutline;
                rippleImg.type = Image.Type.Sliced;
                // 点击光环用暖金色（只存在约 0.35 秒），和常驻的青色光带区分；不是角色卡那种静态金框
                var rippleCol = UiKit.Gold; rippleCol.a = 0f; rippleImg.color = rippleCol;
                rippleImg.raycastTarget = false;
                rippleImg.enabled = false;

                // 点击瞬间：四粒青/金色小光屑从页签底边向上散开
                var motes = new Image[4];
                for (var mi = 0; mi < motes.Length; mi++)
                {
                    var mRt = UiKit.Rect(rt, "TabMote" + mi);
                    mRt.anchorMin = mRt.anchorMax = new Vector2(0.5f, 0f);
                    mRt.pivot = new Vector2(0.5f, 0.5f);
                    mRt.anchoredPosition = Vector2.zero;
                    mRt.sizeDelta = mi % 2 == 0 ? new Vector2(12f, 12f) : new Vector2(8.5f, 8.5f);
                    var mImg = mRt.gameObject.AddComponent<Image>();
                    mImg.sprite = UiSkins.CircleSolid;
                    mImg.color = mi % 2 == 0 ? new Color(0.66f, 0.93f, 1f, 0f) : new Color(1f, 0.88f, 0.54f, 0f);
                    mImg.raycastTarget = false;
                    mImg.enabled = false;
                    motes[mi] = mImg;
                }

                var fx = rt.gameObject.AddComponent<TabFeedback>();
                fx.aura = aura;
                fx.underline = uImg;
                fx.bead = beadImg;
                fx.ripple = rippleImg;
                fx.motes = motes;
                btns[i] = b;
            }

            tabLevels = btns[0];
            tabChars = btns[1];
            tabLan = btns[2];
            tabCodex = btns[3];
            tabSettings = btns[4];
            tabCredits = btns[5];
        }

        // ---------------------------------------------------------- 星灯商城入口（月相）
        void BuildShopEntry(RectTransform root)
        {
            var rt = UiKit.Rect(root, "ShopEntry");
            UiKit.Place(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -226f), new Vector2(266f, 56f));
            var bg = UiKit.Image(rt, new Color(0.20f, 0.16f, 0.34f, 0.96f));
            bg.sprite = UiSkins.RoundedPanel;
            bg.type = Image.Type.Sliced;
            var edge = UiKit.Rect(rt, "Edge");
            UiKit.Stretch(edge);
            var ei = edge.gameObject.AddComponent<Image>();
            ei.sprite = UiSkins.RoundedOutline;
            ei.type = Image.Type.Sliced;
            ei.color = new Color(1f, 0.82f, 0.56f, 0.72f);
            ei.raycastTarget = false;

            // 真正的彩色月亮小图（🌙）紧挨着月相余额，而不是只写一个汉字+字体符号。
            var moonRt = UiKit.Rect(rt, "MoonIcon");
            UiKit.Place(moonRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(40f, 40f));
            var moonImg = moonRt.gameObject.AddComponent<Image>();
            moonImg.sprite = Art.Get("ui_moon_coin");
            moonImg.preserveAspect = true;
            moonImg.raycastTarget = false;
            var shopLabelRt = UiKit.Rect(rt, "ShopLabel");
            UiKit.Stretch(shopLabelRt, 58f, 0f, 8f, 0f);
            shopEntryLabel = UiKit.Label(shopLabelRt, "月相 0 · 商城", 20, new Color(1f, 0.92f, 0.72f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(shopEntryLabel, new Color(0.08f, 0.04f, 0.14f, 0.9f), 1.8f);
            shopEntry = rt.gameObject.AddComponent<Button>();
            shopEntry.targetGraphic = bg;
            shopEntry.onClick.AddListener(() =>
            {
                Sound.Play("ui");
                ShowShop();
            });
            UiHoverFx.Attach(rt.gameObject);
            RefreshShopEntry();
        }

        public void RefreshShopEntry()
        {
            if (shopEntryLabel != null)
                shopEntryLabel.text = Account.IsLoggedIn
                    ? "月相 " + ShopAccount.Points + " · 商城"
                    : "星灯商城";
        }

        void ShowShop()
        {
            if (!Account.IsLoggedIn) { ShowToast("请先登录账号，再打开星灯商城"); return; }
            if (shopPanel != null)
            {
                shopPanel.Open();
                return;
            }
            shopPanel = ShopPanel.Open(transform, OnShopChanged, () => { shopPanel = null; RefreshShopEntry(); });
        }

        // ---------------------------------------------------------- 星轨补给站（本地演示广告）

        void BuildRewardAdEntry(RectTransform root)
        {
            var rt = UiKit.Rect(root, "RewardAdEntry");
            UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -154f), new Vector2(310f, 56f));
            var bg = UiKit.Image(rt, new Color(0.23f, 0.12f, 0.25f, 0.95f));
            bg.raycastTarget = true;
            FrameAdEntry(rt, new Color(1f, 0.72f, 0.68f, 0.72f));
            var icon = UiKit.Rect(rt, "PlayIcon");
            UiKit.Place(icon, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 0f), new Vector2(38f, 38f));
            var it = UiKit.Label(icon, "▶", 23, new Color(1f, 0.87f, 0.53f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(it, new Color(0.2f, 0.05f, 0.04f, 0.9f), 1.5f);
            var lr = UiKit.Rect(rt, "Label");
            UiKit.Stretch(lr, 52f, 0f, 8f, 0f);
            rewardAdEntryLabel = UiKit.Label(lr, "星轨补给站 · 0/3", 20, new Color(1f, 0.91f, 0.82f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(rewardAdEntryLabel, new Color(0.10f, 0.03f, 0.10f, 0.9f), 1.8f);
            var entry = rt.gameObject.AddComponent<Button>();
            entry.targetGraphic = bg;
            entry.onClick.AddListener(delegate { Sound.Play("ui"); ShowRewardAdStation(); });
            UiHoverFx.Attach(rt.gameObject);
            RefreshRewardAdEntry();
        }

        static void FrameAdEntry(RectTransform rt, Color c)
        {
            var er = UiKit.Rect(rt, "Edge"); UiKit.Stretch(er);
            var ei = er.gameObject.AddComponent<Image>();
            ei.sprite = UiSkins.RoundedOutline; ei.type = Image.Type.Sliced; ei.color = c; ei.raycastTarget = false;
        }

        public void RefreshRewardAdEntry()
        {
            if (rewardAdEntryLabel == null) return;
            rewardAdEntryLabel.text = Account.IsLoggedIn
                ? "星轨补给站 · " + RewardAdAccount.ClaimedToday + "/3"
                : "星轨补给站 · 请先登录";
        }

        public void ShowRewardAdStation()
        {
            if (rewardAdStation != null)
            {
                rewardAdStation.Open();
                return;
            }
            rewardAdStation = RewardAdStation.Open(transform, RefreshRewardAdEntry, RefreshRewardAdEntry);
        }

        public RewardAdStation RewardStationForTest { get { return rewardAdStation; } }
        public string RewardAdEntryLabelForTest { get { return rewardAdEntryLabel != null ? rewardAdEntryLabel.text : ""; } }
        public ShopPanel ActiveShopForTest { get { return shopPanel; } }
        public void ShowShopForTest() { ShowShop(); }

        void OnShopChanged()
        {
            RefreshShopEntry();
            if (tab == Tab.Characters || tab == Tab.Levels) ApplyTab(tab);
        }

        void BuildFooter(RectTransform root)
        {
            // 页脚整体下移并压缩，给内容区让出空间
            var line = UiKit.Rect(root, "FooterLine");
            UiKit.Place(line, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 68f), new Vector2(1500f, 2f));
            UiKit.Image(line, new Color(0.3f, 0.4f, 0.6f, 0.4f));

            var hint = UiKit.Rect(root, "Hint");
            UiKit.Place(hint, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1500f, 24f));
            UiKit.Label(hint, KeyBindings.PrimaryName(GameAction.MoveLeft) + " / " + KeyBindings.PrimaryName(GameAction.MoveRight) +
                               " 选择     Tab 切换页签     Enter 开始     ESC 退出     F11 UniTask 任务", 18, UiKit.TextDim);

            var keys = UiKit.Rect(root, "Keys");
            UiKit.Place(keys, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1600f, 22f));
            UiKit.Label(keys, "游戏中：" + KeyBindings.PrimaryName(GameAction.MoveLeft) + " / " + KeyBindings.PrimaryName(GameAction.MoveRight) +
                               " 移动　" + KeyBindings.PrimaryName(GameAction.Jump) + " 跳跃　" +
                               KeyBindings.PrimaryName(GameAction.Dash) + " 冲刺　" +
                               KeyBindings.PrimaryName(GameAction.Crouch) + " 蹲伏　" +
                               KeyBindings.PrimaryName(GameAction.Slide) + " 滑铲　" +
                               KeyBindings.PrimaryName(GameAction.Signature) + " 招牌动作　贴墙跳　踩头击杀", 15,
                new Color(0.50f, 0.57f, 0.70f));
        }

        // ============================================================ 页签切换

        /// <summary>开发者模式修改进度后，刷新当前页签。</summary>
        public void RefreshAfterProgressChange()
        {
            selLevel = Mathf.Clamp(selLevel, 0, LevelCatalog.LevelCount - 1);
            ApplyTab(tab);
        }

        /// <summary>供验证脚本切换页签用。</summary>
        public void AuditSwitchTab(string tabName)
        {
            Tab t;
            switch (tabName)
            {
                case "Levels": t = Tab.Levels; break;
                case "Characters": t = Tab.Characters; break;
                case "Lan": t = Tab.Lan; break;
                case "Settings": t = Tab.Settings; break;
                case "Codex": t = Tab.Codex; break;
                case "Credits": t = Tab.Credits; break;
                default: t = Tab.Levels; break;
            }
            ApplyTab(t);
        }

        void ApplyTab(Tab newTab)
        {
            tab = newTab;
            ConfigureToastForTab(newTab);

            // 切页签时收起按键面板与改键状态
            capturing = false;
            keysOpen = false;
            keysPanel = null;
            keySlotTexts = null;

            foreach (var go in spawned) if (go != null) Destroy(go);
            spawned.Clear();

            HighlightTab(tabLevels, tab == Tab.Levels);
            HighlightTab(tabChars, tab == Tab.Characters);
            HighlightTab(tabLan, tab == Tab.Lan);
            HighlightTab(tabSettings, tab == Tab.Settings);
            HighlightTab(tabCodex, tab == Tab.Codex);
            HighlightTab(tabCredits, tab == Tab.Credits);

            switch (tab)
            {
                case Tab.Levels: BuildLevelPage(); break;
                case Tab.Characters: BuildCharPage(); break;
                case Tab.Lan: BuildLanPage(); break;
                case Tab.Settings: BuildSettingsPage(); break;
            case Tab.Codex: BuildCodexPage(); break;
            case Tab.Credits: BuildCreditsPage(); break;
            }
            RefreshShopEntry();
            // PrimeTween：仅切页时对内容层做 0.16 秒快速淡入，不改布局坐标，不使用夸张位移/回弹。
            if (contentRoot != null)
            {
                if (menuRevealGroup == null) menuRevealGroup = contentRoot.GetComponent<CanvasGroup>();
                if (menuRevealGroup == null) menuRevealGroup = contentRoot.gameObject.AddComponent<CanvasGroup>();
                menuRevealTween.Stop();
                menuRevealTween = UiPolish.RevealPage(menuRevealGroup, 0.16f);
            }
        }

        /// <summary>自动化测试用：按页签切换。</summary>
        public void ApplyTabForTest(Tab t) { ApplyTab(t); }

        /// <summary>
        /// 全局 Toast 的安全落位：普通页保持原居中位置；联机页移到主面板下方、页脚分隔线上方的留白带。
        /// 联机页原 toast 中心 y(top)=840、高44，与 P2 角色面板 y820..924 完全重叠；
        /// 现在联机页用更宽/稍小字号的单行提示带，y948..1008，位于面板底942与页脚线1010之间，不与任何控件相交。
        /// </summary>
        void ConfigureToastForTab(Tab t)
        {
            if (toastRect == null || toastText == null) return;
            if (t == Tab.Lan)
            {
                toastRect.anchoredPosition = new Vector2(0f, -438f);
                toastRect.sizeDelta = new Vector2(1160f, 60f);
                toastText.fontSize = 24;
            }
            else if (t == Tab.Levels)
            {
                // 关卡页："需要先通关上一关" 原 Toast y818..862 会盖住开始按钮 y830..892。
                // 移到「无尽跑酷」按钮底970与页脚分隔线顶1010之间的留白带：y973..1007，单行24号字高约26。
                toastRect.anchoredPosition = new Vector2(0f, -450f);
                toastRect.sizeDelta = new Vector2(1100f, 34f);
                toastText.fontSize = 24;
            }
            else
            {
                toastRect.anchoredPosition = new Vector2(0f, -300f);
                toastRect.sizeDelta = new Vector2(760f, 44f);
                toastText.fontSize = 26;
            }
        }

        void HighlightTab(Button b, bool on)
        {
            if (b == null) return;
            var img = b.GetComponent<Image>();
            if (img != null) img.color = on ? UiKit.Blue : UiKit.Panel;
            var txt = b.GetComponentInChildren<Text>();
            if (txt != null)
            {
                txt.color = on ? UiKit.TextMain : UiKit.TextDim;
                txt.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
            }

            // 选中/点击：流光光带、滑动光点、扩散光环和光屑由 TabFeedback 统一驱动
            var fb = b.GetComponent<TabFeedback>();
            if (fb != null) fb.SetSelected(on);
        }

        GameObject Spawn(RectTransform rt)
        {
            spawned.Add(rt.gameObject);
            return rt.gameObject;
        }

        static void Edge(RectTransform parent, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = UiKit.Rect(parent, "Edge");
            UiKit.Place(rt, anchor, pivot, pos, size);
            UiKit.Image(rt, c).raycastTarget = false;
        }

        static void AddCardBorder(RectTransform rt, Color c, float th, float w, float h)
        {
            Edge(rt, c, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(w, th));
            Edge(rt, c, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(w, th));
            Edge(rt, c, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(th, h));
            Edge(rt, c, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(th, h));
        }

        // ---------------------------------------------------------- 关卡页

        void BuildLevelPage()
        {
            var levels = LevelCatalog.All();

            const float cardW = 270f;
            const float cardH = 330f;
            const float gap = 26f;
            const int perRow = 5;

            // ---- 用 GridLayoutGroup 自动排列（PPT 要求的自动布局组件）
            var row = UiKit.Rect(contentRoot, "LevelGrid");
            UiKit.Place(row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 40f),
                new Vector2(perRow * cardW + (perRow - 1) * gap, cardH));
            Spawn(row);

            var grid = row.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(cardW, cardH);
            grid.spacing = new Vector2(gap, gap);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.MiddleCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = 1;

            for (var i = 0; i < levels.Length; i++)
                BuildLevelCard(row, i, levels[i], 0f, cardW, cardH);

            // 底部信息条（用 HorizontalLayoutGroup 横排）
            var infoBar = UiKit.Rect(contentRoot, "InfoBar");
            UiKit.Place(infoBar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 186f), new Vector2(900f, 30f));
            Spawn(infoBar);

            var hlg = infoBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.padding = new RectOffset(10, 10, 0, 0);

            var ch = CharacterCatalog.SafeCurrent;
            AddInfoChip(infoBar, "当前角色", ch.displayName);
            AddInfoChip(infoBar, "能力", ch.AbilityText);
            AddInfoChip(infoBar, "已解锁", Account.UnlockedCharacters() + " / " + CharacterCatalog.All().Length);

            // 开始按钮（放在信息条与页脚之间，不与页脚重叠）
            var btnRt = UiKit.Rect(contentRoot, "StartBtn");
            UiKit.Place(btnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(400f, 62f));
            Spawn(btnRt);

            var open = LevelCatalog.Unlocked(selLevel);
            var b = UiKit.Button(btnRt, open ? "开 始 游 戏" : "尚 未 解 锁", 26,
                open ? UiKit.Green : new Color(0.28f, 0.30f, 0.36f),
                open ? new Color(0.05f, 0.12f, 0.07f) : UiKit.TextDim);

            b.onClick.AddListener(() =>
            {
                if (LevelCatalog.Unlocked(selLevel)) Launch(selLevel);
                else ShowToast("需要先通关上一关");
            });

            UiHoverFx.Attach(btnRt.gameObject);

            // ---- 无尽跑酷入口：自动奔跑、生命归零才结束、光屑/光点计分、全服榜（同一 PayServer 的所有玩家）
            var endlessRt = UiKit.Rect(contentRoot, "EndlessBtn");
            UiKit.Place(endlessRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(540f, 46f));
            Spawn(endlessRt);
            var eb = UiKit.Button(endlessRt, "∞  星轨疾行 · 无尽跑酷", 23, new Color(0.17f, 0.44f, 0.56f, 1f), new Color(0.94f, 1f, 1f, 1f));
            eb.onClick.AddListener(LaunchEndless);
            UiHoverFx.Attach(endlessRt.gameObject);
        }

        /// <summary>信息条上的一个小标签（自动布局驱动尺寸）。</summary>
        void AddInfoChip(RectTransform parent, string label, string value)
        {
            var go = new GameObject("Chip");
            go.transform.SetParent(parent, false);

            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(160f, 28f);

            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = 160f;
            le.preferredHeight = 28f;

            var img = go.AddComponent<Image>();
            img.sprite = UiSkins.RoundedPanel;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.08f, 0.11f, 0.19f, 0.8f);
            img.raycastTarget = false;

            var txtRt = UiKit.Rect(rt, "T");
            UiKit.Stretch(txtRt, 6, 2, 6, 2);
            var t = UiKit.Label(txtRt, label + "  " + value, 15, new Color(0.78f, 0.86f, 0.98f),
                TextAnchor.MiddleCenter);

            // 按文字实际宽度自适应
            var le2 = rt.gameObject.GetComponent<LayoutElement>();
            if (le2 != null) le2.preferredWidth = Mathf.Max(120f, t.preferredWidth + 24f);
        }

        void BuildLevelCard(RectTransform row, int idx, LevelDef def, float x, float w, float h)
        {
            var open = LevelCatalog.Unlocked(idx);
            var sel = selLevel == idx;

            var rt = UiKit.Rect(row, "Card" + idx);
            // GridLayoutGroup 会自动控制位置与尺寸，这里只设 pivot
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);

            // 每关一套识别色：底色、描边、徽章、提示与星点都跟着关卡主题走
            var accent = LevelVisuals.Accent(idx);
            var soft = LevelVisuals.AccentSoft(idx);
            var tone = open ? accent : new Color(accent.r * 0.40f, accent.g * 0.40f, accent.b * 0.40f, 0.55f);
            var bgColor = open ? LevelVisuals.PanelBg(idx) : UiKit.PanelLo;
            if (open) bgColor.a = 0.97f;
            var bg = UiKit.Image(rt, bgColor);
            AddCardBorder(rt, open ? new Color(accent.r, accent.g, accent.b, 0.55f) : new Color(0.30f, 0.42f, 0.62f, 0.55f), 2f, w, h);

            // 选中态只用「金色装饰框 + 更亮底色」区分，不改变卡片结构
            if (sel)
            {
                var selTint = UiKit.Rect(rt, "SelTint");
                UiKit.Stretch(selTint);
                var stImg = selTint.gameObject.AddComponent<Image>();
                stImg.sprite = UiSkins.RoundedSolid;
                stImg.type = Image.Type.Sliced;
                stImg.color = new Color(accent.r * 0.32f, accent.g * 0.32f, accent.b * 0.32f, 0.55f);
                stImg.raycastTarget = false;

                UiDeco.AddCardFrame(rt, new Color(accent.r, accent.g, accent.b, 0.95f));
            }

            // 悬停高亮层（事件接口驱动透明度）
            var glowRt = UiKit.Rect(rt, "HoverGlow");
            UiKit.Stretch(glowRt);
            var glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = UiSkins.RoundedGlow;
            glowImg.type = Image.Type.Sliced;
            glowImg.color = new Color(accent.r, accent.g, accent.b, 0f);
            glowImg.raycastTarget = false;

            // 编号徽章：圆环按关卡主题着色
            var badge = UiKit.Rect(rt, "Badge");
            UiKit.Place(badge, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -14f), new Vector2(46f, 46f));

            var ringSp = Art.Get("UiDeco/deco_badge_ring");
            var badgeImg = badge.gameObject.AddComponent<Image>();
            if (ringSp != null)
            {
                badgeImg.sprite = ringSp;
                badgeImg.color = new Color(accent.r, accent.g, accent.b, open ? 0.9f : 0.45f);
            }
            else
            {
                badgeImg.sprite = UiSkins.CircleSolid;
                badgeImg.color = new Color(0.18f, 0.28f, 0.46f, 0.95f);
            }
            badgeImg.raycastTarget = false;

            var bt = UiKit.Rect(badge, "N");
            UiKit.Stretch(bt);
            UiKit.Label(bt, (idx + 1).ToString(), 20, open ? soft : UiKit.TextDim, TextAnchor.MiddleCenter, FontStyle.Bold);

            // 右上角主题小签（四字）：一眼区分五关风景
            var moodRt = UiKit.Rect(rt, "Mood");
            UiKit.Place(moodRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -18f), new Vector2(130f, 24f));
            UiKit.Label(moodRt, LevelVisuals.MoodBadge(idx), 14, open ? soft : new Color(0.45f, 0.48f, 0.56f), TextAnchor.MiddleRight, FontStyle.Bold);

            var titleRt = UiKit.Rect(rt, "Title");
            UiKit.Place(titleRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(w - 20f, 30f));
            UiKit.Label(titleRt, def.displayName, 23, open ? soft : UiKit.TextMain, TextAnchor.MiddleCenter, FontStyle.Bold);

            // 副标题：上移到标题正下方，只保留一行高度
            var subRt = UiKit.Rect(rt, "Sub");
            UiKit.Place(subRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(w - 20f, 22f));
            var st = UiKit.Label(subRt, def.subtitle, 13, UiKit.TextDim);
            st.horizontalOverflow = HorizontalWrapMode.Wrap;

            // 立绘：放在卡片中段（副标题下方、机制提示上方）
            var hero = Art.Get(CharacterCatalog.SafeCurrent.SpritePrefix + "idle_0");
            if (hero != null)
            {
                var pv = UiKit.Rect(rt, "Preview");
                UiKit.Place(pv, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(80f, 96f));
                UiKit.SpriteImage(pv, hero);
            }

            // 机制提示：放在立绘下方，与评级之间
            var hintRt = UiKit.Rect(rt, "Hint");
            UiKit.Place(hintRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(w - 20f, 34f));
            var ht = UiKit.Label(hintRt, def.hint, 12, open ? accent : UiKit.Gold);
            ht.horizontalOverflow = HorizontalWrapMode.Wrap;

            var g = LevelCatalog.Grade(idx);
            var gStr = g == 3 ? "S" : (g == 2 ? "A" : (g == 1 ? "B" : "—"));
            var gColor = g == 3 ? UiKit.Gold : (g == 2 ? UiKit.Green : UiKit.Blue);

            var grRt = UiKit.Rect(rt, "Grade");
            UiKit.Place(grRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(w - 16f, 28f));
            UiKit.Label(grRt, "评级 " + gStr, 22, gColor, TextAnchor.MiddleCenter, FontStyle.Bold);

            var best = LevelCatalog.BestTime(idx);
            var timeRt = UiKit.Rect(rt, "Best");
            UiKit.Place(timeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(w - 16f, 20f));
            UiKit.Label(timeRt, best > 0 ? "最佳 " + (best / 100f).ToString("0.00") + " 秒" : "尚无记录", 13,
                new Color(0.6f, 0.68f, 0.8f));

            // 卡片右下角点缀星芒（参考图每张卡片都有）
            UiDeco.AddCardSparkle(rt, new Color(tone.r, tone.g, tone.b, 0.55f));

            if (!open)
            {
                var mask = UiKit.Rect(rt, "Mask");
                UiKit.Stretch(mask);
                UiKit.Image(mask, new Color(0f, 0f, 0f, 0.6f)).raycastTarget = false;

                var lk = UiKit.Rect(rt, "Lock");
                UiKit.Place(lk, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(w - 24f, 30f));
                UiKit.Label(lk, "通关上一关解锁", 16, new Color(0.8f, 0.74f, 0.6f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var i2 = idx;
            btn.onClick.AddListener(() =>
            {
                if (LevelCatalog.Unlocked(i2)) { selLevel = i2; ApplyTab(Tab.Levels); Sound.Play("ui"); }
                else ShowToast("需要先通关上一关");
            });

            // GridLayoutGroup 需要的尺寸声明
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;

            // 悬停/按下反馈（UGUI 事件接口）
            UiHoverFx.Attach(rt.gameObject, glowImg, open);
        }

        // ---------------------------------------------------------- 角色页

        void BuildCharPage()
        {
            var chars = CharacterCatalog.All();

            const float cardW = 188f;
            const float cardH = 330f;
            const float gap = 12f;

            // ---- GridLayoutGroup 自动排列角色卡
            // 卡片放在内容区上半部，详情面板固定在下半部，互不重叠
            var row = UiKit.Rect(contentRoot, "CharGrid");
            UiKit.Place(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f),
                new Vector2(chars.Length * cardW + (chars.Length - 1) * gap, cardH));
            Spawn(row);

            var grid = row.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(cardW, cardH);
            grid.spacing = new Vector2(gap, gap);
            grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            grid.startAxis = GridLayoutGroup.Axis.Horizontal;
            grid.childAlignment = TextAnchor.MiddleCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedRowCount;
            grid.constraintCount = 1;

            for (var i = 0; i < chars.Length; i++)
                BuildCharCard(row, i, chars[i], 0f, cardW, cardH);

            var cur = CharacterCatalog.SafeCurrent;
            var dRt = UiKit.Rect(contentRoot, "Detail");
            // 详情面板贴内容区底部，与卡片区完全分开
            UiKit.Place(dRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(900f, 136f));
            Spawn(dRt);

            // 圆角面板 + 描边
            var dbg = UiKit.Image(dRt, UiKit.Panel);
            dbg.raycastTarget = false;
            var dStroke = UiKit.Rect(dRt, "Stroke");
            UiKit.Stretch(dStroke);
            var dsImg = dStroke.gameObject.AddComponent<Image>();
            dsImg.sprite = UiSkins.RoundedOutline;
            dsImg.type = Image.Type.Sliced;
            dsImg.color = new Color(0.38f, 0.58f, 0.92f, 0.45f);
            dsImg.raycastTarget = false;

            // ---- 用 VerticalLayoutGroup 竖排文字信息
            var infoCol = UiKit.Rect(dRt, "InfoCol");
            UiKit.Place(infoCol, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -14f), new Vector2(800f, 112f));

            var vlg = infoCol.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            AddInfoRow(infoCol, "名字", cur.displayName + "　·　" + cur.title, 26, UiKit.TextMain, FontStyle.Bold, 34f);
            var sigName = cur.id == "ashan" ? "追风旋身" : (cur.id == "axiang" ? "云端礼步" : (cur.id == "aying" ? "萤火守夜" : "提灯问好"));
            if (!string.IsNullOrEmpty(cur.signatureName)) sigName = cur.signatureName;
            var flavor = cur.description + "　招牌动作「" + sigName + "」";
            if (!string.IsNullOrEmpty(cur.heldPropName)) flavor += "　手持「" + cur.heldPropName + "」";
            AddInfoRow(infoCol, "", flavor, 17, UiKit.TextDim, FontStyle.Normal, 26f);
            AddInfoRow(infoCol, "", "能力：" + cur.AbilityText, 19, UiKit.Gold, FontStyle.Bold, 28f);
            BuildEquippedTitleBadge();
        }

        /// <summary>
        /// 角色页右侧的独立称号徽章。旧版只把称号混在底部灰色小字里几乎看不见；
        /// 这里用金色标题牌明确显示“我的称号”，未佩戴时也指明去商城小物杂货选择。
        /// </summary>
        static RectTransform TitleBadgeBox(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));
            return rt;
        }

        void BuildEquippedTitleBadge()
        {
            string equipped = ShopAccount.EquippedTitle;
            var rt = UiKit.Rect(contentRoot, "EquippedTitleBadge");
            UiKit.Place(rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-52f, 8f), new Vector2(340f, 112f));
            Spawn(rt);
            var bg = UiKit.Image(rt, new Color(0.095f, 0.085f, 0.175f, 0.97f), UiSkins.RoundedPanel);
            bg.raycastTarget = false;
            var stroke = UiKit.Rect(rt, "Stroke");
            UiKit.Stretch(stroke);
            var si = stroke.gameObject.AddComponent<Image>();
            si.sprite = UiSkins.RoundedOutline;
            si.type = Image.Type.Sliced;
            si.color = string.IsNullOrEmpty(equipped) ? new Color(0.55f, 0.58f, 0.76f, 0.48f) : new Color(1f, 0.82f, 0.47f, 0.82f);
            si.raycastTarget = false;
            UiKit.Label(TitleBadgeBox(rt, "Caption", 0f, 10f, 340f, 24f), "我 的 称 号   /   T I T L E", 15,
                new Color(0.74f, 0.77f, 0.94f, 0.9f), TextAnchor.MiddleCenter, FontStyle.Bold);
            string main = string.IsNullOrEmpty(equipped) ? "尚未佩戴称号" : "✦  " + equipped + "  ✦";
            var title = UiKit.Label(TitleBadgeBox(rt, "EquippedTitleName", 0f, 37f, 340f, 42f), main, string.IsNullOrEmpty(equipped) ? 25 : 29,
                string.IsNullOrEmpty(equipped) ? UiKit.TextDim : new Color(1f, 0.86f, 0.52f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(title, new Color(0.16f, 0.08f, 0.02f, 0.9f), 2f);
            UiKit.Label(TitleBadgeBox(rt, "Hint", 0f, 82f, 340f, 22f), string.IsNullOrEmpty(equipped) ? "星灯商城 → 小物杂货 · 选择佩戴" : "已佩戴 · 星灯商城 → 小物杂货可切换",
                14, new Color(0.69f, 0.76f, 0.9f, 0.9f), TextAnchor.MiddleCenter);
        }

        /// <summary>竖排信息行（VerticalLayoutGroup 驱动尺寸）。</summary>
        void AddInfoRow(RectTransform parent, string label, string value, int size, Color color,
            FontStyle style, float height)
        {
            var go = new GameObject("Row");
            go.transform.SetParent(parent, false);

            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, height);

            var le = go.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleWidth = 1f;

            var text = string.IsNullOrEmpty(label) ? value : (label + "　" + value);
            UiKit.Label(rt, text, size, color, TextAnchor.MiddleLeft, style);
        }

        void BuildCharCard(RectTransform row, int idx, CharacterDef def, float x, float w, float h)
        {
            var unlocked = CharacterCatalog.IsUnlocked(idx);
            var on = CharacterCatalog.CurrentIndex == idx && unlocked;

            var rt = UiKit.Rect(row, "CC" + idx);
            // GridLayoutGroup 自动定位
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);

            // 所有角色卡外观统一，选中态只叠加装饰框
            var bg = UiKit.Image(rt, !unlocked ? UiKit.PanelLo : UiKit.Panel);
            AddCardBorder(rt, new Color(0.30f, 0.42f, 0.62f, 0.85f), 2f, w, h);

            if (on)
            {
                var selTint = UiKit.Rect(rt, "SelTint");
                UiKit.Stretch(selTint);
                var stImg = selTint.gameObject.AddComponent<Image>();
                stImg.sprite = UiSkins.RoundedSolid;
                stImg.type = Image.Type.Sliced;
                stImg.color = new Color(0.16f, 0.24f, 0.42f, 0.55f);
                stImg.raycastTarget = false;

                UiDeco.AddCardFrame(rt, new Color(1f, 0.85f, 0.42f, 0.95f));
            }

            // 悬停高亮层
            var hoverRt = UiKit.Rect(rt, "HoverGlow");
            UiKit.Stretch(hoverRt);
            var hoverImg = hoverRt.gameObject.AddComponent<Image>();
            hoverImg.sprite = UiSkins.RoundedGlow;
            hoverImg.type = Image.Type.Sliced;
            hoverImg.color = new Color(1f, 0.9f, 0.5f, 0f);
            hoverImg.raycastTarget = false;

            // 光晕
            var glow = UiKit.Rect(rt, "Glow");
            UiKit.Place(glow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(w - 60f, 140f));
            // 角色卡底色跟随角色灯光色（与局内灯光同一来源）：阿跃蓝、阿闪红、阿翔绿、阿萤暖黄。
            var gc = def.lampLight;
            UiKit.Image(glow, new Color(gc.r / 255f, gc.g / 255f, gc.b / 255f, unlocked ? 0.10f : 0.02f)).raycastTarget = false;

            // 立绘（未解锁则压暗）
            var sp = Art.Get(def.SpritePrefix + "idle_0");
            if (sp != null)
            {
                var pv = UiKit.Rect(rt, "PV");
                UiKit.Place(pv, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(100f, 135f));
                var img = UiKit.SpriteImage(pv, sp);
                if (!unlocked) img.color = new Color(0.22f, 0.22f, 0.28f, 1f);
            }

            var nRt = UiKit.Rect(rt, "N");
            UiKit.Place(nRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(w - 16f, 28f));
            UiKit.Label(nRt, def.displayName, 22, unlocked ? UiKit.TextMain : new Color(0.5f, 0.5f, 0.56f),
                TextAnchor.MiddleCenter, FontStyle.Bold);

            var tRt = UiKit.Rect(rt, "T");
            UiKit.Place(tRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -198f), new Vector2(w - 16f, 22f));
            UiKit.Label(tRt, def.title, 15, unlocked ? UiKit.Gold : new Color(0.4f, 0.4f, 0.45f));

            if (unlocked)
            {
                var aRt = UiKit.Rect(rt, "A");
                UiKit.Place(aRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(w - 20f, 42f));
                var at = UiKit.Label(aRt, def.AbilityText, 14, UiKit.TextDim);
                at.horizontalOverflow = HorizontalWrapMode.Wrap;
            }
            else
            {
                // 锁提示
                var lk = UiKit.Rect(rt, "Lock");
                UiKit.Place(lk, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(w - 20f, 50f));
                var lt = UiKit.Label(lk, "🔒 " + CharacterCatalog.UnlockHint(idx), 14,
                    new Color(0.72f, 0.66f, 0.52f), TextAnchor.MiddleCenter, FontStyle.Bold);
                lt.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            if (on)
            {
                var bd = UiKit.Rect(rt, "Using");
                UiKit.Place(bd, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(72f, 24f));
                UiKit.Image(bd, UiKit.Gold);
                var bt = UiKit.Rect(bd, "x");
                UiKit.Stretch(bt);
                UiKit.Label(bt, "使用中", 13, new Color(0.1f, 0.1f, 0.12f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            var i2 = idx;
            btn.onClick.AddListener(() =>
            {
                if (!CharacterCatalog.IsUnlocked(i2))
                {
                    ShowToast(CharacterCatalog.UnlockHint(i2));
                    return;
                }
                CharacterCatalog.CurrentIndex = i2;
                ApplyTab(Tab.Characters);
                Sound.Play("ui");
            });

            // 卡片右下角点缀星芒
            UiDeco.AddCardSparkle(rt, new Color(1f, 0.87f, 0.5f, 0.55f));

            // GridLayoutGroup 尺寸声明
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;

            // 悬停/按下反馈
            UiHoverFx.Attach(rt.gameObject, hoverImg, unlocked);
        }

        // ---------------------------------------------------------- 局域网联机

        void BuildLanPage()
        {
            var box = UiKit.Rect(contentRoot, "LanBox");
            // 高度 620：原来 560 时「状态」行（自顶 318~346）与「等待队友加入」按钮（自底 182~244）重叠，
            // 加高 60 后两者之间留出 30px 间距；上下仍不压页签栏和底部操作提示。
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(900f, 620f));
            Spawn(box);
            UiKit.Image(box, UiKit.Panel);

            var t1 = UiKit.Rect(box, "Title");
            UiKit.Place(t1, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(600f, 40f));
            UiKit.Label(t1, "双 人 联 机", 32, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);

            var sub = UiKit.Rect(box, "Sub");
            UiKit.Place(sub, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(820f, 26f));
            UiKit.Label(sub, "局域网直连 · 无需注册账号 · 一人创建 4 位房间号，另一人输入房间号加入（同一 Wi-Fi/网段）", 17, UiKit.TextDim);

            var net = LanNetwork.Instance;

            // 显示全部可用 IP（可能有多个网卡，让用户挑对的那个）
            string ip;
            if (net != null)
            {
                var all = net.AllLocalIPs();
                ip = all.Length > 0 ? string.Join("  或  ", all) : net.LocalIP();
            }
            else
            {
                var tmp = new GameObject("LanProbe").AddComponent<LanNetwork>();
                var all = tmp.AllLocalIPs();
                ip = all.Length > 0 ? string.Join("  或  ", all) : tmp.LocalIP();
                Destroy(tmp.gameObject);
            }

            var ipLabel = UiKit.Rect(box, "RoomCodeLabel");
            UiKit.Place(ipLabel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -108f), new Vector2(820f, 32f));
            lanRoomText = UiKit.Label(ipLabel, "房间号：点「创建房间」生成 4 位数字", 24, UiKit.Cyan, TextAnchor.MiddleCenter, FontStyle.Bold);
            lanRoomText.name = "RoomCodeText";

            // 提示行
            var ipHint = UiKit.Rect(box, "IpHint");
            // 原 -136 与上一行房间号文字底 140 重叠4px；下移12px 后留出8px 行距，且距主机/加入按钮仍有12px。
            UiKit.Place(ipHint, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -148f), new Vector2(820f, 24f));
            UiKit.Label(ipHint, "房间号无需输入 IP/域名，自动在同一局域网发现房主；连不上请放行 UDP 47778 + TCP 47777（包内一键脚本）", 15,
                new Color(0.6f, 0.68f, 0.82f));

            // 主机
            var hostRt = UiKit.Rect(box, "HostBtn");
            UiKit.Place(hostRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -184f), new Vector2(366f, 58f));
            var hostBtn = UiKit.Button(hostRt, "创建房间（生成房间号）", 21, UiKit.Green, new Color(0.05f, 0.12f, 0.07f));
            hostBtn.onClick.AddListener(() =>
            {
                EnsureNetwork();
                LanNetwork.Instance.StartHostWithCode(LanNetwork.GenerateRoomCode());
                RefreshLanStatus();
                ShowToast("房间已创建：4 位房间号 " + LanNetwork.Instance.RoomCode + "，告诉同一局域网的队友输入加入");
            });

            // 加入
            var joinRt = UiKit.Rect(box, "JoinBtn");
            UiKit.Place(joinRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -184f), new Vector2(366f, 58f));
            var joinBtn = UiKit.Button(joinRt, "加入房间", 21, UiKit.Blue, Color.white);
            joinBtn.onClick.AddListener(() =>
            {
                var code2 = lanIpField != null ? lanIpField.text.Trim() : "";
                if (!LanNetwork.IsFourDigitCode(code2)) { ShowToast("请输入房主告诉你的 4 位数字房间号（1000~9999）"); return; }
                EnsureNetwork();
                LanNetwork.Instance.JoinByRoomCode(code2);
                RefreshLanStatus();
            });

            // 输入框：填房主给的 4 位房间号
            var inputRt = UiKit.Rect(box, "IpInput");
            UiKit.Place(inputRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -262f), new Vector2(720f, 52f));
            var inBg = UiKit.Image(inputRt, new Color(0.06f, 0.08f, 0.14f, 1f));

            var textRt = UiKit.Rect(inputRt, "Text");
            UiKit.Stretch(textRt, 16, 6, 16, 6);
            var txt = UiKit.Label(textRt, "", 20, UiKit.TextMain, TextAnchor.MiddleLeft);

            var phRt = UiKit.Rect(inputRt, "Placeholder");
            UiKit.Stretch(phRt, 16, 6, 16, 6);
            var ph = UiKit.Label(phRt, "输入 4 位房间号，例如 5832", 20,
                new Color(0.5f, 0.56f, 0.68f), TextAnchor.MiddleLeft);
            ph.fontStyle = FontStyle.Italic;

            lanIpField = inputRt.gameObject.AddComponent<InputField>();
            lanIpField.textComponent = txt;
            lanIpField.placeholder = ph;
            lanIpField.targetGraphic = inBg;
            lanIpField.characterLimit = 4;
            lanIpField.characterValidation = InputField.CharacterValidation.Integer;

            // 状态：联机诊断会有两行文字（实测失败说明高度44）。原28高会超出到输入框底636和下方按钮顶698；
            // 扩为820×50并下移2：y642..692，上距输入框6、下距「等待队友」按钮6，一行/两行都完整容纳。
            var stRt = UiKit.Rect(box, "Status");
            UiKit.Place(stRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -320f), new Vector2(820f, 50f));
            lanStatusText = UiKit.Label(stRt, "状态：未连接", 19, UiKit.TextDim, TextAnchor.MiddleCenter);

            // ---- 玩家 2 角色面板：左中右三段布局，互不重叠
            var p2 = UiKit.Rect(box, "P2Panel");
            UiKit.Place(p2, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(860f, 104f));
            lanP2Panel = p2.gameObject;
            UiKit.Image(p2, new Color(0.08f, 0.10f, 0.18f, 0.9f));

            // 左段：标题在面板顶部一行
            var p2l = UiKit.Rect(p2, "L");
            UiKit.Place(p2l, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -10f), new Vector2(180f, 24f));
            UiKit.Label(p2l, "玩家 2 角色", 18, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

            lanP2CharIndex = CharacterCatalog.Player2Index;

            // 左段：立绘在标题下方，不与标题重叠
            var prevRt = UiKit.Rect(p2, "P");
            UiKit.Place(prevRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(26f, 8f), new Vector2(46f, 52f));

            var prevImg = prevRt.gameObject.AddComponent<RawImage>();
            lanP2Preview = prevImg;
            RefreshP2Preview();

            // 中段：切换按钮
            var leftRt = UiKit.Rect(p2, "Left");
            // 原 x=200 的按钮与标题文字矩形（x22..202）有2px交界；整组右移8px，标题与按钮净空6px，按钮组与名字仍净空18px。
            UiKit.Place(leftRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(208f, 0f), new Vector2(52f, 44f));
            var lb = UiKit.Button(leftRt, "<", 24, UiKit.PanelHi, UiKit.TextMain);
            lb.onClick.AddListener(() => CycleP2(-1));

            var rightRt = UiKit.Rect(p2, "Right");
            UiKit.Place(rightRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(270f, 0f), new Vector2(52f, 44f));
            var rb = UiKit.Button(rightRt, ">", 24, UiKit.PanelHi, UiKit.TextMain);
            rb.onClick.AddListener(() => CycleP2(1));

            // 右段：名字与能力
            var nameRt = UiKit.Rect(p2, "Name");
            UiKit.Place(nameRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(340f, 16f), new Vector2(500f, 28f));
            lanP2CharText = UiKit.Label(nameRt, "", 21, UiKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);

            var hintRt = UiKit.Rect(p2, "Hint");
            UiKit.Place(hintRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(340f, -16f), new Vector2(500f, 24f));
            var hintText = UiKit.Label(hintRt, "", 16, UiKit.TextDim, TextAnchor.MiddleLeft);
            hintText.name = "P2Hint";
            lanP2HintText = hintText;

            UpdateP2Display();

            // ---- 联机开始按钮（联机成功后才可点）
            var startRt = UiKit.Rect(box, "LanStartBtn");
            UiKit.Place(startRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 182f), new Vector2(420f, 62f));

            lanStartBtn = UiKit.Button(startRt, "等 待 队 友 加 入", 24,
                new Color(0.28f, 0.30f, 0.36f), UiKit.TextDim);
            lanStartBtn.onClick.AddListener(() =>
            {
                var net = LanNetwork.Instance;
                if (net == null || !net.IsConnected)
                {
                    ShowToast("还没连上队友，无法开始");
                    return;
                }

                if (net.HotVersionMismatch)
                {
                    ShowToast("双方热更新版本不一致（我 " + net.LocalHotVersion + " / 队友 " + (string.IsNullOrEmpty(net.RemoteHotVersion) ? "旧版" : net.RemoteHotVersion) + "），请都到热更新中心应用同一版本再开始");
                    return;
                }

                if (!net.IsMasterClient)
                {
                    ShowToast("只有房主可以开始游戏");
                    return;
                }

                StartLanGame();
            });

            // ---- 关卡选择器（联机模式也能选关，与单人一致的解锁规则）
            var lvPanel = UiKit.Rect(box, "LanLevelPanel");
            UiKit.Place(lvPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 128f), new Vector2(760f, 52f));

            // 左箭头
            var lvPrev = UiKit.Rect(lvPanel, "Prev");
            UiKit.Place(lvPrev, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(0f, 0f), new Vector2(56f, 46f));
            var lvPrevBtn = UiKit.Button(lvPrev, "<", 24, UiKit.PanelHi, UiKit.TextMain);
            lvPrevBtn.onClick.AddListener(() => CycleLanLevel(-1));

            // 关卡名
            var lvName = UiKit.Rect(lvPanel, "Name");
            UiKit.Place(lvName, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(600f, 40f));
            lanLevelText = UiKit.Label(lvName, "", 20, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);

            // 右箭头
            var lvNext = UiKit.Rect(lvPanel, "Next");
            UiKit.Place(lvNext, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(0f, 0f), new Vector2(56f, 46f));
            var lvNextBtn = UiKit.Button(lvNext, ">", 24, UiKit.PanelHi, UiKit.TextMain);
            lvNextBtn.onClick.AddListener(() => CycleLanLevel(1));

            RefreshLanLevelText();
        }

        Button lanStartBtn;
        Text lanLevelText;

        /// <summary>联机页切换关卡（只在已解锁的关卡间循环）。</summary>
        void CycleLanLevel(int dir)
        {
            var n = LevelCatalog.LevelCount;
            for (var step = 1; step <= n; step++)
            {
                var idx = (selLevel + dir * step + n * 4) % n;
                if (LevelCatalog.Unlocked(idx))
                {
                    selLevel = idx;
                    break;
                }
            }

            RefreshLanLevelText();
            Sound.Play("ui");
        }

        void RefreshLanLevelText()
        {
            if (lanLevelText == null) return;

            var idx = Mathf.Clamp(selLevel, 0, LevelCatalog.LevelCount - 1);
            var lv = LevelCatalog.All()[idx];
            var open = LevelCatalog.Unlocked(idx);

            if (open)
            {
                lanLevelText.text = (idx + 1) + " / " + LevelCatalog.LevelCount + "　" + lv.displayName;
                lanLevelText.color = UiKit.Gold;
            }
            else
            {
                lanLevelText.text = (idx + 1) + " / " + LevelCatalog.LevelCount + "　🔒 尚未解锁";
                lanLevelText.color = new Color(0.6f, 0.6f, 0.68f);
            }
        }

        /// <summary>房主开始双人游戏。</summary>
        void StartLanGame()
        {
            var net = LanNetwork.Instance;
            if (net == null) return;
            if (net.HotVersionMismatch)
            {
                ShowToast("双方热更新版本不一致，已阻止开局；请统一热更版本后再试");
                return;
            }

            // 通知客人进入同一关
            net.SendEvent("start:" + selLevel);

            CharacterCatalog.Player2Index = lanP2CharIndex;

            Sound.Play("goal");
            LaunchLan(selLevel);
        }

        RawImage lanP2Preview;

        /// <summary>刷新玩家 2 头像（RawImage 需要换 texture + uvRect）。</summary>
        void RefreshP2Preview()
        {
            if (lanP2Preview == null) return;

            var def = CharacterCatalog.All()[lanP2CharIndex];
            var sp = Art.Get(def.SpritePrefix + "idle_0");

            if (sp == null)
            {
                lanP2Preview.color = new Color(1f, 1f, 1f, 0.12f);
                return;
            }

            lanP2Preview.texture = sp.texture;

            var tr = sp.textureRect;
            var tw = sp.texture.width;
            var th = sp.texture.height;
            lanP2Preview.uvRect = new Rect(tr.x / tw, tr.y / th, tr.width / tw, tr.height / th);
            lanP2Preview.color = Color.white;
        }

        void EnsureNetwork()
        {
            if (LanNetwork.Instance != null) return;
            var go = new GameObject("LanNetwork");
            go.AddComponent<LanNetwork>();
        }

        void CycleP2(int dir)
        {
            var n = CharacterCatalog.All().Length;
            // 只在已解锁角色间循环
            for (var step = 1; step <= n; step++)
            {
                var idx = (lanP2CharIndex + dir * step + n * 4) % n;
                if (CharacterCatalog.IsUnlocked(idx))
                {
                    lanP2CharIndex = idx;
                    break;
                }
            }
            CharacterCatalog.Player2Index = lanP2CharIndex;
            var lan = LanNetwork.Instance;
            if (lan != null && lan.IsConnected)
            {
                if (lan.IsMasterClient) lan.SetGuestCharacterFromHost(lanP2CharIndex);
                else lan.RequestGuestCharacter(lanP2CharIndex);
            }
            UpdateP2Display();
            Sound.Play("ui");
        }

        void UpdateP2Display()
        {
            if (lanP2CharText == null) return;

            var def = CharacterCatalog.All()[lanP2CharIndex];
            lanP2CharText.text = def.displayName + "（" + def.title + "）";

            // 头像：改用 RawImage 刷新（原来查 Image 组件永远是 null，所以头像不换）
            RefreshP2Preview();

            // UiKit.Label 把 Text 直接加在 Hint 自身，并不存在子物体 "Hint/P2Hint"；旧查找永远为空，能力提示因此一直是空白。
            // 改为持有真正的 Text 引用，在角色名下方显示简短能力摘要，仍在原 500×24 提示行内。
            if (lanP2HintText != null) lanP2HintText.text = def.AbilityText;
        }

        void RefreshLanStatus()
        {
            if (lanStatusText == null) return;

            var net = LanNetwork.Instance;
            if (lanRoomText != null)
            {
                if (net != null && net.CurrentRole == LanNetwork.Role.Host && !string.IsNullOrEmpty(net.RoomCode))
                {
                    lanRoomText.text = "当前房间号：" + net.RoomCode + "　（同一局域网/热点输入加入）";
                    lanRoomText.color = UiKit.Cyan;
                }
                else if (net != null && net.IsConnected && !net.IsMasterClient)
                {
                    lanRoomText.text = "已加入房主房间 · 联机热更版本 " + net.LocalHotVersion + " 已同步核验";
                    lanRoomText.color = UiKit.Green;
                }
                else
                {
                    lanRoomText.text = "房间号：输入 4 位数字加入好友的房间";
                    lanRoomText.color = UiKit.TextDim;
                }
            }
            if (net == null)
            {
                lanStatusText.text = "状态：未连接";
                lanStatusText.color = UiKit.TextDim;
                RefreshLanStartBtn(null);
                return;
            }

            var extra = "";
            if (net.IsConnected)
            {
                extra = "　·　延迟 " + net.PingMs + "ms";
                if (net.IsMasterClient) extra += "　·　房主";
            }

            if (net.IsConnected && net.HotVersionMismatch)
            {
                // 联机画面必须一致：低版本玩家不能继续看到旧贴图混进同一房间
                lanStatusText.text = "热更版本不一致：我 " + net.LocalHotVersion + " / 队友 " + (string.IsNullOrEmpty(net.RemoteHotVersion) ? "旧版" : net.RemoteHotVersion) + "　请都到热更新中心应用同一版本";
                lanStatusText.color = new Color(1f, 0.62f, 0.54f, 1f);
            }
            else
            {
                lanStatusText.text = "状态：" + net.StatusMessage + extra + (net.IsConnected ? "　·　热更 " + net.LocalHotVersion + " 已同步" : "");
                lanStatusText.color = net.IsConnected ? UiKit.Green : UiKit.Gold;
            }

            RefreshLanStartBtn(net);
        }

        /// <summary>根据连接状态更新开始按钮。</summary>
        void RefreshLanStartBtn(LanNetwork net)
        {
            if (lanStartBtn == null) return;

            var img = lanStartBtn.GetComponent<Image>();
            var txt = lanStartBtn.GetComponentInChildren<Text>();

            var connected = net != null && net.IsConnected;
            var isHost = net != null && net.IsMasterClient;

        if (!connected)
        {
            if (txt != null) txt.text = "等 待 队 友 加 入";
            if (img != null) img.color = new Color(0.28f, 0.30f, 0.36f);
            if (txt != null) txt.color = UiKit.TextDim;
            lanStartBtn.interactable = false;
        }
        else if (net.HotVersionMismatch)
        {
            if (txt != null) txt.text = "热 更 版 本 不 一 致";
            if (img != null) img.color = new Color(0.48f, 0.20f, 0.22f);
            if (txt != null) txt.color = new Color(1f, 0.78f, 0.72f);
            lanStartBtn.interactable = false;
        }
        else if (!isHost)
            {
                if (txt != null) txt.text = "等 待 房 主 开 始";
                if (img != null) img.color = new Color(0.30f, 0.42f, 0.62f);
                if (txt != null) txt.color = UiKit.TextMain;
                lanStartBtn.interactable = false;
            }
            else
            {
                if (txt != null) txt.text = "开 始 双 人 游 戏";
                if (img != null) img.color = UiKit.Green;
                if (txt != null) txt.color = new Color(0.05f, 0.12f, 0.07f);
                lanStartBtn.interactable = true;
            }

            RefreshLanLevelText();
        }

        // ---------------------------------------------------------- 设置页

        void BuildSettingsPage()
        {
            // 内容区(Content)顶部只到导航栏下方 300px，可用高度 688。
            // 这里必须 <=688 且居中，否则面板顶部会盖住上面的页签栏（之前 700 高 + y=20 溢出 26px）。
            var box = UiKit.Rect(contentRoot, "SettingsBox");
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(780f, 680f));
            Spawn(box);
            UiKit.Image(box, UiKit.Panel);

            // 三路音量：Master / BGM / SFX（接到 AudioMixer 的暴露参数）
            var slider = AddMixerSlider(box, "主音量", -30f,
                SaveStore.GetGlobalFloat("LumenTrail.Volume", 0.8f), v => LumenAudio.SetMaster(v));
            var bgmSlider = AddMixerSlider(box, "背景音乐音量", -126f,
                SaveStore.GetGlobalFloat("LumenTrail.BgmVolume", 0.75f), v => LumenAudio.SetBgm(v));
            var sfxSlider = AddMixerSlider(box, "音效音量", -222f,
                SaveStore.GetGlobalFloat("LumenTrail.SfxVolume", 0.85f), v => LumenAudio.SetSfx(v));

            var t2 = UiKit.Rect(box, "FsLabel");
            UiKit.Place(t2, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -330f), new Vector2(300f, 32f));
            UiKit.Label(t2, "全屏显示", 24, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

            var tgRt = UiKit.Rect(box, "FsToggle");
            UiKit.Place(tgRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -330f), new Vector2(44f, 44f));
            var togBg = UiKit.Image(tgRt, new Color(0.18f, 0.22f, 0.32f, 1f));
            var toggle = tgRt.gameObject.AddComponent<Toggle>();

            var check = UiKit.Rect(tgRt, "Check");
            UiKit.Stretch(check, 6, 6, 6, 6);
            var checkImg = UiKit.Image(check, UiKit.Green);
            checkImg.raycastTarget = false;

            toggle.targetGraphic = togBg;
            toggle.graphic = checkImg;
            toggle.isOn = ScreenSettings.SavedFullscreen;
            toggle.onValueChanged.AddListener(v =>
            {
                ScreenSettings.SetFullscreen(v);
                ShowToast(v ? "已切换为全屏" : "已切换为窗口模式");
                Sound.Play("ui");
            });

            var svRt = UiKit.Rect(box, "Save");
            UiKit.Place(svRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-250f, 36f), new Vector2(220f, 54f));
            var svBtn = UiKit.Button(svRt, "保 存 设 置", 21, UiKit.Green, new Color(0.05f, 0.12f, 0.07f));
            svBtn.onClick.AddListener(() =>
            {
                SaveStore.SetGlobalFloat("LumenTrail.Volume", slider.value);
                SaveStore.SetGlobalFloat("LumenTrail.BgmVolume", bgmSlider.value);
                SaveStore.SetGlobalFloat("LumenTrail.SfxVolume", sfxSlider.value);
                SaveStore.SetGlobalInt("LumenTrail.Fullscreen", toggle.isOn ? 1 : 0);
                ShowToast("设置已保存");
                Sound.Play("ui");
            });

            // ---- 账号信息与退出登录
            var accRt = UiKit.Rect(box, "AccInfo");
            UiKit.Place(accRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 104f), new Vector2(680f, 26f));
            var accText = Account.IsLoggedIn
                ? (CloudAccount.NeedsReauthentication
                    ? "已登录：" + Account.CurrentUser + " · 云同步待重验（本机进度保留）"
                    : "已登录： " + Account.CurrentUser + "　　（已通关 " + Account.ClearedCount() + " / " + LevelCatalog.LevelCount + " 关）"
                        + (AdminAccess.IsCurrentUserAdmin ? "　【管理员 · F1 开发者模式】" : ""))
                : "游客模式（进度不保存）";
            UiKit.Label(accRt, accText, 18, UiKit.TextDim, TextAnchor.MiddleLeft);

            var loRt = UiKit.Rect(box, "Logout");
            UiKit.Place(loRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(250f, 36f), new Vector2(220f, 54f));
            var loBtn = UiKit.Button(loRt, "退 出 登 录", 20, new Color(0.55f, 0.28f, 0.22f), UiKit.TextMain);
            loBtn.onClick.AddListener(() =>
            {
                Account.Logout();
                RefreshShopEntry();
                RefreshRewardAdEntry();
                ShowToast("已退出登录");
                Sound.Play("ui");

            // 重新打开登录界面
                var lg = new GameObject("LoginPanel");
                lg.transform.SetParent(transform, false);
                var lp = lg.AddComponent<LoginPanel>();
                lp.OnLoggedIn = () =>
                {
                    selLevel = LevelCatalog.CurrentIndex;
                    ApplyTab(Tab.Levels);
                    RefreshShopEntry();
                    RefreshRewardAdEntry();
                    ShowToast(AdminAccess.WelcomeText(Account.CurrentUser));
                };
            });

            // ---- 按键设置入口（中间按钮）
            var kbRt = UiKit.Rect(box, "KeySettings");
            UiKit.Place(kbRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(220f, 54f));
            var kbBtn = UiKit.Button(kbRt, "按 键 设 置", 21, UiKit.Blue, Color.white);
            kbBtn.onClick.AddListener(OpenKeysPanel);

            // ---- 分辨率下拉框（Dropdown 控件）
            BuildResolutionDropdown(box, toggle);

            // ---- 新手教学引导开关（默认开；关闭后第一关不再显示教学气泡与箭头）
            var tutLabelRt = UiKit.Rect(box, "TutorialLabel");
            UiKit.Place(tutLabelRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -432f), new Vector2(420f, 32f));
            UiKit.Label(tutLabelRt, "新手教学引导（仅第一关）", 24, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

            var tutTogRt = UiKit.Rect(box, "TutorialToggle");
            UiKit.Place(tutTogRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-60f, -432f), new Vector2(44f, 44f));
            var tutTogBg = UiKit.Image(tutTogRt, new Color(0.18f, 0.22f, 0.32f, 1f));
            var tutToggle = tutTogRt.gameObject.AddComponent<Toggle>();
            var tutCheck = UiKit.Rect(tutTogRt, "Check");
            UiKit.Stretch(tutCheck, 6, 6, 6, 6);
            var tutCheckImg = UiKit.Image(tutCheck, UiKit.Green);
            tutCheckImg.raycastTarget = false;
            tutToggle.targetGraphic = tutTogBg;
            tutToggle.graphic = tutCheckImg;
            tutToggle.isOn = TutorialGuide.IsEnabled;
            tutToggle.onValueChanged.AddListener(v =>
            {
                SaveStore.SetGlobalInt(TutorialGuide.SettingKey, v ? 1 : 0);
                ShowToast(v ? "已开启新手教学引导（第一关）" : "已关闭新手教学引导（第一关）");
                Sound.Play("ui");
            });
        }

        // ============================================================ 按键设置

        GameObject keysPanel;
        bool keysOpen;
        bool capturing;
        GameAction captureAction;
        int captureSlot;
        Text[,] keySlotTexts;

        public bool KeysPanelOpen { get { return keysOpen; } }
        public bool IsCapturing { get { return capturing; } }
        public GameAction CaptureAction { get { return captureAction; } }
        public int CaptureSlot { get { return captureSlot; } }

        /// <summary>打开按键设置面板（覆盖在常规设置之上）。</summary>
        public void OpenKeysPanel()
        {
            if (tab != Tab.Settings) ApplyTab(Tab.Settings);
            capturing = false;              // 重新打开面板时不允许残留捕获状态
            HideGeneralSettings(true);

            if (keysPanel != null) { keysPanel.SetActive(true); keysOpen = true; RefreshKeyLabels(); return; }

            var box = UiKit.Rect(contentRoot, "KeysPanel");
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(780f, 660f));
            Spawn(box);
            // 完全不透明的底板：即使常规设置没有被隐藏，也不会透出下层文字
            UiKit.Image(box, new Color(0.08f, 0.10f, 0.18f, 1f));
            keysPanel = box.gameObject;
            keysOpen = true;

            var titleRt = UiKit.Rect(box, "KeysTitle");
            UiKit.Place(titleRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -14f), new Vector2(400f, 38f));
            UiKit.Label(titleRt, "按 键 设 置", 27, UiKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);

            var tipRt = UiKit.Rect(box, "KeysTip");
            UiKit.Place(tipRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -54f), new Vector2(700f, 24f));
            UiKit.Label(tipRt, "点击键位后按下新按键；Backspace 取消，Delete 清除该键位。", 14,
                new Color(0.62f, 0.70f, 0.84f), TextAnchor.MiddleLeft);

            var actions = KeyBindings.AllActions;
            keySlotTexts = new Text[actions.Length, KeyBindings.SlotCount];

            for (var i = 0; i < actions.Length; i++)
            {
                var a = actions[i];
                var y = -88f - i * 49f;

                var labRt = UiKit.Rect(box, "Act_" + a);
                UiKit.Place(labRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(200f, 42f));
                UiKit.Label(labRt, KeyBindings.ActionName(a), 19, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

                for (var s = 0; s < KeyBindings.SlotCount; s++)
                {
                    var slot = s;
                    var act = a;
                    var bRt = UiKit.Rect(box, "Slot_" + a + "_" + s);
                    UiKit.Place(bRt, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(250f + s * 168f, y), new Vector2(156f, 40f));
                    var btn = UiKit.Button(bRt, "—", 19, new Color(0.16f, 0.21f, 0.33f, 1f), Color.white);
                    var txt = bRt.GetComponentInChildren<Text>();
                    keySlotTexts[i, s] = txt;
                    btn.onClick.AddListener(() => BeginKeyCapture(act, slot));
                }
            }

            var resetRt = UiKit.Rect(box, "KeysReset");
            UiKit.Place(resetRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-130f, 18f), new Vector2(220f, 44f));
            var resetBtn = UiKit.Button(resetRt, "恢 复 默 认", 20, new Color(0.55f, 0.42f, 0.18f), Color.white);
            resetBtn.onClick.AddListener(() =>
            {
                CancelKeyCapture();         // 捕获中直接点「恢复默认」也要退出捕获
                KeyBindings.ResetToDefaults();
                RefreshKeyLabels();
                ShowToast("已恢复默认键位");
                Sound.Play("ui");
            });

            var backRt = UiKit.Rect(box, "KeysBack");
            UiKit.Place(backRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(130f, 18f), new Vector2(220f, 44f));
            var backBtn = UiKit.Button(backRt, "返 回 设 置", 20, UiKit.PanelHi, UiKit.TextMain);
            backBtn.onClick.AddListener(CloseKeysPanel);

            RefreshKeyLabels();
        }

        public void CloseKeysPanel()
        {
            capturing = false;
            keysOpen = false;
            if (keysPanel != null) keysPanel.SetActive(false);
            HideGeneralSettings(false);
        }

        /// <summary>如果正处于改键捕获中，先退出捕获并刷新标签。</summary>
        void CancelKeyCapture()
        {
            if (!capturing) return;
            capturing = false;
            RefreshKeyLabels();
        }

        /// <summary>打开按键面板时隐藏常规设置（避免视觉叠加），关闭时恢复。</summary>
        void HideGeneralSettings(bool hide)
        {
            if (contentRoot == null) return;
            var t = contentRoot.Find("SettingsBox");
            if (t != null) t.gameObject.SetActive(!hide);
        }

        void BeginKeyCapture(GameAction a, int slot)
        {
            capturing = true;
            captureAction = a;
            captureSlot = slot;

            // 关键：清掉 UGUI 的选中对象。按钮点击后仍是 EventSystem 的当前选中项，
            // 改键时按下空格 / 回车会被 UGUI 当作 Submit 再次触发该按钮 → 又重新进入捕获，看起来像「提示一直不消失」。
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);

            RefreshKeyLabels();
            ShowToast("请按下「" + KeyBindings.ActionName(a) + "」的新按键（Backspace 取消 / Delete 清除）");
            Sound.Play("ui");
        }

        void HandleKeyCapture()
        {
            if (Input.GetKeyDown(KeyCode.Backspace))
            {
                capturing = false;
                RefreshKeyLabels();
                ShowToast("已取消改键");
                return;
            }

            if (Input.GetKeyDown(KeyCode.Delete))
            {
                string err;
                var ok = KeyBindings.TryClear(captureAction, captureSlot, out err);
                capturing = false;
                RefreshKeyLabels();
                ShowToast(ok ? "已清除该键位" : err);
                return;
            }

            foreach (KeyCode k in (KeyCode[])Enum.GetValues(typeof(KeyCode)))
            {
                if (k == KeyCode.None || !Input.GetKeyDown(k)) continue;
                FeedCaptureKey(k);
                return;
            }
        }

        /// <summary>把一次按键喂给当前的改键捕获（自动化测试用；正常流程由 HandleKeyCapture 调用）。</summary>
        public void FeedCaptureKey(KeyCode k)
        {
            if (!capturing) return;

            string err;
            var ok = KeyBindings.TryBind(captureAction, captureSlot, k, out err);
            capturing = false;
            RefreshKeyLabels();
            ShowToast(ok
                ? "「" + KeyBindings.ActionName(captureAction) + "」已设为 " + KeyBindings.KeyName(k)
                : err);
            Sound.Play(ok ? "checkpoint" : "hurt");
        }

        /// <summary>自动化测试用：直接开始捕获某个键位。</summary>
        public void BeginKeyCaptureForTest(GameAction a, int slot) { BeginKeyCapture(a, slot); }

        /// <summary>自动化测试用：读取某个键位按钮上实际显示的文字。</summary>
        public string SlotLabelForTest(GameAction a, int slot)
        {
            if (keySlotTexts == null) return null;
            var actions = KeyBindings.AllActions;
            for (var i = 0; i < actions.Length; i++)
                if (actions[i] == a && slot >= 0 && slot < KeyBindings.SlotCount && keySlotTexts[i, slot] != null)
                    return keySlotTexts[i, slot].text;
            return null;
        }

        void RefreshKeyLabels()
        {
            if (keySlotTexts == null) return;
            var actions = KeyBindings.AllActions;
            for (var i = 0; i < actions.Length; i++)
                for (var s = 0; s < KeyBindings.SlotCount; s++)
                {
                    var txt = keySlotTexts[i, s];
                    if (txt == null) continue;
                    txt.text = (capturing && captureAction == actions[i] && captureSlot == s)
                        ? "按下按键…"
                        : KeyBindings.KeyName(KeyBindings.Get(actions[i], s));
                }
        }

        /// <summary>在设置面板里生成一行「标签 + 百分比 + 滑条」，回调接入 AudioMixer。</summary>
        Slider AddMixerSlider(RectTransform box, string label, float y, float cur, System.Action<float> apply)
        {
            var t1 = UiKit.Rect(box, label + "Label");
            UiKit.Place(t1, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, y), new Vector2(360f, 32f));
            UiKit.Label(t1, label, 24, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

            var vv = UiKit.Rect(box, label + "Val");
            UiKit.Place(vv, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, y), new Vector2(120f, 32f));
            var valueLabel = UiKit.Label(vv, Mathf.RoundToInt(cur * 100) + "%", 22, UiKit.Gold, TextAnchor.MiddleRight);

            var slRt = UiKit.Rect(box, label + "Slider");
            UiKit.Place(slRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y - 58f), new Vector2(660f, 30f));

            var slider = slRt.gameObject.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = cur;

            var slBg = UiKit.Rect(slRt, "Background");
            UiKit.Stretch(slBg, 0, 11, 0, 11);
            UiKit.Image(slBg, new Color(0.16f, 0.19f, 0.28f, 1f));

            var fillArea = UiKit.Rect(slRt, "FillArea");
            UiKit.Stretch(fillArea, 0, 11, 0, 11);
            var fill = UiKit.Rect(fillArea, "Fill");
            UiKit.Stretch(fill);
            UiKit.Image(fill, UiKit.Blue);

            var handleArea = UiKit.Rect(slRt, "HandleArea");
            UiKit.Stretch(handleArea);
            var handle = UiKit.Rect(handleArea, "Handle");
            handle.sizeDelta = new Vector2(26f, 26f);
            var handleImg = UiKit.Image(handle, UiKit.Gold);

            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;

            slider.onValueChanged.AddListener(v =>
            {
                apply(v);
                if (valueLabel != null) valueLabel.text = Mathf.RoundToInt(v * 100) + "%";
            });
            return slider;
        }

        /// <summary>分辨率选择下拉框（UGUI Dropdown）。</summary>
        void BuildResolutionDropdown(RectTransform box, Toggle fullscreenToggle)
        {
            var lbl = UiKit.Rect(box, "ResLabel");
            UiKit.Place(lbl, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -380f), new Vector2(300f, 32f));
            UiKit.Label(lbl, "窗口分辨率", 24, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

            var ddRt = UiKit.Rect(box, "ResDropdown");
            UiKit.Place(ddRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -380f), new Vector2(280f, 44f));

            var bg = ddRt.gameObject.AddComponent<Image>();
            bg.sprite = UiSkins.RoundedButton;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.18f, 0.24f, 0.36f, 1f);

            // 显示当前值的文字
            var captionRt = UiKit.Rect(ddRt, "Caption");
            UiKit.Stretch(captionRt, 18, 4, 34, 4);
            var caption = UiKit.Label(captionRt, "", 19, UiKit.TextMain, TextAnchor.MiddleLeft);

            // 右侧小三角
            var arrowRt = UiKit.Rect(ddRt, "Arrow");
            UiKit.Place(arrowRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(14f, 10f));
            var arrowImg = arrowRt.gameObject.AddComponent<Image>();
            arrowImg.sprite = UiSkins.RoundedSolid;
            arrowImg.type = Image.Type.Sliced;
            arrowImg.color = new Color(0.7f, 0.8f, 1f, 0.9f);
            arrowImg.raycastTarget = false;

            var dd = ddRt.gameObject.AddComponent<Dropdown>();

            // 模板（Dropdown 必需）
            var template = UiKit.Rect(ddRt, "Template");
            template.anchorMin = new Vector2(0f, 0f);
            template.anchorMax = new Vector2(1f, 0f);
            template.pivot = new Vector2(0.5f, 1f);
            template.anchoredPosition = new Vector2(0f, -2f);
            template.sizeDelta = new Vector2(0f, 180f);
            var tplImg = template.gameObject.AddComponent<Image>();
            tplImg.sprite = UiSkins.RoundedPanel;
            tplImg.type = Image.Type.Sliced;
            tplImg.color = new Color(0.08f, 0.10f, 0.17f, 0.99f);

            var scrollRt = UiKit.Rect(template, "Viewport");
            UiKit.Stretch(scrollRt, 4, 4, 4, 4);
            scrollRt.gameObject.AddComponent<RectMask2D>();

            var contentRt = UiKit.Rect(scrollRt, "Content");
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 44f);

            var itemRt = UiKit.Rect(contentRt, "Item");
            itemRt.anchorMin = new Vector2(0f, 1f);
            itemRt.anchorMax = new Vector2(1f, 1f);
            itemRt.pivot = new Vector2(0.5f, 1f);
            itemRt.anchoredPosition = Vector2.zero;
            itemRt.sizeDelta = new Vector2(0f, 42f);

            var itemBg = itemRt.gameObject.AddComponent<Image>();
            itemBg.sprite = UiSkins.RoundedSolid;
            itemBg.type = Image.Type.Sliced;
            itemBg.color = new Color(0.16f, 0.22f, 0.34f, 0.7f);

            var itemCheck = UiKit.Rect(itemRt, "Checkmark");
            UiKit.Stretch(itemCheck, 8, 8, 8, 8);
            var checkImg = itemCheck.gameObject.AddComponent<Image>();
            checkImg.sprite = UiSkins.RoundedSolid;
            checkImg.type = Image.Type.Sliced;
            checkImg.color = new Color(0.45f, 0.75f, 1f, 0.35f);
            checkImg.raycastTarget = false;

            var itemLabelRt = UiKit.Rect(itemRt, "Label");
            UiKit.Stretch(itemLabelRt, 18, 4, 18, 4);
            var itemLabel = UiKit.Label(itemLabelRt, "1920 × 1080", 19, UiKit.TextMain, TextAnchor.MiddleLeft);

            var toggle = itemRt.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = itemBg;
            toggle.graphic = checkImg;

            dd.template = template;
            dd.captionText = caption;
            dd.itemText = itemLabel;
            dd.targetGraphic = bg;

            var options = new List<Dropdown.OptionData>
            {
                new Dropdown.OptionData("1920 × 1080"),
                new Dropdown.OptionData("1600 × 900"),
                new Dropdown.OptionData("1280 × 720"),
                new Dropdown.OptionData("2560 × 1440")
            };
            dd.options = options;

            var idx = ScreenSettings.SavedIndex;
            dd.value = Mathf.Clamp(idx, 0, options.Count - 1);
            dd.RefreshShownValue();

            dd.onValueChanged.AddListener(v =>
            {
                var wasFull = fullscreenToggle != null && fullscreenToggle.isOn;
                ScreenSettings.ChooseResolution(v);   // 保存并立即应用；选窗口分辨率会切到窗口模式
                if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(false);
                ShowToast("分辨率已设为 " + ScreenSettings.Widths[v] + " × " + ScreenSettings.Heights[v] +
                          (wasFull ? "（已切为窗口模式）" : ""));
                Sound.Play("ui");
            });

            // 关闭模板显示
            template.gameObject.SetActive(false);

            UiHoverFx.Attach(ddRt.gameObject);
        }

        // ---------------------------------------------------------- 制作人员

        // ---------------------------------------------------------- 图鉴 / 成就页

        void BuildCodexPage()
        {
            var box = UiKit.Rect(contentRoot, "CodexBox");
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 0f), new Vector2(1460f, 650f));
            Spawn(box);
            UiKit.Image(box, UiKit.Panel);

            var entries = CodexCatalog.Entries();
            var totalEntries = entries.Count;
            var foundEntries = 0;
            foreach (var e in entries) if (e.unlocked) foundEntries++;
            var achs = CodexCatalog.Achievements();
            var totalAch = achs.Count;
            var foundAch = 0;
            foreach (var a in achs) if (a.unlocked) foundAch++;

            var titleRt = UiKit.Rect(box, "Title");
            UiKit.Place(titleRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -16f), new Vector2(600f, 40f));
            UiKit.Label(titleRt, "图 鉴 与 成 就", 30, UiKit.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);

            var sumRt = UiKit.Rect(box, "Summary");
            UiKit.Place(sumRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-32f, -20f), new Vector2(900f, 32f));
            UiKit.Label(sumRt, "图鉴  " + foundEntries + " / " + totalEntries + "　·　成就  " + foundAch + " / " + totalAch + "　·　账号进度自动保存", 18, UiKit.TextDim, TextAnchor.MiddleRight);

            var lineRt = UiKit.Rect(box, "Divider");
            UiKit.Place(lineRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(1396f, 2f));
            UiKit.Image(lineRt, new Color(0.35f, 0.5f, 0.8f, 0.32f)).raycastTarget = false;

            // -------- 共同滚动区：21条图鉴为7行，必须可上下滚动；RectMask2D只裁切内容，
            // 溢出卡片不会再画到面板外、压住最下方全局操作键位提示。标题/列头/存档提示保持固定。
            const float viewportX = 34f, viewportY = 100f, viewportW = 1392f, viewportH = 500f;
            var viewportRt = UiKit.Rect(box, "ScrollViewport");
            UiKit.Place(viewportRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(viewportX, -viewportY), new Vector2(viewportW, viewportH));
            // 需要一个可被射线命中的透明 Graphic，鼠标滚轮/按住拖动才会交给 ScrollRect。
            var viewportHit = viewportRt.gameObject.AddComponent<Image>();
            viewportHit.color = new Color(0f, 0f, 0f, 0.002f);
            viewportHit.raycastTarget = true;
            viewportRt.gameObject.AddComponent<RectMask2D>();

            int achRows = achs.Count;
            int codexRows = (entries.Count + 2) / 3;
            float contentHeight = Mathf.Max(achRows * 64f - 6f, codexRows * 90f - 6f) + 18f;
            var contentRt = UiKit.Rect(viewportRt, "ScrollContent");
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, contentHeight);

            var scroll = viewportRt.gameObject.AddComponent<ScrollRect>();
            scroll.content = contentRt;
            scroll.viewport = viewportRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 36f;

            // 常显的右侧滑轨：窄轨道 + 金色滑块，既能看到当前在列表中的位置，也可直接拖动。
            var barRt = UiKit.Rect(box, "VerticalScrollbar");
            UiKit.Place(barRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -viewportY), new Vector2(10f, viewportH));
            var trackImg = barRt.gameObject.AddComponent<Image>();
            trackImg.sprite = UiSkins.RoundedSolid;
            trackImg.type = Image.Type.Sliced;
            trackImg.color = new Color(0.12f, 0.15f, 0.27f, 0.98f);
            trackImg.raycastTarget = true;
            var handleRt = UiKit.Rect(barRt, "Handle");
            handleRt.anchorMin = Vector2.zero;
            handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = Vector2.zero;
            handleRt.offsetMax = Vector2.zero;
            var handleImg = handleRt.gameObject.AddComponent<Image>();
            handleImg.sprite = UiSkins.RoundedSolid;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = new Color(1f, 0.76f, 0.38f, 0.98f);
            handleImg.raycastTarget = true;
            var sb = barRt.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;
            sb.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
            scroll.verticalScrollbarSpacing = 0f;
            scroll.verticalNormalizedPosition = 1f;

            // -------- 左列：成就
            var achHead = UiKit.Rect(box, "AchHead");
            UiKit.Place(achHead, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -66f), new Vector2(430f, 28f));
            UiKit.Label(achHead, "成 就　" + foundAch + " / " + totalAch, 23, UiKit.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);

            var codexRevealRows = new List<RectTransform>();
            var codexRevealCards = new List<RectTransform>();
            for (var i = 0; i < achs.Count; i++)
            {
                var a = achs[i];
                var row = UiKit.Rect(contentRt, "Ach_" + a.id);
                UiKit.Place(row, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -i * 64f), new Vector2(430f, 58f));
                codexRevealRows.Add(row);
                UiKit.Image(row, a.unlocked ? new Color(0.15f, 0.23f, 0.35f, 0.94f) : new Color(0.08f, 0.10f, 0.17f, 0.9f)).raycastTarget = false;

                var stripe = UiKit.Rect(row, "Stripe");
                stripe.anchorMin = new Vector2(0f, 0f); stripe.anchorMax = new Vector2(0f, 1f); stripe.pivot = new Vector2(0f, 0.5f);
                stripe.anchoredPosition = Vector2.zero; stripe.sizeDelta = new Vector2(4f, 0f);
                UiKit.Image(stripe, a.unlocked ? UiKit.Gold : new Color(0.25f, 0.32f, 0.45f, 0.7f)).raycastTarget = false;

                var markRt = UiKit.Rect(row, "Mark");
                UiKit.Place(markRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(28f, 28f));
                UiKit.Label(markRt, a.unlocked ? "★" : "☆", 23, a.unlocked ? UiKit.Gold : new Color(0.42f, 0.5f, 0.64f), TextAnchor.MiddleCenter, FontStyle.Bold);

                var nameRt = UiKit.Rect(row, "Name");
                UiKit.Place(nameRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -4f), new Vector2(250f, 26f));
                UiKit.Label(nameRt, a.title, 20, a.unlocked ? Color.white : UiKit.TextDim, TextAnchor.MiddleLeft, FontStyle.Bold);

                var descRt = UiKit.Rect(row, "Desc");
                UiKit.Place(descRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(48f, -30f), new Vector2(280f, 22f));
                UiKit.Label(descRt, a.desc, 14, new Color(0.62f, 0.70f, 0.84f), TextAnchor.MiddleLeft);

                var progRt = UiKit.Rect(row, "Progress");
                UiKit.Place(progRt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(100f, 24f));
                UiKit.Label(progRt, a.ProgressText, 15, a.unlocked ? UiKit.Green : new Color(0.56f, 0.64f, 0.78f), TextAnchor.MiddleRight, a.unlocked ? FontStyle.Bold : FontStyle.Normal);
            }

            var tipRt = UiKit.Rect(box, "FootTip");
            UiKit.Place(tipRt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(34f, 20f), new Vector2(440f, 24f));
            UiKit.Label(tipRt, "小提示：图鉴、成就和通关记录都会随账号写入 JSON 存档。", 14, new Color(0.52f, 0.60f, 0.74f), TextAnchor.MiddleLeft);

            // -------- 右列：5×3 收集图鉴卡片
            var codexHead = UiKit.Rect(box, "CodexHead");
            UiKit.Place(codexHead, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(492f, -66f), new Vector2(600f, 28f));
            UiKit.Label(codexHead, "收 集 图 鉴　" + foundEntries + " / " + totalEntries, 23, UiKit.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);

            // 全部图鉴 → 3 列（当前 21 条为 7 行）；放进与成就共用的滚动内容，不再超出面板。
            const float cardW = 300f, cardH = 84f, gapX = 12f, gapY = 6f;
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var col = i % 3;
                var row = i / 3;
                var card = UiKit.Rect(contentRt, "Codex_" + e.id);
                UiKit.Place(card, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(458f + col * (cardW + gapX), -row * (cardH + gapY)), new Vector2(cardW, cardH));
                codexRevealCards.Add(card);
                var cardBg = UiKit.Image(card, e.unlocked ? new Color(0.11f, 0.15f, 0.27f, 0.95f) : new Color(0.065f, 0.08f, 0.14f, 0.9f));
                cardBg.raycastTarget = false;
                // UIEffect：只对未解锁条目的底图去饱和；不影响已解锁条目/图标/文字，不改变可读性。
                if (!e.unlocked) UiPolish.MuteLocked(cardBg, 1f);

                // 左侧强调色条：已解锁金色，未解锁灰蓝
                var stripe = UiKit.Rect(card, "Stripe");
                stripe.anchorMin = new Vector2(0f, 0f); stripe.anchorMax = new Vector2(0f, 1f); stripe.pivot = new Vector2(0f, 0.5f);
                stripe.anchoredPosition = Vector2.zero; stripe.sizeDelta = new Vector2(4f, 0f);
                UiKit.Image(stripe, e.unlocked ? UiKit.Gold : new Color(0.24f, 0.31f, 0.45f, 0.6f)).raycastTarget = false;

                var iconBg = UiKit.Rect(card, "IconBg");
                UiKit.Place(iconBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(64f, 64f));
                UiKit.Image(iconBg, e.unlocked ? new Color(0.16f, 0.22f, 0.36f, 0.9f) : new Color(0.10f, 0.12f, 0.20f, 0.85f)).raycastTarget = false;

                var sprite = Art.Get(e.sprite);
                if (sprite != null)
                {
                    var iconRt = UiKit.Rect(iconBg, "Icon");
                    UiKit.Stretch(iconRt, 8, 8, 8, 8);
                    var iconImg = UiKit.SpriteImage(iconRt, sprite, e.tint);
                    iconImg.raycastTarget = false;
                }

                var nameRt = UiKit.Rect(card, "Name");
                UiKit.Place(nameRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(86f, -9f), new Vector2(206f, 26f));
                UiKit.Label(nameRt, e.name, 19, e.unlocked ? Color.white : new Color(0.58f, 0.65f, 0.78f), TextAnchor.MiddleLeft, FontStyle.Bold);

                var descRt = UiKit.Rect(card, "Desc");
                UiKit.Place(descRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(86f, -36f), new Vector2(206f, 44f));
                UiKit.Label(descRt, e.desc, 13, e.unlocked ? new Color(0.68f, 0.76f, 0.88f) : new Color(0.44f, 0.51f, 0.64f), TextAnchor.UpperLeft);
            }
            // PrimeTween：进入图鉴成就页时，先成就行后图鉴卡，极短交错淡入并回到100%尺寸；滑轨/滚动逻辑不变。
            UiPolish.RevealCards(codexRevealRows, 0.035f, 0.022f);
            UiPolish.RevealCards(codexRevealCards, 0.08f, 0.018f);
        }

        void BuildCreditsPage()
        {
            var box = UiKit.Rect(contentRoot, "CreditsBox");
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(900f, 420f));
            Spawn(box);
            UiKit.Image(box, UiKit.Panel);

            var lines = new[]
            {
                ("《跃光小径》Lumen Trail", 30, UiKit.Gold, FontStyle.Bold),
                ("2D 横版跳跃闯关游戏 · Unity 2022.3", 19, UiKit.TextDim, FontStyle.Normal),
                ("", 14, UiKit.TextDim, FontStyle.Normal),
                ("策 划 / 程 序：丁一　1240283069", 22, UiKit.TextMain, FontStyle.Normal),
                ("美 术 / 音 频：董浩辉　1240283022", 22, UiKit.TextMain, FontStyle.Normal),
                ("", 14, UiKit.TextDim, FontStyle.Normal),
                ("全部像素美术由代码程序化生成", 17, UiKit.TextDim, FontStyle.Normal),
                ("音效与 BGM 由代码合成", 17, UiKit.TextDim, FontStyle.Normal),
                ("局域网联机：纯 TCP 自建（无需第三方服务）", 17, UiKit.TextDim, FontStyle.Normal),
                ("UI 系统：UGUI（Canvas / CanvasScaler / GraphicRaycaster）", 17, UiKit.TextDim, FontStyle.Normal),
                ("自动布局：GridLayoutGroup / VerticalLayoutGroup / HorizontalLayoutGroup", 17, UiKit.TextDim, FontStyle.Normal),
                ("事件系统：IPointerEnter / Exit / Down / Up 接口", 17, UiKit.TextDim, FontStyle.Normal),
                ("", 14, UiKit.TextDim, FontStyle.Normal),
                ("愿你的前路始终有光", 21, UiKit.GoldSoft, FontStyle.Italic)
            };

            // ---- ScrollView：可滚动的内容区
            var viewportRt = UiKit.Rect(box, "Viewport");
            UiKit.Stretch(viewportRt, 20, 20, 20, 20);
            viewportRt.gameObject.AddComponent<RectMask2D>();

            var contentRt = UiKit.Rect(viewportRt, "Content");
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;

            // 用 VerticalLayoutGroup + ContentSizeFitter 自动排版并撑开高度
            var vlg = contentRt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.padding = new RectOffset(10, 10, 12, 12);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;

            var fitter = contentRt.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            foreach (var item in lines)
            {
                var rt = UiKit.Rect(contentRt, "Line");

                var le = rt.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = item.Item2 + 12f;
                le.flexibleWidth = 1f;

                var txt = UiKit.Label(rt, item.Item1, item.Item2, item.Item3, TextAnchor.MiddleCenter, item.Item4);
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            }

            var scroll = box.gameObject.AddComponent<ScrollRect>();
            scroll.content = contentRt;
            scroll.viewport = viewportRt;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.12f;
            scroll.scrollSensitivity = 30f;

            // 右侧滚动条
            var barRt = UiKit.Rect(box, "Scrollbar");
            barRt.anchorMin = new Vector2(1f, 0f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(1f, 0.5f);
            barRt.anchoredPosition = new Vector2(-8f, 0f);
            barRt.sizeDelta = new Vector2(8f, -32f);

            var barBg = barRt.gameObject.AddComponent<Image>();
            barBg.sprite = UiSkins.RoundedSolid;
            barBg.type = Image.Type.Sliced;
            barBg.color = new Color(0.12f, 0.15f, 0.23f, 0.9f);

            var handleRt = UiKit.Rect(barRt, "Handle");
            handleRt.anchorMin = new Vector2(0f, 0f);
            handleRt.anchorMax = new Vector2(1f, 1f);
            handleRt.sizeDelta = Vector2.zero;

            var handleImg = handleRt.gameObject.AddComponent<Image>();
            handleImg.sprite = UiSkins.RoundedSolid;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = new Color(0.42f, 0.58f, 0.85f, 0.85f);

            var sb = barRt.gameObject.AddComponent<Scrollbar>();
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;
            sb.direction = Scrollbar.Direction.BottomToTop;

            scroll.verticalScrollbar = sb;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scroll.verticalScrollbarSpacing = 8f;
        }

        void ShowToast(string msg)
        {
            if (toastText == null) return;
            toastText.text = msg;
            toastText.color = new Color(1f, 0.92f, 0.55f, 1f);
            toastTimer = 1.8f;
        }

        // ---------------------------------------------------------- UI 管理器

        UiManager uiManager;
        ToastPanel toastPanel;

        void BuildUiManager(RectTransform root)
        {
            // UiManager 挂在本对象上
            uiManager = GetComponent<UiManager>();
            if (uiManager == null) uiManager = gameObject.AddComponent<UiManager>();

            // 提示面板（继承 BasePanel）
            var toastRt = UiManager.CreatePanel(root, "ToastPanel");
            toastPanel = toastRt.gameObject.AddComponent<ToastPanel>();

            // AddComponent时BasePanel.Awake已完成OnBuild。这里只隐藏；不能调用ShowMessage("")，
            // 那会让一个无文字的辉光底板每次主菜单构建都显示约2秒（退出关卡后反复出现）。
            toastPanel.Hide();

            uiManager.Register(toastPanel);
        }

        /// <summary>通过 UI 管理器显示提示面板。</summary>
        public void ShowPanelToast(string msg)
        {
            if (toastPanel != null) toastPanel.ShowMessage(msg);
            else ShowToast(msg);
        }

        public static void Launch(int idx)
        {
            LoadLevel(idx, false);
        }

        /// <summary>进入独立无尽跑酷场景：单人；不触碰真实账本/云存档，结算只上传星轨榜成绩。</summary>
        public static void LaunchEndless()
        {
            GameManager.TwoPlayerMode = false;
            var net = LanNetwork.Instance;
            if (net != null) net.Shutdown();
            if (Application.CanStreamedLevelBeLoaded(EndlessRunner.SceneName)) SceneFlow.Load(EndlessRunner.SceneName);
            else Debug.LogWarning("[MainMenu] 无尽模式场景不在 Build Settings: " + EndlessRunner.SceneName);
        }

        /// <summary>联机房主 / 收到房主开局通知时进入双人模式（与单人 Launch 严格区分）。</summary>
        public static void LaunchLan(int idx)
        {
            LoadLevel(idx, true);
        }

        static void LoadLevel(int idx, bool coop)
        {
            // 单人/双人必须显式设定，不能沿用上一次联机遗留的静态状态
            GameManager.TwoPlayerMode = coop;
            if (!coop)
            {
                // 从“关卡选择”页开单人时，顺手关闭残留的联机房间，避免旧连接继续干扰单人关卡
                var net = LanNetwork.Instance;
                if (net != null) net.Shutdown();
            }

            LevelCatalog.CurrentIndex = idx;
            var scene = "LumenTrail_Level0" + (idx + 1);
            if (Application.CanStreamedLevelBeLoaded(scene)) SceneFlow.Load(scene);
            else SceneFlow.Load("LumenTrail_Level01");
        }
    }
}
