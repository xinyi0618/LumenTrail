using System;
using System.Globalization;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 广告奖励的客户端适配器（Adapter/Gateway）：只把“视频已经真实看完”的领奖请求交给 PayServer 账本。
    /// 每日3张的最终裁决在服务端；本地仅缓存该账号的进度用于界面展示。
    /// </summary>
    public static class RewardAdAccount
    {
        public const int DailyLimit = 3;
        public const int RewardPerAd = 1;
        public const string KeyDay = "Ad.Reward.Day";
        public const string KeyCount = "Ad.Reward.Count";
        public const string KeyPending = "Ad.Reward.PendingRequest";

        public static string Today()
        {
            return DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static int ClaimedToday
        {
            get
            {
                if (Account.GetString(KeyDay, "") != Today()) return 0;
                return Mathf.Clamp(Account.GetInt(KeyCount, 0), 0, DailyLimit);
            }
        }

        public static int RemainingToday { get { return Mathf.Max(0, DailyLimit - ClaimedToday); } }
        public static bool HasPendingClaim { get { return !string.IsNullOrEmpty(Account.GetString(KeyPending, "")); } }
        public static string PendingRequestId { get { return Account.GetString(KeyPending, ""); } }

        static void ApplyProgress(ShopAdRewardReply r)
        {
            if (r == null) return;
            if (!(r.ok || r.code == "daily_limit" || r.code == "inventory_cap")) return;
            Account.SetString(KeyDay, Today());
            Account.SetInt(KeyCount, Mathf.Clamp(r.claimedToday, 0, DailyLimit));
            if (r.wallet != null) ShopAccount.ApplyWallet(r.wallet);
        }

        static void ClearPending(string requestId)
        {
            if (Account.GetString(KeyPending, "") == requestId) Account.SetString(KeyPending, "");
        }

        /// <summary>进入补给站/恢复焦点时向服务端读取真实剩余次数，防止换设备或改本地时间绕过上限。</summary>
        public static async UniTask<ShopAdRewardReply> RefreshStatusAsync(string user)
        {
            if (string.IsNullOrEmpty(user)) return new ShopAdRewardReply { ok = false, code = "not_logged_in", error = "请先登录账号" };
            ShopAdRewardReply r;
            try { r = await ShopApi.GetAdRewardStatusAsync(user); }
            catch (Exception ex) { r = new ShopAdRewardReply { ok = false, code = "transport", error = "读取广告奖励进度失败：" + ex.Message }; }
            if (Account.CurrentUser != user) return new ShopAdRewardReply { ok = false, code = "account_changed", error = "账号已切换" };
            ApplyProgress(r);
            return r;
        }

        public static string EnsurePendingClaim()
        {
            var id = Account.GetString(KeyPending, "");
            if (string.IsNullOrEmpty(id))
            {
                id = Guid.NewGuid().ToString("N");
                Account.SetString(KeyPending, id);
            }
            return id;
        }

        /// <summary>
        /// 仅在 RewardAdFlow 已由真实回放完成确认后调用。网络失败保留同一 requestId，稍后恢复原请求不会重复发卡。
        /// 只有服务端明确成功/达到上限/库存上限才清待领；临时断线不清，避免看完广告丢奖励。
        /// </summary>
        public static async UniTask<ShopAdRewardReply> DeliverAsync(string user, string requestId)
        {
            if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(requestId))
                return new ShopAdRewardReply { ok = false, code = "bad_request", error = "缺少领奖信息" };
            ShopAdRewardReply r;
            try { r = await ShopApi.ClaimRewardedAdAsync(user, requestId); }
            catch (Exception ex) { r = new ShopAdRewardReply { ok = false, code = "transport", error = "广告奖励发放失败：" + ex.Message }; }
            if (Account.CurrentUser != user) return r; // 已切号：保留该账号待领记录，下次登录该账号自动补发
            ApplyProgress(r);
            if (r.ok || r.code == "daily_limit" || r.code == "inventory_cap") ClearPending(requestId);
            return r;
        }

        public static UniTask<ShopAdRewardReply> ResumePendingAsync(string user)
        {
            var id = Account.GetString(KeyPending, "");
            if (string.IsNullOrEmpty(id)) return UniTask.FromResult<ShopAdRewardReply>(null);
            return DeliverAsync(user, id);
        }
    }
}
