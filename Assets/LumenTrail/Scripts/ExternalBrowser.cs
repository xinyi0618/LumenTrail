using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 支付宝沙箱收银台专用浏览器启动器。
    /// Unity 的 Application.OpenURL 在 Windows 上走 shell 关联；若系统里已有以管理员权限运行的 Edge，
    /// 普通权限的游戏把链接交给它时会弹出“现有实例正在以提升的权限运行，是否重启”的框，点了也常常没有窗口。
    /// 这里改为直接启动浏览器可执行文件，并用一个独立的评测/沙箱专用 profile 目录，
    /// 不碰用户正在用的 Edge 会话，也不需要管理员权限或改注册表默认浏览器。
    /// </summary>
    public static class ExternalBrowser
    {
        public static bool OpenPaymentUrl(string url, out string method)
        {
            method = "";
            if (string.IsNullOrEmpty(url)) return false;
            // 受控的独立配置目录：放 Unity 自己带 Low 完整性标签的 persistentDataPath 下。
                // Unity 发行的 Windows 播放器进程运行在 Low 完整性级别，不能在我们这里往普通 Local 目录建文件夹；
                // persistentDataPath 由播放器创建并带 Low 标签，进程可写，启动的 Edge 子进程也能读写同一配置。
                // 同一 profile 会记住沙箱登录，之后充值无需反复登录；不会与“以提升权限运行的 Edge”抢单实例。
                string profile = Path.Combine(Application.persistentDataPath, "PayBrowserProfile");
                string edge = FindEdge();
                if (!string.IsNullOrEmpty(edge))
                {
                    Directory.CreateDirectory(profile);
                    string edgeArgs = "--user-data-dir=\"" + profile + "\" --no-first-run --no-default-browser-check --disable-features=msEdgeFirstRunExperience --new-window \"" + url + "\"";
                    // IL2CPP 后端下 System.Diagnostics.Process.Start 的 Win32 包装会失败（Native error=Success）；
                    // 直接走 kernel32!CreateProcessW，和已验证可用的随包 PayServer 启动方式一致。
                    int edgePid;
                    if (HotUpdateRuntime.StartDetachedProcessNative(edge, edgeArgs, Path.GetDirectoryName(edge) ?? "", out edgePid))
                    {
                        method = "native-edge:" + edge + " pid=" + edgePid;
                        return true;
                    }
                    // 非 Windows / 原生调用失败时的托管回退（编辑器 Mono 下可用）。
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = edge,
                            Arguments = edgeArgs,
                            WorkingDirectory = Path.GetDirectoryName(edge) ?? "",
                            UseShellExecute = false,
                            CreateNoWindow = false
                        };
                        Process.Start(psi);
                        method = "direct-edge:" + edge;
                        return true;
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.LogWarning("[ExternalBrowser] native/direct Edge 均失败，尝试系统关联：" + ex.Message);
                    }
                }
            // 没有 Edge 或原生/托管调用都失败：退回系统 URL 关联。
            try
            {
                Application.OpenURL(url);
                method = "Application.OpenURL";
                return true;
            }
            catch (Exception ex)
            {
                method = "error:" + ex.Message;
                return false;
            }
        }

        static string FindEdge()
        {
            string[] candidates =
            {
                @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
            };
            foreach (var p in candidates) if (File.Exists(p)) return p;
            return "";
        }
    }
}
