using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace LumenTrail
{
    /// <summary>
    /// 星轨补给站（View + Controller）：本地演示广告轮播、真实播放进度校验、退出确认、领奖结果展示。
    /// 业务规则分别在 RewardAdFlow（状态机）、RewardAdAccount（奖励适配器）和 PayServer（每日上限账本）。
    /// </summary>
    public class RewardAdStation : MonoBehaviour
    {
        public static RewardAdStation Instance { get; private set; }
        public bool IsOpen { get; private set; }
        public RewardAdFlow Flow { get; private set; }
        public RewardAdCreative CurrentCreative { get; private set; }
        public ShopAdRewardReply LastReply { get; private set; }
        public string LastNoticeTitle { get; private set; }
        public float LastPlaybackSeconds { get; private set; }
        public bool IsBusy { get { return busy; } }
        public int DisplayedCreativeIndex { get { return Flow != null && Flow.Session != null ? Flow.Session.creativeIndex : -1; } }
        public bool VideoPrepared { get { return videoPlayer != null && videoPlayer.isPrepared; } }
        public bool VideoPlaying { get { return videoPlayer != null && videoPlayer.isPlaying; } }
        public bool IsExitPromptVisible { get { return exitModal != null && exitModal.activeSelf; } }
        public bool IsNoticeVisible { get { return noticeModal != null && noticeModal.activeSelf; } }
        public bool IsPlayerVisible { get { return playerRoot != null && playerRoot.gameObject.activeSelf; } }
        public bool IsHubVisible { get { return hubPage != null && hubPage.gameObject.activeSelf; } }
        public bool IsConfirmVisible { get { return confirmPage != null && confirmPage.gameObject.activeSelf; } }
        public bool HubPrimaryInteractableForTest { get { return hubPrimary != null && hubPrimary.interactable; } }
        public string HubPrimaryLabelForTest { get { return ButtonText(hubPrimary); } }
        public bool ResultPrimaryInteractableForTest { get { return resultPrimary != null && resultPrimary.interactable; } }
        public string ResultPrimaryLabelForTest { get { return ButtonText(resultPrimary); } }
        public bool CurrentSessionRewardEligible { get { return Flow != null && Flow.Session != null && Flow.Session.rewardEligible; } }
        public bool LastResultWasNoRewardView { get { return lastResultWasNoRewardView; } }
        public float ObservedVideoLength { get { return videoPlayer != null ? (float)videoPlayer.length : 0f; } }
        public long ObservedVideoFrame { get { return videoPlayer != null ? (long)videoPlayer.frame : -1L; } }
        public long ObservedFrameCount { get { return videoPlayer != null ? (long)videoPlayer.frameCount : 0L; } }
        public int ClaimedDisplayed { get { return DisplayedClaimCount; } }

        Action onClosed, onChanged;
        Canvas canvas;
        RectTransform root, outer, hubPage, confirmPage, resultPage, playerRoot;
        IRewardAdProvider provider;
        readonly List<Texture2D> textures = new List<Texture2D>();
        float bornAt;

        // 广告创意卡片 / 主页面
        RawImage[] thumbs = new RawImage[0];
        Image[] cardEdges = new Image[0];
        Text[] cardStates = new Text[0];
        Text[] cardTitles = new Text[0];
        Text hubReviveCount, hubProgress, hubPipsText, hubStatus, hubPrimaryLabel;
        Button hubPrimary, hubBack;

        // 播放前确认
        Text confirmTitle, confirmSubtitle, confirmAccent;
        Text confirmRule1, confirmRule2, confirmRule4, confirmWarning, confirmFoot;
        Button confirmStartButton;

        // 播放器
        VideoPlayer videoPlayer;
        RawImage videoSurface;
        RenderTexture videoTexture;
        AudioSource videoAudio;
        CanvasGroup playerGroup;
        Text countdownText, playerTitleText, playerReelText;
        Text playerHint;
        RectTransform progressFill;
        float progressFullWidth = 1740f;
        Button exitButton;
        bool playbackStarted, completionHandled;
        int activeSessionId;
        bool menuAudioCaptured;
        readonly List<AudioSource> menuSources = new List<AudioSource>();
        readonly List<float> menuVolumes = new List<float>();

        // 退出确认 / 通用通知
        GameObject exitModal, noticeModal;
        Text exitDetail, exitExtra, noticeTitleText, noticeBodyText, noticeButtonLabel;
        Button exitCancelButton, exitConfirmButton, noticeButton;
        Action noticeCallback;

        // 结果页
        Text resultEyebrow, resultTitle, resultBig, resultBody, resultFoot, resultPrimaryLabel, resultSecondaryLabel;
        Button resultPrimary, resultSecondary;
        bool lastResultWasLimit, lastResultWasSuccess, lastResultDeferred;
        bool lastResultWasNoRewardView;
        bool busy;

        static readonly Color Gold = new Color(1f, 0.84f, 0.48f, 1f);
        static readonly Color Soft = new Color(0.75f, 0.86f, 1f, 0.94f);
        static readonly Color Dim = new Color(0.55f, 0.65f, 0.80f, 0.95f);
        static readonly Color Main = new Color(0.95f, 0.97f, 1f, 1f);
        static readonly Color AccentA = new Color(0.48f, 0.93f, 1f, 1f);   // 霜境来信：冰青
        static readonly Color AccentB = new Color(1f, 0.47f, 0.76f, 1f);   // 破晓星轨：霓虹紫粉
        static readonly Color AccentC = new Color(1f, 0.77f, 0.39f, 1f);   // 三幕灯火：金橙
        static readonly Color Good = new Color(0.28f, 0.82f, 0.66f, 1f);
        static readonly Color Warn = new Color(1f, 0.55f, 0.48f, 1f);

        public static RewardAdStation Open(Transform parent, Action changed, Action closed)
        {
            var go = new GameObject("RewardAdStation");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<RewardAdStation>();
            p.onChanged = changed;
            p.onClosed = closed;
            p.Build();
            p.Open();
            return p;
        }

        void Awake() { Instance = this; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (videoPlayer != null)
            {
                videoPlayer.errorReceived -= OnVideoError;
                videoPlayer.Stop();
            }
            RestoreMenuAudio();
            if (videoTexture != null) videoTexture.Release();
            for (int i = 0; i < textures.Count; i++) if (textures[i] != null) Destroy(textures[i]);
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));
            return rt;
        }

        static Text Label(Transform parent, string name, string text, int size, Color color, float x, float y, float w, float h,
            TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var rt = Box(parent, name, x, y, w, h);
            return UiKit.Label(rt, text, size, color, anchor, style);
        }

        static Image Backdrop(GameObject go, Color c)
        {
            var img = go.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = true;
            return img;
        }

        static void Frame(RectTransform rt, Color color)
        {
            var edge = UiKit.Rect(rt, "Edge");
            UiKit.Stretch(edge);
            var e = edge.gameObject.AddComponent<Image>();
            e.sprite = UiSkins.RoundedOutline;
            e.type = Image.Type.Sliced;
            e.color = color;
            e.raycastTarget = false;
        }

        Button MakeButton(Transform parent, string name, string text, int size, Color bg, Color fg, float x, float y, float w, float h, Action click)
        {
            var rt = Box(parent, name, x, y, w, h);
            var b = UiKit.Button(rt, text, size, bg, fg);
            b.onClick.AddListener(delegate { Sound.Play("ui"); if (click != null) click(); });
            UiHoverFx.Attach(rt.gameObject);
            return b;
        }

        static string ButtonText(Button b) { var t = b != null ? b.GetComponentInChildren<Text>(true) : null; return t != null ? t.text : ""; }
        static void SetButtonText(Button b, string text) { var t = b != null ? b.GetComponentInChildren<Text>(true) : null; if (t != null) t.text = text; }

        Texture2D LoadTexture(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(File.ReadAllBytes(path))) { Destroy(tex); return null; }
                tex.name = Path.GetFileNameWithoutExtension(path);
                tex.wrapMode = TextureWrapMode.Clamp;
                textures.Add(tex);
                return tex;
            }
            catch (Exception e) { Debug.LogWarning("[RewardAd] thumbnail load failed " + path + " " + e.Message); return null; }
        }

        void Build()
        {
            provider = new BundledRewardAdProvider();
            // 同一主菜单实例内一直保留本组件，NextIndex 完成一条推进一条，三条循环。
            Flow = new RewardAdFlow(provider, 15f, 0);
            canvas = UiKit.CreateCanvas("RewardAdCanvas", 130);
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;
            var shade = UiKit.Rect(root, "Backdrop");
            UiKit.Stretch(shade);
            Backdrop(shade.gameObject, new Color(0.015f, 0.025f, 0.065f, 0.95f));
            BuildOuter();
            BuildHub();
            BuildConfirm();
            BuildResult();
            BuildPlayer();
            BuildExitModal();
            BuildNoticeModal();
            bornAt = Time.unscaledTime;
        }

        void BuildOuter()
        {
            outer = UiKit.Rect(root, "StationPanel");
            UiKit.Place(outer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(1520f, 940f));
            var bg = UiKit.Image(outer, new Color(0.055f, 0.075f, 0.145f, 0.995f), UiSkins.RoundedPanel);
            bg.raycastTarget = true;
            Frame(outer, new Color(0.48f, 0.72f, 1f, 0.38f));
            var topLine = Box(outer, "TopLight", 0f, 0f, 1520f, 3f);
            var ti = topLine.gameObject.AddComponent<Image>();
            ti.color = new Color(1f, 0.82f, 0.47f, 0.82f); ti.raycastTarget = false;
            var corner = Label(outer, "BrandMini", "L U M E N   T R A I L   /   S T A R   S U P P L Y", 15, new Color(0.55f, 0.76f, 1f, 0.72f), 0f, 18f, 1520f, 24f);
            corner.fontStyle = FontStyle.Bold;
        }

        void BuildHub()
        {
            hubPage = UiKit.Rect(outer, "HubPage"); UiKit.Stretch(hubPage);
            Label(hubPage, "Title", "星轨补给站", 58, Gold, 0f, 37f, 1520f, 82f, TextAnchor.MiddleCenter, FontStyle.Bold);
            Label(hubPage, "Sub", "本地演示广告  ·  每条 15 秒  ·  完整看完赠 1 张复活卡  ·  每日最多 3 张", 23, Soft, 0f, 119f, 1520f, 36f);
            var divider = Box(hubPage, "Divider", 110f, 166f, 1300f, 2f);
            var di = divider.gameObject.AddComponent<Image>(); di.color = new Color(0.44f, 0.72f, 1f, 0.28f); di.raycastTarget = false;

            thumbs = new RawImage[provider.Count]; cardEdges = new Image[provider.Count]; cardStates = new Text[provider.Count]; cardTitles = new Text[provider.Count];
            Color[] accents = { AccentA, AccentB, AccentC };
            for (int i = 0; i < provider.Count; i++)
            {
                var c = provider.GetCreative(i);
                float x = 100f + i * 460f;
                var card = Box(hubPage, "Creative" + i, x, 190f, 400f, 350f);
                var cimg = UiKit.Image(card, new Color(0.075f, 0.10f, 0.195f, 0.99f), UiSkins.RoundedPanel);
                cimg.raycastTarget = false;
                var edgeRt = UiKit.Rect(card, "CreativeEdge"); UiKit.Stretch(edgeRt);
                var edge = edgeRt.gameObject.AddComponent<Image>(); edge.sprite = UiSkins.RoundedOutline; edge.type = Image.Type.Sliced; edge.color = new Color(accents[i].r, accents[i].g, accents[i].b, 0.35f); edge.raycastTarget = false;
                cardEdges[i] = edge;
                var trt = Box(card, "Preview", 12f, 12f, 376f, 211f);
                var raw = trt.gameObject.AddComponent<RawImage>();
                raw.texture = LoadTexture(provider.GetThumbnailPath(c));
                raw.raycastTarget = false;
                thumbs[i] = raw;
                var chip = Box(card, "State", 250f, 23f, 132f, 32f);
                var chipBg = UiKit.Image(chip, new Color(0.025f, 0.045f, 0.095f, 0.90f));
                chipBg.raycastTarget = false;
                cardStates[i] = Label(chip, "StateText", i == 0 ? "下一条" : "候播", 17, Gold, 0f, 0f, 132f, 32f, TextAnchor.MiddleCenter, FontStyle.Bold);
                cardTitles[i] = Label(card, "CreativeTitle", c.title, 31, Main, 0f, 232f, 400f, 42f, TextAnchor.MiddleCenter, FontStyle.Bold);
                Label(card, "CreativeSub", c.subtitle, 20, Soft, 0f, 275f, 400f, 30f);
                Label(card, "CreativeReel", c.reelLabel + "   /   15s", 16, Dim, 0f, 311f, 400f, 24f);
            }

            // 持有复活卡
            var leftStats = Box(hubPage, "ReviveStats", 100f, 556f, 620f, 118f);
            var lsbg = UiKit.Image(leftStats, new Color(0.08f, 0.135f, 0.24f, 0.95f)); lsbg.raycastTarget = false; Frame(leftStats, new Color(0.48f, 0.93f, 1f, 0.36f));
            Label(leftStats, "Caption", "我 的 复 活 卡", 20, Soft, 26f, 14f, 260f, 30f, TextAnchor.MiddleLeft, FontStyle.Bold);
            Label(leftStats, "Hint", "仅在单人致命伤时选择使用", 17, Dim, 270f, 16f, 320f, 28f, TextAnchor.MiddleRight);
            hubReviveCount = Label(leftStats, "Count", "♥  0 张", 42, new Color(1f, 0.62f, 0.68f), 26f, 47f, 560f, 58f, TextAnchor.MiddleLeft, FontStyle.Bold);
            // 今日进度
            var rightStats = Box(hubPage, "DailyStats", 740f, 556f, 680f, 118f);
            var rsbg = UiKit.Image(rightStats, new Color(0.095f, 0.115f, 0.22f, 0.95f)); rsbg.raycastTarget = false; Frame(rightStats, new Color(1f, 0.84f, 0.48f, 0.37f));
            Label(rightStats, "Caption", "今 日 广 告 奖 励", 20, Soft, 26f, 14f, 300f, 30f, TextAnchor.MiddleLeft, FontStyle.Bold);
            Label(rightStats, "Reset", "每日 0 点刷新 · 跨登录累计", 17, Dim, 340f, 16f, 310f, 28f, TextAnchor.MiddleRight);
            hubProgress = Label(rightStats, "Progress", "0 / 3", 40, Gold, 26f, 50f, 200f, 56f, TextAnchor.MiddleLeft, FontStyle.Bold);
            hubPipsText = Label(rightStats, "Pips", "◇  ◇  ◇", 35, new Color(0.65f, 0.73f, 0.88f, 0.62f), 225f, 51f, 220f, 52f, TextAnchor.MiddleLeft);
            Label(rightStats, "PipNote", "每条 +1", 18, Dim, 470f, 62f, 180f, 30f, TextAnchor.MiddleRight);

            hubPrimary = MakeButton(hubPage, "WatchButton", "观看广告 · 领取复活卡", 31, new Color(0.15f, 0.57f, 0.48f, 0.99f), Color.white, 330f, 697f, 860f, 82f, OnHubWatch);
            hubPrimaryLabel = hubPrimary.GetComponentInChildren<Text>();
            hubBack = MakeButton(hubPage, "BackButton", "返回星轨", 22, new Color(0.16f, 0.23f, 0.38f, 0.96f), Soft, 650f, 798f, 220f, 54f, CloseStation);
            hubStatus = Label(hubPage, "HubStatus", "三条原创短片轮播  ·  每条视频结尾才记为完整观看", 18, Dim, 0f, 873f, 1520f, 30f);
        }

        void BuildConfirm()
        {
            confirmPage = UiKit.Rect(outer, "ConfirmPage"); UiKit.Stretch(confirmPage);
            confirmAccent = Label(confirmPage, "Kicker", "观 看 前 请 确 认", 21, Gold, 0f, 46f, 1520f, 34f, TextAnchor.MiddleCenter, FontStyle.Bold);
            confirmTitle = Label(confirmPage, "ConfirmTitle", "即将播放 · 霜境来信", 48, Main, 0f, 95f, 1520f, 72f, TextAnchor.MiddleCenter, FontStyle.Bold);
            confirmSubtitle = Label(confirmPage, "ConfirmSub", "霜绯 · 雪巫剑姬", 25, AccentA, 0f, 171f, 1520f, 40f);
            var rules = Box(confirmPage, "Rules", 230f, 247f, 1060f, 320f);
            var rb = UiKit.Image(rules, new Color(0.075f, 0.105f, 0.205f, 0.98f)); rb.raycastTarget = false; Frame(rules, new Color(0.48f, 0.73f, 1f, 0.38f));
            confirmRule1 = Label(rules, "R1", "◆  完整看完 15 秒后，可领取 1 张复活卡", 28, new Color(0.62f, 0.95f, 0.83f), 46f, 30f, 968f, 48f, TextAnchor.MiddleLeft, FontStyle.Bold);
            confirmRule2 = Label(rules, "R2", "◆  每条广告只奖励 1 张；每日最多领取 3 张", 28, new Color(0.62f, 0.95f, 0.83f), 46f, 88f, 968f, 48f, TextAnchor.MiddleLeft, FontStyle.Bold);
            var warnRow = Box(rules, "WarnRow", 30f, 154f, 1000f, 72f);
            var wr = UiKit.Image(warnRow, new Color(0.45f, 0.13f, 0.15f, 0.78f)); wr.raycastTarget = false; Frame(warnRow, new Color(1f, 0.55f, 0.48f, 0.72f));
            confirmWarning = Label(warnRow, "WarnText", "！ 中途退出、关闭广告或退出游戏：本次没有奖励", 27, new Color(1f, 0.83f, 0.72f), 24f, 0f, 952f, 72f, TextAnchor.MiddleLeft, FontStyle.Bold);
            confirmRule4 = Label(rules, "R4", "◆  中途退出不扣今日次数；再次完整看完 15 秒才可领取", 23, Soft, 46f, 249f, 968f, 44f, TextAnchor.MiddleLeft);
            confirmStartButton = MakeButton(confirmPage, "ConfirmStartButton", "开始观看（15秒）", 31, new Color(0.15f, 0.57f, 0.48f, 0.99f), Color.white, 380f, 612f, 760f, 84f, BeginConfirmedPlayback);
            MakeButton(confirmPage, "ConfirmBackButton", "暂不观看", 23, new Color(0.16f, 0.23f, 0.38f, 0.96f), Soft, 660f, 720f, 200f, 54f, ShowHub);
            confirmFoot = Label(confirmPage, "ConfirmFoot", "只有看到播放结束并进入领奖结果页，才会发放复活卡", 21, Gold, 0f, 812f, 1520f, 40f, TextAnchor.MiddleCenter, FontStyle.Bold);
            Label(confirmPage, "LocalNote", "本地演示广告 · 非真实第三方投放 · 视频为原创游戏主题短片", 18, Dim, 0f, 870f, 1520f, 30f);
        }

        void BuildResult()
        {
            resultPage = UiKit.Rect(outer, "ResultPage"); UiKit.Stretch(resultPage);
            resultEyebrow = Label(resultPage, "Eyebrow", "观 看 完 成   /   A D   C O M P L E T E D", 21, Good, 0f, 45f, 1520f, 34f, TextAnchor.MiddleCenter, FontStyle.Bold);
            resultTitle = Label(resultPage, "ResultTitle", "奖励已到账！", 56, Gold, 0f, 96f, 1520f, 80f, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(resultTitle, new Color(0f, 0f, 0f, 0.55f), 3f);
            var glowLine = Box(resultPage, "GlowLine", 610f, 188f, 300f, 2f); var gli = glowLine.gameObject.AddComponent<Image>(); gli.color = new Color(1f, 0.84f, 0.48f, 0.58f); gli.raycastTarget = false;
            resultBig = Label(resultPage, "ResultBig", "♥  +1 复活卡", 66, new Color(1f, 0.68f, 0.72f), 0f, 217f, 1520f, 102f, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(resultBig, new Color(0.20f, 0.04f, 0.09f, 0.82f), 3f);
            resultBody = Label(resultPage, "ResultBody", "今日已领取 1 / 3 张 · 当前持有复活卡 1 张", 28, Main, 0f, 350f, 1520f, 52f, TextAnchor.MiddleCenter, FontStyle.Bold);
            resultFoot = Label(resultPage, "ResultFoot", "本条已计入今日次数；继续观看下一条原创短片将依次轮播", 22, Soft, 0f, 420f, 1520f, 40f, TextAnchor.MiddleCenter);
            resultPrimary = MakeButton(resultPage, "ResultPrimary", "继续看下一条", 30, new Color(0.15f, 0.57f, 0.48f, 0.99f), Color.white, 380f, 553f, 760f, 82f, OnResultPrimary);
            resultPrimaryLabel = resultPrimary.GetComponentInChildren<Text>();
            resultSecondary = MakeButton(resultPage, "ResultSecondary", "返回星轨", 23, new Color(0.16f, 0.23f, 0.38f, 0.96f), Soft, 640f, 665f, 240f, 56f, CloseStation);
            resultSecondaryLabel = resultSecondary.GetComponentInChildren<Text>();
            Label(resultPage, "ResultNote", "奖励由本机 PayServer 账本原子发放 · 每日上限跨登录生效 · 中途退出不发奖", 18, Dim, 0f, 808f, 1520f, 32f);
            Label(resultPage, "ResultBrand", "星轨补给站  ·  本地演示广告", 17, new Color(0.52f, 0.68f, 0.9f, 0.72f), 0f, 865f, 1520f, 28f);
        }

        void BuildPlayer()
        {
            playerRoot = UiKit.Rect(root, "Player"); UiKit.Stretch(playerRoot); Backdrop(playerRoot.gameObject, Color.black);
            var videoGo = new GameObject("RewardAdVideo", typeof(RectTransform));
            var surfaceRt = (RectTransform)videoGo.transform; surfaceRt.SetParent(playerRoot, false);
            surfaceRt.anchorMin = Vector2.zero; surfaceRt.anchorMax = Vector2.one; surfaceRt.offsetMin = Vector2.zero; surfaceRt.offsetMax = Vector2.zero;
            videoSurface = videoGo.AddComponent<RawImage>(); videoSurface.raycastTarget = false; videoSurface.color = Color.white;
            // 保持16:9，两侧/上下留黑而不是拉伸视频。
            var fit = surfaceRt.gameObject.AddComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 16f / 9f;
            videoTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            videoTexture.name = "RewardAdRenderTexture"; videoTexture.Create();
            videoPlayer = videoGo.AddComponent<VideoPlayer>();
            videoPlayer.playOnAwake = false; videoPlayer.isLooping = false; videoPlayer.waitForFirstFrame = true; videoPlayer.skipOnDrop = false;
            videoPlayer.source = VideoSource.Url;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture; videoPlayer.targetTexture = videoTexture;
            videoAudio = videoGo.AddComponent<AudioSource>(); videoAudio.playOnAwake = false; videoAudio.spatialBlend = 0f; videoAudio.volume = 0.92f;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            videoPlayer.controlledAudioTrackCount = 1;
            videoPlayer.EnableAudioTrack(0, true);
            videoPlayer.SetTargetAudioSource(0, videoAudio);
            videoPlayer.errorReceived += OnVideoError;
            videoSurface.texture = videoTexture;
            playerGroup = playerRoot.gameObject.AddComponent<CanvasGroup>(); playerGroup.blocksRaycasts = true;

            var topShade = Box(playerRoot, "TopShade", 0f, 0f, 1920f, 108f);
            var tsi = topShade.gameObject.AddComponent<Image>(); tsi.color = new Color(0.015f, 0.025f, 0.06f, 0.74f); tsi.raycastTarget = false;
            var adBadge = Box(playerRoot, "AdBadge", 48f, 25f, 286f, 52f);
            var abi = UiKit.Image(adBadge, new Color(0.04f, 0.065f, 0.13f, 0.92f)); abi.raycastTarget = false;
            Frame(adBadge, new Color(1f, 0.83f, 0.46f, 0.62f));
            Label(adBadge, "BadgeText", "广告  ·  本地演示", 23, Gold, 0f, 0f, 286f, 52f, TextAnchor.MiddleCenter, FontStyle.Bold);
            playerTitleText = Label(playerRoot, "PlayingTitle", "霜境来信", 31, Main, 360f, 25f, 880f, 52f, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(playerTitleText, new Color(0f, 0f, 0f, 0.85f), 2f);
            exitButton = MakeButton(playerRoot, "ExitAdButton", "退出广告  ✕", 23, new Color(0.38f, 0.12f, 0.17f, 0.93f), new Color(1f, 0.91f, 0.86f), 1648f, 26f, 224f, 54f, RequestExit);

            var bottomShade = Box(playerRoot, "BottomShade", 0f, 855f, 1920f, 225f);
            var bsi = bottomShade.gameObject.AddComponent<Image>(); bsi.color = new Color(0.015f, 0.025f, 0.06f, 0.80f); bsi.raycastTarget = false;
            playerHint = Label(playerRoot, "PlayerHint", "完整看完15秒并进入领奖结果页，才发放1张复活卡 · 中途退出没有奖励", 25, new Color(1f, 0.89f, 0.69f), 100f, 882f, 1720f, 44f, TextAnchor.MiddleLeft, FontStyle.Bold);
            var track = Box(playerRoot, "ProgressTrack", 100f, 947f, 1740f, 12f);
            var tri = track.gameObject.AddComponent<Image>(); tri.sprite = UiSkins.RoundedSolid; tri.type = Image.Type.Sliced; tri.color = new Color(0.7f, 0.8f, 1f, 0.19f); tri.raycastTarget = false;
            progressFill = UiKit.Rect(track, "ProgressFill");
            UiKit.Place(progressFill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 12f));
            var pfi = progressFill.gameObject.AddComponent<Image>(); pfi.sprite = UiSkins.RoundedSolid; pfi.type = Image.Type.Sliced; pfi.color = Gold; pfi.raycastTarget = false;
            countdownText = Label(playerRoot, "Countdown", "正在准备本地演示广告…", 27, Main, 100f, 969f, 620f, 42f, TextAnchor.MiddleLeft, FontStyle.Bold);
            playerReelText = Label(playerRoot, "Reel", "霜境映像 壹 / 叁", 22, Soft, 1040f, 969f, 800f, 42f, TextAnchor.MiddleRight);
            Label(playerRoot, "PlayerNote", "原创主题短片 · 15秒 · 本地演示广告", 17, new Color(0.62f, 0.75f, 0.92f, 0.76f), 100f, 1016f, 1740f, 28f, TextAnchor.MiddleLeft);
        }

        void BuildExitModal()
        {
            var shade = UiKit.Rect(root, "ExitConfirmShade"); UiKit.Stretch(shade); Backdrop(shade.gameObject, new Color(0f, 0.01f, 0.035f, 0.82f));
            exitModal = shade.gameObject;
            var box = UiKit.Rect(shade, "ExitConfirmBox"); UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(850f, 405f));
            var bi = UiKit.Image(box, new Color(0.115f, 0.075f, 0.125f, 0.998f)); bi.raycastTarget = true; Frame(box, new Color(1f, 0.55f, 0.48f, 0.76f));
            Label(box, "ExitTitle", "确定要退出广告吗？", 43, new Color(1f, 0.81f, 0.59f), 0f, 40f, 850f, 65f, TextAnchor.MiddleCenter, FontStyle.Bold);
            exitDetail = Label(box, "ExitDetail", "现在退出不会获得复活卡奖励。\n已观看进度将作废；需重新完整看完15秒才能领取1张。", 26, Main, 55f, 124f, 740f, 92f, TextAnchor.MiddleCenter);
            exitExtra = Label(box, "ExitExtra", "中途退出不扣今日次数 · 当前不会到账", 20, Warn, 0f, 223f, 850f, 34f, TextAnchor.MiddleCenter, FontStyle.Bold);
            exitCancelButton = MakeButton(box, "ContinueWatchingButton", "继续观看", 27, new Color(0.15f, 0.57f, 0.48f, 0.99f), Color.white, 85f, 296f, 320f, 70f, ContinueWatchingAfterPrompt);
            exitConfirmButton = MakeButton(box, "ConfirmExitButton", "确认退出（无奖励）", 25, new Color(0.47f, 0.19f, 0.22f, 0.98f), new Color(1f, 0.89f, 0.8f), 435f, 296f, 330f, 70f, ConfirmExitWithoutReward);
            exitModal.SetActive(false);
        }

        void BuildNoticeModal()
        {
            var shade = UiKit.Rect(root, "NoticeShade"); UiKit.Stretch(shade); Backdrop(shade.gameObject, new Color(0f, 0.01f, 0.035f, 0.83f));
            noticeModal = shade.gameObject;
            var box = UiKit.Rect(shade, "NoticeBox"); UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 430f));
            var bi = UiKit.Image(box, new Color(0.07f, 0.10f, 0.19f, 0.999f)); bi.raycastTarget = true; Frame(box, new Color(0.65f, 0.82f, 1f, 0.54f));
            noticeTitleText = Label(box, "NoticeTitle", "", 42, Gold, 0f, 36f, 900f, 68f, TextAnchor.MiddleCenter, FontStyle.Bold);
            noticeBodyText = Label(box, "NoticeBody", "", 26, Main, 70f, 120f, 760f, 140f, TextAnchor.MiddleCenter);
            noticeButton = MakeButton(box, "NoticeButton", "知道了", 28, new Color(0.22f, 0.44f, 0.72f, 0.99f), Color.white, 280f, 315f, 340f, 72f, DismissNotice);
            noticeButtonLabel = noticeButton.GetComponentInChildren<Text>();
            noticeModal.SetActive(false);
        }

        // ======================================================== open / refresh

        public void Open()
        {
            if (Flow == null) return;
            IsOpen = true;
            gameObject.SetActive(true);
            bornAt = Time.unscaledTime;
            exitModal.SetActive(false); noticeModal.SetActive(false);
            playerRoot.gameObject.SetActive(false); outer.gameObject.SetActive(true);
            busy = false; LastReply = null; lastResultWasLimit = lastResultWasSuccess = lastResultDeferred = lastResultWasNoRewardView = false;
            ShowHub();
            Debug.Log("[RewardAd] OPEN nextIndex=" + Flow.NextIndex + " claimedToday=" + RewardAdAccount.ClaimedToday + "/3 hasPending=" + RewardAdAccount.HasPendingClaim);
            RefreshOpeningAsync().Forget();
        }

        async UniTaskVoid RefreshOpeningAsync()
        {
            string user = Account.CurrentUser;
            if (!Account.IsLoggedIn) return;
            try
            {
                var r = await RewardAdAccount.RefreshStatusAsync(user);
                if (!IsOpen || this == null || Account.CurrentUser != user) return;
                if (r != null && r.ok)
                {
                    RefreshHub();
                    if (onChanged != null) onChanged();
                    if (RewardAdAccount.HasPendingClaim)
                    {
                        hubStatus.text = "发现一条已看完但尚未到账的奖励，正在自动补发…";
                        await ResumePendingInternalAsync(user);
                    }
                }
                else if (r != null)
                {
                    hubStatus.text = "今日次数核对失败：" + (r.error ?? "服务暂不可用") + " · 稍后会自动重试";
                }
            }
            catch (Exception e) { if (this != null) Debug.LogWarning("[RewardAd] refresh " + e.Message); }
        }

        int DisplayedClaimCount
        {
            get
            {
                if (LastReply != null && (LastReply.ok || LastReply.code == "daily_limit" || LastReply.code == "inventory_cap"))
                    return Mathf.Clamp(LastReply.claimedToday, 0, RewardAdAccount.DailyLimit);
                return RewardAdAccount.ClaimedToday;
            }
        }

        void RefreshHub()
        {
            if (hubReviveCount == null) return;
            int claimed = DisplayedClaimCount;
            int remain = Mathf.Max(0, RewardAdAccount.DailyLimit - claimed);
            hubReviveCount.text = "♥  " + ShopAccount.ReviveCards + " 张";
            hubProgress.text = claimed + " / " + RewardAdAccount.DailyLimit;
            string pips = "";
            for (int i = 0; i < RewardAdAccount.DailyLimit; i++) { if (i > 0) pips += "  "; pips += i < claimed ? "♥" : "◇"; }
            hubPipsText.text = pips;
            hubPipsText.color = claimed >= RewardAdAccount.DailyLimit ? new Color(1f, 0.67f, 0.68f, 1f) : new Color(0.82f, 0.87f, 0.96f, 0.9f);
            if (!Account.IsLoggedIn)
            {
                hubProgress.text = "未登录";
                hubPipsText.text = "◇  ◇  ◇";
                hubPipsText.color = new Color(0.65f, 0.73f, 0.88f, 0.62f);
                hubPrimary.interactable = true;
                hubPrimaryLabel.text = "观看广告（未登录 · 本次无奖励）";
                hubPrimary.targetGraphic.color = new Color(0.22f, 0.44f, 0.72f, 0.99f);
                hubStatus.text = "当前未登录：仍可欣赏三条原创短片；观看不会发放复活卡，登录后才可领取";
            }
            else if (claimed >= RewardAdAccount.DailyLimit)
            {
                hubPrimary.interactable = true;
                hubPrimaryLabel.text = "观看广告 · 今日已领满（仍可看）";
                hubPrimary.targetGraphic.color = new Color(0.22f, 0.44f, 0.72f, 0.99f);
                hubStatus.text = "今日 3 / 3 张已领满 · 仍可观看三条原创短片，观看不再发卡、不增加次数 · 明日 0 点刷新";
            }
            else
            {
                hubPrimary.interactable = true;
                hubPrimaryLabel.text = "观看广告 · 领取复活卡（剩 " + remain + " 次）";
                hubPrimary.targetGraphic.color = new Color(0.15f, 0.57f, 0.48f, 0.99f);
                hubStatus.text = "三条原创短片轮播  ·  完整看完15秒才计奖  ·  中途退出没有奖励";
            }
            for (int i = 0; i < thumbs.Length; i++)
            {
                bool active = i == Flow.NextIndex;
                thumbs[i].color = active ? Color.white : new Color(0.62f, 0.68f, 0.8f, 0.55f);
                cardTitles[i].color = active ? Main : new Color(0.68f, 0.73f, 0.84f, 0.8f);
                cardStates[i].text = active ? "下一条" : "候播";
                cardStates[i].color = active ? Gold : Dim;
                Color ac = i == 0 ? AccentA : i == 1 ? AccentB : AccentC;
                cardEdges[i].color = new Color(ac.r, ac.g, ac.b, active ? 0.98f : 0.24f);
            }
        }

        void ShowHub()
        {
            if (Flow.Phase == RewardAdPhase.Playing) return;
            exitModal.SetActive(false); noticeModal.SetActive(false);
            playerRoot.gameObject.SetActive(false); outer.gameObject.SetActive(true);
            hubPage.gameObject.SetActive(true); confirmPage.gameObject.SetActive(false); resultPage.gameObject.SetActive(false);
            RefreshHub();
        }

        // ======================================================== hub actions

        public void OnHubWatch()
        {
            if (busy) return;
            if (Account.IsLoggedIn && RewardAdAccount.HasPendingClaim)
            {
                hubStatus.text = "正在补发上一条已看完广告的奖励…";
                ResumePendingInternalAsync(Account.CurrentUser).Forget();
                return;
            }
            var next = Flow.PeekNext();
            CurrentCreative = next;
            bool rewardEligible = Account.IsLoggedIn && DisplayedClaimCount < RewardAdAccount.DailyLimit;
            confirmTitle.text = rewardEligible ? "即将播放 · " + next.title : "仍可观看 · " + next.title;
            confirmSubtitle.text = next.subtitle;
            Color accent = Flow.NextIndex == 0 ? AccentA : Flow.NextIndex == 1 ? AccentB : AccentC;
            confirmSubtitle.color = accent;
            confirmAccent.color = rewardEligible ? Gold : new Color(0.69f, 0.88f, 1f, 1f);
            confirmAccent.text = rewardEligible
                ? next.reelLabel.ToUpperInvariant() + "   /   观 看 前 请 确 认"
                : "今 日 奖 励 已 领 满   /   仍 可 观 看 · 无 奖 励";
            confirmWarning.text = rewardEligible
                ? "！ 中途退出、关闭广告或退出游戏：本次没有奖励"
                : "！ 本次为无奖励观看：无论看完或中途退出，都不会发放复活卡";
            if (rewardEligible)
            {
                confirmRule1.text = "◆  完整看完 15 秒后，可领取 1 张复活卡";
                confirmRule2.text = "◆  每条广告只奖励 1 张；每日最多领取 3 张";
                confirmRule1.color = new Color(0.62f, 0.95f, 0.83f);
                confirmRule2.color = new Color(0.62f, 0.95f, 0.83f);
                confirmRule4.text = "◆  中途退出不扣今日次数；重新完整看完 15 秒后可领取";
                confirmFoot.text = "只有看到播放结束并进入领奖结果页，才会发放复活卡";
                SetButtonText(confirmStartButton, "开始观看（15秒）");
            }
            else
            {
                if (Account.IsLoggedIn)
                {
                    confirmRule1.text = "◆  今日已领取 " + DisplayedClaimCount + " / 3 张复活卡，已达每日领取上限";
                    confirmRule2.text = "◆  仍可观看本条原创短片；完整看完也不会获得复活卡或增加次数";
                    confirmRule4.text = "◆  本次不生成领奖请求；不扣余额，也不影响明日 0 点刷新额度";
                    confirmFoot.text = "本次是无奖励观看 · 看完只记为完整观看并轮播下一条 · 不会到账";
                }
                else
                {
                    confirmRule1.text = "◆  当前未登录账号，本次观看没有复活卡奖励";
                    confirmRule2.text = "◆  你仍可观看本条原创短片；完整看完也不会获得复活卡或增加次数";
                    confirmRule4.text = "◆  本次不生成领奖请求、不改存档；登录后仍可按当日额度领取";
                    confirmFoot.text = "本次是无奖励观看 · 登录账号后才可领取每日最多 3 张复活卡";
                }
                confirmRule1.color = new Color(1f, 0.83f, 0.62f);
                confirmRule2.color = Soft;
                SetButtonText(confirmStartButton, "仍然观看（本次无奖励）");
            }
            hubPage.gameObject.SetActive(false); confirmPage.gameObject.SetActive(true); resultPage.gameObject.SetActive(false);
            Debug.Log("[RewardAd] CONFIRM_SHOWN nextIndex=" + Flow.NextIndex + " id=" + next.id + " warning=true rewardEligible=" + rewardEligible + " loggedIn=" + Account.IsLoggedIn + " claimedToday=" + DisplayedClaimCount + "/3");
        }

        // ======================================================== playback

        public void BeginConfirmedPlayback()
        {
            if (busy) return;
            if (Account.IsLoggedIn && RewardAdAccount.HasPendingClaim) { ResumePendingInternalAsync(Account.CurrentUser).Forget(); return; }
            // 未登录、每日领满甚至服务端随后判定超限，都只失去领奖资格，不剥夺观看权。
            bool rewardEligible = Account.IsLoggedIn && DisplayedClaimCount < RewardAdAccount.DailyLimit;
            var session = Flow.BeginNext(rewardEligible);
            if (session == null) return;
            activeSessionId = session.sessionId; CurrentCreative = session.creative; LastReply = null;
            playbackStarted = false; completionHandled = false; LastPlaybackSeconds = 0f;
            confirmPage.gameObject.SetActive(false); resultPage.gameObject.SetActive(false); hubPage.gameObject.SetActive(false);
            outer.gameObject.SetActive(false); playerRoot.gameObject.SetActive(true);
            exitButton.gameObject.SetActive(true);
            playerTitleText.text = CurrentCreative.title;
            playerReelText.text = CurrentCreative.reelLabel + "  ·  " + CurrentCreative.subtitle;
            playerHint.text = session.rewardEligible
                ? "完整看完15秒并进入领奖结果页，才发放1张复活卡 · 中途退出没有奖励"
                : "本次为无奖励观看 · 可以完整欣赏本条短片；看完或中途退出都不会发放复活卡、不会增加次数";
            countdownText.text = "正在准备本地演示广告…（15秒）";
            progressFill.sizeDelta = new Vector2(0f, 12f);
            CaptureAndMuteMenuAudio();
            try
            {
                videoPlayer.Stop();
                videoPlayer.url = provider.GetMediaPath(CurrentCreative);
                videoPlayer.targetTexture = videoTexture;
                videoPlayer.timeReference = VideoTimeReference.InternalTime;
                videoPlayer.Prepare();
            }
            catch (Exception e) { OnVideoFailure("准备视频失败：" + e.Message); return; }
            Debug.Log("[RewardAd] PLAY_START index=" + session.creativeIndex + " id=" + CurrentCreative.id + " duration=" + CurrentCreative.durationSeconds + " session=" + activeSessionId);
        }

        public void RequestExit()
        {
            if (Flow == null || Flow.Phase != RewardAdPhase.Playing) return;
            if (videoPlayer.isPlaying) videoPlayer.Pause();
            if (CurrentSessionRewardEligible)
            {
                exitDetail.text = "现在退出不会获得复活卡奖励。\n已观看 " + LastPlaybackSeconds.ToString("0.0") + " / 15.0 秒，退出后本次进度作废；\n需重新完整看完15秒才能领取1张。";
                exitExtra.text = "中途退出不扣今日次数 · 当前不会到账";
            }
            else
            {
                exitDetail.text = "本次是无奖励观看，退出不会损失领取次数。\n已观看 " + LastPlaybackSeconds.ToString("0.0") + " / 15.0 秒，退出后本次进度作废；\n重看完整也不会额外发放复活卡。";
                exitExtra.text = "观看不会发放复活卡 · 不改变今日已领记录或余额";
            }
            exitModal.SetActive(true);
            Debug.Log("[RewardAd] EXIT_PROMPT watched=" + LastPlaybackSeconds.ToString("0.0") + " warning=no_reward rewardEligible=" + CurrentSessionRewardEligible);
        }

        public void ContinueWatchingAfterPrompt()
        {
            if (!IsOpen || Flow.Phase != RewardAdPhase.Playing) return;
            exitModal.SetActive(false);
            if (videoPlayer.isPrepared && !videoPlayer.isPlaying) videoPlayer.Play();
            Debug.Log("[RewardAd] EXIT_CANCELLED_CONTINUE session=" + activeSessionId);
        }

        public void ConfirmExitWithoutReward()
        {
            if (!IsOpen) return;
            exitModal.SetActive(false);
            bool rewardEligible = Flow.Session != null && Flow.Session.rewardEligible;
            if (Flow.Phase == RewardAdPhase.Playing) Flow.CancelNoReward();
            StopPlaybackAndRestoreAudio();
            Debug.Log("[RewardAd] MID_EXIT_NO_REWARD session=" + activeSessionId + " watched=" + LastPlaybackSeconds.ToString("0.0") + " reward=0");
            ShowHub();
            LastNoticeTitle = "已退出广告 · 本次没有奖励";
            if (rewardEligible)
                ShowNotice(LastNoticeTitle, "中途退出不会获得复活卡。\n本次已观看 " + LastPlaybackSeconds.ToString("0.0") + " 秒，不发奖、也不扣今日次数。\n需要从开头重新完整看完15秒，才可领取1张复活卡。", delegate { if (IsOpen) ShowHub(); }, "返回补给站");
            else
                ShowNotice(LastNoticeTitle, "本次为无奖励观看，中途退出不会损失领取次数。\n已观看 " + LastPlaybackSeconds.ToString("0.0") + " 秒，不会发放复活卡。\n今日已领记录、余额与每日次数均保持不变。", delegate { if (IsOpen) ShowHub(); }, "返回补给站");
        }

        void CaptureAndMuteMenuAudio()
        {
            if (menuAudioCaptured) return;
            var rootAudio = GameObject.Find("MenuAudio");
            menuSources.Clear(); menuVolumes.Clear();
            if (rootAudio != null) foreach (var s in rootAudio.GetComponentsInChildren<AudioSource>(true)) { menuSources.Add(s); menuVolumes.Add(s.volume); s.volume = 0f; }
            menuAudioCaptured = true;
        }

        void RestoreMenuAudio()
        {
            if (!menuAudioCaptured) return;
            for (int i = 0; i < menuSources.Count; i++) if (menuSources[i] != null) menuSources[i].volume = menuVolumes[i];
            menuAudioCaptured = false;
        }

        void StopPlaybackAndRestoreAudio()
        {
            if (videoPlayer != null) { try { videoPlayer.Stop(); } catch { } }
            playbackStarted = false;
            RestoreMenuAudio();
        }

        void OnVideoError(VideoPlayer source, string message)
        {
            if (Flow == null || Flow.Phase != RewardAdPhase.Playing) return;
            OnVideoFailure("video error: " + message);
        }

        void OnVideoFailure(string message)
        {
            Debug.LogWarning("[RewardAd] VIDEO_FAIL " + message + " · 不发奖");
            if (Flow.Phase == RewardAdPhase.Playing) Flow.CancelNoReward();
            StopPlaybackAndRestoreAudio();
            ShowHub();
            ShowNotice("广告播放失败 · 未发放奖励", "本地演示视频无法播放或解码异常，本次不计奖、不扣次数。\n请确认使用完整解压的新版目录（StreamingAssets/Ads 三个mp4齐全），或重新解压后再试。\n" + message, null, "知道了");
        }

        void UpdatePlayerVisuals()
        {
            if (Flow.Phase != RewardAdPhase.Playing) return;
            if (!videoPlayer.isPrepared)
            {
                countdownText.text = "正在准备本地演示广告…（15秒）";
                return;
            }
            if (!playbackStarted)
            {
                playbackStarted = true;
                videoPlayer.Play();
                Debug.Log("[RewardAd] VIDEO_PLAYING index=" + DisplayedCreativeIndex + " length=" + videoPlayer.length.ToString("0.000") + " width=" + videoPlayer.width + " height=" + videoPlayer.height + " audioTracks=" + videoPlayer.audioTrackCount + " session=" + activeSessionId);
            }
            double t = Math.Max(0.0, videoPlayer.time);
            double length = videoPlayer.length > 0.01 ? videoPlayer.length : 15.0;
            LastPlaybackSeconds = Mathf.Min(15f, (float)t);
            float remain = Mathf.Max(0f, (float)length - (float)t);
            countdownText.text = "剩余 " + remain.ToString("0.0") + " 秒  ·  已观看 " + Mathf.Min(15f, (float)t).ToString("0.0") + " / 15.0";
            float frac = Mathf.Clamp01((float)(t / length));
            progressFill.sizeDelta = new Vector2(progressFullWidth * frac, 12f);
            if (completionHandled) return;

            // 只认 VideoPlayer 的真实帧/真实播放时间。暂停、退出确认、解码失败都不会满足。
            bool finalFrame = videoPlayer.frameCount > 0 && videoPlayer.frame >= (long)videoPlayer.frameCount - 1;
            bool finalTime = t >= length - 0.055 && !videoPlayer.isPlaying && t > 1.0;
            if (finalFrame || finalTime)
            {
                if (videoPlayer.isPlaying) videoPlayer.Pause();
                if (Flow.ReportPlaybackProgress(length <= 0 ? 15.0 : length) || Flow.Complete())
                {
                    completionHandled = true;
                    LastPlaybackSeconds = 15f;
                    progressFill.sizeDelta = new Vector2(progressFullWidth, 12f);
                    countdownText.text = "剩余 0.0 秒  ·  完整观看完成";
                    RewardAdSession completed = Flow.Session;
                    Debug.Log("[RewardAd] VIDEO_COMPLETED index=" + completed.creativeIndex + " id=" + completed.creative.id + " watched=" + completed.maxObservedSeconds.ToString("0.000") + " length=" + length.ToString("0.000") + " frames=" + videoPlayer.frameCount + " session=" + completed.sessionId + " rewardEligible=" + completed.rewardEligible);
                    if (completed.rewardEligible) ClaimAfterCompletionAsync(completed).Forget();
                    else
                    {
                        ShowNoRewardCompletion(completed);
                        Debug.Log("[RewardAd] WATCHED_NO_REWARD index=" + completed.creativeIndex + " nextIndex=" + Flow.NextIndex + " claimedToday=" + DisplayedClaimCount + "/3 reviveCards=" + ShopAccount.ReviveCards + " pending=" + RewardAdAccount.HasPendingClaim + " claimRequestCreated=false");
                        if (onChanged != null) onChanged();
                    }
                }
            }
        }

        // ======================================================== reward delivery / result

        async UniTaskVoid ClaimAfterCompletionAsync(RewardAdSession session)
        {
            busy = true;
            string user = Account.CurrentUser;
            string rid = RewardAdAccount.EnsurePendingClaim();
            LastReply = null;
            ShowResultWorking("正在发放观看奖励…", "正在请求本机 PayServer 原子记入 1 张复活卡，请稍候。");
            ShopAdRewardReply reply;
            try { reply = await RewardAdAccount.DeliverAsync(user, rid); }
            catch (Exception e) { reply = new ShopAdRewardReply { ok = false, code = "exception", error = e.Message }; }
            if (this == null || !IsOpen || Flow.Session != session) return;
            busy = false; LastReply = reply;
            Debug.Log("[RewardAd] CLAIM_REPLY session=" + session.sessionId + " code=" + (reply != null ? reply.code : "null") + " ok=" + (reply != null && reply.ok) + " rewarded=" + (reply != null && reply.rewarded) + " claimedToday=" + (reply != null ? reply.claimedToday : -1) + " walletCards=" + (reply != null && reply.wallet != null ? reply.wallet.reviveCards : -1) + " repeated=" + (reply != null && reply.repeated));
            if (reply != null && reply.ok && reply.rewarded)
            {
                Flow.MarkRewardGranted(session.sessionId);
                ShowRewardSuccess("奖励已到账！", "♥  +1 复活卡", reply, false);
                Debug.Log("[RewardAd] REWARD_GRANTED index=" + session.creativeIndex + " nextIndex=" + Flow.NextIndex + " claimedToday=" + reply.claimedToday + "/3 reviveCards=" + ShopAccount.ReviveCards);
            }
            else if (reply != null && reply.code == "daily_limit")
            {
                Flow.MarkDailyLimit(session.sessionId);
                ShowLimitResult();
                Debug.Log("[RewardAd] LIMIT_REJECTED_BY_SERVER claimed=" + reply.claimedToday + "/3 reward=0");
            }
            else
            {
                Flow.MarkRewardDeferred(session.sessionId);
                string why = reply != null && !string.IsNullOrEmpty(reply.error) ? reply.error : "本机PayServer暂未确认";
                ShowResultDeferred(why);
                Debug.Log("[RewardAd] REWARD_DEFERRED pending=" + RewardAdAccount.HasPendingClaim + " error=" + why);
            }
            if (onChanged != null) onChanged();
        }

        async UniTask ResumePendingInternalAsync(string user)
        {
            if (busy) return;
            busy = true; LastReply = null;
            ShopAdRewardReply reply;
            try { reply = await RewardAdAccount.ResumePendingAsync(user); }
            catch (Exception e) { reply = new ShopAdRewardReply { ok = false, code = "exception", error = e.Message }; }
            if (this == null || !IsOpen || Account.CurrentUser != user) return;
            busy = false; LastReply = reply;
            if (reply == null) { RefreshHub(); return; }
            Debug.Log("[RewardAd] RESUME_PENDING code=" + reply.code + " ok=" + reply.ok + " rewarded=" + reply.rewarded + " repeated=" + reply.repeated + " claimedToday=" + reply.claimedToday);
            if (reply.ok && reply.rewarded)
            {
                ShowRewardSuccess("已补发观看奖励！", "♥  +1 复活卡", reply, true);
                Debug.Log("[RewardAd] REWARD_RECOVERED claimedToday=" + reply.claimedToday + "/3 reviveCards=" + ShopAccount.ReviveCards);
            }
            else if (reply.code == "daily_limit") { ShowLimitResult(); }
            else { ShowResultDeferred(reply.error ?? "本机PayServer暂未确认"); }
            if (onChanged != null) onChanged();
        }

        void PrepareResultPage(Color eyebrow, string eyebrowText, string title, Color titleColor, string big, Color bigColor)
        {
            exitModal.SetActive(false); noticeModal.SetActive(false);
            playerRoot.gameObject.SetActive(false); outer.gameObject.SetActive(true);
            hubPage.gameObject.SetActive(false); confirmPage.gameObject.SetActive(false); resultPage.gameObject.SetActive(true);
            resultEyebrow.text = eyebrowText; resultEyebrow.color = eyebrow;
            resultTitle.text = title; resultTitle.color = titleColor;
            resultBig.text = big; resultBig.color = bigColor;
        }

        void ShowResultWorking(string title, string body)
        {
            lastResultWasLimit = lastResultWasSuccess = lastResultDeferred = lastResultWasNoRewardView = false;
            PrepareResultPage(Soft, "观 看 完 成   /   ＡＷＡＩＴＩＮＧ   R E W A R D", title, Main, "…", Soft);
            resultBody.text = body; resultFoot.text = "已保留本次观看完成记录；临时断线不会要求重看";
            resultPrimary.interactable = false; resultPrimaryLabel.text = "正在发放…"; resultSecondary.gameObject.SetActive(false);
        }

        void ShowRewardSuccess(string title, string big, ShopAdRewardReply reply, bool recovered)
        {
            lastResultWasSuccess = true; lastResultWasLimit = lastResultDeferred = lastResultWasNoRewardView = false;
            PrepareResultPage(new Color(0.5f, 1f, 0.82f), recovered ? "观 看 记 录 已 确 认   /   R E C O V E R E D" : "观 看 完 成   /   A D   C O M P L E T E D", title, Gold, big, new Color(1f, 0.68f, 0.72f));
            int claimed = reply != null && reply.ok ? reply.claimedToday : RewardAdAccount.ClaimedToday;
            int remain = Mathf.Max(0, RewardAdAccount.DailyLimit - claimed);
            resultBody.text = "今日已领取 " + claimed + " / 3 张  ·  当前持有复活卡 " + ShopAccount.ReviveCards + " 张";
            resultFoot.text = remain > 0 ? "还可在今日领取 " + remain + " 张；下一条原创短片已排好，继续看将自动轮播" : "今日 3 张已全部领取完毕 · 明日 0 点刷新额度；领满后仍可继续观看，只是不再发卡";
            resultSecondary.gameObject.SetActive(true);
            resultSecondaryLabel.text = "返回星轨";
            // 领满不是观看终点：主按钮保持可用，下一条将以“无奖励观看”确认页继续。
            resultPrimary.interactable = true;
            resultPrimaryLabel.text = remain > 0 ? "继续看下一条（剩 " + remain + " 次）" : "继续欣赏下一条（无奖励）";
            resultPrimary.targetGraphic.color = remain > 0 ? new Color(0.15f, 0.57f, 0.48f, 0.99f) : new Color(0.22f, 0.44f, 0.72f, 0.99f);
        }

        void ShowResultDeferred(string why)
        {
            lastResultDeferred = true; lastResultWasSuccess = lastResultWasLimit = lastResultWasNoRewardView = false;
            PrepareResultPage(Gold, "观 看 完 成   /   R E W A R D   P E N D I N G", "已看完 · 奖励待发放", Gold, "♥  +1 复活卡（待入账）", new Color(1f, 0.78f, 0.62f));
            resultBody.text = "观看记录已保留，不会要求重新看广告；可在网络/本机服务恢复后重试领取。\n" + why;
            resultFoot.text = "当前尚未到账：下方“重试领奖”使用同一请求编号，服务端幂等不会重复发卡";
            resultSecondary.gameObject.SetActive(true); resultSecondaryLabel.text = "返回星轨";
            resultPrimary.interactable = true; resultPrimary.targetGraphic.color = new Color(0.24f, 0.46f, 0.75f, 0.99f);
            resultPrimaryLabel.text = "重试领奖";
        }

        void ShowLimitResult()
        {
            lastResultWasLimit = true; lastResultWasSuccess = lastResultDeferred = lastResultWasNoRewardView = false;
            PrepareResultPage(Warn, "每 日 上 限   /   D A I L Y   L I M I T", "今日已达领取上限", new Color(1f, 0.76f, 0.59f), "今日 3 / 3 张已领满", new Color(1f, 0.73f, 0.63f));
            resultBody.text = "每个账号每天最多领取 3 张复活卡，本次未增加复活卡。\n服务端拒绝超出上限的领奖；明日 0 点自动刷新额度。";
            resultFoot.text = "当前持有复活卡仍为 " + ShopAccount.ReviveCards + " 张 · 不会扣次数或余额";
            resultSecondary.gameObject.SetActive(false); resultPrimary.interactable = true;
            resultPrimary.targetGraphic.color = new Color(0.24f, 0.38f, 0.57f, 0.98f);
            resultPrimaryLabel.text = "返回补给站 · 仍可继续观看";
        }

        /// <summary>领满/未登录时真实播放结束：记录完成并轮播，但没有领奖请求、没有pending、钱包与次数不变。</summary>
        void ShowNoRewardCompletion(RewardAdSession session)
        {
            lastResultWasNoRewardView = true; lastResultWasSuccess = lastResultWasLimit = lastResultDeferred = false;
            bool guest = !Account.IsLoggedIn;
            PrepareResultPage(new Color(0.55f, 0.82f, 1f), "无 奖 励 观 看   /   W A T C H E D   ·   N O   R E W A R D", "完整观看 · 本次无奖励", Main, guest ? "未登录 · 本次无奖励" : "今日奖励 " + DisplayedClaimCount + " / 3 已领满", Gold);
            resultBody.text = guest
                ? "你已完整看完《" + session.creative.title + "》，但当前未登录账号，本次不发放复活卡。\n没有创建领奖请求，不会改动任何账号进度或余额。"
                : "你已完整看完《" + session.creative.title + "》，但今日 3 张奖励已领满，本次不增加复活卡；当前仍持有 " + ShopAccount.ReviveCards + " 张。\n没有创建领奖请求，也不会扣除余额或改变今日已领次数。";
            resultFoot.text = guest ? "仍可继续观看下一条原创短片；登录账号后可按每日最多 3 张领取" : "仍可继续观看下一条原创短片，三条照常轮播；明日 0 点刷新领取额度";
            resultSecondary.gameObject.SetActive(true); resultSecondaryLabel.text = "返回星轨";
            resultPrimary.interactable = true; resultPrimary.targetGraphic.color = new Color(0.22f, 0.44f, 0.72f, 0.99f);
            resultPrimaryLabel.text = "继续欣赏下一条（无奖励）";
        }

        public void OnResultPrimary()
        {
            if (busy) return;
            if (lastResultDeferred)
            {
                if (!Account.IsLoggedIn) return;
                ResumePendingInternalAsync(Account.CurrentUser).Forget();
                return;
            }
            // 成功、领满后的纯观看、服务端拒绝：都只回补给站；即使领满也仍可从那里继续观看。
            ShowHub();
        }

        // ======================================================== notice / close / update

        void ShowNotice(string title, string body, Action afterDismiss, string button = "知道了")
        {
            LastNoticeTitle = title;
            noticeTitleText.text = title;
            noticeBodyText.text = body;
            noticeButtonLabel.text = button;
            noticeCallback = afterDismiss;
            noticeModal.SetActive(true);
            noticeModal.transform.SetAsLastSibling();
            Debug.Log("[RewardAd] NOTICE title=" + title + " body=" + (body ?? "").Replace("\n", " / "));
        }

        public void DismissNotice()
        {
            if (noticeModal == null || !noticeModal.activeSelf) return;
            noticeModal.SetActive(false);
            var cb = noticeCallback; noticeCallback = null;
            if (cb != null) cb();
        }

        public void CloseStation()
        {
            if (!IsOpen || busy) return;
            if (Flow.Phase == RewardAdPhase.Playing) return; // 播放中只能走退出确认
            if (Flow.Phase == RewardAdPhase.CompletedAwaitingReward) return;
            StopPlaybackAndRestoreAudio();
            exitModal.SetActive(false); noticeModal.SetActive(false);
            playerRoot.gameObject.SetActive(false); outer.gameObject.SetActive(true);
            IsOpen = false;
            if (onClosed != null) onClosed();
            gameObject.SetActive(false);
            Debug.Log("[RewardAd] CLOSED nextIndex=" + Flow.NextIndex + " claimedToday=" + RewardAdAccount.ClaimedToday + "/3");
        }

        void Update()
        {
            if (!IsOpen) return;
            // 原生日志/自动化可确认：本帧仍是打开且当前激活面板；防止淡入占位。
            if (exitModal.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) ContinueWatchingAfterPrompt();
                return;
            }
            if (noticeModal.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) DismissNotice();
                return;
            }
            if (Flow.Phase == RewardAdPhase.Playing) { UpdatePlayerVisuals(); return; }
            if (!busy && Input.GetKeyDown(KeyCode.Escape))
            {
                if (confirmPage.gameObject.activeSelf) ShowHub();
                else if (hubPage.gameObject.activeSelf || resultPage.gameObject.activeSelf) CloseStation();
            }
        }
    }
}
