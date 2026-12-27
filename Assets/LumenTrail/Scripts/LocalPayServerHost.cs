using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace LumenTrail
{
    /// <summary>
    /// 发行包内的“本机全服榜/月相服务”看护。
    /// 仅当默认端点在本机回环地址时工作：先做兼容性握手（/health 的 api 级别），不是只看端口有没有 HTTP 200。
    /// 若默认端口被旧版/不兼容的 LumenTrailPayServer（或别的程序）占用，不结束用户的进程，也不改存档端点：
    /// 在相邻回环端口 47811..47829 里找已就绪的新版，或自动拉起随包新版，并仅在本次进程内切换 ShopApi.RuntimeEndpoint。
    /// 支付、商城、复活、全服榜仍走真实的本地 LumenTrailPayServer，不联网绕过。
    /// </summary>
    public static class LocalPayServerHost
    {
        const int RequiredApi = 3; // api 3 = v1.2.0：全服榜 + 原子每日限次的看广告领复活卡
        enum ProbeState { Unavailable, Incompatible, Compatible }

        [Serializable]
        class HealthInfo
        {
            public bool ok;
            public string service = "";
            public string version = "";
            public int api;
        }

        public static string LastStatus = "idle";
        static bool starting;
        static float startingSince;

        public static IEnumerator EnsureRunning()
        {
            // 主菜单预热和第一次点排行榜可能几乎同时调用：等待第一个看护协程完成，不要各拉一个进程。
            if (starting)
            {
                // 若主菜单预热协程因切场景被销毁，不能让静态标记永远卡住第一次排行榜请求。
                float waitUntil = startingSince + 6f;
                while (starting && Time.realtimeSinceStartup < waitUntil) yield return null;
                if (starting) starting = false;
                else yield break;
            }

            string configured = ShopApi.ConfiguredEndpoint;
            Uri uri;
            if (!Uri.TryCreate(configured, UriKind.Absolute, out uri) || !uri.IsLoopback ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) yield break;

            if (!string.IsNullOrEmpty(ShopApi.RuntimeEndpoint))
            {
                Uri runningUri;
                if (Uri.TryCreate(ShopApi.RuntimeEndpoint, UriKind.Absolute, out runningUri))
                {
                    ProbeState runningState = ProbeState.Unavailable;
                    yield return Probe(runningUri, delegate(ProbeState s) { runningState = s; });
                    if (runningState == ProbeState.Compatible)
                    {
                        LastStatus = "ready existing selected port=" + runningUri.Port + " api=" + RequiredApi;
                        yield break;
                    }
                }
                ShopApi.RuntimeEndpoint = null;
            }

            starting = true;
            startingSince = Time.realtimeSinceStartup;
            try { yield return NegotiateOrLaunch(uri); }
            finally { starting = false; }
        }

        static string BaseAtPort(Uri uri, int port)
        {
            var b = new UriBuilder(uri);
            b.Port = port;
            b.Path = "";
            b.Query = "";
            b.Fragment = "";
            return b.Uri.GetLeftPart(UriPartial.Authority);
        }

        static IEnumerator NegotiateOrLaunch(Uri configuredUri)
        {
            Uri uri = configuredUri;
            bool canFallback = ShopApi.ConfiguredEndpoint == ShopApi.DefaultEndpoint;
            ProbeState initial = ProbeState.Unavailable;
            yield return Probe(uri, delegate(ProbeState s) { initial = s; });
            if (initial == ProbeState.Compatible)
            {
                LastStatus = "ready existing bundled port=" + uri.Port + " api=" + RequiredApi;
                yield break;
            }

            int port = uri.Port;
            string selectedBase = null;
            if (initial == ProbeState.Incompatible)
            {
                if (!canFallback)
                {
                    LastStatus = "incompatible service already listening on custom port=" + port;
                    yield break;
                }

                // 最关键的修复：旧版 /health 也回 200，但没有 api / 排行榜路由。不能把“端口有响应”当作可用。
                // 不杀掉旧版（可能属于另一个仍在运行的游戏或玩家自己的终端），让随包新版使用相邻空闲端口。
                int last = Math.Min(65535, port + 19);
                for (int p = port + 1; p <= last; p++)
                {
                    Uri candidate = new Uri(BaseAtPort(uri, p) + "/");
                    ProbeState state = ProbeState.Unavailable;
                    yield return Probe(candidate, delegate(ProbeState s) { state = s; });
                    if (state == ProbeState.Compatible)
                    {
                        selectedBase = BaseAtPort(uri, p);
                        ShopApi.RuntimeEndpoint = selectedBase;
                        LastStatus = "ready compatible fallback port=" + p + " api=" + RequiredApi + " (old service left untouched on " + port + ")";
                        yield break;
                    }
                    if (state == ProbeState.Unavailable) { port = p; break; }
                }
                if (selectedBase == null && port == uri.Port)
                {
                    LastStatus = "only incompatible local services on ports " + uri.Port + ".." + last;
                    yield break;
                }
            }

            // Authority 可能含旧端口；用候选端口重建不带路径的基地址。
            selectedBase = BaseAtPort(uri, port);
            string exeDir = Environment.GetEnvironmentVariable("LUMEN_PAY_DIR");
            if (string.IsNullOrEmpty(exeDir)) exeDir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "PayServer");
            string exe = Path.Combine(exeDir, "LumenTrailPayServer.exe");
            if (!File.Exists(exe)) { LastStatus = "missing bundled exe: " + exe; yield break; }
            string launchArgs = "--port " + port + " --exit-with-pid " + System.Diagnostics.Process.GetCurrentProcess().Id;
            bool launched = false;
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = exeDir,
                    // 随包服务与当前游戏进程绑定；游戏关闭/崩溃后它自动退出，不残留占用 PayServer 目录。
                    Arguments = launchArgs,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                };
                var p = System.Diagnostics.Process.Start(psi);
                launched = p != null;
                LastStatus = "started pid=" + (p != null ? p.Id.ToString() : "?") + " port=" + port;
                Debug.Log("[LocalPayServerHost] " + LastStatus + " dir=" + exeDir);
            }
            catch (Exception ex)
            {
                // IL2CPP 下 .NET Process.Start 的 Win32 包装在本机报 Native error=Success；用 kernel32!CreateProcessW 直接拉起。
                int npid;
                if (HotUpdateRuntime.StartDetachedProcessNative(exe, launchArgs, exeDir, out npid))
                {
                    launched = true;
                    LastStatus = "started native pid=" + npid + " port=" + port;
                    Debug.Log("[LocalPayServerHost] " + LastStatus + " dir=" + exeDir + " (CreateProcessW fallback after: " + ex.Message + ")");
                }
                else
                {
                    LastStatus = "start failed: " + ex.Message;
                    Debug.LogWarning("[LocalPayServerHost] " + LastStatus);
                    yield break;
                }
            }
            if (!launched) { LastStatus = "start failed: process not created port=" + port; yield break; }

            // 冷启动 .NET 服务在有些机器要 2~4 秒；等 4.5 秒，而且必须以新版 api 握手成功才算就绪。
            float until = Time.realtimeSinceStartup + 4.5f;
            Uri selectedUri = new Uri(selectedBase + "/");
            ProbeState finalState = ProbeState.Unavailable;
            while (Time.realtimeSinceStartup < until)
            {
                yield return Probe(selectedUri, delegate(ProbeState s) { finalState = s; });
                if (finalState == ProbeState.Compatible)
                {
                    ShopApi.RuntimeEndpoint = selectedBase;
                    LastStatus = "ready bundled port=" + port + " api=" + RequiredApi
                                 + (uri.Port != port ? " (fallback; incompatible service left untouched on " + uri.Port + ")" : "");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.12f);
            }
            LastStatus = finalState == ProbeState.Incompatible
                ? "started but port " + port + " answered with an incompatible service"
                : "started but new bundled service not ready: port=" + port;
        }

        // 真正的兼容性探测：200 不够，必须是 LumenTrailPayServer 且 health.api >= RequiredApi（旧版只报 version=1.0.0/api=0）。
        static IEnumerator Probe(Uri uri, Action<ProbeState> done)
        {
            ProbeState state = ProbeState.Unavailable;
            using (var req = UnityWebRequest.Get(uri.Scheme + "://" + uri.Authority + "/health"))
            {
                req.timeout = 1;
                yield return req.SendWebRequest();
                if (req.responseCode >= 200 && req.responseCode < 300)
                {
                    state = ProbeState.Incompatible;
                    try
                    {
                        var h = JsonUtility.FromJson<HealthInfo>(req.downloadHandler.text);
                        if (req.result == UnityWebRequest.Result.Success && h != null && h.ok &&
                            h.service == "LumenTrailPayServer" && h.api >= RequiredApi) state = ProbeState.Compatible;
                    }
                    catch { state = ProbeState.Incompatible; }
                }
                else if (req.responseCode != 0) state = ProbeState.Incompatible;
            }
            if (done != null) done(state);
        }

        public static string FriendlyLeaderboardError(string raw)
        {
            string r = raw ?? "";
            if (r.IndexOf("404", StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.IndexOf("Not Found", StringComparison.OrdinalIgnoreCase) >= 0)
                return "全服榜接口不可用：本机端口被旧版或不兼容的支付服务占用，随包新版未能接管。\n请完全退出旧的 LumenTrailPayServer.exe（任务管理器或关闭占用它的旧游戏），再重新启动本游戏；新版会自动使用合适端口，无需改存档。\n状态：" + LastStatus;
            if (r.IndexOf("Cannot connect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.IndexOf("Couldn't connect", StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.IndexOf("Connection refused", StringComparison.OrdinalIgnoreCase) >= 0 ||
                r.IndexOf("Failed to connect", StringComparison.OrdinalIgnoreCase) >= 0)
                return "无法连接全服榜服务：本机 LumenTrailPayServer 尚未启动或启动失败。\n请到游戏目录 PayServer 文件夹运行「启用月相商城服务.bat」，或直接双击 LumenTrailPayServer.exe，再点「刷新排行榜」。\n（全服榜仅同一 PayServer 的玩家共享；默认是本机 127.0.0.1:47810，不联网）\n状态：" + LastStatus;
            return r;
        }
    }
}
