using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 已购永久小物的“穿戴偏好”。所有权仍由PayServer钱包确认；这里只决定已拥有外观是否显示。
    /// 偏好随账号存档保存，不改变任何数值、碰撞、伤害或机关规则，也不产生新的扣费。
    /// </summary>
    public static class ShopWardrobe
    {
        public const string KeyCompanion = "Shop.Equipped.Companion";
        public const string KeyTitle = "Shop.Equipped.Title";
        public const string None = "none";
        public const string Bunny = "bunny";
        public const string TitleMoon = "moon";
        public const string TitleStar = "star";

        /// <summary>当前携带的局内陪伴ID；空字符串=已收起或未拥有。</summary>
        public static string EquippedCompanionId
        {
            get
            {
                var raw = Account.GetString(KeyCompanion, "");
                if (raw == None) return "";
                if (raw == Bunny) return ShopAccount.OwnsCompanionBunny ? Bunny : "";
                // 旧存档没有偏好键：保留原本“拥有绒月兔即自动伴游”的默认。
                return raw.Length == 0 && ShopAccount.OwnsCompanionBunny ? Bunny : "";
            }
        }

        public static bool IsCompanionEquipped(string id)
        {
            return !string.IsNullOrEmpty(id) && EquippedCompanionId == id;
        }

        /// <summary>当前佩戴的称号ID：moon / star；空字符串=未佩戴或无可用称号。</summary>
        public static string EquippedTitleId
        {
            get
            {
                var raw = Account.GetString(KeyTitle, "");
                if (raw == None) return "";
                if (raw == TitleMoon) return ShopAccount.OwnsTitleMoon ? TitleMoon : (ShopAccount.OwnsTitleStar ? TitleStar : "");
                if (raw == TitleStar) return ShopAccount.OwnsTitleStar ? TitleStar : (ShopAccount.OwnsTitleMoon ? TitleMoon : "");
                // 旧存档同时拥有两个称号时原本固定显示绒月旅人；无偏好键时保留该默认。
                if (raw.Length == 0)
                {
                    if (ShopAccount.OwnsTitleMoon) return TitleMoon;
                    if (ShopAccount.OwnsTitleStar) return TitleStar;
                }
                return "";
            }
        }

        public static string EquippedTitleName
        {
            get
            {
                var id = EquippedTitleId;
                if (id == TitleMoon) return "绒月旅人";
                if (id == TitleStar) return "星灯收藏家";
                return "";
            }
        }

        public static bool IsTitleEquipped(string sku)
        {
            if (sku == "title_moon") return EquippedTitleId == TitleMoon;
            if (sku == "title_star") return EquippedTitleId == TitleStar;
            return false;
        }

        /// <summary>携带/收起已拥有的绒月兔。返回false表示并未拥有；不做任何购买或扣款。</summary>
        public static bool SetCompanionEquipped(bool on)
        {
            if (on && !ShopAccount.OwnsCompanionBunny) return false;
            if (!Account.IsLoggedIn) return false;
            Account.SetString(KeyCompanion, on ? Bunny : None);
            return true;
        }

        /// <summary>佩戴指定已拥有的称号（两称号互斥）；不改变钱包所有权。</summary>
        public static bool EquipTitle(string sku)
        {
            if (!Account.IsLoggedIn) return false;
            if (sku == "title_moon" && ShopAccount.OwnsTitleMoon) { Account.SetString(KeyTitle, TitleMoon); return true; }
            if (sku == "title_star" && ShopAccount.OwnsTitleStar) { Account.SetString(KeyTitle, TitleStar); return true; }
            return false;
        }

        public static bool UnequipTitle()
        {
            if (!Account.IsLoggedIn) return false;
            Account.SetString(KeyTitle, None);
            return true;
        }

        /// <summary>测试/诊断用标题预览，不修改存档。</summary>
        public static string PreviewStatus(string sku)
        {
            if (sku == "companion_bunny")
                return ShopAccount.OwnsCompanionBunny ? (IsCompanionEquipped(Bunny) ? "✓ 已拥有 · 正在局内伴游" : "✓ 已拥有 · 已收起，不跟随") : "尚未拥有";
            if ((sku == "title_moon" && ShopAccount.OwnsTitleMoon) || (sku == "title_star" && ShopAccount.OwnsTitleStar))
                return IsTitleEquipped(sku) ? "✓ 已拥有 · 当前佩戴中" : "✓ 已拥有 · 可切换佩戴";
            return "尚未拥有";
        }
    }
}
