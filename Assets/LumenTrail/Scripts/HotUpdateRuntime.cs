using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace LumenTrail
{
    [Serializable]
    public class HotUpdateConfig
    {
        public string manifestUrl = "http://127.0.0.1:47899/manifest.json";
        public bool autoCheck = true;
        public float timeoutSeconds = 2.5f;
    }

    [Serializable]
    public class HotVersionInfo
    {
        public string version = "";
        public string title = "";
        public string publishedAt = "";
        public long size;
        public string sha256 = "";
        public string url = "";
        public string summary = "";
        public List<string> notes = new List<string>();
    }

    [Serializable]
    public class HotManifest
    {
        public int schema = 1;
        public string latest = "";
        public string channel = "stable";
        public string generatedAt = "";
        public List<HotVersionInfo> versions = new List<HotVersionInfo>();
    }

    [Serializable]
    public class HotArtEntry
    {
        public string key = "";
        public string file = "";
        public string sha256 = "";
    }

    [Serializable]
    public class HotStringEntry
    {
        public string key = "";
        public string value = "";
    }

    [Serializable]
    public class HotLayer
    {
        public string version = "";
        public string title = "";
        public List<HotArtEntry> art = new List<HotArtEntry>();
        public List<HotStringEntry> strings = new List<HotStringEntry>();
    }

    [Serializable]
    public class HotPayload
    {
        public string file = "";
        public string sha256 = "";
        public string base64 = "";
    }

    [Serializable]
    public class HotPack
    {
        public int schema = 1;
        public string version = "";
        public HotLayer layer = new HotLayer();
        public List<HotPayload> payload = new List<HotPayload>();
    }

    [Serializable]
    public class HotInstalledPack
    {
        public string version = "";
        public string title = "";
        public string sha256 = "";
    }

    [Serializable]
    public class HotState
    {
        public string baseVersion = "";
        public List<HotInstalledPack> installed = new List<HotInstalledPack>();
    }

    /// <summary>
    /// 资源/内容热更新运行时（不改 C# 程序集与原有场景结构）：
    ///   - 清单与增量内容包由 HTTP 更新服务提供；每个版本是一层 art/strings 覆盖，按版本顺序叠加。
    ///   - 下载后校验整包 SHA-256、大小、逐文件 SHA-256，原子写入 persistentDataPath/HotUpdates/qc。
    ///   - 启动时只读本地已校验缓存，不联网阻塞；Art.Get 先查热更精灵，未命中则完全走原来的 Resources / PixelArt。
    ///   - 支持回落到内置版本；不改存档、账号、月相账本、联机、关卡与数值框架。
    /// 只热更美术与文本等内容包；不含也不会执行下载来的 C# 程序集。
    /// </summary>
    public static class HotUpdateRuntime
    {
        public const string BaseVersion = "1.0.1";
        public const int Schema = 1;
        [StructLayout(LayoutKind.Sequential)]
        struct WinStartupInfo
        {
            public int cb; public IntPtr lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct WinProcessInfo { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcessW(string lpApplicationName, StringBuilder lpCommandLine, IntPtr lpProcessAttributes, IntPtr lpThreadAttributes, bool bInheritHandles, uint dwCreationFlags, IntPtr lpEnvironment, string lpCurrentDirectory, ref WinStartupInfo lpStartupInfo, out WinProcessInfo lpProcessInformation);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr hObject);

        /// <summary>IL2CPP 下 .NET Process.Start 的 Win32 包装可能返回 Native error=Success；直接调 CreateProcessW 并关闭继承句柄。</summary>
        internal static bool StartDetachedProcessNative(string exe, string args, string dir, out int pid)
        {
            pid = 0;
            var si = new WinStartupInfo(); si.cb = Marshal.SizeOf(typeof(WinStartupInfo));
            var cmd = new StringBuilder("\"" + exe + "\" " + args);
            WinProcessInfo pi;
            bool ok = CreateProcessW(exe, cmd, IntPtr.Zero, IntPtr.Zero, false, 0x08000000u, IntPtr.Zero, dir, ref si, out pi);
            if (!ok) return false;
            pid = pi.dwProcessId;
            if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
            if (pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
            return true;
        }
        public static string LastMessage = "未检查";
        public static HotUpdateConfig Config = new HotUpdateConfig();
        public static HotManifest LastManifest;

        static readonly Dictionary<string, Sprite> art = new Dictionary<string, Sprite>();
        static readonly Dictionary<string, string> strings = new Dictionary<string, string>();
        static readonly List<HotInstalledPack> installed = new List<HotInstalledPack>();
        static bool loaded;
        static bool demoServerProbed;

        public static bool IsLoaded { get { return loaded; } }
        public static int OverrideCount { get { return art.Count; } }
        public static IEnumerable<string> OverrideKeys { get { return art.Keys; } }
        public static string ActiveVersion
        {
            get { return installed.Count == 0 ? BaseVersion : installed[installed.Count - 1].version; }
        }
        public static bool HasOverrides { get { return installed.Count > 0; } }
        public static IReadOnlyList<HotInstalledPack> Installed { get { return installed; } }

        public static string GameDir { get { return Path.GetDirectoryName(Application.dataPath); } }
        public static string ConfigPath { get { return Path.Combine(GameDir, "hot_update_config.json"); } }
        public static string CacheDir
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("LT_HOT_CACHE_DIR");
                if (!string.IsNullOrEmpty(env)) return env;
                return Path.Combine(Application.persistentDataPath, "HotUpdates");
            }
        }
        public static string PackDir { get { return Path.Combine(CacheDir, "packs"); } }
        public static string StatePath { get { return Path.Combine(CacheDir, "state.json"); } }
        public static string ManifestCachePath { get { return Path.Combine(CacheDir, "manifest_cache.json"); } }
        public static string ManifestUrl
        {
            get
            {
                string env = Environment.GetEnvironmentVariable("LT_HOT_MANIFEST");
                if (!string.IsNullOrEmpty(env)) return env;
                EnsureLoaded();
                return Config != null ? (Config.manifestUrl ?? "") : "";
            }
        }

        public static void EnsureLoaded() { if (!loaded) Initialize(); }

        /// <summary>
        /// 本机演示便利：默认清单是回环地址、且没有服务在监听时，若随包带有官方下载的
        /// HotUpdateServer\LumenTrailHotUpdateServer.exe 与 Updates 清单，就自动拉起并传 --exit-with-pid。
        /// 它只在本机回环目录分发静态演示内容；远端 HTTPS 地址永远不触发本地进程。
        /// </summary>
        public static bool EnsureLocalDemoServer(out bool started)
        {
            started = false;
            if (demoServerProbed) return false;
            demoServerProbed = true;
            try
            {
                if (Environment.GetEnvironmentVariable("LT_HOT_NO_AUTOSTART") == "1") return false;
                string url = ManifestUrl;
                Uri uri;
                if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out uri) || !uri.IsLoopback || uri.Scheme != Uri.UriSchemeHttp) return false;
                if (TcpReady(uri.Host, uri.Port, 140)) return false;
                string[] candidates = { Path.Combine(GameDir, "HotUpdateServer"), Path.Combine(GameDir, "Tools", "HotUpdateServer") };
                foreach (var dir in candidates)
                {
                    string exe = Path.Combine(dir, "LumenTrailHotUpdateServer.exe");
                    string updates = Path.Combine(dir, "Updates");
                    if (!File.Exists(exe) || !File.Exists(Path.Combine(updates, "manifest.json"))) continue;
                    string launchArgs = "--port " + uri.Port + " --dir \"" + updates + "\" --exit-with-pid " + System.Diagnostics.Process.GetCurrentProcess().Id;
                    System.Diagnostics.Process p = null;
                    try
                    {
                        p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = exe, WorkingDirectory = dir, Arguments = launchArgs,
                            UseShellExecute = false, CreateNoWindow = true,
                            WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                        });
                    }
                    catch (Exception first)
                    {
                        // IL2CPP 的 Process.Start(UseShellExecute=false) 在部分 Windows 环境返回 Win32 false+failure；
                        // 回退到 ShellExecute 启动同一个随包 exe（仍带 --exit-with-pid 看门狗）。只用于本机回环静态演示服务。
                        Debug.LogWarning("[HotUpdate] 直接拉起失败，尝试 ShellExecute：pid=" + System.Diagnostics.Process.GetCurrentProcess().Id + " · " + first.Message);
                        try
                        {
                            p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                            {
                                FileName = exe, WorkingDirectory = dir, Arguments = launchArgs,
                                UseShellExecute = true, WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
                            });
                        }
                        catch (Exception second)
                        {
                            Debug.LogWarning("[HotUpdate] ShellExecute 也失败：" + second.Message + "；改用 kernel32!CreateProcessW");
                            int npid;
                            if (StartDetachedProcessNative(exe, launchArgs, dir, out npid))
                            {
                                started = true;
                                LastMessage = "已自动拉起本机热更演示服务 pid=" + npid + " (CreateProcessW)";
                                Debug.Log("[HotUpdate] " + LastMessage + " dir=" + dir);
                                for (int i = 0; i < 12 && !TcpReady(uri.Host, uri.Port, 80); i++) System.Threading.Thread.Sleep(60);
                                return true;
                            }
                            Debug.LogWarning("[HotUpdate] CreateProcessW 也失败：" + Marshal.GetLastWin32Error());
                        }
                    }
                    if (p != null)
                    {
                        started = true;
                        LastMessage = "已自动拉起本机热更演示服务 pid=" + p.Id;
                        Debug.Log("[HotUpdate] " + LastMessage + " dir=" + dir);
                        for (int i = 0; i < 12 && !TcpReady(uri.Host, uri.Port, 80); i++) System.Threading.Thread.Sleep(60);
                        return true;
                    }
                }
            }
            catch (Exception ex) { Debug.LogWarning("[HotUpdate] 拉起本机演示服务失败：" + ex.Message); }
            return false;
        }

        static bool TcpReady(string host, int port, int ms)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    var ar = c.BeginConnect(host, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(ms)) return false;
                    c.EndConnect(ar); return true;
                }
            }
            catch { return false; }
        }

        public static void Initialize()
        {
            Config = LoadConfig();
            loaded = true;
            art.Clear();
            strings.Clear();
            installed.Clear();
            LastManifest = null;
            try
            {
                if (File.Exists(ManifestCachePath)) LastManifest = JsonUtility.FromJson<HotManifest>(File.ReadAllText(ManifestCachePath, Encoding.UTF8));
            }
            catch { LastManifest = null; }

            HotState st = null;
            try { if (File.Exists(StatePath)) st = JsonUtility.FromJson<HotState>(File.ReadAllText(StatePath, Encoding.UTF8)); } catch { }
            if (st != null && st.installed != null)
            {
                int valid = 0;
                foreach (var rec in st.installed)
                {
                    try { LoadPackLayer(rec); valid++; }
                    catch (Exception ex) { Debug.LogWarning("[HotUpdate] 本地缓存层 " + (rec != null ? rec.version : "?") + " 未通过校验，回落：" + ex.Message); break; }
                }
                for (int i = 0; i < valid; i++) installed.Add(st.installed[i]);
                if (valid != st.installed.Count) SaveState();
            }
            Art.ClearCache();
            LastMessage = installed.Count == 0 ? "内置版本 " + BaseVersion : "已应用至 " + ActiveVersion;
        }

        public static void ReloadFromDisk()
        {
            loaded = false;
            Initialize();
        }

        static HotUpdateConfig LoadConfig()
        {
            var c = new HotUpdateConfig();
            try
            {
                if (File.Exists(ConfigPath))
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(ConfigPath, Encoding.UTF8), c);
            }
            catch (Exception ex) { Debug.LogWarning("[HotUpdate] hot_update_config.json 读取失败，用默认值：" + ex.Message); }
            if (string.IsNullOrEmpty(c.manifestUrl)) c.manifestUrl = "";
            if (c.timeoutSeconds <= 0f) c.timeoutSeconds = 2.5f;
            return c;
        }

        /// <summary>Art.Get 入口：热更精灵优先；返回 null 表示使用原包素材（不改变调用方）。</summary>
        public static Sprite GetSprite(string key)
        {
            if (!loaded || string.IsNullOrEmpty(key)) return null;
            Sprite s;
            return art.TryGetValue(key, out s) ? s : null;
        }

        public static string GetString(string key)
        {
            if (!loaded || string.IsNullOrEmpty(key)) return null;
            string v;
            return strings.TryGetValue(key, out v) ? v : null;
        }

        /// <summary>读热更层里的 #RRGGBB / #RRGGBBAA 颜色；键不存在或格式非法则返回 fallback（原版颜色）。</summary>
        public static Color GetColor(string key, Color fallback)
        {
            string s = GetString(key);
            if (string.IsNullOrEmpty(s)) return fallback;
            Color c;
            return ColorUtility.TryParseHtmlString(s, out c) ? c : fallback;
        }

        // ---------------------------------------------------------------- manifest / install

        public static bool IsNewer(string a, string b)
        {
            return CompareVersion(a, b) > 0;
        }

        public static int CompareVersion(string a, string b)
        {
            Version va, vb;
            if (!Version.TryParse(a ?? "", out va)) va = new Version(0, 0);
            if (!Version.TryParse(b ?? "", out vb)) vb = new Version(0, 0);
            return va.CompareTo(vb);
        }

        public static string ResolveUrl(string baseUrl, string relative)
        {
            if (string.IsNullOrEmpty(relative)) return "";
            Uri u;
            if (Uri.TryCreate(relative, UriKind.Absolute, out u)) return relative;
            Uri b;
            if (!Uri.TryCreate(baseUrl ?? "", UriKind.Absolute, out b)) return relative;
            return new Uri(b, relative).AbsoluteUri;
        }

        public static IEnumerator FetchManifest(string url, Action<HotManifest, string> done)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(url)) { if (done != null) done(null, "未配置更新清单地址"); yield break; }
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(1, Mathf.CeilToInt(Config.timeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (done != null) done(null, "更新服务未连接（" + req.error + "）");
                    yield break;
                }
                HotManifest m = null;
                string err = null;
                try
                {
                    m = JsonUtility.FromJson<HotManifest>(req.downloadHandler.text);
                    err = ValidateManifest(m, url);
                }
                catch (Exception ex) { err = "清单格式错误：" + ex.Message; }
                if (err != null) { if (done != null) done(null, err); yield break; }
                m.versions.Sort((x, y) => CompareVersion(x.version, y.version));
                LastManifest = m;
                try
                {
                    Directory.CreateDirectory(CacheDir);
                    string tmp = ManifestCachePath + ".tmp";
                    File.WriteAllText(tmp, req.downloadHandler.text, new UTF8Encoding(false));
                    if (File.Exists(ManifestCachePath)) File.Delete(ManifestCachePath);
                    File.Move(tmp, ManifestCachePath);
                }
                catch { }
                if (done != null) done(m, null);
            }
        }

        static string ValidateManifest(HotManifest m, string baseUrl)
        {
            if (m == null) return "空清单";
            if (m.schema != Schema) return "清单 schema 不支持：" + m.schema;
            if (m.versions == null || m.versions.Count == 0) return "清单没有可用版本";
            bool foundLatest = false;
            foreach (var v in m.versions)
            {
                if (v == null || string.IsNullOrEmpty(v.version) || string.IsNullOrEmpty(v.title) || string.IsNullOrEmpty(v.url) || string.IsNullOrEmpty(v.sha256))
                    return "清单版本条目不完整";
                if (CompareVersion(v.version, BaseVersion) <= 0) return "热更版本必须高于内置版本 " + BaseVersion;
                if (v.sha256.Length != 64) return "版本 " + v.version + " 的 sha256 长度不正确";
                v.url = ResolveUrl(baseUrl, v.url);
            }
            foreach (var v in m.versions) if (v.version == m.latest) foundLatest = true;
            if (!foundLatest) return "latest 未出现在版本列表中";
            return null;
        }

        public static IEnumerator DownloadPack(string url, Action<byte[], string> done)
        {
            EnsureLoaded();
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 30;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (done != null) done(null, "下载失败：" + req.error);
                    yield break;
                }
                if (done != null) done(req.downloadHandler.data, null);
            }
        }

        public static string PreparePlan(HotManifest manifest, string target, out List<HotVersionInfo> plan)
        {
            plan = new List<HotVersionInfo>();
            if (manifest == null || manifest.versions == null) return "尚无更新清单，请先检查更新";
            var sorted = new List<HotVersionInfo>(manifest.versions);
            sorted.Sort((a, b) => CompareVersion(a.version, b.version));
            bool found = false;
            foreach (var v in sorted)
            {
                plan.Add(v);
                if (v.version == target) { found = true; break; }
            }
            if (!found) { plan.Clear(); return "清单中找不到版本 " + target; }

            // 已安装序列必须是目标链的前缀；否则（例如从1.0.4降到1.0.2）清缓存重来，绝不让高层残留。
            bool prefix = installed.Count <= plan.Count;
            if (prefix)
            {
                for (int i = 0; i < installed.Count; i++)
                    if (installed[i].version != plan[i].version) { prefix = false; break; }
            }
            if (!prefix) ResetToBase(false);
            int skip = installed.Count;
            if (skip > 0) plan.RemoveRange(0, skip);
            return null;
        }

        public static string VerifyPack(HotVersionInfo info, byte[] bytes, out HotPack pack)
        {
            pack = null;
            if (bytes == null || bytes.Length == 0) return "内容包为空";
            if (info.size > 0 && bytes.LongLength != info.size) return "大小不符（期望 " + info.size + "，实际 " + bytes.LongLength + "）";
            string got = Sha256Hex(bytes);
            if (!string.Equals(got, info.sha256, StringComparison.OrdinalIgnoreCase)) return "整包 SHA-256 校验失败";
            try { pack = JsonUtility.FromJson<HotPack>(Encoding.UTF8.GetString(bytes)); }
            catch (Exception ex) { return "内容包不是有效 JSON：" + ex.Message; }
            if (pack == null || pack.schema != Schema) return "内容包 schema 不支持";
            if (pack.version != info.version || pack.layer == null || pack.layer.version != info.version) return "内容包版本与清单不一致";
            if (pack.payload == null) return "内容包无 payload";
            var seen = new HashSet<string>();
            foreach (var p in pack.payload)
            {
                if (p == null || !IsSafeFileName(p.file) || !seen.Add(p.file)) return "内容包文件名不合法";
                byte[] data;
                try { data = Convert.FromBase64String(p.base64 ?? ""); } catch { return "内容包 base64 损坏：" + p.file; }
                if (!string.Equals(Sha256Hex(data), p.sha256, StringComparison.OrdinalIgnoreCase)) return "文件校验失败：" + p.file;
            }
            if (pack.layer.art == null) pack.layer.art = new List<HotArtEntry>();
            foreach (var a in pack.layer.art)
            {
                if (a == null || string.IsNullOrEmpty(a.key) || !IsSafeFileName(a.file) || !seen.Contains(a.file)) return "美术映射无效：" + (a != null ? a.key : "?");
                string fileHash = null;
                foreach (var p in pack.payload) if (p.file == a.file) { fileHash = p.sha256; break; }
                if (!string.Equals(fileHash, a.sha256, StringComparison.OrdinalIgnoreCase)) return "美术条目的哈希与 payload 不一致：" + a.key;
            }
            if (pack.layer.strings == null) pack.layer.strings = new List<HotStringEntry>();
            return null;
        }

        public static string CommitPack(HotVersionInfo info, byte[] bytes, out string error)
        {
            error = null;
            HotPack pack;
            error = VerifyPack(info, bytes, out pack);
            if (error != null) return error;
            // 在内存里先完整装载一遍（解码 PNG/生成 Sprite），确认本版本可真正生效后才落盘。
            var tempArt = new Dictionary<string, Sprite>();
            var tempStrings = new Dictionary<string, string>();
            try { BuildLayer(pack, tempArt, tempStrings); }
            catch (Exception ex) { error = "内容包应用预检失败：" + ex.Message; return error; }
            try
            {
                Directory.CreateDirectory(PackDir);
                string dst = Path.Combine(PackDir, info.version + ".json");
                string tmp = dst + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(tmp, dst);
                var rec = new HotInstalledPack { version = info.version, title = info.title, sha256 = info.sha256 };
                // 同名版本已在 installed 中时替换其后的尾部（正常流程不会发生，防止外部改状态）。
                int existing = installed.FindIndex(x => x.version == info.version);
                if (existing >= 0) installed.RemoveRange(existing, installed.Count - existing);
                installed.Add(rec);
                SaveState();
                CommitInMemory(pack, tempArt, tempStrings);
                LastMessage = "已应用 " + ActiveVersion;
                return null;
            }
            catch (Exception ex) { error = "写入更新缓存失败：" + ex.Message; return error; }
        }

        public static void ResetToBase() { ResetToBase(true); }
        static void ResetToBase(bool clearManifest)
        {
            installed.Clear();
            foreach (var kv in art) if (kv.Value != null) { if (kv.Value.texture != null) UnityEngine.Object.Destroy(kv.Value.texture); UnityEngine.Object.Destroy(kv.Value); }
            art.Clear();
            strings.Clear();
            try
            {
                if (Directory.Exists(PackDir)) Directory.Delete(PackDir, true);
                if (File.Exists(StatePath)) File.Delete(StatePath);
                if (clearManifest && File.Exists(ManifestCachePath)) File.Delete(ManifestCachePath);
            }
            catch (Exception ex) { Debug.LogWarning("[HotUpdate] 清理缓存失败：" + ex.Message); }
            if (clearManifest) LastManifest = null;
            SaveState();
            Art.ClearCache();
            LastMessage = "已恢复内置版本 " + BaseVersion;
        }

        static void LoadPackLayer(HotInstalledPack rec)
        {
            if (rec == null || string.IsNullOrEmpty(rec.version)) throw new Exception("状态记录为空");
            string dst = Path.Combine(PackDir, rec.version + ".json");
            if (!File.Exists(dst)) throw new Exception("缺少缓存包 " + rec.version);
            byte[] bytes = File.ReadAllBytes(dst);
            if (!string.Equals(Sha256Hex(bytes), rec.sha256, StringComparison.OrdinalIgnoreCase)) throw new Exception("缓存包哈希不符 " + rec.version);
            HotPack pack;
            string err = VerifyPack(new HotVersionInfo { version = rec.version, title = rec.title, sha256 = rec.sha256, url = "cache", size = bytes.Length }, bytes, out pack);
            if (err != null) throw new Exception(err);
            var tempArt = new Dictionary<string, Sprite>();
            var tempStrings = new Dictionary<string, string>();
            BuildLayer(pack, tempArt, tempStrings);
            CommitInMemory(pack, tempArt, tempStrings);
        }

        static void BuildLayer(HotPack pack, Dictionary<string, Sprite> toArt, Dictionary<string, string> toStr)
        {
            var payload = new Dictionary<string, byte[]>();
            foreach (var p in pack.payload) payload[p.file] = Convert.FromBase64String(p.base64 ?? "");
            foreach (var a in pack.layer.art)
            {
                byte[] bytes;
                if (!payload.TryGetValue(a.file, out bytes)) throw new Exception("缺少文件 " + a.file);
                if (!string.Equals(Sha256Hex(bytes), a.sha256, StringComparison.OrdinalIgnoreCase)) throw new Exception("文件二次校验失败 " + a.file);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(bytes, false)) { UnityEngine.Object.Destroy(tex); throw new Exception("PNG 解码失败 " + a.file); }
                tex.name = "hot_" + pack.version + "_" + a.key;
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                var sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                sp.name = "hot_" + pack.version + "_" + a.key;
                toArt[a.key] = sp;
            }
            foreach (var s in pack.layer.strings) toStr[s.key] = s.value ?? "";
        }

        static void CommitInMemory(HotPack pack, Dictionary<string, Sprite> layerArt, Dictionary<string, string> layerStrings)
        {
            foreach (var kv in layerArt)
            {
                Sprite old;
                if (art.TryGetValue(kv.Key, out old) && old != null)
                {
                    if (old.texture != null) UnityEngine.Object.Destroy(old.texture);
                    UnityEngine.Object.Destroy(old);
                }
                art[kv.Key] = kv.Value;
            }
            foreach (var kv in layerStrings) strings[kv.Key] = kv.Value;
            Art.ClearCache();
        }

        static void SaveState()
        {
            try
            {
                Directory.CreateDirectory(CacheDir);
                var st = new HotState { baseVersion = BaseVersion, installed = installed };
                string tmp = StatePath + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(st, true), new UTF8Encoding(false));
                if (File.Exists(StatePath)) File.Delete(StatePath);
                File.Move(tmp, StatePath);
            }
            catch (Exception ex) { Debug.LogWarning("[HotUpdate] 写状态失败：" + ex.Message); }
        }

        static bool IsSafeFileName(string name)
        {
            if (string.IsNullOrEmpty(name) || name == "." || name == "..") return false;
            return name.IndexOfAny(new[] { '/', '\\', ':' }) < 0 && name.IndexOf("..", StringComparison.Ordinal) < 0 && name.IndexOf('\0') < 0;
        }

        public static string Sha256Hex(byte[] bytes)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(bytes ?? new byte[0]);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }
    }
}
