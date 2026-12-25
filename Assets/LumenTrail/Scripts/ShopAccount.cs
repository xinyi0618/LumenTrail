using System;
using UnityEngine;

namespace LumenTrail
{
    [Serializable]
    public class ShopWallet
    {
        public bool ok;
        public string error = "";
        public string code = "";
        public int points;
        public string[] ownedCharacters = new string[0];
        public int reviveCards;
        public bool ownsCompanionBunny;
        public bool ownsTitleMoon;
        public bool ownsTitleStar;
        public bool first6Claimed;
        public int revision;
    }

    /// <summary>
    /// 当前登录账号的月相/付费角色/小物镜像。交易与账本由 LumenTrailPayServer 原子处理；
    /// 这里把返回的钱包写进该账号的 SaveStore（随云存档同步），离线可查看但不可自行充值/购买。
    /// </summary>
    public static class ShopAccount
    {
        public const string PremiumXingrong = "xingrong";
        public const string PremiumLuxi = "luxi";
        public const string PremiumFeiye = "feiye";
        public const string PremiumShuangfei = "shuangfei";
        public const string KeyPoints = "Shop.Points";
        public const string KeyRevive = "Shop.ReviveCards";
        public const string KeyCompanionBunny = "Shop.Cosmetic.CompanionBunny";
        public const string KeyTitleMoon = "Shop.Cosmetic.TitleMoon";
        public const string KeyTitleStar = "Shop.Cosmetic.TitleStar";
        public const string KeyFirst6 = "Shop.First6Claimed";
        public const string KeyRevision = "Shop.WalletRevision";

        public static readonly string[] PaidCharacterIds = { PremiumXingrong, PremiumLuxi, PremiumFeiye, PremiumShuangfei };

        public static int Points { get { return Mathf.Max(0, Account.GetInt(KeyPoints, 0)); } }
        public static int ReviveCards { get { return Mathf.Max(0, Account.GetInt(KeyRevive, 0)); } }
        public static bool OwnsCompanionBunny { get { return Account.GetInt(KeyCompanionBunny, 0) > 0; } }
        public static bool OwnsTitleMoon { get { return Account.GetInt(KeyTitleMoon, 0) > 0; } }
        public static bool OwnsTitleStar { get { return Account.GetInt(KeyTitleStar, 0) > 0; } }
        public static bool First6Claimed { get { return Account.GetInt(KeyFirst6, 0) > 0; } }
        public static int WalletRevision { get { return Account.GetInt(KeyRevision, 0); } }

        public static string OwnedKey(string characterId) { return "Shop.Own." + characterId; }
        public static bool OwnsCharacter(string characterId)
        {
            return !string.IsNullOrEmpty(characterId) && Account.GetInt(OwnedKey(characterId), 0) > 0;
        }

        public static string EquippedTitle
        {
            get
            {
                if (OwnsTitleMoon) return "绒月旅人";
                if (OwnsTitleStar) return "星灯收藏家";
                return "";
            }
        }

        /// <summary>只应用服务端钱包；不会在客户端凭空加月相/发角色。</summary>
        public static void ApplyWallet(ShopWallet w)
        {
            if (w == null || !w.ok || !Account.IsLoggedIn) return;
            Account.SetInt(KeyPoints, Mathf.Max(0, w.points));
            Account.SetInt(KeyRevive, Mathf.Clamp(w.reviveCards, 0, 999));
            Account.SetInt(KeyCompanionBunny, w.ownsCompanionBunny ? 1 : 0);
            Account.SetInt(KeyTitleMoon, w.ownsTitleMoon ? 1 : 0);
            Account.SetInt(KeyTitleStar, w.ownsTitleStar ? 1 : 0);
            Account.SetInt(KeyFirst6, w.first6Claimed ? 1 : 0);
            Account.SetInt(KeyRevision, Mathf.Max(0, w.revision));
            foreach (var id in PaidCharacterIds)
            {
                var own = false;
                if (w.ownedCharacters != null)
                    foreach (var o in w.ownedCharacters) if (o == id) { own = true; break; }
                Account.SetInt(OwnedKey(id), own ? 1 : 0);
            }
        }

        public static ShopWallet ReadLocalMirror(string user)
        {
            // 仅用于服务不可达时展示上次成功同步的钱包；所有写操作仍必须经过 PayServer。
            var w = new ShopWallet { ok = true, revision = 0 };
            if (string.IsNullOrEmpty(user)) return w;
            w.points = Mathf.Max(0, SaveStore.GetAccountInt(user, KeyPoints, 0));
            w.reviveCards = Mathf.Max(0, SaveStore.GetAccountInt(user, KeyRevive, 0));
            w.ownsCompanionBunny = SaveStore.GetAccountInt(user, KeyCompanionBunny, 0) > 0;
            w.ownsTitleMoon = SaveStore.GetAccountInt(user, KeyTitleMoon, 0) > 0;
            w.ownsTitleStar = SaveStore.GetAccountInt(user, KeyTitleStar, 0) > 0;
            w.first6Claimed = SaveStore.GetAccountInt(user, KeyFirst6, 0) > 0;
            w.revision = SaveStore.GetAccountInt(user, KeyRevision, 0);
            var list = new System.Collections.Generic.List<string>();
            foreach (var id in PaidCharacterIds)
                if (SaveStore.GetAccountInt(user, OwnedKey(id), 0) > 0) list.Add(id);
            w.ownedCharacters = list.ToArray();
            return w;
        }

        /// <summary>单人关卡中致命伤时自动消耗一张；不作用于纯判定回检查点的机关。</summary>
        public static bool ConsumeReviveCard()
        {
            if (!Account.IsLoggedIn) return false;
            if (ReviveCards <= 0) return false;
            Account.SetInt(KeyRevive, ReviveCards - 1);
            return true;
        }
    }
}
