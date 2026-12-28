using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 独立的全屏“星灯小铺”：月相充值 / 三位月相角色橱窗 / 小物杂货。
    /// 所有金额与月相到账由 LumenTrailPayServer 处理；本界面不直接接触商户私钥。
    /// </summary>
    public class ShopPanel : MonoBehaviour
    {
        public const string Currency = "月相";
        public const string Moon = "☾";

        class RechargeInfo
        {
            public string id, price, title, gift;
            public int basePoints, bonusPoints;
            public bool featured;
        }

        static readonly RechargeInfo[] Recharges =
        {
            new RechargeInfo { id="recharge_6", price="¥6.00", title="月相小袋", basePoints=60, bonusPoints=0, featured=true,
                gift="首次充值此档 · 赠永久角色「琳奈」" },
            new RechargeInfo { id="recharge_188", price="¥18.80", title="月相锦囊", basePoints=188, bonusPoints=0,
                gift="刚好为一位月相角色购买 188 月相" },
            new RechargeInfo { id="recharge_30", price="¥30.00", title="月相宝瓶", basePoints=300, bonusPoints=30,
                gift="基础 300 + 额外赠送 30 月相" },
            new RechargeInfo { id="recharge_68", price="¥68.00", title="月相宝匣", basePoints=680, bonusPoints=80,
                gift="基础 680 + 额外赠送 80 月相" }
        };

        class ItemInfo
        {
            public string sku, name, glyph, desc, detail;
            public int price;
            public Color tint;
        }

        static readonly ItemInfo[] Items =
        {
            new ItemInfo { sku="revive_10", name="复活卡 × 10", glyph="♥", price=60, tint=new Color(1f,0.47f,0.56f),
                desc="单人关卡受到致命伤时暂停并弹框询问；玩家点“使用”才消耗 1 张：保留 1 心并原地弹起、获得 1.8 秒护幕。点“不用”则正常结算。不会绕过必蹲/必滑等关卡判定。",
                detail="日常小物 · 十张成组" },
            new ItemInfo { sku="companion_bunny", name="星屑旅伴 · 绒月兔", glyph="✦", price=48, tint=new Color(0.83f,0.74f,1f),
                desc="永久：一只抱月的小绒兔会绕着你漂流，纯装饰，不影响手感、数值或任何机关判定。",
                detail="永久装饰 · 局内相伴" },
            new ItemInfo { sku="title_moon", name="称号 · 绒月旅人", glyph="❀", price=28, tint=new Color(1f,0.77f,0.86f),
                desc="永久：在角色页与商城展示「绒月旅人」称号，是给认真走完月路的小小纪念。",
                detail="永久装饰 · 角色页展示" },
            new ItemInfo { sku="title_star", name="称号 · 星灯收藏家", glyph="✧", price=38, tint=new Color(1f,0.85f,0.56f),
                desc="永久：在角色页与商城展示「星灯收藏家」称号；不提供额外数值。",
                detail="永久装饰 · 角色页展示" }
        };

        Action onChanged;
        Action onClosed;
        RectTransform root;
        CanvasGroup rootRevealGroup;
        RectTransform walletPill;
        Tween walletPulseTween;
        readonly List<RectTransform> revealCards = new List<RectTransform>();
        int lastShownPoints = -1;
        RectTransform content;
        RectTransform pageRoot;
        Text headerPoints;
        Text noticeText;
        Text serviceText;
        Text titleText;
        Button[] tabButtons;
        Text[] tabLabels;
        Button mockPayButton;
        Text mockPayLabel;
        readonly Button[] goodsActionButtons = new Button[Items.Length];
        ShopWallet wallet;
        int tab;
        int requestSerial;
        bool busy;
        bool serverOnline;
        bool serverMock;
        string pendingMockOrder = "";

        static readonly Color Gold = new Color(1f, 0.84f, 0.58f);
        static readonly Color TextMain = new Color(0.94f, 0.93f, 0.99f);
        static readonly Color TextDim = new Color(0.65f, 0.68f, 0.80f);
        static readonly Color Panel = new Color(0.075f, 0.075f, 0.14f, 0.97f);

        public static ShopPanel Open(Transform parent, Action changed, Action closed)
        {
            var go = new GameObject("ShopPanel");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<ShopPanel>();
            p.onChanged = changed;
            p.onClosed = closed;
            p.BuildChrome();
            p.RefreshFromServer().Forget();
            return p;
        }

        public void Open() { gameObject.SetActive(true); RefreshFromServer().Forget(); }

        void RefreshHeader()
        {
            if (wallet == null) wallet = ShopAccount.ReadLocalMirror(Account.CurrentUser);
            int shown = Mathf.Max(0, wallet.points);
            bool gained = lastShownPoints >= 0 && shown > lastShownPoints;
            if (headerPoints != null) headerPoints.text = "月相  " + shown;
            if (gained && walletPill != null)
            {
                // PrimeTween：钱包到账仅做一次约 +4.5% 的短促呼吸；UIParticle：同时在钱包旁喷出少量金色星屑。
                walletPulseTween.Stop();
                walletPulseTween = UiPolish.PulseWallet(walletPill);
                UiPolish.RewardSparkle(walletPill, new Color(1f, 0.82f, 0.42f, 0.95f));
            }
            lastShownPoints = shown;
            if (onChanged != null) onChanged();
        }

        void Notice(string msg)
        {
            if (noticeText != null) noticeText.text = msg ?? "";
            if (!string.IsNullOrEmpty(msg)) Debug.Log("[Shop] " + msg);
        }

        void PlayUi() { Sound.Play("ui"); }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));
            return rt;
        }

        void PanelBg(RectTransform rt, Color c)
        {
            var img = UiKit.Image(rt, c, UiSkins.RoundedPanel);
            img.raycastTarget = false;
        }

        void Border(RectTransform rt, Color c)
        {
            var b = UiKit.Rect(rt, "Border");
            UiKit.Stretch(b);
            var im = b.gameObject.AddComponent<Image>();
            im.sprite = UiSkins.RoundedOutline;
            im.type = Image.Type.Sliced;
            im.color = c;
            im.raycastTarget = false;
        }

        Text Label(RectTransform parent, string name, string text, int size, Color color, float x, float y, float w, float h,
            TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Box(parent, name, x, y, w, h);
            var t = UiKit.Label(rt, text, size, color, anchor, style);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            return t;
        }

        Button MakeButton(RectTransform parent, string name, string text, int fontSize, Color bg, Color fg, float x, float y,
            float w, float h, Action onClick)
        {
            var rt = Box(parent, name, x, y, w, h);
            var b = UiKit.Button(rt, text, fontSize, bg, fg);
            b.onClick.AddListener(() => { PlayUi(); if (onClick != null) onClick(); });
            UiHoverFx.Attach(rt.gameObject);
            return b;
        }

        /// <summary>实际的彩色弯月图（🌙），用于余额与价格旁边；不是字体里的单色月牙符号。</summary>
        Image MoonIcon(RectTransform parent, string name, float x, float y, float size)
        {
            var rt = Box(parent, name, x, y, size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Art.Get("ui_moon_coin");
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>给按钮左侧贴上月相小图，并把文字右移，图标+金额作为一组居中。</summary>
        Button DecorateMoonButton(Button b, int iconSize = 32, float padLeft = 16f)
        {
            if (b == null) return null;
            var rt = (RectTransform)b.transform;
            var t = b.GetComponentInChildren<Text>(true);
            var bw = rt.rect.width;
            var tw = t != null ? t.preferredWidth : 0f;
            if (bw <= 0f) bw = 240f;
            if (tw <= 0f || float.IsNaN(tw)) tw = Mathf.Max(40f, bw - iconSize - 36f);
            const float gap = 7f;
            var start = Mathf.Max(8f, (bw - (iconSize + gap + tw)) * 0.5f);
            var irt = UiKit.Rect(rt, "MoonIcon");
            UiKit.Place(irt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(start, 0f), new Vector2(iconSize, iconSize));
            var img = irt.gameObject.AddComponent<Image>();
            img.sprite = Art.Get("ui_moon_coin");
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (t != null)
            {
                t.alignment = TextAnchor.MiddleLeft;
                UiKit.Place(t.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(start + iconSize + gap, 0f), new Vector2(tw + 2f, rt.rect.height));
            }
            return b;
        }

        void BuildChrome()
        {
            wallet = ShopAccount.ReadLocalMirror(Account.CurrentUser);
            var canvas = UiKit.CreateCanvas("ShopCanvas", 100);
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;
            // 小铺的卡片/标题按1920逻辑宽排版。通用Canvas采用宽高折中缩放：
            // 在16:10(2560×1600/1707×1067)时逻辑宽只剩约1822，右栏、第4档充值和返回按钮会出屏。
            // 小铺独立画布改为按宽度适配，任何宽高比都保留完整1920逻辑宽；窄屏只是整体等比缩小，
            // 比16:9更高的屏幕则多出的纵向空间留白，不拉伸/不裁切任何固定坐标控件。
            var shopScaler = canvas.GetComponent<CanvasScaler>();
            if (shopScaler != null) shopScaler.matchWidthOrHeight = 0f;
            // PrimeTween：打开商城只做一次很短的整体淡入（约0.16秒，从72%不透明度到100%），
            // 不从全透明出现，避免 backdrop 一瞬间透出后面的主菜单；不缩放全屏、不改输入/布局。
            rootRevealGroup = root.gameObject.AddComponent<CanvasGroup>();
            rootRevealGroup.alpha = 0f;

            var backdrop = UiKit.Rect(root, "Backdrop");
            UiKit.Stretch(backdrop);
            var bg = backdrop.gameObject.AddComponent<Image>();
            bg.color = new Color(0.022f, 0.026f, 0.065f, 0.985f);
            bg.raycastTarget = true;

            var glow = UiKit.Rect(root, "Aurora");
            UiKit.Place(glow, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-460f, -10f), new Vector2(1750f, 880f));
            var gi = glow.gameObject.AddComponent<Image>();
            gi.sprite = UiSkins.RadialGlow;
            gi.type = Image.Type.Simple;
            gi.color = new Color(0.48f, 0.42f, 0.90f, 0.24f);
            gi.raycastTarget = false;
            var glow2 = UiKit.Rect(root, "Aurora2");
            UiKit.Place(glow2, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(560f, 90f), new Vector2(1050f, 650f));
            var gi2 = glow2.gameObject.AddComponent<Image>();
            gi2.sprite = UiSkins.RadialGlow;
            gi2.color = new Color(1f, 0.62f, 0.72f, 0.15f);
            gi2.raycastTarget = false;

            // 真正的彩色月亮图作为小铺招牌（不是字体里的单色月牙）。
            MoonIcon(root, "TitleMoonIcon", 42f, 23f, 56f);
            titleText = Label(root, "Title", "星灯小铺", 48, Gold, 118f, 17f, 500f, 62f, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.AddShadow(titleText, new Color(0f, 0f, 0f, 0.8f), 3f);
            var sub = Label(root, "Subtitle", "MOONLIGHT  ATELIER  ·  以月亮作货币的温柔小铺", 21, new Color(0.75f, 0.76f, 0.97f), 122f, 77f, 800f, 30f);

            var pil = UiKit.Rect(root, "MoonWallet");
            UiKit.Place(pil, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -26f), new Vector2(330f, 58f));
            walletPill = pil;
            UiKit.Image(pil, new Color(0.16f, 0.14f, 0.29f, 0.96f), UiSkins.RoundedPanel).raycastTarget = false;
            Border(pil, new Color(1f, 0.81f, 0.51f, 0.65f));
            MoonIcon(pil, "WalletMoonIcon", 18f, 11f, 38f);
            var pointsRt = UiKit.Rect(pil, "PointsText");
            UiKit.Stretch(pointsRt, 60f, 0f, 10f, 0f);
            headerPoints = UiKit.Label(pointsRt, "月相  0", 25, new Color(1f, 0.91f, 0.68f), TextAnchor.MiddleCenter, FontStyle.Bold);
            headerPoints.raycastTarget = false;

            var closeShopButton = MakeButton(root, "CloseShop", "✕ 返回主菜单", 20, new Color(0.17f, 0.16f, 0.28f, 0.95f), new Color(0.83f, 0.84f, 0.97f),
                1640f, 96f, 250f, 48f, CloseShop);
            // 固定x=1640只在1920宽的16:9画布合适；16:10等窄逻辑画布会把右半按钮裁到屏幕外。
            // 与右上月相钱包同心锚定右边，保持原宽度/右留白，在任何分辨率都完整显示且仍可点击。
            var closeRt = (RectTransform)closeShopButton.transform;
            UiKit.Place(closeRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -96f), new Vector2(250f, 48f));

            var side = Box(root, "Sidebar", 28f, 140f, 224f, 802f);
            PanelBg(side, new Color(0.07f, 0.067f, 0.14f, 0.92f));
            Border(side, new Color(0.45f, 0.44f, 0.83f, 0.35f));
            tabButtons = new Button[3];
            tabLabels = new Text[3];
            var tabTexts = new[] { "月相充值", "✦  角色橱窗", "♡  小物杂货" };
            for (var i = 0; i < 3; i++)
            {
                var idx = i;
                tabButtons[i] = MakeButton(side, "Tab" + i, tabTexts[i], 22, new Color(0.12f, 0.115f, 0.22f), TextDim,
                    14f, 26f + i * 84f, 196f, 64f, () => { tab = idx; pendingMockOrder = ""; BuildTab(); UpdateTabColors(); });
                if (i == 0) DecorateMoonButton(tabButtons[i], 26, 20f);
                tabLabels[i] = tabButtons[i].GetComponentInChildren<Text>();
            }
            var sep = Label(side, "SideTipTitle", "月相小知识", 19, Gold, 22f, 308f, 184f, 28f, TextAnchor.MiddleLeft, FontStyle.Bold);
            var tip = Label(side, "SideTip",
                "月相是月亮碎下的柔光，也是小铺里的货币。\n\n· 1 元 = 10 月相\n· 首充 6 元档赠永久角色「琳奈」\n· 心月狐/清宵/霜绯各 188 月相\n· 小物只影响外观/续航，不绕过关卡规则",
                15, TextDim, 20f, 344f, 184f, 300f);
            tip.lineSpacing = 1.25f;
            serviceText = Label(side, "Service", "支付服务：正在连接…", 15, new Color(0.72f, 0.78f, 0.95f), 20f, 686f, 190f, 92f);
            serviceText.lineSpacing = 1.1f;

            // 标题区钱包（26..84）与「返回主菜单」（96..144）占上方；内容统一从154开始并收短8px，
            // 与返回按钮留出10px净空，底部仍在提示条938之前（此前140会与返回按钮重叠4px）。
            content = Box(root, "Content", 272f, 154f, 1620f, 782f);
            noticeText = Label(root, "Notice", "", 18, new Color(0.91f, 0.87f, 1f), 276f, 938f, 1220f, 36f);
            mockPayButton = MakeButton(root, "MockPayBtn", "✓ 模拟沙箱 · 确认已付款", 19, new Color(0.24f, 0.52f, 0.43f), new Color(0.93f, 1f, 0.95f),
                1204f, 932f, 380f, 44f, () => ConfirmMockAsync().Forget());
            mockPayLabel = mockPayButton.GetComponentInChildren<Text>();
            mockPayButton.gameObject.SetActive(false);
            var foot = Label(root, "Foot", "月相充值由本地沙箱服务核验到账  ·  不收集支付密码  ·  适龄提示：本游戏为轻松向横版跳跃", 14,
                new Color(0.48f, 0.50f, 0.67f), 276f, 990f, 1300f, 26f);
            var ver = Label(root, "Version", "LUMEN TRAIL  /  STARLIGHT SHOP", 14, new Color(0.47f, 0.48f, 0.69f), 1500f, 990f, 360f, 26f,
                TextAnchor.MiddleRight);
            tab = 0;
            UpdateTabColors();
            BuildTab();
            UiPolish.RevealPage(rootRevealGroup, 0.16f, 0.72f);
        }

        void UpdateTabColors()
        {
            if (tabButtons == null) return;
            for (var i = 0; i < tabButtons.Length; i++)
            {
                var on = i == tab;
                var img = tabButtons[i].GetComponent<Image>();
                if (img != null) img.color = on ? new Color(0.38f, 0.31f, 0.68f, 0.98f) : new Color(0.12f, 0.115f, 0.22f, 0.96f);
                if (tabLabels[i] != null) tabLabels[i].color = on ? new Color(1f, 0.92f, 0.72f) : TextDim;
            }
        }

        void ClearPage()
        {
            if (pageRoot != null) Destroy(pageRoot.gameObject);
            pageRoot = Box(content, "Page", 0f, 0f, 1620f, 782f);
        }

        void BuildTab()
        {
            revealCards.Clear();
            ClearPage();
            if (tab == 0) BuildRechargeTab();
            else if (tab == 1) BuildCharactersTab();
            else BuildGoodsTab();
            UiPolish.RevealCards(revealCards, 0.055f, 0.04f);
        }

        // ---------------------------------------------------------- 月相充值
        void BuildRechargeTab()
        {
            var hero = Box(pageRoot, "Banner", 0f, 0f, 1572f, 112f);
            PanelBg(hero, new Color(0.18f, 0.15f, 0.35f, 0.95f));
            Border(hero, new Color(1f, 0.82f, 0.58f, 0.5f));
            MoonIcon(hero, "BannerMoon", 32f, 18f, 76f);
            Label(hero, "BannerTitle", "月相充值 · 首充赠礼", 31, new Color(1f, 0.91f, 0.74f), 120f, 16f, 700f, 40f, TextAnchor.MiddleLeft, FontStyle.Bold);
            Label(hero, "BannerDesc", "首次完成 6 元档：60 月相 + 永久角色「琳奈」（折光溢彩）。月相可用于角色橱窗与小物杂货。", 19,
                new Color(0.84f, 0.82f, 1f), 122f, 61f, 1400f, 32f);

            const float cw = 372f, gap = 28f, top = 138f, ch = 464f;
            for (var i = 0; i < Recharges.Length; i++)
            {
                var p = Recharges[i];
                var x = i * (cw + gap);
                var card = Box(pageRoot, "Recharge" + i, x, top, cw, ch);
                revealCards.Add(card);
                var accent = p.featured ? new Color(1f, 0.80f, 0.57f) : new Color(0.62f, 0.75f, 1f);
                PanelBg(card, p.featured ? new Color(0.19f, 0.13f, 0.26f, 0.97f) : new Color(0.075f, 0.085f, 0.17f, 0.97f));
                Border(card, new Color(accent.r, accent.g, accent.b, p.featured ? 0.82f : 0.38f));
                if (p.featured)
                {
                    var badge = Box(card, "Badge", 22f, 20f, 184f, 30f);
                    PanelBg(badge, new Color(1f, 0.72f, 0.37f, 0.95f));
                    Label(badge, "T", "首充限定", 16, new Color(0.17f, 0.09f, 0.10f), 0f, 0f, 184f, 30f, TextAnchor.MiddleCenter, FontStyle.Bold);
                }
                else
                {
                    Label(card, "Tag", i == 2 ? "多赠 30" : (i == 3 ? "多赠 80" : "灵活补给"), 16, accent, 22f, 20f, 220f, 30f, TextAnchor.MiddleLeft, FontStyle.Bold);
                }
                MoonIcon(card, "Moon", 28f, 72f, 68f);
                Label(card, "Title", p.title, 25, TextMain, 116f, 86f, 230f, 36f, TextAnchor.MiddleLeft, FontStyle.Bold);
                Label(card, "Price", p.price, 39, Gold, 22f, 150f, 300f, 50f, TextAnchor.MiddleLeft, FontStyle.Bold);
                var total = p.basePoints + p.bonusPoints;
                MoonIcon(card, "PointsMoon", 22f, 215f, 32f);
                Label(card, "Points", total + " 月相", 29, new Color(1f, 0.94f, 0.80f), 62f, 210f, 290f, 40f, TextAnchor.MiddleLeft, FontStyle.Bold);
                var gift = p.gift;
                if (p.featured && ShopAccount.First6Claimed)
                    gift = "首充赠礼已领取 · 本档仍可继续购买月相";
                else if (p.featured)
                    gift = "首充赠礼：永久「琳奈」（另含 60 月相）";
                var gt = Label(card, "Gift", gift, 16, p.featured ? new Color(1f, 0.84f, 0.65f) : TextDim, 22f, 260f, cw - 44f, 66f);
                gt.lineSpacing = 1.15f;
                if (p.bonusPoints > 0)
                    Label(card, "Bonus", "含基础 " + p.basePoints + " + 赠送 " + p.bonusPoints, 15, new Color(0.67f, 0.83f, 0.86f), 22f, 334f, cw - 44f, 25f);
                else
                    Label(card, "Bonus", "1 元 = 10 月相 · 足额到账", 15, new Color(0.67f, 0.76f, 0.90f), 22f, 334f, cw - 44f, 25f);
                var pid = p.id;
                var buyBtn = MakeButton(card, "Buy", "立即充值", 22, p.featured ? new Color(1f, 0.73f, 0.40f) : new Color(0.37f, 0.47f, 0.82f),
                    p.featured ? new Color(0.18f, 0.09f, 0.08f) : new Color(0.97f, 0.97f, 1f), 22f, 382f, cw - 44f, 58f,
                    () => BeginTopUp(pid).Forget());
                // UIEffect：只给首充主按钮一次0.62秒、低宽度柔光扫过；其它三个按钮与其他页签不加闪光，避免花哨。
                if (p.featured) UiPolish.AddGentleShineOnce(buyBtn.targetGraphic as Graphic, 0.55f, 0.72f);
            }

            var info = Box(pageRoot, "FirstGiftInfo", 0f, 630f, 1572f, 142f);
            PanelBg(info, new Color(0.07f, 0.065f, 0.135f, 0.92f));
            Border(info, new Color(0.55f, 0.52f, 0.90f, 0.38f));
            MoonIcon(info, "InfoMoon", 24f, 18f, 26f);
            Label(info, "InfoTitle", "月相说明", 22, Gold, 60f, 14f, 240f, 30f, TextAnchor.MiddleLeft, FontStyle.Bold);
            Label(info, "InfoBody",
                "· 月相充值在 LumenTrailPayServer 创建订单，支付宝沙箱付款成功后由服务端核验并原子入账；本游戏端不保存商户私钥。\n· 首充「琳奈」只送一次；三位 188 月相角色为心月狐（万相岁主）、清宵（云隐剑仙）与霜绯（雪巫剑姬），全账号永久拥有。\n· 小物：复活卡×10 = 60 月相；星屑旅伴 = 48 月相；称号 = 28 / 38 月相。所有装饰、复活卡均不替代关卡必蹲/必滑机关规则。",
                15, TextDim, 24f, 50f, 1515f, 88f);
        }

        // ---------------------------------------------------------- 角色橱窗
        void BuildCharactersTab()
        {
            var ids = new[] { ShopAccount.PremiumXingrong, ShopAccount.PremiumLuxi, ShopAccount.PremiumFeiye, ShopAccount.PremiumShuangfei };
            var all = CharacterCatalog.All();
            const float cw = 384f, gap = 12f, ch = 704f;
            for (var i = 0; i < ids.Length; i++)
            {
                var def = CharacterCatalog.Get(ids[i]);
                var idx = Array.IndexOf(all, def);
                var owned = CharacterCatalog.IsUnlocked(idx);
                var selected = owned && CharacterCatalog.CurrentIndex == idx;
                var accent = i == 0 ? new Color(0.95f, 0.72f, 1f) : (i == 1 ? new Color(0.50f, 0.90f, 0.92f) : new Color(1f, 0.48f, 0.62f));
                var card = Box(pageRoot, "HeroCard" + i, i * (cw + gap), 0f, cw, ch);
                revealCards.Add(card);
                PanelBg(card, i == 0 ? new Color(0.13f, 0.095f, 0.21f, 0.98f) : (i == 1 ? new Color(0.055f, 0.13f, 0.17f, 0.98f) : new Color(0.16f, 0.07f, 0.12f, 0.98f)));
                Border(card, new Color(accent.r, accent.g, accent.b, selected ? 0.95f : 0.42f));

                var halo = UiKit.Rect(card, "Halo");
                UiKit.Place(halo, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(340f, 330f));
                var hi = halo.gameObject.AddComponent<Image>();
                hi.sprite = UiSkins.RadialGlow;
                hi.color = new Color(accent.r, accent.g, accent.b, 0.25f);
                hi.raycastTarget = false;
                var halo2 = UiKit.Rect(card, "HaloCore");
                UiKit.Place(halo2, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(230f, 230f));
                var hi2 = halo2.gameObject.AddComponent<Image>();
                hi2.sprite = UiSkins.CircleSolid;
                hi2.color = new Color(accent.r, accent.g, accent.b, 0.08f);
                hi2.raycastTarget = false;

                var pv = UiKit.Rect(card, "Preview");
                UiKit.Place(pv, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(232f, 290f));
                var pimg = pv.gameObject.AddComponent<Image>();
                pimg.sprite = Art.Get(def.SpritePrefix + "signature_0");
                if (pimg.sprite == null) pimg.sprite = Art.Get(def.SpritePrefix + "idle_0");
                pimg.preserveAspect = true;
                pimg.raycastTarget = false;
                var anim = pv.gameObject.AddComponent<ShopHeroPreview>();
                anim.image = pimg; anim.characterId = def.id;

                var badgeText = i == 0 ? "首充 6 元赠礼" : "188 月相";
                var badge = Box(card, "Badge", 14f, 14f, 154f, 28f);
                PanelBg(badge, new Color(accent.r, accent.g, accent.b, 0.92f));
                if (i == 0)
                    Label(badge, "T", badgeText, 14, new Color(0.10f, 0.07f, 0.12f), 0f, 0f, 154f, 28f, TextAnchor.MiddleCenter, FontStyle.Bold);
                else
                {
                    MoonIcon(badge, "BadgeMoon", 22f, 3f, 22f);
                    Label(badge, "T", badgeText, 14, new Color(0.10f, 0.07f, 0.12f), 47f, 0f, 94f, 28f, TextAnchor.MiddleLeft, FontStyle.Bold);
                }

                Label(card, "Name", def.displayName, 31, new Color(1f, 0.95f, 0.90f), 22f, 326f, 190f, 40f, TextAnchor.MiddleLeft, FontStyle.Bold);
                Label(card, "Title", def.title, 21, accent, 200f, 332f, 162f, 30f, TextAnchor.MiddleRight, FontStyle.Bold);
                Label(card, "Prop", "手持：" + def.heldPropName + " · 「" + def.signatureName + "」", 15, new Color(0.93f, 0.85f, 0.77f),
                    22f, 371f, 340f, 26f);
                var blurb = Label(card, "Blurb", def.shopBlurb + "\n" + def.description, 15, TextDim, 22f, 400f, 340f, 86f);
                blurb.lineSpacing = 1.12f;

                var maxHearts = 3 + def.bonusHearts;
                var stats = "生命 " + maxHearts + " 心  ·  专属特性「" + def.traitName + "」" +
                            "\n速度 ×" + def.speedMultiplier.ToString("0.00") + "  ·  跳 " + def.jumpCount + " 段 ×" + def.jumpMultiplier.ToString("0.00") +
                            "  ·  空冲 " + def.airDashCount + " 段" +
                            "\n冲刺 ×" + def.dashMultiplier.ToString("0.00") + " / 冷却 ×" + def.dashCooldownMultiplier.ToString("0.00") + "  ·  月相永久角色";
                var st = Label(card, "Stats", stats, 15, new Color(0.93f, 0.89f, 0.80f), 22f, 492f, 340f, 66f);
                st.lineSpacing = 1.16f;
                var ownedText = owned ? (selected ? "● 当前出战" : "✓ 已拥有") : "未拥有";
                Label(card, "Owned", ownedText, 16, owned ? accent : new Color(0.65f, 0.65f, 0.75f), 22f, 562f, 340f, 24f,
                    TextAnchor.MiddleLeft, FontStyle.Bold);

                var bid = ids[i];
                var bIdx = idx;
                if (owned)
                {
                    MakeButton(card, "Equip", selected ? "正在使用" : "设为出战", 22,
                        selected ? new Color(0.24f, 0.27f, 0.36f) : new Color(0.34f, 0.56f, 0.65f),
                        selected ? TextDim : TextMain, 22f, 596f, 340f, 54f,
                        () => SelectCharacter(bIdx).Forget());
                }
                else if (i == 0)
                {
                    MakeButton(card, "GoFirst", "去 6 元首充获得", 21, new Color(1f, 0.73f, 0.42f), new Color(0.18f, 0.09f, 0.08f),
                        22f, 596f, 340f, 54f, () => { tab = 0; pendingMockOrder = ""; BuildTab(); UpdateTabColors(); Notice("选择 6 元档完成首充，即可把琳奈带回家。"); });
                }
                else
                {
                    var buyCharBtn = MakeButton(card, "BuyChar", "188 月相 · 购买", 21, new Color(0.42f, 0.31f, 0.73f), new Color(1f, 0.96f, 0.87f),
                        22f, 596f, 340f, 54f, () => BuyAsync("char_" + bid).Forget());
                    DecorateMoonButton(buyCharBtn, 32);
                }
                var tag = Label(card, "TagHint", owned ? "全账号永久角色 · 可随时切换" : (i == 0 ? "琳奈：首充即得的衍射佩枪少女" : "比常驻与首充角色更强的月相限定"),
                    14, new Color(0.65f, 0.67f, 0.82f), 22f, 666f, 340f, 24f, TextAnchor.MiddleLeft);
            }
        }

        // ---------------------------------------------------------- 小物杂货
        void BuildGoodsTab()
        {
            for (var i = 0; i < Items.Length; i++)
            {
                var it = Items[i];
                var col = i % 2;
                var row = i / 2;
                var card = Box(pageRoot, "GoodsCard" + i, col * 798f, row * 382f, 774f, 360f);
                revealCards.Add(card);
                PanelBg(card, new Color(0.07f, 0.075f, 0.15f, 0.97f));
                Border(card, new Color(it.tint.r, it.tint.g, it.tint.b, 0.48f));
                var iconHalo = UiKit.Rect(card, "Halo");
                UiKit.Place(iconHalo, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -70f), new Vector2(208f, 208f));
                var hi = iconHalo.gameObject.AddComponent<Image>();
                hi.sprite = UiSkins.CircleSolid;
                hi.color = new Color(it.tint.r, it.tint.g, it.tint.b, 0.15f);
                hi.raycastTarget = false;
                var glyph = Label(card, "Glyph", it.glyph, 77, it.tint, 48f, 40f, 180f, 160f, TextAnchor.MiddleCenter, FontStyle.Bold);
                Label(card, "Tag", it.detail, 15, it.tint, 240f, 24f, 500f, 26f, TextAnchor.MiddleLeft, FontStyle.Bold);
                Label(card, "Name", it.name, 30, TextMain, 240f, 53f, 500f, 42f, TextAnchor.MiddleLeft, FontStyle.Bold);
                var desc = Label(card, "Desc", it.desc, 17, TextDim, 240f, 108f, 500f, 96f);
                desc.lineSpacing = 1.18f;
                string ownedStr;
                if (it.sku == "revive_10") ownedStr = "当前持有：" + wallet.reviveCards + " 张复活卡";
                else ownedStr = ShopWardrobe.PreviewStatus(it.sku);
                bool cosmeticActive = it.sku == "companion_bunny" ? ShopWardrobe.IsCompanionEquipped(ShopWardrobe.Bunny) : ShopWardrobe.IsTitleEquipped(it.sku);
                Label(card, "Owned", ownedStr, 17, cosmeticActive ? new Color(0.62f, 0.96f, 0.82f) : new Color(0.91f, 0.84f, 0.73f), 240f, 210f, 500f, 26f, TextAnchor.MiddleLeft, FontStyle.Bold);
                MoonIcon(card, "PriceMoon", 36f, 272f, 32f);
                Label(card, "Price", it.price + " 月相", 28, Gold, 74f, 268f, 222f, 38f, TextAnchor.MiddleLeft, FontStyle.Bold);
                var sku = it.sku;
                var ownedOnce = (sku == "companion_bunny" && wallet.ownsCompanionBunny) ||
                                (sku == "title_moon" && wallet.ownsTitleMoon) ||
                                (sku == "title_star" && wallet.ownsTitleStar);
                if (ownedOnce)
                {
                    // 已拥有不再是死按钮：绒月兔可携带/收起；两个称号可切换佩戴或取下（三件均为纯外观）。
                    string actionText = sku == "companion_bunny"
                        ? (cosmeticActive ? "✓ 伴游中 · 点此收起" : "携带绒月兔伴游")
                        : (cosmeticActive ? "✓ 佩戴中 · 点此取下" : "切换佩戴此称号");
                    Color actionBg = cosmeticActive ? new Color(0.17f, 0.54f, 0.45f, 0.98f) : new Color(it.tint.r * 0.80f, it.tint.g * 0.80f, it.tint.b * 0.92f, 0.98f);
                    Color actionFg = cosmeticActive ? new Color(0.9f, 1f, 0.95f) : new Color(0.11f, 0.075f, 0.17f);
                    goodsActionButtons[i] = MakeButton(card, "OwnedBtn", actionText, 19, actionBg, actionFg, 492f, 270f, 246f, 54f, () => ToggleCosmetic(sku));
                }
                else
                {
                    var buyGoodsBtn = MakeButton(card, "Buy", "用月相购买", 21, new Color(it.tint.r, it.tint.g, it.tint.b, 0.92f), new Color(0.11f, 0.075f, 0.12f),
                        492f, 270f, 246f, 54f, () => BuyAsync(sku).Forget());
                    DecorateMoonButton(buyGoodsBtn, 27);
                    goodsActionButtons[i] = buyGoodsBtn;
                }
            }
            var note = Label(pageRoot, "GoodsNote", "♡ 小物说明：复活卡仅在单人致命伤时选择使用；绒月兔与称号纯装饰，已拥有后可点右侧按钮携带/收起或切换佩戴，不改数值或机关判定。", 16,
                TextDim, 4f, 746f, 1560f, 30f);
        }

        /// <summary>切换已拥有的纯装饰小物：只写账号外观偏好，不扣款、不修改所有权、不碰关卡规则。</summary>
        void ToggleCosmetic(string sku)
        {
            if (busy) return;
            if (!Account.IsLoggedIn) return;
            if (sku == "companion_bunny")
            {
                if (!ShopAccount.OwnsCompanionBunny) { Notice("尚未拥有绒月兔，不能携带。"); return; }
                bool was = ShopWardrobe.IsCompanionEquipped(ShopWardrobe.Bunny);
                ShopWardrobe.SetCompanionEquipped(!was);
                Notice(was ? "已收起「星屑旅伴 · 绒月兔」· 不会跟随进关，可随时回来再携带"
                           : "已携带「星屑旅伴 · 绒月兔」· 进入关卡后会漂游伴行（纯装饰，不影响数值）");
                Debug.Log("[ShopWardrobe] companion_bunny equipped=" + ShopWardrobe.IsCompanionEquipped(ShopWardrobe.Bunny));
            }
            else if (sku == "title_moon" || sku == "title_star")
            {
                bool was = ShopWardrobe.IsTitleEquipped(sku);
                if (was) { ShopWardrobe.UnequipTitle(); Notice("已取下当前称号 · 角色页将不再显示称号"); }
                else if (ShopWardrobe.EquipTitle(sku))
                {
                    Notice("已佩戴称号「" + ShopWardrobe.EquippedTitleName + "」· 角色页会立即显示，可随时切换另一称号");
                }
                else { Notice("尚未拥有这个称号，不能佩戴。"); return; }
                Debug.Log("[ShopWardrobe] title equipped=" + ShopWardrobe.EquippedTitleId);
            }
            if (onChanged != null) onChanged();
            BuildTab();
        }

        // 最终exe外观切换回归入口：只读查询与模拟点击同一批真实按钮。
        public void ShowGoodsTabForTest() { tab = 2; pendingMockOrder = ""; BuildTab(); UpdateTabColors(); }
        public Button GoodsActionButtonForTest(int index) { return index >= 0 && index < goodsActionButtons.Length ? goodsActionButtons[index] : null; }
        public string GoodsTextForTest(int index, string field)
        {
            if (pageRoot == null) return "";
            var card = pageRoot.Find("GoodsCard" + index);
            if (card == null) return "";
            var t = card.Find(field);
            var label = t != null ? t.GetComponent<Text>() : null;
            return label != null ? label.text : "";
        }
        public string NoticeForTest { get { return noticeText != null ? noticeText.text : ""; } }
        public void CloseForTest() { CloseShop(); }

        async UniTaskVoid RefreshFromServer()
        {
            bool online = false; string mode = ""; string err = "";
            try
            {
                var h = await ShopApi.HealthAsync();
                if (this == null) return;
                online = h != null && h.ok;
                mode = h != null ? h.mode : "";
                if (!online) err = h != null ? h.error : "无响应";
            }
            catch (Exception ex) { err = ex.Message; }
            serverOnline = online; serverMock = mode == "mock";
            if (serviceText != null)
            {
                serviceText.text = !online ? "支付服务：未连接\n请先启动随包服务 LumenTrailPayServer.exe\n（当前仅显示本机上次同步月相）"
                    : (serverMock ? "支付服务：✓ 已连接\n模式：本地模拟沙箱\n可点充值后直接“模拟付款”" : "支付服务：✓ 已连接\n模式：支付宝沙箱\n将在浏览器打开沙箱收银台");
                serviceText.color = !online ? new Color(1f, 0.62f, 0.60f) : new Color(0.68f, 0.94f, 0.80f);
            }
            if (!online)
            {
                Notice("支付服务未连接；请先运行 LumenTrailPayServer.exe 后再刷新（或重启商城）。");
                if (this != null) RefreshHeader();
                return;
            }
            try
            {
                // 先把离线排队的复活卡使用提交账本；即使仍断线，下面 ApplyWallet 也会按 pending 预扣显示。
                await ShopAccount.FlushPendingReviveConsumesAsync();
                if (this == null) return;
                var w = await ShopApi.GetWalletAsync(Account.CurrentUser);
                if (this == null) return;
                if (w != null && w.ok)
                {
                    ShopAccount.ApplyWallet(w); wallet = w; RefreshHeader(); BuildTab();
                    Notice("月相钱包已同步 · 以服务端账本为准");
                    return;
                }
                Notice("读取月相钱包失败：" + (w != null ? w.error : "空响应"));
            }
            catch (Exception ex) { Notice("读取月相钱包失败：" + ex.Message); }
            if (this != null) RefreshHeader();
        }

        async UniTaskVoid BeginTopUp(string productId)
        {
            if (busy) return;
            if (!serverOnline) { Notice("支付服务未连接：先启动随包的 LumenTrailPayServer.exe"); return; }
            busy = true; pendingMockOrder = "";
            Notice("正在创建月相订单…");
            var rid = Guid.NewGuid().ToString("N");
            ShopOrderReply r = null;
            try { r = await ShopApi.CreateOrderAsync(Account.CurrentUser, productId, rid); }
            catch (Exception ex) { Notice("创建订单失败：" + ex.Message); }
            if (this == null) return;
            if (r == null || !r.ok || string.IsNullOrEmpty(r.orderId))
            {
                busy = false; Notice("创建订单失败：" + (r != null ? r.error : "无响应")); return;
            }
            if (ServerMockMode())
            {
                pendingMockOrder = r.orderId;
                busy = false;
                Notice("模拟沙箱订单已创建：" + r.orderId + " · 请点击右下角「模拟沙箱确认已付款」");
                if (mockPayButton != null) mockPayButton.gameObject.SetActive(true);
                return;
            }
            Notice("订单 " + r.orderId + " 已创建，正在打开支付宝沙箱收银台…");
            // 不再用 Application.OpenURL 交给可能处在管理员权限的旧 Edge 会话。
            // 直接启动独立 profile 的 Edge 窗口（不需要管理员权限），并把链接放剪贴板作为双重兜底。
            string openMethod;
            bool opened = ExternalBrowser.OpenPaymentUrl(r.payUrl, out openMethod);
            try { GUIUtility.systemCopyBuffer = r.payUrl; } catch { }
            Debug.Log("[Shop] 打开沙箱收银台 method=" + openMethod + " ok=" + opened);
            if (!opened) Notice("订单 " + r.orderId + " 已创建；自动打开浏览器失败，支付链接已复制到剪贴板，请粘贴到浏览器地址栏打开（订单15分钟内有效）。");
            else Notice("订单 " + r.orderId + " 已创建；已打开沙箱收银台。若没看到窗口，可在浏览器地址栏粘贴链接（已复制到剪贴板）。");
            await PollOrder(r.orderId);
        }

        bool ServerMockMode()
        {
            if (serverMock) return true;
            return false;
        }

        async UniTask PollOrder(string orderId)
        {
            var start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 190f)
            {
                await UniTask.Delay(TimeSpan.FromSeconds(1.2f), ignoreTimeScale: true);
                if (this == null) return;
                ShopOrderReply q = null;
                try { q = await ShopApi.QueryOrderAsync(Account.CurrentUser, orderId); } catch { }
                if (this == null) return;
                if (q == null) continue;
                if (q.ok && q.status == "paid")
                {
                    CompletePaid(q);
                    return;
                }
                if (q.ok && (q.status == "failed" || q.status == "closed"))
                {
                    busy = false; Notice("订单未完成：" + q.status + "，请重新发起充值。"); return;
                }
                if (!q.ok && !string.IsNullOrEmpty(q.error))
                    Notice("等待支付结果中…（" + q.error + "）");
            }
            busy = false; Notice("订单查询超时；若已付款请重新打开商城/稍后点刷新。");
        }

        async UniTaskVoid ConfirmMockAsync()
        {
            if (string.IsNullOrEmpty(pendingMockOrder) || busy) return;
            var oid = pendingMockOrder;
            busy = true; Notice("模拟沙箱：正在确认付款并核验订单…");
            ShopOrderReply r = null;
            try { r = await ShopApi.MockPayAsync(oid); } catch (Exception ex) { Notice("模拟付款失败：" + ex.Message); busy = false; return; }
            if (this == null) return;
            if (r == null || !r.ok) { busy = false; Notice("模拟付款失败：" + (r != null ? r.error : "无响应")); return; }
            await UniTask.Yield();
            ShopOrderReply q = null;
            try { q = await ShopApi.QueryOrderAsync(Account.CurrentUser, oid); } catch { }
            if (this == null) return;
            if (q != null && q.ok && q.status == "paid") CompletePaid(q);
            else { busy = false; Notice("付款已确认，但读取月相订单失败：" + (q != null ? q.error : "无响应")); }
        }

        void CompletePaid(ShopOrderReply q)
        {
            busy = false; pendingMockOrder = "";
            if (mockPayButton != null) mockPayButton.gameObject.SetActive(false);
            if (q.wallet != null && q.wallet.ok)
            {
                ShopAccount.ApplyWallet(q.wallet); wallet = q.wallet;
                RefreshHeader();
                var gift = q.firstGift ? "；首充赠礼「琳奈」已送达角色橱窗" : "";
                Notice("月相到账 +" + q.totalPoints + "（订单 " + q.orderId + "）" + gift);
            }
            else Notice("订单已付款，但月相钱包同步失败，请重新打开商城。");
            if (onChanged != null) onChanged();
            BuildTab();
        }

        async UniTaskVoid BuyAsync(string sku)
        {
            if (busy) return;
            if (!serverOnline) { Notice("支付服务未连接：先启动随包的 LumenTrailPayServer.exe"); return; }
            busy = true;
            Notice("正在用月相结算…");
            ShopBuyReply r = null;
            var rid = Guid.NewGuid().ToString("N");
            try { r = await ShopApi.BuyAsync(Account.CurrentUser, sku, rid); } catch (Exception ex) { Notice("购买失败：" + ex.Message); }
            if (this == null) return;
            busy = false;
            if (r == null || !r.ok)
            {
                Notice("购买失败：" + (r != null ? r.error : "无响应"));
                return;
            }
            if (r.wallet != null) { ShopAccount.ApplyWallet(r.wallet); wallet = r.wallet; }
            RefreshHeader();
            if (sku.StartsWith("char_"))
            {
                var cid = sku.Substring(5);
                var all = CharacterCatalog.All();
                for (var i = 0; i < all.Length; i++)
                    if (all[i].id == cid && CharacterCatalog.IsUnlocked(i))
                    {
                        CharacterCatalog.CurrentIndex = i;
                        Notice("已将「" + all[i].displayName + "」设为出战角色 ♡");
                        break;
                    }
            }
            else if (sku == "revive_10") Notice("已购入复活卡 ×10，当前持有 " + wallet.reviveCards + " 张。");
            else if (sku == "companion_bunny")
            {
                ShopWardrobe.SetCompanionEquipped(true);
                Notice("已购入并携带「星屑旅伴 · 绒月兔」· 进入关卡后会伴游；可随时在右侧按钮收起");
            }
            else if (sku == "title_moon" || sku == "title_star")
            {
                ShopWardrobe.EquipTitle(sku);
                Notice("已购入并佩戴称号「" + ShopWardrobe.EquippedTitleName + "」· 可随时切换或取下");
            }
            else Notice("小物已永久收入你的星灯小铺衣柜。");
            if (onChanged != null) onChanged();
            BuildTab();
        }

        async UniTaskVoid SelectCharacter(int index)
        {
            if (busy) return;
            if (!CharacterCatalog.IsUnlocked(index)) { Notice("这个角色尚未拥有。"); return; }
            CharacterCatalog.CurrentIndex = index;
            var def = CharacterCatalog.All()[index];
            Notice("已切换为「" + def.displayName + "」 · " + def.AbilityText);
            await UniTask.Yield();
            if (this == null) return;
            if (onChanged != null) onChanged();
            BuildTab();
        }

        void CloseShop()
        {
            if (onClosed != null) { var cb = onClosed; onClosed = null; cb(); }
            Destroy(gameObject);
        }
    }
}
