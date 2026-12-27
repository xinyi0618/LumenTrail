using System;
using System.Text;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace LumenTrail
{
    [Serializable]
    public class ShopOrderReply
    {
        public bool ok;
        public string error = "";
        public string code = "";
        public string orderId = "";
        public string status = "";
        public string payUrl = "";
        public string mode = "";
        public string productId = "";
        public int amountFen;
        public int points;
        public int bonus;
        public int totalPoints;
        public string tradeNo = "";
        public bool firstGift;
        public int pointsAdded;
        public ShopWallet wallet;
    }

    [Serializable]
    public class ShopBuyReply
    {
        public bool ok;
        public string error = "";
        public string code = "";
        public string sku = "";
        public string status = "";
        public ShopWallet wallet;
    }

    [Serializable]
    public class ShopUseReviveReply
    {
        public bool ok;
        public string error = "";
        public string code = "";
        public string status = "";
        public ShopWallet wallet;
    }

    [Serializable]
    public class ShopHealthReply
    {
        public bool ok;
        public string service = "";
        public string version = "";
        public string mode = "";
        public string error = "";
    }

    [Serializable]
    public class ShopAdRewardReply
    {
        public bool ok;
        public string error = "";
        public string code = "";
        public string status = "";
        public bool rewarded;
        public int rewardCards;
        public bool repeated;
        public int claimedToday;
        public int dailyLimit;
        public int remainingToday;
        public ShopWallet wallet;
    }

    /// <summary>
    /// 商城客户端：只和伴随的 LumenTrailPayServer 通信，不直接持任何支付宝商户私钥。
    /// 默认 http://127.0.0.1:47810；可用存档全局键 LumenTrail.ShopEndpoint 或环境变量 LUMEN_PAY_URL 覆盖。
    /// </summary>
    public static class ShopApi
    {
        const string EndpointKey = "LumenTrail.ShopEndpoint";
        public const string DefaultEndpoint = "http://127.0.0.1:47810";
        /// <summary>本次进程自动协商到的本机端点（例如旧版占用47810时的新版47811）；不写入存档，下次重新探测。</summary>
        public static string RuntimeEndpoint { get; internal set; }

        public static string ConfiguredEndpoint
        {
            get
            {
                var env = Environment.GetEnvironmentVariable("LUMEN_PAY_URL");
                if (!string.IsNullOrEmpty(env)) return env.TrimEnd('/');
                var saved = SaveStore.GetGlobalString(EndpointKey, "");
                return (string.IsNullOrEmpty(saved) ? DefaultEndpoint : saved).TrimEnd('/');
            }
        }

        public static string Endpoint
        {
            get
            {
                // 自动协商结果只在本进程生效；支付、商城、复活和全服榜都走同一个已验证端点。
                if (!string.IsNullOrEmpty(RuntimeEndpoint)) return RuntimeEndpoint.TrimEnd('/');
                return ConfiguredEndpoint;
            }
            set { SaveStore.SetGlobalString(EndpointKey, (value ?? "").Trim().TrimEnd('/')); }
        }

        [Serializable] class UserReq { public string user = ""; }
        [Serializable] class BuyReq { public string user = ""; public string sku = ""; public string requestId = ""; }
        [Serializable] class UseReviveReq { public string user = ""; public string requestId = ""; }
        [Serializable] class OrderCreateReq { public string user = ""; public string productId = ""; public string requestId = ""; }
        [Serializable] class OrderQueryReq { public string user = ""; public string orderId = ""; }
        [Serializable] class MockPayReq { public string orderId = ""; }

        sealed class RawReply { public bool transportOk; public string error = ""; public long httpCode; public string text = ""; }

        static async UniTask<RawReply> PostAsync(string path, string json, int timeoutSeconds)
        {
            var url = Endpoint + path;
            using (var req = new UnityWebRequest(url, "POST"))
            {
                req.timeout = timeoutSeconds;
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                await req.SendWebRequest().ToUniTask();
                var raw = new RawReply { httpCode = req.responseCode };
                if (req.result != UnityWebRequest.Result.Success)
                {
                    raw.error = req.error;
                    return raw;
                }
                raw.transportOk = true;
                raw.text = req.downloadHandler.text;
                return raw;
            }
        }

        static T ErrorReply<T>(string error, string code) where T : new()
        {
            var obj = new T();
            var t = typeof(T);
            var f = t.GetField("ok"); if (f != null) f.SetValue(obj, false);
            f = t.GetField("error"); if (f != null) f.SetValue(obj, error ?? "");
            f = t.GetField("code"); if (f != null) f.SetValue(obj, code ?? "");
            return obj;
        }

        static async UniTask<T> PostJson<T>(string path, string json, int timeoutSeconds) where T : new()
        {
            var raw = await PostAsync(path, json, timeoutSeconds);
            if (!raw.transportOk)
                return ErrorReply<T>("商城服务未连接：" + raw.error, "transport");
            try { return JsonUtility.FromJson<T>(raw.text) ?? new T(); }
            catch (Exception ex) { return ErrorReply<T>("响应解析失败：" + ex.Message, "bad_response"); }
        }

        public static async UniTask<ShopHealthReply> HealthAsync()
        {
            using (var req = UnityWebRequest.Get(Endpoint + "/health"))
            {
                req.timeout = 2;
                await req.SendWebRequest().ToUniTask();
                if (req.result != UnityWebRequest.Result.Success)
                    return new ShopHealthReply { ok = false, error = req.error };
                try { return JsonUtility.FromJson<ShopHealthReply>(req.downloadHandler.text); }
                catch { return new ShopHealthReply { ok = false, error = "响应格式错误" }; }
            }
        }

        public static async UniTask<ShopWallet> GetWalletAsync(string user)
        {
            if (string.IsNullOrEmpty(user)) return new ShopWallet { ok = false, error = "请先登录账号", code = "not_logged_in" };
            var reply = await PostJson<ShopWallet>("/api/wallet", JsonUtility.ToJson(new UserReq { user = user }), 4);
            if (!reply.ok && string.IsNullOrEmpty(reply.error)) reply.error = "读取钱包失败";
            return reply;
        }

        public static async UniTask<ShopBuyReply> BuyAsync(string user, string sku, string requestId)
        {
            var r = await PostJson<ShopBuyReply>("/api/shop/buy",
                JsonUtility.ToJson(new BuyReq { user = user, sku = sku, requestId = requestId }), 6);
            if (!r.ok && string.IsNullOrEmpty(r.error)) r.error = "购买失败";
            return r;
        }

        /// <summary>服务端账本原子扣 1 张复活卡；requestId 用于断线/重试幂等，不重复扣卡。</summary>
        public static async UniTask<ShopUseReviveReply> ConsumeReviveAsync(string user, string requestId)
        {
            var r = await PostJson<ShopUseReviveReply>("/api/revive/consume",
                JsonUtility.ToJson(new UseReviveReq { user = user, requestId = requestId }), 6);
            if (!r.ok && string.IsNullOrEmpty(r.error)) r.error = "扣除复活卡失败";
            return r;
        }

        public static async UniTask<ShopOrderReply> CreateOrderAsync(string user, string productId, string requestId)
        {
            var r = await PostJson<ShopOrderReply>("/api/orders/create",
                JsonUtility.ToJson(new OrderCreateReq { user = user, productId = productId, requestId = requestId }), 18);
            if (!r.ok && string.IsNullOrEmpty(r.error)) r.error = "创建订单失败";
            return r;
        }

        public static async UniTask<ShopOrderReply> QueryOrderAsync(string user, string orderId)
        {
            var r = await PostJson<ShopOrderReply>("/api/orders/query",
                JsonUtility.ToJson(new OrderQueryReq { user = user, orderId = orderId }), 18);
            if (!r.ok && string.IsNullOrEmpty(r.error)) r.error = "查询订单失败";
            return r;
        }

        /// <summary>只对 mock 模式服务有效：模拟沙箱用户点“确认付款”。alipay_sandbox 模式必须走支付宝网关。</summary>
        public static async UniTask<ShopOrderReply> MockPayAsync(string orderId)
        {
            var r = await PostJson<ShopOrderReply>("/api/mock/pay", JsonUtility.ToJson(new MockPayReq { orderId = orderId }), 6);
            if (!r.ok && string.IsNullOrEmpty(r.error)) r.error = "模拟付款失败";
            return r;
        }

        /// <summary>只读获取账号当天的广告奖励领取进度；日界线由服务端本地自然日决定。</summary>
        public static async UniTask<ShopAdRewardReply> GetAdRewardStatusAsync(string user)
        {
            if (string.IsNullOrEmpty(user)) return new ShopAdRewardReply { ok = false, error = "请先登录账号", code = "not_logged_in" };
            var r = await PostJson<ShopAdRewardReply>("/api/ads/status", JsonUtility.ToJson(new AdUserReq { user = user }), 4);
            if (!r.ok && string.IsNullOrEmpty(r.error)) r.error = "读取今日广告奖励进度失败";
            return r;
        }

        /// <summary>视频真实播到末尾后才调用；同一requestId重试幂等，服务端原子加1张并执行每日3张上限。</summary>
        public static async UniTask<ShopAdRewardReply> ClaimRewardedAdAsync(string user, string requestId)
        {
            var r = await PostJson<ShopAdRewardReply>("/api/ads/revive-reward",
                JsonUtility.ToJson(new AdClaimReq { user = user, requestId = requestId }), 6);
            if (!r.ok && string.IsNullOrEmpty(r.error)) r.error = "广告奖励发放失败";
            return r;
        }

        [Serializable] class AdUserReq { public string user = ""; }
        [Serializable] class AdClaimReq { public string user = ""; public string requestId = ""; }
    }
}
