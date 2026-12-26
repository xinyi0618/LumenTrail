using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using HybridCLR;

namespace LumenTrail
{
    [Serializable]
    public class HotCodeEntry
    {
        public string codeVersion = "";
        public string title = "";
        public string publishedAt = "";
        public long size;
        public string sha256 = "";
        public string url = "";
        public string entryType = "";
        public string summary = "";
        public List<string> notes = new List<string>();
    }

    [Serializable]
    public class HotCodeCatalog
    {
        public int schema = 1;
        public string channel = "stable";
        public string latest = "";
        public List<HotCodeEntry> packages = new List<HotCodeEntry>();
    }

    [Serializable]
    public class HotCodePayloadFile
    {
        public string file = "";
        public string sha256 = "";
        public string base64 = "";
    }

    [Serializable]
    public class HotCodePack
    {
        public int schema = 1;
        public string codeVersion = "";
        public string title = "";
        public string entryType = "";
        public string summary = "";
        public List<HotCodePayloadFile> files = new List<HotCodePayloadFile>();
    }

    [Serializable]
    public class HotCodeState
    {
        public string codeVersion = "";
        public string title = "";
        public string packSha256 = "";
        public string dllSha256 = "";
        public string entryType = "";
        public string summary = "";
    }

    /// <summary>
    /// 真正的 C# 代码热更入口（HybridCLR / IL2CPP interpreter）。
    /// AOT 基础程序只认识这个桥和 HotRules.RequiredDust(int levelIndex,int builtinGoal) 的调用约定；
    /// 规则 DLL 从独立代码包下载/校验后由 HybridCLR 动态装入。无代码包时一定回落到 AOT 内置规则。
    /// 当前试点仅将第一关“过关所需光屑数”下沉为可热更规则；不是全量游戏代码迁移。
    /// </summary>
    public static class HotCodeRuntime
    {
        public const int Schema = 1;
        public const string EntryType = "LumenTrail.HotCode.HotRules";
        public const string DllName = "LumenTrail.HotCode.dll";
        public const string BuiltinCodeVersion = "builtin-rules-1.0.0";
        public static string LastMessage = "内置规则";
        public static string LastError = "";
        public static HotCodeCatalog LastCatalog;
        static bool initialized;
        static bool loaded;
        static HotCodeState state;
        static MethodInfo requiredDustMethod;
        static MethodInfo versionMethod;
        static MethodInfo titleMethod;
        static MethodInfo summaryMethod;
        static bool warnedInvoke;
        static bool aotMetadataLoaded;

        public static string CacheRoot { get { return Path.Combine(HotUpdateRuntime.CacheDir, "hotcode"); } }
        public static string StatePath { get { return Path.Combine(CacheRoot, "installed.json"); } }
        public static string DllPath { get { return Path.Combine(CacheRoot, "current", DllName); } }
        public static bool IsCodeLoaded { get { return loaded; } }
        public static string ActiveCodeVersion { get { return loaded && state != null ? state.codeVersion : BuiltinCodeVersion; } }
        public static string ActiveCodeTitle { get { return loaded && state != null && !string.IsNullOrEmpty(state.title) ? state.title : "AOT 内置规则"; } }
        public static string ActiveCodeSummary { get { return loaded && state != null ? state.summary : "未加载代码热更；第一关目标保持内置 12 枚光屑。"; } }
        public static HotCodeState InstalledState { get { return loaded ? state : null; } }
        public static string CatalogUrl { get { return HotUpdateRuntime.ResolveUrl(HotUpdateRuntime.ManifestUrl, "code/catalog.json"); } }

        public static void EnsureInitialized() { if (!initialized) Initialize(); }

        public static void Initialize()
        {
            initialized = true;
            loaded = false; state = null; requiredDustMethod = null; versionMethod = null; titleMethod = null; summaryMethod = null; warnedInvoke = false;
            LastError = "";
            string dll = DllPath;
            try
            {
                if (!File.Exists(StatePath) || !File.Exists(dll))
                {
                    LastMessage = "未安装代码热更 · 内置规则";
                    Debug.Log("[HotCode] AOT 内置规则：RequiredDust(0,12)=" + RequiredDust(0, 12) + "（无热更代码包）");
                    return;
                }
                var st = JsonUtility.FromJson<HotCodeState>(File.ReadAllText(StatePath, Encoding.UTF8));
                if (st == null || string.IsNullOrEmpty(st.codeVersion) || string.IsNullOrEmpty(st.dllSha256) || st.entryType != EntryType) throw new Exception("代码热更状态记录无效");
                byte[] bytes = File.ReadAllBytes(dll);
                if (!string.Equals(HotUpdateRuntime.Sha256Hex(bytes), st.dllSha256, StringComparison.OrdinalIgnoreCase)) throw new Exception("已缓存代码 DLL 的 SHA-256 不符");
                var bound = BindAssembly(bytes, st.entryType);
                if (InvokeString(bound.Item2) != st.codeVersion) throw new Exception("缓存 DLL 的代码版本与状态记录不符");
                requiredDustMethod = bound.Item1; versionMethod = bound.Item2; titleMethod = bound.Item3; summaryMethod = bound.Item4;
                state = st; loaded = true;
                LastMessage = "代码热更 " + st.codeVersion + " 已加载（HybridCLR）";
                Debug.Log("[HotCode] 已加载 " + st.codeVersion + " · " + st.title + " · dllSha=" + st.dllSha256.Substring(0, 12) + " · " + LastMessage);
                Debug.Log("[HotCode] 经 HybridCLR 解释执行真实规则：RequiredDust(0,12)=" + RequiredDust(0, 12) + "，RequiredDust(3,12)=" + RequiredDust(3, 12));
            }
            catch (Exception ex)
            {
                loaded = false; state = null; requiredDustMethod = null;
                LastError = ex.Message; LastMessage = "代码热更加载失败，已回落内置规则";
                Debug.LogWarning("[HotCode] 加载失败，回落 AOT 内置规则：" + ex);
            }
        }

        public static void ReloadFromDisk() { Initialize(); }

        static Tuple<MethodInfo, MethodInfo, MethodInfo, MethodInfo> BindAssembly(byte[] dllBytes, string entryType)
        {
            if (dllBytes == null || dllBytes.Length < 2 || dllBytes[0] != 'M' || dllBytes[1] != 'Z') throw new Exception("不是有效的托管 DLL");
            EnsureAOTMetadata();
            Assembly asm = Assembly.Load(dllBytes);
            Type t = asm.GetType(entryType, false);
            if (t == null) throw new Exception("热更 DLL 缺少入口类型 " + entryType);
            var req = t.GetMethod("RequiredDust", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(int), typeof(int) }, null);
            if (req == null || req.ReturnType != typeof(int)) throw new Exception("热更 DLL 缺少 int RequiredDust(int,int) 约定");
            var gv = t.GetMethod("GetCodeVersion", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            var gt = t.GetMethod("GetRuleTitle", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            var gs = t.GetMethod("GetRuleSummary", BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            if (gv == null || gt == null || gs == null) throw new Exception("热更 DLL 缺少规则说明方法");
            // 预检：第一关内置12、第五关内置任意值；必须只改约定规则并合法返回。实际触发热更解释执行。
            object probe = req.Invoke(null, new object[] { 0, 12 });
            if (!(probe is int) || (int)probe < 1 || (int)probe > 12) throw new Exception("热更规则返回值不合法：" + probe);
            object untouched = req.Invoke(null, new object[] { 1, 19 });
            if (!(untouched is int) || (int)untouched != 19) throw new Exception("热更规则破坏了非目标关卡（期望19，实际" + untouched + "）");
            return Tuple.Create(req, gv, gt, gs);
        }

        /// <summary>HybridCLR 补充元数据：由当前基础构建裁剪出的 mscorlib/System/System.Core 与原 exe 同源，仅补充解释器所需的 AOT 元数据。</summary>
        static void EnsureAOTMetadata()
        {
            if (aotMetadataLoaded) return;
            aotMetadataLoaded = true;
            if (Application.isEditor) return; // Editor 下 Assembly.Load 走 Mono，同样执行真实热更 DLL 字节
            string root = Environment.GetEnvironmentVariable("LT_HOTCODE_AOT_DIR");
            if (string.IsNullOrEmpty(root)) root = Path.Combine(HotUpdateRuntime.GameDir, "HotUpdateServer", "Updates", "code", "aot");
            string[] names = { "mscorlib.dll", "System.dll", "System.Core.dll" };
            foreach (var n in names)
            {
                string p = Path.Combine(root, n);
                if (!File.Exists(p)) throw new Exception("缺少 HybridCLR 补充元数据 " + p);
                var r = RuntimeApi.LoadMetadataForAOTAssembly(File.ReadAllBytes(p), HomologousImageMode.SuperSet);
                Debug.Log("[HotCode] AOT metadata " + n + " => " + r);
                if (r != LoadImageErrorCode.OK) throw new Exception("补充元数据加载失败 " + n + " => " + r);
            }
        }

        static string InvokeString(MethodInfo m)
        {
            if (m == null) return "";
            try { return Convert.ToString(m.Invoke(null, null)) ?? ""; } catch { return ""; }
        }

        /// <summary>真实规则入口：现在第一关需要多少光屑由热更程序集决定；未加载或异常时回落内置。</summary>
        public static int RequiredDust(int levelIndex, int builtinGoal)
        {
            EnsureInitialized();
            if (!loaded || requiredDustMethod == null || builtinGoal <= 0) return builtinGoal;
            try
            {
                object r = requiredDustMethod.Invoke(null, new object[] { levelIndex, builtinGoal });
                int n = (int)r;
                if (n < 1 || n > builtinGoal) throw new Exception("规则返回越界 " + n + " / " + builtinGoal);
                return n;
            }
            catch (Exception ex)
            {
                if (!warnedInvoke) { warnedInvoke = true; Debug.LogError("[HotCode] 热更规则执行异常，回落内置：" + ex); }
                return builtinGoal;
            }
        }

        public static int CompareCodeVersion(string a, string b)
        {
            Version va, vb;
            a = (a ?? "").Replace("rule-", ""); b = (b ?? "").Replace("rule-", "");
            if (!Version.TryParse(a ?? "", out va)) va = new Version(0, 0);
            if (!Version.TryParse(b ?? "", out vb)) vb = new Version(0, 0);
            return va.CompareTo(vb);
        }

        static string ValidateCatalog(HotCodeCatalog c, string baseUrl)
        {
            if (c == null) return "代码目录为空";
            if (c.schema != Schema) return "代码目录 schema 不支持";
            if (c.packages == null || c.packages.Count == 0) return "没有代码热更包";
            bool found = false;
            foreach (var p in c.packages)
            {
                if (p == null || string.IsNullOrEmpty(p.codeVersion) || string.IsNullOrEmpty(p.title) || string.IsNullOrEmpty(p.url) || p.sha256 == null || p.sha256.Length != 64) return "代码包条目无效";
                if (p.entryType != EntryType) return "代码入口约定不匹配：" + p.entryType;
                p.url = HotUpdateRuntime.ResolveUrl(baseUrl, p.url);
                if (p.codeVersion == c.latest) found = true;
            }
            if (!found) return "latest 代码版本不在目录中";
            c.packages.Sort((a, b) => CompareCodeVersion(a.codeVersion, b.codeVersion));
            return null;
        }

        public static IEnumerator FetchCatalog(string url, Action<HotCodeCatalog, string> done)
        {
            EnsureInitialized();
            if (string.IsNullOrEmpty(url)) { if (done != null) done(null, "未配置代码热更目录"); yield break; }
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = Mathf.Max(1, Mathf.CeilToInt(HotUpdateRuntime.Config.timeoutSeconds));
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { if (done != null) done(null, "代码更新服务未连接（" + req.error + "）"); yield break; }
                HotCodeCatalog c = null; string err = null;
                try { c = JsonUtility.FromJson<HotCodeCatalog>(req.downloadHandler.text); err = ValidateCatalog(c, url); }
                catch (Exception ex) { err = "代码目录格式错误：" + ex.Message; }
                if (err == null) LastCatalog = c;
                if (done != null) done(err == null ? c : null, err);
            }
        }

        public static IEnumerator DownloadPack(string url, Action<byte[], string> done)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 30;
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success) { if (done != null) done(null, "代码包下载失败：" + req.error); yield break; }
                if (done != null) done(req.downloadHandler.data, null);
            }
        }

        /// <summary>校验整包/内层 DLL SHA-256、入口/规则预检后原子落盘并激活；返回 null 表示成功。</summary>
        public static string ApplyPack(HotCodeEntry info, byte[] bytes)
        {
            EnsureInitialized();
            if (info == null || bytes == null || bytes.Length == 0) return "代码包为空";
            if (info.size > 0 && bytes.LongLength != info.size) return "代码包大小不符";
            if (!string.Equals(HotUpdateRuntime.Sha256Hex(bytes), info.sha256, StringComparison.OrdinalIgnoreCase)) return "代码包 SHA-256 校验失败（拒绝加载）";
            HotCodePack pack;
            try { pack = JsonUtility.FromJson<HotCodePack>(Encoding.UTF8.GetString(bytes)); } catch (Exception ex) { return "代码包不是有效 JSON：" + ex.Message; }
            if (pack == null || pack.schema != Schema || pack.codeVersion != info.codeVersion || pack.entryType != EntryType) return "代码包元数据与目录不一致";
            if (pack.files == null || pack.files.Count != 1 || pack.files[0].file != DllName) return "代码包只允许约定的唯一 LumenTrail.HotCode.dll";
            byte[] dll;
            try { dll = Convert.FromBase64String(pack.files[0].base64 ?? ""); } catch { return "代码包 base64 损坏"; }
            string dllSha = HotUpdateRuntime.Sha256Hex(dll);
            if (!string.Equals(dllSha, pack.files[0].sha256, StringComparison.OrdinalIgnoreCase)) return "DLL 逐文件 SHA-256 不符";
            Tuple<MethodInfo, MethodInfo, MethodInfo, MethodInfo> bound;
            try { bound = BindAssembly(dll, EntryType); } catch (Exception ex) { return "代码程序集校验失败：" + ex.Message; }
            string codeReportedVersion = InvokeString(bound.Item2);
            if (codeReportedVersion != info.codeVersion) return "代码 DLL 自报版本 " + codeReportedVersion + " 与目录不一致";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(DllPath));
                string dt = DllPath + ".tmp"; File.WriteAllBytes(dt, dll); if (File.Exists(DllPath)) File.Delete(DllPath); File.Move(dt, DllPath);
                var next = new HotCodeState { codeVersion = info.codeVersion, title = info.title, packSha256 = info.sha256, dllSha256 = dllSha, entryType = EntryType, summary = pack.summary ?? info.summary ?? "" };
                string st = StatePath + ".tmp"; File.WriteAllText(st, JsonUtility.ToJson(next, true), new UTF8Encoding(false)); if (File.Exists(StatePath)) File.Delete(StatePath); File.Move(st, StatePath);
                state = next; requiredDustMethod = bound.Item1; versionMethod = bound.Item2; titleMethod = bound.Item3; summaryMethod = bound.Item4; loaded = true; initialized = true; LastError = "";
                LastMessage = "代码热更 " + info.codeVersion + " 已应用（无需重装客户端）";
                Debug.Log("[HotCode] 已应用代码包 " + info.codeVersion + " · " + info.title + " · packSha=" + info.sha256.Substring(0, 12) + " · dllSha=" + dllSha.Substring(0, 12));
                return null;
            }
            catch (Exception ex) { return "写入代码热更缓存失败：" + ex.Message; }
        }

        /// <summary>恢复 AOT 内置规则（同时删除本地已安装代码包）。已加载的旧汇编不能再卸载，但不再被调用。</summary>
        public static void ResetToBuiltin()
        {
            EnsureInitialized();
            loaded = false; state = null; requiredDustMethod = null; versionMethod = null; titleMethod = null; summaryMethod = null;
            try { if (File.Exists(StatePath)) File.Delete(StatePath); if (File.Exists(DllPath)) File.Delete(DllPath); } catch (Exception ex) { LastError = ex.Message; }
            LastMessage = "已恢复 AOT 内置规则（第一关 12 枚光屑）";
            Debug.Log("[HotCode] " + LastMessage);
        }
    }
}
