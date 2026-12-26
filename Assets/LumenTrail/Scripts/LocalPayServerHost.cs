using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace LumenTrail
{
    /// <summary>
    /// 发行包内的“本机全服榜/月相服务”看护：榜单是同一台电脑上的 LumenTrailPayServer 共享的。
    /// 玩家只启动 LumenTrail.exe 时，若默认端点在本机且没有服务在监听，就自动启动随包 PayServer 并等它就绪；
    /// 不启动、不替换任何远端服务，不联网绕过，仍走真正的 /api/endless/submit 与 /act 路由。
    /// 仅允许回环地址（127.0.0.1 / localhost / ::1）；远端端点完全不动，失败时给玩家可操作的中文指引。
    /// </summary>
    public static class LocalPayServerHost
    {
        public static string LastStatus = "idle";
        static float nextAttemptAt;

        public static IEnumerator EnsureRunning()
        {
            Uri uri;
            if (!Uri.TryCreate(ShopApi.Endpoint, UriKind.Absolute, out uri) || !uri.IsLoopback ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) yield break;
            int port = uri.Port;
            bool ready = false;
            yield return Probe(uri, delegate(bool ok) { ready = ok; });
            if (ready) yield break;
            if (Time.unscaledTime < nextAttemptAt) yield break;
            nextAttemptAt = Time.unscaledTime + 4f;
            string dir = Environment.GetEnvironmentVariable("LUMEN_PAY_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "PayServer");
            string exe = Path.Combine(dir, "LumenTrailPayServer.exe");
            if (!File.Exists(exe)) { LastStatus = "missing bundled exe: " + exe; yield break; }
            string launchArgs = "--port " + port + " --exit-with-pid " + System.Diagnostics.Process.GetCurrentProcess().Id;
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = dir,
                    // --exit-with-pid：让随包 PayServer 把生命周期绑定到本游戏进程。游戏关闭/崩溃后它自动退出，
                    // 不再残留后台进程锁住解压目录里的 PayServer 文件夹（否则覆盖安装/重新解压会提示“文件夹正在使用”）。
                    Arguments = launchArgs,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                };
                var p = System.Diagnostics.Process.Start(psi);
                LastStatus = "started pid=" + (p != null ? p.Id.ToString() : "?") + " port=" + port;
                Debug.Log("[LocalPayServerHost] " + LastStatus + " dir=" + dir);
            }
            catch (Exception ex)
            {
                // IL2CPP 后端下 .NET Process.Start 的 Win32 包装在本机报 Native error=Success；
                // 与热更演示服务相同，最终用 kernel32!CreateProcessW 直接拉起随包 PayServer。
                int npid;
                if (HotUpdateRuntime.StartDetachedProcessNative(exe, launchArgs, dir, out npid))
                {
                    LastStatus = "started native pid=" + npid + " port=" + port;
                    Debug.Log("[LocalPayServerHost] " + LastStatus + " dir=" + dir + " (CreateProcessW fallback after: " + ex.Message + ")");
                }
                else
                {
                    LastStatus = "start failed: " + ex.Message;
                    Debug.LogWarning("[LocalPayServerHost] " + LastStatus);
                    yield break;
                }
            }
            // 冷启动 .NET 服务在有些机器要 2~4 秒；等足 4.5 秒再发第一个请求，避免第一次点刷新偶发失败。
            float until = Time.realtimeSinceStartup + 4.5f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return Probe(uri, delegate(bool ok) { ready = ok; });
                if (ready) { LastStatus = "ready port=" + port; yield break; }
                yield return new WaitForSecondsRealtime(0.12f);
            }
            LastStatus = "started but port not ready: " + port;
        }

        // 用真正的 /health GET 探测可连接性（Mono 下 TcpClient.BeginConnect 的 Connected 标志不可靠）。
        static IEnumerator Probe(Uri uri, Action<bool> done)
        {
            bool ok = false;
            using (var req = UnityWebRequest.Get(uri.Scheme + "://" + uri.Authority + "/health"))
            {
                req.timeout = 1;
                yield return req.SendWebRequest();
                ok = req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300;
            }
            if (done != null) done(ok);
        }

        public static string FriendlyLeaderboardError(string raw)
        {
            string r = raw ?? "";
            if (r.IndexOf("Cannot connect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.IndexOf("Couldn't connect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.IndexOf("Connection refused", StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.IndexOf("Failed to connect", StringComparison.OrdinalIgnoreCase) >= 0)
                return "无法连接全服榜服务：本机 LumenTrailPayServer 尚未启动或启动失败。\n请到游戏目录 PayServer 文件夹运行「启用月相商城服务.bat」，或直接双击 LumenTrailPayServer.exe，再点「刷新排行榜」。\n（全服榜仅同一 PayServer 的玩家共享；默认是本机 127.0.0.1:47810，不联网）";
            return r;
        }
    }
}
