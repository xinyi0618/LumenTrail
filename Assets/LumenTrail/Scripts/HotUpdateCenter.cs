using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 热更新入口与中心面板（仅挂主菜单，纯增量 UI，不改动原来的页签/关卡/商城流程）。
    /// 自动静默检查清单 → 手动选择版本安装 → 校验/应用 → 重载主菜单即看到新内容。
    /// </summary>
    public class HotUpdateCenter : MonoBehaviour
    {
        // 跟随 HotUpdateTheme.ApplyMenuPalette() 的主题色，同一个热更中心在圣诞/跨年/新春下各有主题调色。
        static Color Gold { get { return UiKit.Gold; } }
        static Color TextDim { get { return UiKit.TextDim; } }
        static Color PanelCol { get { var c = Color.Lerp(UiKit.Panel, UiKit.Ink, 0.48f); c.a = 0.985f; return c; } }
        static Color Dimmed(Color c, float f) { return new Color(c.r * f, c.g * f, c.b * f, c.a); }

        Button entryButton;
        RectTransform hostCanvas;
        Text entryLabel;
        Canvas panelCanvas;
        RectTransform panelBox;
        RectTransform listRoot;
        Text panelStatus;
        Button latestButton;
        Text latestLabel;
        Button codeApplyButton;
        Button codeResetButton;
        bool codeBusy;
        Text previewTitle;
        Text previewSlogan;
        Text previewTip;
        Image previewBanner;
        Text previewEmpty;
        bool busy;
        bool checking;
        string notice = "";
        bool noticeError;

        public static HotUpdateCenter Mount(RectTransform menuRoot)
        {
            HotUpdateRuntime.EnsureLoaded();
            var go = new GameObject("HotUpdateCenter");
            go.transform.SetParent(menuRoot, false);
            var c = go.AddComponent<HotUpdateCenter>();
            c.BuildEntry(menuRoot);
            return c;
        }

        void Start()
        {
            if (HotUpdateRuntime.Config != null && HotUpdateRuntime.Config.autoCheck && !string.IsNullOrEmpty(HotUpdateRuntime.ManifestUrl))
            {
                bool started;
                HotUpdateRuntime.EnsureLocalDemoServer(out started);
                StartCoroutine(AutoCheckSoon(started));
            }
        }

        IEnumerator AutoCheckSoon(bool demoServerStarted)
        {
            if (demoServerStarted) yield return new WaitForSecondsRealtime(0.45f);
            yield return CheckRoutine(true);
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));
            return rt;
        }

        void BuildEntry(RectTransform root)
        {
            hostCanvas = root;
            var rt = Box(root, "HotUpdateEntry", 30f, 226f, 310f, 56f);
            UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -226f), new Vector2(310f, 56f));
            var ec = UiKit.PanelHi; ec.a = 0.96f;
            var bg = UiKit.Image(rt, ec);
            bg.sprite = UiSkins.RoundedSolid;
            bg.type = Image.Type.Sliced;
            entryButton = rt.gameObject.AddComponent<Button>();
            entryButton.targetGraphic = bg;
            var colors = entryButton.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(1.16f, 1.16f, 1.16f); colors.pressedColor = new Color(0.8f, 0.8f, 0.8f); colors.fadeDuration = 0.08f;
            entryButton.colors = colors;
            entryButton.onClick.AddListener(() => { Sound.Play("ui"); OpenPanel(); });

            var iconRt = UiKit.Rect(rt, "SeasonIcon");
            UiKit.Place(iconRt, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(29f, 0f), new Vector2(36f, 36f));
            var icon = iconRt.gameObject.AddComponent<Image>();
            icon.sprite = Art.Get("ui_moon_coin");
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            var labelRt = UiKit.Rect(rt, "Label");
            UiKit.Stretch(labelRt, 52f, 4f, 10f, 4f);
            entryLabel = UiKit.Label(labelRt, "", 20, new Color(1f, 0.94f, 0.78f), TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(entryLabel, new Color(0f, 0f, 0f, 0.72f), 1.8f);
            RefreshEntry();
        }

        void RefreshEntry()
        {
            if (entryLabel == null) return;
            string active = HotUpdateRuntime.ActiveVersion;
            var m = HotUpdateRuntime.LastManifest;
            if (m != null && !string.IsNullOrEmpty(m.latest) && HotUpdateRuntime.IsNewer(m.latest, active))
                entryLabel.text = "热更新 · 发现 " + m.latest;
            else if (HotUpdateRuntime.HasOverrides)
                entryLabel.text = "热更新 · " + active + " 已应用";
            else
                entryLabel.text = "热更新 · 内置 " + active;
        }

        void OpenPanel()
        {
            if (panelCanvas == null) BuildPanel();
            panelCanvas.gameObject.SetActive(true);
            panelCanvas.transform.SetAsLastSibling();
            RefreshPanel();
        }

        void ClosePanel()
        {
            if (panelCanvas != null) panelCanvas.gameObject.SetActive(false);
            RefreshEntry();
        }

        void BuildPanel()
        {
            panelCanvas = UiKit.CreateCanvas("HotUpdateCanvas", 120);
            // 与主菜单 Canvas 同级挂到场景根，而不是挂在菜单 Canvas 或普通 Transform 下：
            // 避免嵌套 ScreenSpaceOverlay 的子 Canvas 继承父级布局导致遮罩/面板被裁切或偏移。
            var hostComponent = hostCanvas != null ? hostCanvas.GetComponent<Canvas>() : null;
            Transform topRoot = hostComponent != null && hostComponent.transform.parent != null ? hostComponent.transform.parent : hostCanvas;
            panelCanvas.transform.SetParent(topRoot, false);
            var overlayRt = UiKit.Rect(panelCanvas.transform, "Overlay");
            UiKit.Stretch(overlayRt);
            var overlay = overlayRt.gameObject.AddComponent<Image>();
            overlay.color = new Color(0.015f, 0.02f, 0.055f, 0.82f);
            overlay.raycastTarget = true;

            panelBox = UiKit.PanelBox(panelCanvas.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1540f, 834f),
                PanelCol, new Color(1f, 0.82f, 0.52f, 0.52f), 2f);
            var box = panelBox;

            var titleRt = Box(box, "Title", 48f, 22f, 900f, 54f);
            var title = UiKit.Label(titleRt, "热更新中心", 38, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(title, new Color(0f, 0f, 0f, 0.7f), 2f);
            var subRt = Box(box, "Subtitle", 50f, 78f, 1020f, 30f);
            UiKit.Label(subRt, "内容热更：美术/文案换肤　＋　HybridCLR 代码热更：经校验的规则 DLL（试点：第一关所需光屑）", 17, TextDim, TextAnchor.MiddleLeft);

            var closeRt = Box(box, "CloseTop", 1410f, 26f, 88f, 42f);
            var closeBtn = UiKit.Button(closeRt, "关闭", 19, new Color(0.22f, 0.25f, 0.38f, 0.96f), UiKit.TextMain);
            closeBtn.onClick.AddListener(() => { Sound.Play("ui"); ClosePanel(); });

            listRoot = Box(box, "VersionList", 48f, 126f, 980f, 542f);
            BuildPreview(box);

            panelStatus = UiKit.Label(Box(box, "Status", 50f, 678f, 1440f, 44f), "", 19, TextDim, TextAnchor.MiddleLeft);

            latestButton = MakeButton(box, "LatestBtn", "一键更新到最新", 21, Dimmed(UiKit.Green, 0.72f), UiKit.TextMain, 50f, 742f, 320f, 56f, null);
            latestLabel = latestButton.GetComponentInChildren<Text>();
            latestButton.onClick.AddListener(() => { Sound.Play("ui"); OnLatestClicked(); });

            var checkBtn = MakeButton(box, "CheckBtn", "检查更新", 20, UiKit.Blue, UiKit.TextMain, 386f, 742f, 210f, 56f, null);
            checkBtn.onClick.AddListener(() => { Sound.Play("ui"); if (!busy && !checking) StartCoroutine(CheckRoutine(false)); });

            var resetBtn = MakeButton(box, "ResetBtn", "恢复内置版本", 20, UiKit.PanelHi, UiKit.GoldSoft, 612f, 742f, 230f, 56f, null);
            resetBtn.onClick.AddListener(() => { Sound.Play("ui"); OnResetClicked(); });

            // 代码热更独立于主题层：原 exe 不变，下载/校验后由 HybridCLR 解释器装载 LumenTrail.HotCode.dll。
            codeApplyButton = MakeButton(box, "CodeApplyBtn", "应用最新代码热更", 18, UiKit.PanelHi, UiKit.Cyan, 858f, 742f, 290f, 56f, null);
            codeApplyButton.onClick.AddListener(() => { Sound.Play("ui"); if (!busy && !checking && !codeBusy) StartCoroutine(OnCodeLatestClicked()); });
            codeResetButton = MakeButton(box, "CodeResetBtn", "恢复内置规则", 18, UiKit.PanelHi, UiKit.GoldSoft, 1158f, 742f, 170f, 56f, null);
            codeResetButton.onClick.AddListener(() => { Sound.Play("ui"); if (!busy && !checking && !codeBusy) OnCodeResetClicked(); });
            var footRt = Box(box, "Footer", 1336f, 742f, 190f, 56f);
            var foot = UiKit.Label(footRt, "HybridCLR · SHA-256\n不改/不重装原 exe", 13, TextDim, TextAnchor.MiddleRight);
            foot.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        void BuildPreview(RectTransform box)
        {
            var pre = UiKit.Rect(box, "PreviewBox");
            UiKit.Place(pre, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1050f, -126f), new Vector2(442f, 542f));
            var bg = pre.gameObject.AddComponent<Image>();
            bg.sprite = UiSkins.RoundedPanel;
            bg.type = Image.Type.Sliced;
            bg.color = Color.Lerp(UiKit.Panel, UiKit.Ink, 0.24f);
            var edgeRt = UiKit.Rect(pre, "Edge");
            UiKit.Stretch(edgeRt);
            var edge = edgeRt.gameObject.AddComponent<Image>();
            edge.sprite = UiSkins.RoundedOutline;
            edge.type = Image.Type.Sliced;
            var ecol = UiKit.Cyan; ecol.a = 0.32f; edge.color = ecol;
            edge.raycastTarget = false;

            var capRt = Box(pre, "PreviewCaption", 22f, 16f, 390f, 26f);
            UiKit.Label(capRt, "当前热更主题（实时生效）", 16, TextDim, TextAnchor.MiddleLeft);

            var banRt = Box(pre, "Banner", 22f, 52f, 398f, 176f);
            var banBg = banRt.gameObject.AddComponent<Image>();
            banBg.sprite = UiSkins.RoundedSolid;
            banBg.type = Image.Type.Sliced;
            var bcol = Color.Lerp(UiKit.Panel, UiKit.Ink, 0.14f); bcol.a = 0.9f; banBg.color = bcol;
            banBg.raycastTarget = false;
            var spRt = Box(banRt, "BannerSprite", 7f, 7f, 384f, 162f);
            previewBanner = spRt.gameObject.AddComponent<Image>();
            previewBanner.preserveAspect = true;
            previewBanner.raycastTarget = false;
            previewEmpty = UiKit.Label(Box(banRt, "EmptyText", 20f, 34f, 358f, 100f), "尚未应用热更新\n当前使用内置素材 v" + HotUpdateRuntime.BaseVersion, 20, TextDim, TextAnchor.MiddleCenter);

            previewTitle = UiKit.Label(Box(pre, "EventTitle", 22f, 242f, 398f, 42f), "", 28, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            previewSlogan = UiKit.Label(Box(pre, "EventSlogan", 22f, 288f, 398f, 74f), "", 18, UiKit.TextMain, TextAnchor.UpperLeft);
            previewSlogan.horizontalOverflow = HorizontalWrapMode.Wrap;
            previewTip = UiKit.Label(Box(pre, "EventTip", 22f, 372f, 398f, 102f), "", 16, TextDim, TextAnchor.UpperLeft);
            previewTip.horizontalOverflow = HorizontalWrapMode.Wrap;
            var footRt = Box(pre, "PreviewFoot", 22f, 494f, 398f, 28f);
            UiKit.Label(footRt, "替换示例：月相币 / 灯笼 / 光屑 / 光点 / 粒子", 14, new Color(0.52f, 0.64f, 0.82f), TextAnchor.MiddleLeft);
        }

        Button MakeButton(RectTransform parent, string name, string text, int size, Color bg, Color fg, float x, float y, float w, float h, Action onClick)
        {
            var rt = Box(parent, name, x, y, w, h);
            var b = UiKit.Button(rt, text, size, bg, fg);
            if (onClick != null) b.onClick.AddListener(() => { onClick(); });
            return b;
        }

        void OnLatestClicked()
        {
            if (busy) return;
            var m = HotUpdateRuntime.LastManifest;
            if (m == null) { StartCoroutine(CheckThenInstall()); return; }
            StartCoroutine(InstallRoutine(m.latest));
        }

        IEnumerator CheckThenInstall()
        {
            yield return CheckRoutine(false);
            if (HotUpdateRuntime.LastManifest != null) yield return InstallRoutine(HotUpdateRuntime.LastManifest.latest);
        }

        IEnumerator CheckRoutine(bool silent)
        {
            if (checking || busy) yield break;
            checking = true;
            if (!silent) { notice = "正在连接更新服务…"; noticeError = false; RefreshStatusOnly(); }
            HotManifest m = null; string err = null;
            yield return HotUpdateRuntime.FetchManifest(HotUpdateRuntime.ManifestUrl, delegate(HotManifest got, string e) { m = got; err = e; });
            checking = false;
            if (err != null || m == null)
            {
                notice = "未连接更新服务（" + (err ?? "无响应") + "）；离线仍按 " + HotUpdateRuntime.ActiveVersion + " 正常运行。";
                noticeError = true;
            }
            else
            {
                noticeError = false;
                string active = HotUpdateRuntime.ActiveVersion;
                if (HotUpdateRuntime.IsNewer(m.latest, active))
                    notice = "发现新版本 " + m.latest + "（当前 " + active + "）· 可一键更新或选择版本。";
                else
                    notice = "已是最新版本 " + active + "。";
            }
            RefreshEntry();
            if (panelCanvas != null && panelCanvas.gameObject.activeSelf) RefreshPanel();
            else RefreshStatusOnly();
            Debug.Log("[HotUpdate] check " + notice);
        }

        IEnumerator InstallRoutine(string target)
        {
            if (busy) yield break;
            var m = HotUpdateRuntime.LastManifest;
            if (m == null) { notice = "请先检查更新"; noticeError = true; RefreshStatusOnly(); yield break; }
            List<HotVersionInfo> plan = null;
            string err = HotUpdateRuntime.PreparePlan(m, target, out plan);
            if (err != null) { notice = err; noticeError = true; RefreshPanel(); yield break; }
            if (plan.Count == 0)
            {
                notice = "当前已经是 " + target + "，无需重复安装。"; noticeError = false; RefreshPanel(); yield break;
            }
            busy = true; noticeError = false;
            int startCount = HotUpdateRuntime.Installed.Count;
            bool failed = false;
            foreach (var v in plan)
            {
                notice = "正在下载 v" + v.version + "「" + v.title + "」…"; RefreshStatusOnly();
                byte[] bytes = null; string derr = null;
                yield return HotUpdateRuntime.DownloadPack(v.url, delegate(byte[] b, string e) { bytes = b; derr = e; });
                if (derr != null) { notice = "v" + v.version + " " + derr; noticeError = true; failed = true; break; }
                notice = "正在校验并应用 v" + v.version + "…"; RefreshStatusOnly();
                yield return null;
                string cerr = HotUpdateRuntime.CommitPack(v, bytes, out cerr);
                if (cerr != null)
                {
                    notice = "v" + v.version + " 校验/应用失败：" + cerr + (HotUpdateRuntime.Installed.Count > startCount ? "（已保留此前成功的版本）" : "");
                    noticeError = true; failed = true; break;
                }
                yield return null;
            }
            busy = false;
            if (failed)
            {
                // 已经成功下载的层已在内存生效；重载主菜单保证 UI 引用也一致。
                if (HotUpdateRuntime.Installed.Count > startCount)
                {
                    notice += " 正在重载主菜单…";
                    RefreshStatusOnly();
                    yield return new WaitForSecondsRealtime(1.2f);
                    SceneManager.LoadScene("MainMenu");
                }
                else RefreshPanel();
                yield break;
            }
            HotUpdateRuntime.ReloadFromDisk();
            notice = "已校验并应用至 " + HotUpdateRuntime.ActiveVersion + "；正在重载主菜单显示新内容…";
            noticeError = false;
            RefreshPanel();
            yield return new WaitForSecondsRealtime(0.32f);
            SceneManager.LoadScene("MainMenu");
        }

        void OnResetClicked()
        {
            if (busy) return;
            HotUpdateRuntime.ResetToBase();
            notice = "已清理热更新缓存，恢复内置版本 " + HotUpdateRuntime.BaseVersion + "；正在重载主菜单…";
            noticeError = false;
            RefreshPanel();
            StartCoroutine(ReloadSoon());
        }

        IEnumerator ReloadSoon()
        {
            yield return new WaitForSecondsRealtime(0.25f);
            SceneManager.LoadScene("MainMenu");
        }

        void RefreshStatusOnly()
        {
            if (panelStatus == null) return;
            string s = string.IsNullOrEmpty(notice) ? "当前 " + HotUpdateRuntime.ActiveVersion + " · " + HotUpdateRuntime.LastMessage : notice;
            panelStatus.text = s;
            panelStatus.color = noticeError ? new Color(1f, 0.64f, 0.58f) : new Color(0.84f, 0.91f, 1f);
        }

    void RefreshPanel()
        {
            if (panelCanvas == null) return;
            var m = HotUpdateRuntime.LastManifest;
            if (string.IsNullOrEmpty(notice))
                noticeError = false;
            RefreshStatusOnly();
            RefreshEntry();
            RefreshPreview();
        if (latestLabel != null) latestLabel.text = (m != null && HotUpdateRuntime.ActiveVersion == m.latest) ? "已是最新版本 ✓" : "一键更新到最新";
        if (latestButton != null) latestButton.interactable = !busy && !checking;
        RefreshCodeButtons();
            if (listRoot == null) return;
            for (int i = listRoot.childCount - 1; i >= 0; i--) Destroy(listRoot.GetChild(i).gameObject);
            if (m == null || m.versions == null || m.versions.Count == 0)
            {
                var empty = UiKit.Label(Box(listRoot, "NoManifest", 8f, 24f, 930f, 120f), "尚未获取到更新清单。\n点击下方「检查更新」连接更新服务（默认 http://127.0.0.1:47899/manifest.json）。\n连不上不影响游戏；仍可照常使用内置版本。", 21, TextDim, TextAnchor.MiddleLeft);
                empty.horizontalOverflow = HorizontalWrapMode.Wrap;
                return;
            }
            float y = 0f;
            foreach (var v in m.versions)
            {
                BuildVersionCard(listRoot, v, y, m);
                y += 174f;
            }
        }

        void BuildVersionCard(RectTransform parent, HotVersionInfo v, float y, HotManifest m)
        {
            bool isInstalled = HotUpdateRuntime.ActiveVersion == v.version;
            bool isIncluded = false;
            foreach (var ins in HotUpdateRuntime.Installed) if (ins.version == v.version) isIncluded = true;
            var card = Box(parent, "Card_" + v.version, 0f, y, 966f, 162f);
            var bg = card.gameObject.AddComponent<Image>();
            bg.sprite = UiSkins.RoundedPanel;
            bg.type = Image.Type.Sliced;
            Color bc = isInstalled ? Color.Lerp(UiKit.Panel, UiKit.Green, 0.20f) : Color.Lerp(UiKit.Panel, UiKit.PanelHi, 0.22f); bc.a = isInstalled ? 0.98f : 0.97f; bg.color = bc;
            var edgeRt = UiKit.Rect(card, "Edge");
            UiKit.Stretch(edgeRt);
            var edge = edgeRt.gameObject.AddComponent<Image>();
            edge.sprite = UiSkins.RoundedOutline;
            edge.type = Image.Type.Sliced;
            Color ec2 = isInstalled ? UiKit.Green : UiKit.Cyan; ec2.a = isInstalled ? 0.62f : 0.26f; edge.color = ec2;
            edge.raycastTarget = false;

            string badge = isInstalled ? "● 当前生效" : (isIncluded ? "已缓存（旧层）" : (HotUpdateRuntime.IsNewer(v.version, HotUpdateRuntime.ActiveVersion) ? "可更新" : "历史版本"));
            var badgeColor = isInstalled ? new Color(0.55f, 1f, 0.86f) : (badge == "可更新" ? Gold : TextDim);
            UiKit.Label(Box(card, "Title", 20f, 12f, 620f, 38f), "v" + v.version + "　" + v.title, 25, isInstalled ? new Color(0.65f, 1f, 0.9f) : Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.Label(Box(card, "Badge", 20f, 48f, 320f, 26f), badge + "　" + v.publishedAt, 15, badgeColor, TextAnchor.MiddleLeft);
            string shaShort = string.IsNullOrEmpty(v.sha256) ? "" : v.sha256.Substring(0, 10);
            UiKit.Label(Box(card, "Meta", 600f, 18f, 180f, 26f), (v.size / 1024f).ToString("0.0") + " KB · " + shaShort, 14, new Color(0.52f, 0.63f, 0.82f), TextAnchor.MiddleRight);

            // 卡片只放“一句话概览 + 主更新项摘要”，保证任何长度的发布说明都不会把三张卡片撑叠；
            // 完整 notes 由清单/验收报告与最终答复承载。
            var body = new StringBuilder();
            if (!string.IsNullOrEmpty(v.summary)) body.Append(v.summary);
            if (v.notes != null && v.notes.Count > 0)
            {
                body.Append("\n• ").Append(Compact(v.notes[0], 58));
                if (v.notes.Count > 1) body.Append("（共 ").Append(v.notes.Count).Append(" 项）");
            }
            var bodyLbl = UiKit.Label(Box(card, "Body", 20f, 75f, 750f, 78f), body.ToString(), 14, UiKit.TextMain, TextAnchor.UpperLeft);
            bodyLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            bodyLbl.lineSpacing = 1.03f;

            var btnRt = Box(card, "Apply", 792f, 100f, 154f, 44f);
            var btn = UiKit.Button(btnRt, isInstalled ? "当前生效" : "应用此版本", 18,
                isInstalled ? Dimmed(UiKit.Green, 0.72f) : UiKit.Blue, UiKit.TextMain);
            btn.interactable = !busy && !isInstalled;
            string target = v.version;
            btn.onClick.AddListener(() => { Sound.Play("ui"); if (!busy) StartCoroutine(InstallRoutine(target)); });
        }

        void RefreshPreview()
        {
            if (previewBanner == null) return;
            var banner = Art.Get("hot_event_banner");
            bool active = HotUpdateRuntime.HasOverrides && banner != null;
            previewBanner.gameObject.SetActive(active);
            if (previewEmpty != null) previewEmpty.gameObject.SetActive(!active);
            if (active)
            {
                previewBanner.sprite = banner;
                string title = HotUpdateRuntime.GetString("event_title");
                string slogan = HotUpdateRuntime.GetString("event_slogan");
                string tip = HotUpdateRuntime.GetString("event_tip");
                previewTitle.text = string.IsNullOrEmpty(title) ? "已应用热更新 " + HotUpdateRuntime.ActiveVersion : title;
                previewSlogan.text = slogan ?? "";
                previewTip.text = Compact(tip ?? "", 108);
            }
            else
            {
                previewTitle.text = "内置原版主题";
                previewSlogan.text = "尚未安装热更新。\n点击下方检查更新，体验无需重装即可换新的外观内容。";
                previewTip.text = "所有热更包都可一键恢复到内置版本，原有存档与设置保持不变。";
            }
        }

        static string Compact(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", "").Replace("\n", " ").Replace("  ", " ");
            return s.Length <= max ? s : s.Substring(0, max) + "…";
        }

    void RefreshCodeButtons()
    {
        if (codeApplyButton == null) return;
        var al = codeApplyButton.GetComponentInChildren<Text>();
        if (al != null) al.text = HotCodeRuntime.IsCodeLoaded ? ("代码生效 · " + HotCodeRuntime.ActiveCodeVersion + " · 第一关 " + HotCodeRuntime.RequiredDust(0, 12) + " 光屑") : "应用最新代码热更（→5 光屑）";
        codeApplyButton.interactable = !busy && !checking && !codeBusy;
        if (codeResetButton != null) codeResetButton.interactable = !busy && !checking && !codeBusy && HotCodeRuntime.IsCodeLoaded;
    }

    IEnumerator OnCodeLatestClicked()
    {
        codeBusy = true; noticeError = false;
        notice = "正在读取代码热更目录…"; RefreshStatusOnly(); RefreshCodeButtons();
        HotCodeCatalog cat = null; string err = null;
        yield return HotCodeRuntime.FetchCatalog(HotCodeRuntime.CatalogUrl, delegate(HotCodeCatalog c, string e) { cat = c; err = e; });
        if (err == null && cat != null)
        {
            HotCodeEntry pick = null;
            foreach (var p in cat.packages) if (p.codeVersion == cat.latest) pick = p;
            if (pick == null) err = "代码目录没有 latest 对应包";
            if (err == null)
            {
                notice = "正在下载规则代码 " + pick.codeVersion + "「" + pick.title + "」…"; RefreshStatusOnly();
                byte[] bytes = null; string de = null;
                yield return HotCodeRuntime.DownloadPack(pick.url, delegate(byte[] b, string e) { bytes = b; de = e; });
                if (de != null) err = de;
                else
                {
                    notice = "正在校验并装入 HybridCLR 程序集 " + pick.codeVersion + "…"; RefreshStatusOnly();
                    yield return null;
                    err = HotCodeRuntime.ApplyPack(pick, bytes);
                }
            }
        }
        codeBusy = false;
        if (err != null) { notice = "代码热更失败（已保留原规则）：" + err; noticeError = true; }
        else
        {
            notice = "已应用代码热更 " + HotCodeRuntime.ActiveCodeVersion + "：" + HotCodeRuntime.ActiveCodeTitle + "。第一关现在只需 " + HotCodeRuntime.RequiredDust(0, 12) + " 个光屑（内置 12）；无需重装客户端。";
            noticeError = false;
            Debug.Log("[HotCode] UI applied " + HotCodeRuntime.ActiveCodeVersion + " RequiredDust(0,12)=" + HotCodeRuntime.RequiredDust(0, 12));
        }
        RefreshPanel();
    }

    void OnCodeResetClicked()
    {
        HotCodeRuntime.ResetToBuiltin();
        notice = "已恢复 AOT 内置规则：第一关需要 12 个光屑（原 exe 未替换）。"; noticeError = false;
        RefreshPanel();
    }
}
}
