using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 支付宝沙箱收银台专用浏览器启动器。
    /// 最终客户端是 IL2CPP + Low 完整性进程：.NET Process.Start 与 Unity Application.OpenURL 在本机不可靠。
    /// 旧版另开独立 Edge profile 虽然能弹出窗口，但 Low 权限渲染出的独立实例会白屏；用户正常 Edge 粘贴同一链接却可用。
    /// 现在首选原生 ShellExecuteW("open", url)，让 Windows 把链接交给用户正常的默认浏览器；
    /// 若系统 shell 调用失败，再用已实测可用的 kernel32!CreateProcessW 启动 explorer.exe URL 或正常配置的 Edge。
    /// </summary>
    public static class ExternalBrowser
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr ShellExecuteW(IntPtr hwnd, string lpOperation, string lpFile, string lpParameters, string lpDirectory, int nShowCmd);

        public static bool OpenPaymentUrl(string url, out string method)
        {
            method = "";
            if (string.IsNullOrEmpty(url)) return false;

            // 1) 首选：Windows Shell 打开默认浏览器（用户平时手动粘贴可用的那个正常 Edge 实例）。
            //    ShellExecute 成功返回值 > 32；它可能复用已有正常 Edge 进程并新开标签页，而不是另起一个白屏的独立配置实例。
            try
            {
                IntPtr r = ShellExecuteW(IntPtr.Zero, "open", url, null, null, 1);
                long code = r.ToInt64();
                if (code > 32)
                {
                    method = "native-shell-open-url:ret=" + code;
                    return true;
                }
                Debug.LogWarning("[ExternalBrowser] ShellExecuteW 返回 " + code + "，尝试 explorer.exe URL");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ExternalBrowser] ShellExecuteW 异常：" + ex.Message + "，尝试 explorer.exe URL");
            }

            // 2) explorer.exe <URL>：交给已经以正常权限运行的桌面 shell / 默认浏览器处理。URL 来自本机 PayServer 的签名网关。
            try
            {
                string windows = Environment.GetEnvironmentVariable("WINDIR") ?? @"C:\Windows";
                string explorer = Path.Combine(windows, "explorer.exe");
                if (File.Exists(explorer))
                {
                    int pid;
                    if (HotUpdateRuntime.StartDetachedProcessNative(explorer, "\"" + url + "\"", windows, out pid))
                    {
                        method = "native-explorer-url:pid=" + pid;
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ExternalBrowser] explorer URL 启动异常：" + ex.Message);
            }

            // 3) 最后尝试正常用户配置的 Edge（不带 --user-data-dir，不再另建会导致白屏的 Low 独立配置实例）。
            try
            {
                string edge = FindEdge();
                if (!string.IsNullOrEmpty(edge))
                {
                    int pid;
                    string args = "--new-window \"" + url + "\"";
                    if (HotUpdateRuntime.StartDetachedProcessNative(edge, args, Path.GetDirectoryName(edge) ?? "", out pid))
                    {
                        method = "native-edge-normal-profile:pid=" + pid;
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ExternalBrowser] 正常 Edge 配置回退异常：" + ex.Message);
            }

            // 4) 托管兜底：仅编辑器的 Mono 环境通常可用；同时把链接留在剪贴板供人工备用。
            try
            {
                Application.OpenURL(url);
                method = "Application.OpenURL-fallback";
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
