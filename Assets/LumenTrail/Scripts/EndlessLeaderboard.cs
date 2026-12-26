using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace LumenTrail
{
    [Serializable]
    public class EndlessBoardEntry
    {
        public int rank;
        public string user = "";
        public int score;
        public int distance;
        public int dust;
        public int lightPoints;
        public string characterId = "";
        public int runs;
        public string updatedAt = "";
    }

    [Serializable]
    public class EndlessBoardTop
    {
        public bool ok;
        public string error = "";
        public string code = "";
        public int total;
        public int myRank;
        public EndlessBoardEntry[] entries;
        public string serverTime = "";
    }

    [Serializable]
    public class EndlessBoardSubmitReply
    {
        public bool ok;
        public string error = "";
        public string code = "";
        public bool improved;
        public int rank;
        public int total;
        public int score;
        public EndlessBoardEntry entry;
    }

    [Serializable] class EndlessBoardTopReq { public string user = ""; public int limit = 10; }
    [Serializable] class EndlessBoardSubmitReq { public string user = ""; public int distance; public int dust; public int lightPoints; public string characterId = ""; }

    /// <summary>
    /// 无尽星轨全服榜客户端：与月相账本共用同一个 LumenTrailPayServer 端点（ShopApi.Endpoint）。
    /// 服务端持久化并计算 score = distance + dust*10 + lightPoints*50；客户端只展示返回值，不在本地伪造全服榜。
    /// </summary>
    public static class EndlessLeaderboard
    {
        static IEnumerator Post(string path, string json, Action<string> done, Action<string> fail, int timeout = 5)
        {
            // 随包 PayServer 由游戏按需拉起：玩家直接启动 LumenTrail.exe 也能用本机全服榜，无需先开 bat。
            yield return LocalPayServerHost.EnsureRunning();
            using (var req = new UnityWebRequest(ShopApi.Endpoint + path, "POST"))
            {
                req.timeout = timeout;
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (fail != null) fail(LocalPayServerHost.FriendlyLeaderboardError("无法连接全服榜服务：" + req.error));
                    yield break;
                }
                if (done != null) done(req.downloadHandler.text);
            }
        }

        public static IEnumerator FetchTop(string user, int limit, Action<EndlessBoardTop> success, Action<string> failed)
        {
            var body = JsonUtility.ToJson(new EndlessBoardTopReq { user = user ?? "", limit = Mathf.Clamp(limit, 1, 100) });
            yield return Post("/api/endless/top", body, delegate(string text)
            {
                EndlessBoardTop reply = null;
                try { reply = JsonUtility.FromJson<EndlessBoardTop>(text); } catch { }
                if (reply == null) { if (failed != null) failed("全服榜返回数据无法解析"); return; }
                if (!reply.ok) { if (failed != null) failed(string.IsNullOrEmpty(reply.error) ? "全服榜返回失败" : reply.error); return; }
                if (success != null) success(reply);
            }, failed);
        }

        public static IEnumerator SubmitRun(string user, int distance, int dust, int lightPoints, string characterId,
            Action<EndlessBoardSubmitReply> success, Action<string> failed)
        {
            var body = JsonUtility.ToJson(new EndlessBoardSubmitReq { user = user ?? "", distance = distance, dust = dust, lightPoints = lightPoints, characterId = characterId ?? "" });
            yield return Post("/api/endless/submit", body, delegate(string text)
            {
                EndlessBoardSubmitReply reply = null;
                try { reply = JsonUtility.FromJson<EndlessBoardSubmitReply>(text); } catch { }
                if (reply == null) { if (failed != null) failed("全服榜返回数据无法解析"); return; }
                if (!reply.ok) { if (failed != null) failed(string.IsNullOrEmpty(reply.error) ? "成绩提交失败" : reply.error); return; }
                if (success != null) success(reply);
            }, failed);
        }
    }
}
