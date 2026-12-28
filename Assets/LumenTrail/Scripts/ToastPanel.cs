using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 提示面板（PPT 实战项目的「提示面板」）。
    /// 继承 BasePanel，由 UiManager 统一管理。
    /// 用于显示 Toast 式的居中提示。
    /// </summary>
    public class ToastPanel : BasePanel
    {
        public override string PanelName { get { return "Toast"; } }

        Text messageText;
        CanvasGroup group;
        float showTimer;
        float fadeSpeed = 3.2f;
        float lifeTime = 1.8f;

        protected override void OnBuild()
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            // 半透明圆角底板
            var boxRt = UiKit.Rect(root, "Box");
            UiKit.Place(boxRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 210f), new Vector2(760f, 66f));

            var glowRt = UiKit.Rect(boxRt, "Glow");
            UiKit.Stretch(glowRt, -50, -30, -50, -30);
            var glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = UiSkins.RadialGlow;
            glowImg.type = Image.Type.Simple;
            glowImg.color = new Color(1f, 0.85f, 0.4f, 0.14f);
            glowImg.raycastTarget = false;

            var bg = boxRt.gameObject.AddComponent<Image>();
            bg.sprite = UiSkins.RoundedPanel;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.07f, 0.09f, 0.16f, 0.92f);
            bg.raycastTarget = false;

            var strokeRt = UiKit.Rect(boxRt, "Stroke");
            UiKit.Stretch(strokeRt);
            var strokeImg = strokeRt.gameObject.AddComponent<Image>();
            strokeImg.sprite = UiSkins.RoundedOutline;
            strokeImg.type = Image.Type.Sliced;
            strokeImg.color = new Color(1f, 0.85f, 0.4f, 0.45f);
            strokeImg.raycastTarget = false;

            var txtRt = UiKit.Rect(boxRt, "Text");
            UiKit.Stretch(txtRt, 20, 6, 20, 6);
            messageText = UiKit.Label(txtRt, "", 26, UiKit.GoldSoft, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.AddShadow(messageText, new Color(0f, 0f, 0f, 0.85f), 3f);

            group.alpha = 0f;
        }

        /// <summary>显示一条提示。</summary>
        public void ShowMessage(string msg, Color? color = null)
        {
            EnsureInit();

            // 空提示不是“显示一条空消息”，而是根本不该出现。旧调用 ShowMessage("") 会把
            // 圆角底板＋金色辉光以 alpha=1 显示 1.8 秒，造成每次加载/返回主菜单的无字空框。
            if (string.IsNullOrWhiteSpace(msg))
            {
                if (messageText != null) messageText.text = "";
                Hide();
                return;
            }

            if (messageText != null)
            {
                messageText.text = msg;
                messageText.color = color ?? UiKit.GoldSoft;
            }

            gameObject.SetActive(true);
            if (group != null) group.alpha = 1f;
            showTimer = lifeTime;
        }

        protected override void OnShow()
        {
            showTimer = lifeTime;
        }

        void Update()
        {
            if (group == null) return;

            if (showTimer > 0f)
            {
                showTimer -= Time.unscaledDeltaTime;
            }
            else
            {
                group.alpha = Mathf.MoveTowards(group.alpha, 0f, fadeSpeed * Time.unscaledDeltaTime);
                if (group.alpha <= 0.001f) Hide();
            }
        }
    }
}
