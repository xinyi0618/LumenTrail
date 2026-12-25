using System;
using Cysharp.Threading.Tasks;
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
        /// <summary>尚未收到服务端确认的复活卡使用请求编号（逗号分隔，断线/退出后继续重试）。</summary>
        public const string KeyPendingRevives = "Shop.PendingReviveConsumes";
        static bool reviveFlushing;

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
            // 服务端钱包是账本，但本地还有尚未上传的扣卡请求时必须先预扣，
            // 否则刷新钱包的瞬间会把刚用的卡又“涨回去”。
            Account.SetInt(KeyRevive, Mathf.Max(0, Mathf.Clamp(w.reviveCards, 0, 999) - PendingReviveCount()));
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

        static System.Collections.Generic.List<string> PendingReviveIds()
        {
            var list = new System.Collections.Generic.List<string>();
            var raw = Account.GetString(KeyPendingRevives, "");
            if (!string.IsNullOrEmpty(raw))
                foreach (var s in raw.Split(','))
                    if (!string.IsNullOrEmpty(s)) list.Add(s);
            return list;
        }

        static int PendingReviveCount() { return PendingReviveIds().Count; }

        static void SavePendingReviveIds(System.Collections.Generic.List<string> ids)
        {
            Account.SetString(KeyPendingRevives, ids.Count == 0 ? "" : string.Join(",", ids.ToArray()));
        }

        /// <summary>单人关卡中玩家确认使用复活卡：本地先预扣并排队，由服务端账本确认扣 1 张。</summary>
        public static bool ConsumeReviveCard()
        {
            if (!Account.IsLoggedIn) return false;
            if (ReviveCards <= 0) return false;
            var ids = PendingReviveIds();
            ids.Add(Guid.NewGuid().ToString("N"));
            SavePendingReviveIds(ids);
            Account.SetInt(KeyRevive, ReviveCards - 1);
            FlushPendingReviveConsumesAsync().Forget();
            return true;
        }

        /// <summary>
        /// 把本地排队的使用请求逐条提交到 PayServer；同一个 requestId 重试不会重复扣卡。
        /// 网络不可达或旧服务端不支持时保留队列，钱包刷新时仍会按未上传数预扣，重开/换关不会回涨。
        /// </summary>
        public static async UniTask FlushPendingReviveConsumesAsync()
        {
            // 若上一轮提交仍在等超时（例如刚断网又恢复），等待它结束再重新读取队列补发；
            // 不能因为“已有 flush 在跑”就直接返回，否则恢复网络后这次补记会被漏掉。
            while (reviveFlushing)
                await UniTask.Delay(TimeSpan.FromMilliseconds(50), ignoreTimeScale: true);
            if (!Account.IsLoggedIn) return;
            reviveFlushing = true;
            try
            {
                while (Account.IsLoggedIn)
                {
                    var user = Account.CurrentUser;
                    var ids = PendingReviveIds();
                    if (ids.Count == 0) break;
                    var rid = ids[0];
                    ShopUseReviveReply r = null;
                    try { r = await ShopApi.ConsumeReviveAsync(user, rid); }
                    catch (Exception ex) { Debug.LogWarning("[ReviveSync] 提交复活卡使用失败，保留队列稍后重试：" + ex.Message); break; }
                    if (Account.CurrentUser != user) break;
                    if (r != null && r.ok)
                    {
                        var now = PendingReviveIds();
                        now.Remove(rid); SavePendingReviveIds(now);
                        if (r.wallet != null) ApplyWallet(r.wallet);
                        continue;
                    }
                    if (r != null && r.code == "no_revive_cards")
                    {
                        // 本地镜像曾比服务端多（过期/异常）：不能凭空造卡；丢弃这笔待同步并按服务端归零。
                        var now = PendingReviveIds();
                        now.Remove(rid); SavePendingReviveIds(now);
                        if (r.wallet != null) ApplyWallet(r.wallet);
                        Debug.LogWarning("[ReviveSync] 服务端库存不足，按服务端钱包归零");
                        continue;
                    }
                    Debug.LogWarning("[ReviveSync] 服务端未确认复活卡使用，保留队列稍后重试：" +
                                     (r != null ? r.code + " " + r.error : "空响应"));
                    break;
                }
            }
            finally { reviveFlushing = false; }
        }
    }
}
