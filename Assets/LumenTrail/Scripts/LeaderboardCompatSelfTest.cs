using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 仅环境变量 LT_LEADERBOARD_COMPAT_TEST=1 启用的成品验收：真实走 LocalPayServerHost 协商与 EndlessLeaderboard.FetchTop。
    /// 不会创建测试排行榜记录（只读 top），正常启动完全不创建。
    /// </summary>
    public class LeaderboardCompatSelfTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_LEADERBOARD_COMPAT_TEST") != "1") return;
            var go = new GameObject("LeaderboardCompatSelfTest");
            DontDestroyOnLoad(go);
            go.AddComponent<LeaderboardCompatSelfTest>();
        }

        IEnumerator Start()
        {
            var lines = new StringBuilder();
            Action<string> log = delegate(string s) { Debug.Log("[LBCOMPAT] " + s); lines.AppendLine(s); };
            yield return new WaitForSecondsRealtime(1.0f);
            log("before configured=" + ShopApi.ConfiguredEndpoint + " runtime=" + (ShopApi.RuntimeEndpoint ?? ""));
            yield return LocalPayServerHost.EnsureRunning();
            log("after ensure endpoint=" + ShopApi.Endpoint + " runtime=" + (ShopApi.RuntimeEndpoint ?? "") + " status=" + LocalPayServerHost.LastStatus);
            bool ok = false;
            string finalError = "";
            EndlessBoardTop top = null;
            yield return EndlessLeaderboard.FetchTop("", 10, delegate(EndlessBoardTop t) { ok = true; top = t; }, delegate(string e) { finalError = e; });
            log("fetch ok=" + ok + " total=" + (top != null ? top.total : -1) + " entries=" + (top != null && top.entries != null ? top.entries.Length : 0) + " error=" + finalError);
            if (top != null && top.entries != null && top.entries.Length > 0)
                log("first rank=" + top.entries[0].rank + " user=" + top.entries[0].user + " score=" + top.entries[0].score);
            string dir = Environment.GetEnvironmentVariable("LT_LB_OUT");
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "leaderboard_compat_result.txt"), lines.ToString(), Encoding.UTF8);
            }
            yield return new WaitForSecondsRealtime(.35f);
            Application.Quit(ok ? 0 : 4);
        }
    }
}
