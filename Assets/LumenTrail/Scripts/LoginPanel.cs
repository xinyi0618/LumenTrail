using UnityEngine;
using UnityEngine.UI;
using Cysharp.Threading.Tasks;

namespace LumenTrail
{
    /// <summary>
    /// 登录 / 注册界面。未登录时显示，登录后隐藏。
    /// 布局严格约束在面板内部：面板 720 宽，输入框 600 宽且居中。
    /// </summary>
    public class LoginPanel : MonoBehaviour
    {
        public System.Action OnLoggedIn;

        Canvas canvas;
        RectTransform root;
        InputField userField;
        InputField passField;
        InputField serverField;
        Text messageText;
        Text userListText;
        Button submitButton;
        Text submitLabel;
        RectTransform noticeRoot;
        Text noticeMessage;

        bool isRegisterMode;
        bool authPending;
        // 成功提示展示0.5秒后关闭。必须用无缩放时钟：旧版Invoke在timeScale=0时永不执行，
        // 于是服务器已经登录成功、界面却永远停在“已从共享服务器同步账号”。
        float closeAtRealtime = -1f;

        // 面板与控件尺寸（设计分辨率 1920x1080）
        const float PanelW = 760f;
        const float PanelH = 600f;
        const float FieldW = 600f;
        const float FieldH = 56f;

        /// <summary>
        /// 供外部调用。内部会做幂等保护，重复调用只建一次。
        /// 同时 Start() 也会兜底调用，保证即使外部忘了调也能显示。
        /// </summary>
        public void Build()
        {
            if (built) return;
            built = true;
            BuildInternal();
        }

        bool built;

        void Start()
        {
            // 兜底：如果外部没调 Build，这里补上
            if (!built) Build();
        }

        void BuildInternal()
        {
            // 保险：确保有 EventSystem，否则所有按钮都点不了
            if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var esGo = new GameObject("LoginEventSystem");
                esGo.transform.SetParent(transform, false);
                esGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
                esGo.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
                Debug.Log("[LoginPanel] 自动创建 EventSystem");
            }

            canvas = UiKit.CreateCanvas("LoginCanvas", 500);
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;

            // 全屏背景：深色 + 顶部渐变
            var bg = UiKit.Rect(root, "Bg");
            UiKit.Stretch(bg);
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = new Color(0.03f, 0.05f, 0.11f, 1f);
            bgImg.raycastTarget = false;

            var bgGrad = UiKit.Rect(root, "BgGrad");
            UiKit.Stretch(bgGrad);
            var gradImg = bgGrad.gameObject.AddComponent<Image>();
            gradImg.sprite = UiSkins.GradientV;
            gradImg.color = new Color(0.30f, 0.45f, 0.95f, 0.20f);
            gradImg.raycastTarget = false;

            // 标题背后的柔光
            var titleGlowRt = UiKit.Rect(root, "TitleGlow");
            UiKit.Place(titleGlowRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 300f), new Vector2(1100f, 460f));
            var tgImg = titleGlowRt.gameObject.AddComponent<Image>();
            tgImg.sprite = UiSkins.RadialGlow;
            tgImg.type = Image.Type.Simple;
            tgImg.color = new Color(1f, 0.82f, 0.35f, 0.20f);
            tgImg.raycastTarget = false;

            // 标题
            var titleRt = UiKit.Rect(root, "Title");
            UiKit.Place(titleRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 300f), new Vector2(1000f, 96f));
            var title = UiKit.Label(titleRt, "跃 光 小 径", 78, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(title, new Color(0f, 0f, 0f, 0.85f), 6f);
            UiKit.AddOutline(title, new Color(0.25f, 0.16f, 0.02f, 0.9f), 2f);

            var subRt = UiKit.Rect(root, "Sub");
            UiKit.Place(subRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 226f), new Vector2(900f, 32f));
            UiKit.Label(subRt, "LUMEN TRAIL  ·  本机离线或共享账号服务器（同账号跨电脑同步）", 22,
                new Color(0.72f, 0.80f, 0.95f), TextAnchor.MiddleCenter);

            // ---- 面板（居中，固定尺寸，圆角 + 外发光 + 描边）
            var panel = UiKit.Rect(root, "Panel");
            UiKit.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -110f), new Vector2(PanelW, PanelH));

            // 外层柔和氛围光（径向，不会出现矩形边）
            var glowRt = UiKit.Rect(panel, "Glow");
            UiKit.Stretch(glowRt, -90, -70, -90, -70);
            var glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = UiSkins.RadialGlow;
            glowImg.type = Image.Type.Simple;
            glowImg.color = new Color(0.35f, 0.58f, 1f, 0.22f);
            glowImg.raycastTarget = false;

            // 主体
            var bodyRt = UiKit.Rect(panel, "Body");
            UiKit.Stretch(bodyRt);
            var bodyImg = bodyRt.gameObject.AddComponent<Image>();
            bodyImg.sprite = UiSkins.RoundedPanel;
            bodyImg.type = Image.Type.Sliced;
            bodyImg.color = new Color(0.10f, 0.13f, 0.22f, 0.97f);

            // 描边
            var strokeRt = UiKit.Rect(panel, "Stroke");
            UiKit.Stretch(strokeRt);
            var strokeImg = strokeRt.gameObject.AddComponent<Image>();
            strokeImg.sprite = UiSkins.RoundedOutline;
            strokeImg.type = Image.Type.Sliced;
            strokeImg.color = new Color(0.38f, 0.58f, 0.92f, 0.6f);
            strokeImg.raycastTarget = false;

            // 面板内边距
            var innerLeft = 80f;   // 相对面板左边
            var contentW = FieldW;

            float y = -40f;        // 相对面板顶部往下的偏移

            // 用户名标签
            var uLabel = UiKit.Rect(panel, "ULabel");
            UiKit.Place(uLabel, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(innerLeft, y), new Vector2(300f, 28f));
            UiKit.Label(uLabel, "用户名", 21, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

            y -= 34f;
            userField = MakeField(panel, innerLeft, y, "输入用户名（3-16 字符）");

            y -= (FieldH + 26f);

            // 密码标签
            var pLabel = UiKit.Rect(panel, "PLabel");
            UiKit.Place(pLabel, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(innerLeft, y), new Vector2(300f, 28f));
            UiKit.Label(pLabel, "密码", 21, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

            y -= 34f;
            passField = MakeField(panel, innerLeft, y, "输入密码（至少 3 位）");
            passField.contentType = InputField.ContentType.Password;

            // ---- 可选共享账号服务器：留空保持原来的本机离线账号模式
            y -= (FieldH + 22f);
            var sLabel = UiKit.Rect(panel, "SLabel");
            UiKit.Place(sLabel, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(innerLeft, y), new Vector2(600f, 28f));
            UiKit.Label(sLabel, "账号服务器（可选 · 同一服务器上的账号跨电脑共享进度）", 19, UiKit.TextMain, TextAnchor.MiddleLeft, FontStyle.Bold);

            y -= 30f;
            serverField = MakeField(panel, innerLeft, y, "留空=本机离线；例如 192.168.1.20:47800");
            serverField.characterLimit = 64;
            serverField.text = CloudAccount.Address;

            y -= (FieldH + 16f);

            // 消息提示
            var msgRt = UiKit.Rect(panel, "Msg");
            UiKit.Place(msgRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y), new Vector2(PanelW - 80f, 28f));
            messageText = UiKit.Label(msgRt, "", 18, UiKit.Red, TextAnchor.MiddleCenter);

            y -= 56f;

            // 主按钮（登录 / 注册）
            var btnRt = UiKit.Rect(panel, "SubmitBtn");
            UiKit.Place(btnRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y), new Vector2(400f, 58f));

            submitButton = UiKit.Button(btnRt, "登 录", 25, UiKit.Green, new Color(0.05f, 0.12f, 0.07f));
            submitLabel = btnRt.GetComponentInChildren<Text>();
            submitButton.onClick.AddListener(DoLogin);

            y -= 66f;

            // 切换模式
            var switchRt = UiKit.Rect(panel, "SwitchBtn");
            UiKit.Place(switchRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, y), new Vector2(400f, 44f));
            var switchBtn = UiKit.Button(switchRt, "没有账号？点此注册", 19, UiKit.PanelHi, UiKit.TextDim);
            switchBtn.onClick.AddListener(ToggleMode);

            // ---- 底部：已注册列表 + 游客
            var listRt = UiKit.Rect(root, "UserList");
            UiKit.Place(listRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 96f), new Vector2(1200f, 34f));
            userListText = UiKit.Label(listRt, "", 17, new Color(0.55f, 0.62f, 0.75f), TextAnchor.MiddleCenter);
            RefreshUserList();

            var guestRt = UiKit.Rect(root, "GuestBtn");
            UiKit.Place(guestRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 34f), new Vector2(320f, 42f));
            var guestBtn = UiKit.Button(guestRt, "游客模式（不保存进度）", 17,
                new Color(0.16f, 0.17f, 0.22f), UiKit.TextDim);
            guestBtn.onClick.AddListener(() =>
            {
                Account.Logout();
                gameObject.SetActive(false);
                if (OnLoggedIn != null) OnLoggedIn();
            });

            BuildNoticeModal();
        }

        /// <summary>注册重名时覆盖在登录面板之上的模态提示框，而不是只改输入框下面的小字。</summary>
        void BuildNoticeModal()
        {
            noticeRoot = UiKit.Rect(root, "AccountExistsNotice");
            UiKit.Stretch(noticeRoot);
            var dim = noticeRoot.gameObject.AddComponent<Image>();
            dim.color = new Color(0.015f, 0.025f, 0.06f, 0.86f);
            dim.raycastTarget = true;

            var box = UiKit.Rect(noticeRoot, "Box");
            UiKit.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(740f, 360f));
            var bgRt = UiKit.Rect(box, "Bg");
            UiKit.Stretch(bgRt);
            var bg = bgRt.gameObject.AddComponent<Image>();
            bg.sprite = UiSkins.RoundedPanel;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.09f, 0.12f, 0.21f, 1f);
            bg.raycastTarget = false;
            var strokeRt = UiKit.Rect(box, "Stroke");
            UiKit.Stretch(strokeRt);
            var stroke = strokeRt.gameObject.AddComponent<Image>();
            stroke.sprite = UiSkins.RoundedOutline;
            stroke.type = Image.Type.Sliced;
            stroke.color = new Color(1f, 0.67f, 0.35f, 0.8f);
            stroke.raycastTarget = false;

            var titleRt = UiKit.Rect(box, "Title");
            UiKit.Place(titleRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 94f), new Vector2(660f, 52f));
            UiKit.Label(titleRt, "该账号已被注册", 36, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);

            var msgRt = UiKit.Rect(box, "Message");
            UiKit.Place(msgRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(660f, 72f));
            noticeMessage = UiKit.Label(msgRt, "", 23, UiKit.TextMain, TextAnchor.MiddleCenter);
            noticeMessage.horizontalOverflow = HorizontalWrapMode.Wrap;
            noticeMessage.verticalOverflow = VerticalWrapMode.Overflow;

            var hintRt = UiKit.Rect(box, "Hint");
            UiKit.Place(hintRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -18f), new Vector2(660f, 30f));
            UiKit.Label(hintRt, "可以点「去登录」使用这个账号，或点「更换用户名」重新注册。", 18, UiKit.TextDim, TextAnchor.MiddleCenter);

            var loginRt = UiKit.Rect(box, "GoLogin");
            UiKit.Place(loginRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-145f, -92f), new Vector2(260f, 58f));
            var loginBtn = UiKit.Button(loginRt, "去 登 录", 23, UiKit.Green, new Color(0.05f, 0.12f, 0.07f));
            loginBtn.onClick.AddListener(() =>
            {
                HideAccountNotice();
                SetMode(false);
                if (passField != null) { passField.text = ""; passField.ActivateInputField(); }
                messageText.text = "该账号已注册，请输入密码登录";
                messageText.color = UiKit.TextDim;
                Sound.Play("ui");
            });

            var renameRt = UiKit.Rect(box, "Rename");
            UiKit.Place(renameRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(145f, -92f), new Vector2(260f, 58f));
            var renameBtn = UiKit.Button(renameRt, "更换用户名", 23, UiKit.PanelHi, UiKit.TextDim);
            renameBtn.onClick.AddListener(() =>
            {
                HideAccountNotice();
                SetMode(true);
                if (userField != null) { userField.text = ""; userField.ActivateInputField(); }
                messageText.text = "请输入新的用户名（至少 3 个字符）";
                messageText.color = UiKit.TextDim;
                Sound.Play("ui");
            });

            noticeRoot.gameObject.SetActive(false);
        }

        void ShowAccountExistsNotice(string user)
        {
            if (noticeRoot == null) BuildNoticeModal();
            noticeRoot.gameObject.SetActive(true);
            noticeRoot.SetAsLastSibling();
            if (noticeMessage != null)
                noticeMessage.text = "用户名「" + user + "」已经被人注册了，不能重复注册同一个账号。";
        }

        void HideAccountNotice()
        {
            if (noticeRoot != null) noticeRoot.gameObject.SetActive(false);
        }

        /// <summary>在面板内创建一个居中于面板宽度的输入框。</summary>
        InputField MakeField(RectTransform panel, float leftPad, float yFromTop, string placeholder)
        {
            var rt = UiKit.Rect(panel, "Field");

            // 关键：锚点左上、pivot 左中，宽度严格 = FieldW，不会溢出
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(leftPad, yFromTop);
            rt.sizeDelta = new Vector2(FieldW, FieldH);

            // 深色底 + 内描边，看起来像凹进去的输入槽
            var bg = UiKit.Image(rt, new Color(0.045f, 0.06f, 0.11f, 1f));

            var innerStroke = UiKit.Rect(rt, "InnerStroke");
            UiKit.Stretch(innerStroke);
            var isImg = innerStroke.gameObject.AddComponent<Image>();
            isImg.sprite = UiSkins.RoundedOutline;
            isImg.type = Image.Type.Sliced;
            isImg.color = new Color(0.30f, 0.45f, 0.70f, 0.45f);
            isImg.raycastTarget = false;

            // 左侧一条竖线作为装饰
            var accentRt = UiKit.Rect(rt, "Accent");
            accentRt.anchorMin = new Vector2(0f, 0.18f);
            accentRt.anchorMax = new Vector2(0f, 0.82f);
            accentRt.pivot = new Vector2(0f, 0.5f);
            accentRt.anchoredPosition = new Vector2(10f, 0f);
            accentRt.sizeDelta = new Vector2(3f, 0f);
            var accentImg = accentRt.gameObject.AddComponent<Image>();
            accentImg.sprite = UiSkins.RoundedSolid;
            accentImg.type = Image.Type.Sliced;
            accentImg.color = new Color(0.45f, 0.75f, 1f, 0.55f);
            accentImg.raycastTarget = false;

            var textRt = UiKit.Rect(rt, "Text");
            UiKit.Stretch(textRt, 26, 6, 18, 6);
            var txt = UiKit.Label(textRt, "", 21, UiKit.TextMain, TextAnchor.MiddleLeft);

            var phRt = UiKit.Rect(rt, "Placeholder");
            UiKit.Stretch(phRt, 26, 6, 18, 6);
            var ph = UiKit.Label(phRt, placeholder, 19, new Color(0.42f, 0.48f, 0.58f), TextAnchor.MiddleLeft);
            ph.fontStyle = FontStyle.Italic;

            var field = rt.gameObject.AddComponent<InputField>();
            field.textComponent = txt;
            field.placeholder = ph;
            field.targetGraphic = bg;
            field.characterLimit = 24;
            field.lineType = InputField.LineType.SingleLine;

            return field;
        }

        void ToggleMode()
        {
            SetMode(!isRegisterMode);
            Sound.Play("ui");
        }

        void SetMode(bool register)
        {
            isRegisterMode = register;

            if (submitLabel != null)
                submitLabel.text = register ? "注 册" : "登 录";

            if (messageText != null)
            {
                messageText.text = register
                    ? "输入至少 3 个字符的用户名和密码，点击注册即自动登录"
                    : "";
                messageText.color = register ? UiKit.TextDim : UiKit.Red;
            }
        }

        void DoLogin()
        {
            if (authPending || closeAtRealtime >= 0f) return;
            DoLoginAsync().Forget();
        }

        async UniTaskVoid DoLoginAsync()
        {
            var user = userField != null ? userField.text.Trim() : "";
            var pass = passField != null ? passField.text : "";
            authPending = true;
            if (submitButton != null) submitButton.interactable = false;
            messageText.color = UiKit.TextDim;

            try
            {
                var server = CloudAccount.SaveAddress(serverField != null ? serverField.text : "");
                string err = null;
                bool ok;
                string successMessage = "";
                bool alreadyRegistered = false;
                if (string.IsNullOrEmpty(server))
                {
                    // 地址留空：完全保留原有的本机账号逻辑，离线也能用。
                    if (isRegisterMode)
                    {
                        ok = Account.Register(user, pass, out err);
                        if (ok)
                        {
                            Account.Login(user, pass, out err);
                            successMessage = "注册成功，已登录（本机离线账号）";
                        }
                        else if (err != null && (err.Contains("已存在") || err.Contains("已被注册") || err.Contains("已注册")))
                            alreadyRegistered = true;
                    }
                    else
                    {
                        ok = Account.Login(user, pass, out err);
                        if (ok) successMessage = "登录成功（本机离线账号）";
                    }
                }
                else
                {
                    // 地址已填写：只认共享服务器；服务器不可达时明确报错，绝不偷偷注册一个本机分叉账号。
                    messageText.text = isRegisterMode
                        ? (CloudAccount.IsSupabaseMode ? "正在注册并同步到 Supabase 云数据库…" : "正在注册并同步到共享服务器…")
                        : (CloudAccount.IsSupabaseMode ? "正在从 Supabase 云数据库读取账号与进度…" : "正在从共享服务器读取账号与进度…");
                    var result = isRegisterMode
                        ? await CloudAccount.RegisterAsync(user, pass)
                        : await CloudAccount.LoginAsync(user, pass);
                    ok = result.ok;
                    err = result.error;
                    alreadyRegistered = isRegisterMode && (result.code == "user_exists" ||
                        (err != null && (err.Contains("已存在") || err.Contains("已被注册") || err.Contains("已注册"))));
                    if (ok) successMessage = result.message;
                }

                if (!ok)
                {
                    if (isRegisterMode && alreadyRegistered)
                    {
                        // 不要让她在弹窗后面还看到“正在注册…”的旧加载文案。
                        messageText.text = "该账号已被注册，请直接登录或更换用户名";
                        messageText.color = UiKit.Red;
                        ShowAccountExistsNotice(user);
                        Sound.Play("hurt");
                        return;
                    }
                    messageText.text = err ?? "操作失败";
                    messageText.color = UiKit.Red;
                    Sound.Play("hurt");
                    return;
                }

                messageText.text = successMessage;
                messageText.color = UiKit.Green;
                Sound.Play("checkpoint");
                RefreshUserList();

                closeAtRealtime = Time.unscaledTime + 0.5f;
                if (submitButton != null) submitButton.interactable = false;
            }
            catch (System.Exception ex)
            {
                messageText.text = "账号操作失败：" + ex.Message;
                messageText.color = UiKit.Red;
            }
            finally
            {
                authPending = false;
                if (submitButton != null && closeAtRealtime < 0f) submitButton.interactable = true;
            }
        }

        void ClosePanel()
        {
            closeAtRealtime = -1f;
            gameObject.SetActive(false);
            if (OnLoggedIn != null) OnLoggedIn();
        }

        /// <summary>最终exe回归专用：填入与真实点击相同的输入框，然后走原始登录按钮处理。</summary>
        public void SubmitForSelfTest(string user, string pass, string server)
        {
            if (userField != null) userField.text = user ?? "";
            if (passField != null) passField.text = pass ?? "";
            if (serverField != null) serverField.text = server ?? "";
            DoLogin();
        }

        public bool IsAuthPendingForTest { get { return authPending || closeAtRealtime >= 0f; } }

        void RefreshUserList()
        {
            if (userListText == null) return;

            if (CloudAccount.IsServerMode)
            {
                userListText.text = (CloudAccount.IsSupabaseMode ? "Supabase 云数据库：" : "共享账号服务器：") + CloudAccount.Address +
                    "　·　同一账号密码在不同电脑登录读取同一份云端存档";
            }
            else
            {
                var users = Account.AllUsers();
                userListText.text = users.Length == 0
                    ? "尚无共享/本机账号：地址留空=本机模式；填写服务器地址=跨电脑共享账号"
                    : "本机离线账号：" + string.Join("、", users);
            }
        }

        void Update()
        {
            // 即使本界面是在 timeScale=0 的暂停场景残留，也按真实时间收尾并进入主菜单。
            if (closeAtRealtime >= 0f)
            {
                if (Time.unscaledTime >= closeAtRealtime) ClosePanel();
                return;
            }
            // Enter 直接提交
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                DoLogin();
            }
        }
    }
}
