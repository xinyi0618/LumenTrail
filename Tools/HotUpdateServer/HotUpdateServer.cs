// LumenTrailHotUpdateServer — tiny local static HTTP server for the demo hot-update feed.
// Build (.NET Framework 4.x):
//   csc /nologo /target:exe /out:LumenTrailHotUpdateServer.exe HotUpdateServer.cs
// Run: LumenTrailHotUpdateServer.exe [--port 47899] [--dir Updates] [--bind 127.0.0.1] [--exit-with-pid <gamePid>]
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace LumenTrail.HotUpdateServer
{
    static class Program
    {
        static string root;
        static int port = 47899;
        static string bind = "127.0.0.1";
        static int exitWithPid = -1;
        const string Version = "1.0.0";

        static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            string dir = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--port" && i + 1 < args.Length) int.TryParse(args[++i], out port);
                else if (args[i] == "--bind" && i + 1 < args.Length) bind = args[++i];
                else if (args[i] == "--dir" && i + 1 < args.Length) dir = args[++i];
                else if (args[i] == "--exit-with-pid" && i + 1 < args.Length) int.TryParse(args[++i], out exitWithPid);
                else if (args[i] == "--help" || args[i] == "-h" || args[i] == "/?")
                {
                    Console.WriteLine("LumenTrailHotUpdateServer [--port 47899] [--bind 127.0.0.1] [--dir Updates] [--exit-with-pid PID]");
                    return 0;
                }
            }
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            root = Path.GetFullPath(string.IsNullOrEmpty(dir) ? Path.Combine(baseDir, "Updates") : (Path.IsPathRooted(dir) ? dir : Path.Combine(baseDir, dir)));
            if (!File.Exists(Path.Combine(root, "manifest.json")))
            {
                Console.WriteLine("[FATAL] 找不到更新清单：" + Path.Combine(root, "manifest.json"));
                Console.WriteLine("请把 LumenTrailHotUpdateServer.exe 与 Updates 文件夹放在同一目录，或用 --dir 指定更新目录。");
                return 2;
            }
            if (exitWithPid > 0)
            {
                var watcher = new Thread(delegate()
                {
                    try { System.Diagnostics.Process.GetProcessById(exitWithPid).WaitForExit(); } catch { }
                    try { Environment.Exit(0); } catch { }
                });
                watcher.IsBackground = true; watcher.Start();
            }
            try
            {
                var listener = new TcpListener(IPAddress.Parse(bind), port);
                listener.Start();
                Console.WriteLine("============================================================");
                Console.WriteLine("  LumenTrailHotUpdateServer v" + Version + "  ·  资源热更新演示服务器");
                Console.WriteLine("============================================================");
                Console.WriteLine("监听: http://" + bind + ":" + port + "/");
                Console.WriteLine("清单: http://" + bind + ":" + port + "/manifest.json");
                Console.WriteLine("目录: " + root);
                Console.WriteLine("模式: 只读静态分发（manifest.json + packs/*.json）；不执行任何上传内容");
                Console.WriteLine("游戏会校验整包 SHA-256 与逐文件 SHA-256；本服务只负责分发。");
                if (exitWithPid > 0) Console.WriteLine("本服务由游戏自动拉起，游戏退出后自动停止。");
                else Console.WriteLine("按 Ctrl+C 停止本窗口。");
                Console.WriteLine("============================================================");
                while (true)
                {
                    TcpClient client = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FATAL] " + ex.Message + "（端口 " + port + " 可能已被占用）");
                return 1;
            }
        }

        static void HandleClient(object state)
        {
            var client = (TcpClient)state;
            try
            {
                using (client)
                {
                    client.ReceiveTimeout = 4000; client.SendTimeout = 8000;
                    var stream = client.GetStream();
                    var buf = new byte[16384]; int used = 0; int headerEnd = -1;
                    while (used < buf.Length)
                    {
                        int n = stream.Read(buf, used, buf.Length - used);
                        if (n <= 0) break;
                        used += n;
                        for (int i = Math.Max(0, used - n - 3); i <= used - 4; i++)
                            if (buf[i] == 13 && buf[i + 1] == 10 && buf[i + 2] == 13 && buf[i + 3] == 10) { headerEnd = i + 4; break; }
                        if (headerEnd >= 0) break;
                    }
                    if (headerEnd < 0) return;
                    string head = Encoding.ASCII.GetString(buf, 0, headerEnd);
                    string first = head.Split('\n')[0].Trim();
                    string[] parts = first.Split(' ');
                    if (parts.Length < 2) { Reply(stream, 400, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Bad Request"), false); return; }
                    bool headOnly = parts[0] == "HEAD";
                    if (parts[0] != "GET" && !headOnly) { Reply(stream, 405, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Method Not Allowed"), false); return; }
                    string rawPath = parts[1];
                    int q = rawPath.IndexOf('?'); if (q >= 0) rawPath = rawPath.Substring(0, q);
                    string path;
                    try { path = Uri.UnescapeDataString(rawPath); } catch { path = rawPath; }
                    Console.WriteLine("[REQ] " + parts[0] + " " + path);
                    if (path == "/health")
                    {
                        string json = "{\"ok\":true,\"service\":\"LumenTrailHotUpdateServer\",\"version\":\"" + Version + "\",\"port\":" + port + "}";
                        Reply(stream, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json), headOnly); return;
                    }
                    if (path == "/" || path == "/index.html")
                    {
                        string html = "<!doctype html><meta charset=utf-8><title>Lumen Trail Hot Update</title><body style='font-family:sans-serif;background:#111827;color:#e8edf8;padding:32px'><h2>跃光小径 · 热更新演示服务</h2><p>游戏清单：<a style='color:#7dd3fc' href='/manifest.json'>/manifest.json</a></p><p>只读分发；安装由游戏客户端校验后写入本地热更缓存。</p></body>";
                        Reply(stream, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html), headOnly); return;
                    }
                    string relative = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                    string full = Path.GetFullPath(Path.Combine(root, relative));
                    string rootWithSep = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!full.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
                    {
                        Reply(stream, 404, "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Not Found"), headOnly); return;
                    }
                    byte[] data = File.ReadAllBytes(full);
                    string ext = Path.GetExtension(full).ToLowerInvariant();
                    string type = ext == ".json" ? "application/json; charset=utf-8" : (ext == ".png" ? "image/png" : "application/octet-stream");
                    Reply(stream, 200, type, data, headOnly); return;
                }
            }
            catch { try { client.Close(); } catch { } }
        }

        static void Reply(NetworkStream stream, int status, string type, byte[] body, bool headOnly)
        {
            string reason = status == 200 ? "OK" : (status == 404 ? "Not Found" : (status == 405 ? "Method Not Allowed" : "Bad Request"));
            string headers = "HTTP/1.1 " + status + " " + reason + "\r\nContent-Type: " + type + "\r\nContent-Length: " + body.Length +
                "\r\nCache-Control: no-store\r\nAccess-Control-Allow-Origin: *\r\nConnection: close\r\n\r\n";
            byte[] h = Encoding.ASCII.GetBytes(headers);
            stream.Write(h, 0, h.Length);
            if (!headOnly) stream.Write(body, 0, body.Length);
            stream.Flush();
        }
    }
}
