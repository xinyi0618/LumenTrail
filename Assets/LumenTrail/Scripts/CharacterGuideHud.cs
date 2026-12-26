using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 每局开局即显示的局内角色框：常驻小卡片写着当前角色/称号/核心能力；
    /// 鼠标指针移到卡片上，展开完整角色详情（基础数值、专属特性、招牌动作、招牌动作后的 Buff 与当前状态）。
    /// 只读展示，不改任何战斗/跑酷/技能数值。可挂在剧情 GameHud 或无尽 HUD 同一个 Canvas 根下。
    /// </summary>
    public class CharacterGuideHud : MonoBehaviour
    {
        RectTransform canvasRoot, card, tip;
        Text cardName, cardSummary, tipTitle, tipBase, tipTraitTitle, tipTraitBody, tipSigTitle, tipSigBody, tipBuffTitle, tipBuffBody, tipStatus;
        string builtId = "";
        bool blocked;
        float width = 392f;
        /// <summary>PlayMode 自动探针用的可选指针覆盖；正常运行为 null，始终读真实鼠标位置。</summary>
        [System.NonSerialized] public static Vector2? debugPointerOverride;

        public void Build(RectTransform uiRoot, float left = 24f, float bottom = 72f, float cardWidth = 392f)
        {
            canvasRoot = uiRoot; width = cardWidth;
            card = UiKit.Rect(uiRoot, "CharacterGuideCard");
            UiKit.Place(card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(left, bottom), new Vector2(cardWidth, 68f));
            var bg = UiKit.Image(card, new Color(0.05f, 0.07f, 0.14f, 0.90f));
            bg.raycastTarget = false;
            var strokeRt = UiKit.Rect(card, "Stroke"); UiKit.Stretch(strokeRt);
            var si = strokeRt.gameObject.AddComponent<Image>(); si.sprite = UiSkins.RoundedOutline; si.type = Image.Type.Sliced; si.color = new Color(0.58f, 0.82f, 1f, 0.52f); si.raycastTarget = false;
            var iconSp = Art.Get("endless_light_0");
            if (iconSp != null)
            {
                var ic = UiKit.Rect(card, "Icon"); UiKit.Place(ic, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(50f, 50f));
                var im = UiKit.SpriteImage(ic, iconSp); im.raycastTarget = false;
            }
            cardName = UiKit.Label(UiKit.Rect(card, "Name"), "", 20, UiKit.GoldSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
            UiKit.Place(cardName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(66f, -5f), new Vector2(cardWidth - 80f, 27f));
            UiKit.AddShadow(cardName, new Color(0f, 0f, 0f, 0.7f), 2f);
            cardSummary = UiKit.Label(UiKit.Rect(card, "Summary"), "", 16, new Color(0.82f, 0.89f, 1f, 0.98f), TextAnchor.MiddleLeft, FontStyle.Normal);
            UiKit.Place(cardSummary.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(66f, -34f), new Vector2(cardWidth - 76f, 26f));
            UiKit.AddShadow(cardSummary, new Color(0f, 0f, 0f, 0.6f), 1.5f);

            tip = UiKit.Rect(uiRoot, "CharacterGuideTip");
            UiKit.Place(tip, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(left + cardWidth + 12f, bottom), new Vector2(814f, 564f));
            var tbg = UiKit.Image(tip, new Color(0.045f, 0.060f, 0.120f, 0.980f)); tbg.raycastTarget = false;
            var ts = UiKit.Rect(tip, "Stroke"); UiKit.Stretch(ts);
            var tsi = ts.gameObject.AddComponent<Image>(); tsi.sprite = UiSkins.RoundedOutline; tsi.type = Image.Type.Sliced; tsi.color = new Color(1f, 0.85f, 0.40f, 0.58f); tsi.raycastTarget = false;
            tipTitle = TipLabel(tip, "Title", 16, -14, 34, 26, UiKit.Gold, FontStyle.Bold);
            tipBase = TipLabel(tip, "Base", 16, -48, 52, 16, new Color(0.83f, 0.91f, 1f, 1f), FontStyle.Normal);
            tipTraitTitle = TipLabel(tip, "TraitTitle", 16, -102, 28, 18, new Color(0.66f, 1f, 0.88f, 1f), FontStyle.Bold);
            tipTraitBody = TipLabel(tip, "TraitBody", 16, -130, 92, 16, new Color(0.88f, 0.93f, 1f, 1f), FontStyle.Normal);
            tipSigTitle = TipLabel(tip, "SigTitle", 16, -228, 28, 18, new Color(1f, 0.84f, 0.54f, 1f), FontStyle.Bold);
            tipSigBody = TipLabel(tip, "SigBody", 16, -258, 46, 16, new Color(0.88f, 0.93f, 1f, 1f), FontStyle.Normal);
            tipBuffTitle = TipLabel(tip, "BuffTitle", 16, -308, 28, 18, new Color(1f, 0.84f, 0.54f, 1f), FontStyle.Bold);
            tipBuffBody = TipLabel(tip, "BuffBody", 16, -336, 126, 16, new Color(0.90f, 0.94f, 1f, 1f), FontStyle.Normal);
            tipStatus = TipLabel(tip, "Status", 16, -474, 70, 16, new Color(0.68f, 1f, 0.86f, 1f), FontStyle.Normal);
            tip.gameObject.SetActive(false);
        }

        Text TipLabel(RectTransform parent, string name, float x, float y, float height, int size, Color color, FontStyle style)
        {
            var rt = UiKit.Rect(parent, name);
            UiKit.Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, y), new Vector2(766f, height));
            var t = UiKit.Label(rt, "", size, color, TextAnchor.UpperLeft, style);
            t.lineSpacing = 1.10f;
            if (style == FontStyle.Bold) UiKit.AddShadow(t, new Color(0f, 0f, 0f, 0.65f), 1.5f);
            return t;
        }

        public void SetBlocked(bool b) { blocked = b; }

        void LateUpdate()
        {
            if (card == null || tip == null) return;
            if (blocked) { if (tip.gameObject.activeSelf) tip.gameObject.SetActive(false); if (card.gameObject.activeSelf) card.gameObject.SetActive(false); return; }
            if (!card.gameObject.activeSelf) card.gameObject.SetActive(true);
            HeroController hero = null; var gm = GameManager.Instance; if (gm != null) hero = gm.hero;
            if (hero == null) hero = FindObjectOfType<HeroController>();
            CharacterDef def = hero != null && hero.Character != null ? hero.Character : CharacterCatalog.SafeCurrent;
            if (def == null) return;
            string id = string.IsNullOrEmpty(def.id) ? "?" : def.id;
            if (builtId != id) { builtId = id; RefreshStatic(def); }
            Vector2 pointer = debugPointerOverride ?? (Vector2)Input.mousePosition;
            bool hover = RectTransformUtility.RectangleContainsScreenPoint(card, pointer, null);
            if (tip.gameObject.activeSelf != hover) tip.gameObject.SetActive(hover);
            if (hover && hero != null && tipStatus != null) tipStatus.text = CharacterGuideText.LiveBuffStatus(hero);
        }

        void RefreshStatic(CharacterDef def)
        {
            string id = def.id ?? "";
            cardName.text = def.displayName + " · " + def.title;
            cardSummary.text = CharacterGuideText.CardSummary(def);
            tipTitle.text = "角色详情 · " + def.displayName + "「" + def.title + "」";
            tipBase.text = CharacterGuideText.BaseStats(def);
            bool hasTrait = !string.IsNullOrEmpty(def.traitName);
            tipTraitTitle.text = hasTrait ? "【常驻专属特性】" + def.traitName : "【角色特点】";
            tipTraitBody.text = hasTrait ? CharacterGuideText.TraitOnly(def) : def.description;
            if (!hasTrait) tipTraitBody.text = string.IsNullOrEmpty(def.description) ? "均衡可靠的基础角色。" : def.description;
            tipSigTitle.text = "【招牌动作】" + CharacterGuideText.SignatureAction(id) + "（按 E 发动）";
            tipSigBody.text = CharacterGuideText.SignatureActionDesc(id) + "\n每局首次发动后触发：" + CharacterGuideText.SignatureBuffName(id) + "（" + CharacterGuideText.SignatureBuffSeconds(id) + "秒）";
            tipBuffTitle.text = "【招牌 Buff 详情】" + CharacterGuideText.SignatureBuffName(id) + " · " + CharacterGuideText.SignatureBuffSeconds(id) + " 秒";
            tipBuffBody.text = CharacterGuideText.SignatureBuffDesc(id);
            tipStatus.text = CharacterGuideText.LiveBuffStatus(null);
        }
    }
}
