using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace LumenTrail
{
    [Serializable]
    public class CloudAccountPayload
    {
        public string user;
        public int created;
        public long revision;
        public List<SaveEntry> data = new List<SaveEntry>();
    }

    [Serializable]
    public class CloudAuthReply
    {
        public bool ok;
        public string error;
        public string code;
        public string token;
        public CloudAccountPayload account;
    }

    [Serializable]
    public class CloudSyncReply
    {
        public bool ok;
        public string error;
        public string code;
        public long revision;
    }

    [Serializable]
    class CloudAuthRequest
    {
        public string user;
        public string secret;
    }

    [Serializable]
    class CloudSyncRequest
    {
        public string user;
        public string token;
        public long baseRevision;
        public List<SaveEntry> data;
    }

    [Serializable]
    class SupabaseAuthRequest
    {
        public string p_user;
        public string p_secret;
    }

    [Serializable]
    class SupabaseSyncRequest
    {
        public string p_user;
        public string p_token;
        public long p_base_revision;
        public List<SaveEntry> p_data;
    }

    [Serializable]
    class SupabaseLogoutRequest
    {
        public string p_token;
    }

    [Serializable]
    class CloudLogoutRequest
    {
        public string token;
    }

    /// <summary>客户端侧的一次账号操作结果（给 LoginPanel 显示）。</summary>
    public sealed class CloudAuthResult
    {
        public bool ok;
        public string error = "";
        public string message = "";
        public string code = "";
    }

    /// <summary>
    /// 可选共享账号模式：登录界面填写“账号服务器地址”后，注册/登录/进度读写以服务器为权威；
    /// 地址留空时完全沿用原本的本地 JSON 账号，不影响离线单机。
    /// 网络请求用 UniTask + UnityWebRequest，进度变更后由 SaveStore.SaveNow 触发串行自动上传。
    /// </summary>
    public static class CloudAccount
    {
        // v2：旧版自托管测试可能把局域网地址/空字符串存在旧键中；Supabase 版改用新键，保证升级后默认走云端。
        public const string AddressKey = "LumenTrail.AccountServer.v2";
        public const int DefaultPort = 47800;
        // Publishable key is designed to be embedded in clients. Authorization is enforced by the SQL RPCs + RLS.
        public const string SupabaseUrl = "https://ejuxwntekhnrybtxhkti.supabase.co";
        public const string SupabasePublishableKey = "sb_publishable_fNRhd-xf9IFubFTXZvCdjw_UfLgbG8r";
        const string SessionUserKey = "LumenTrail.CloudSession.user";
        const string SessionTokenKey = "LumenTrail.CloudSession.token";
        const string SessionRevisionKey = "LumenTrail.CloudSession.revision";
        const string SessionEndpointKey = "LumenTrail.CloudSession.endpoint";

        sealed class Session
        {
            public string user;
            public string token;
            public long revision;
        }

        sealed class RawReply
        {
            public bool transportOk;
            public string error = "";
            public string text = "";
        }

        static Session session;
        static bool suppressUpload;
        static bool uploadRunning;
        static bool retryScheduled;
        static int saveVersion;
        static int uploadedVersion;

        public static string Address
        {
            get
            {
                // 新存档默认使用已配置的 Supabase；在登录界面把地址清空并提交后，明确回到本机离线模式。
                var saved = SaveStore.GetGlobalString(AddressKey, null);
                return saved == null ? SupabaseUrl : saved;
            }
        }

        public static bool IsServerMode { get { return !string.IsNullOrEmpty(Address); } }
        public static bool IsSupabaseMode { get { return IsSupabaseAddress(Address); } }
        public static bool IsRemoteSessionActive { get { return session != null && SaveStore.CurrentUser == session.user; } }
        /// <summary>
        /// 本机仍有已登录账号，但云令牌缺失/失效或同步被服务器拒绝。
        /// 这不是退出登录：保留本地账号可进入主菜单与离线游玩，只暂停云端上传，重新登录后恢复。
        /// </summary>
        public static bool NeedsReauthentication { get { return IsServerMode && !string.IsNullOrEmpty(SaveStore.CurrentUser) && !IsRemoteSessionActive; } }
        public static string ConnectedUser { get { return session != null ? session.user : ""; } }
        public static long Revision { get { return session != null ? session.revision : 0L; } }
        public static string LastStatus { get; private set; } = "本机离线账号模式";
        public static string LastError { get; private set; } = "";
        public static int UploadCount { get; private set; }
        public static int ConflictCount { get; private set; }
        public static bool IsUploadPending { get { return uploadRunning || retryScheduled || uploadedVersion != saveVersion; } }

        public static string NormalizeAddress(string raw)
        {
            raw = (raw ?? "").Trim();
            if (raw.Length == 0) return "";
            var hasScheme = raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            if (!hasScheme) raw = "http://" + raw;
            var scheme = raw.IndexOf("://", StringComparison.Ordinal);
            var hostStart = scheme + 3;
            var slash = raw.IndexOf('/', hostStart);
            var hostEnd = slash >= 0 ? slash : raw.Length;
            var hostPart = raw.Substring(0, hostEnd);
            var isHttps = raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            // 自托管 TCP HTTP 服务默认 47800；HTTPS/Supabase 使用标准 443，不能擅自追加端口。
            if (!isHttps && hostPart.IndexOf(':', hostStart) < 0) hostPart += ":" + DefaultPort;
            return (hostPart + (slash >= 0 ? raw.Substring(slash) : "")).TrimEnd('/');
        }

        public static bool IsSupabaseAddress(string address)
        {
            return !string.IsNullOrEmpty(address) &&
                   string.Equals(NormalizeAddress(address), SupabaseUrl, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>登录界面提交时保存地址；留空=离线本机模式。返回规范化后的地址。</summary>
        public static string SaveAddress(string raw)
        {
            var normalized = NormalizeAddress(raw);
            if (normalized != Address)
            {
                if (session != null) EndSessionLocally(false);
                SaveStore.SetGlobalString(AddressKey, normalized);
            }
            return normalized;
        }

        static string Validate(string user, string pass, bool registering)
        {
            if (string.IsNullOrWhiteSpace(user)) return "用户名不能为空";
            if (registering)
            {
                if (user.Length < 3) return "用户名至少 3 个字符";
                if (user.Length > 16) return "用户名最多 16 个字符";
                if (user.Contains("|")) return "用户名不能包含 |";
            }
            if (string.IsNullOrEmpty(pass) || pass.Length < 3) return "密码至少 3 位";
            return null;
        }

        static string AuthDigest(string user, string pass)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes("LumenTrailAuth::" + user + "::" + pass));
                var sb = new StringBuilder(bytes.Length * 2);
                foreach (var b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        static async UniTask<RawReply> PostAsync(string path, string json, int timeoutSeconds)
        {
            var address = Address;
            if (string.IsNullOrEmpty(address))
                return new RawReply { error = "未配置账号服务器地址" };
            var supabase = IsSupabaseMode;
            using (var req = new UnityWebRequest(address.TrimEnd('/') + path, "POST"))
            {
                req.timeout = timeoutSeconds;
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                if (supabase)
                {
                    // Supabase Data API: publishable key identifies the project; the SQL functions enforce authorization.
                    req.SetRequestHeader("apikey", SupabasePublishableKey);
                    req.SetRequestHeader("Authorization", "Bearer " + SupabasePublishableKey);
                }
                try
                {
                    using (var cts = new CancellationTokenSource())
                    {
                        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds + 1));
                        await req.SendWebRequest().ToUniTask(cancellationToken: cts.Token);
                    }
                }
                catch (OperationCanceledException)
                {
                    return new RawReply { error = "账号服务器请求超时" };
                }
                catch (Exception ex)
                {
                    return new RawReply { error = "无法连接账号服务器：" + ex.Message };
                }
                if (req.result != UnityWebRequest.Result.Success)
                    return new RawReply { error = "无法连接账号服务器：" + req.error };
                return new RawReply { transportOk = true, text = req.downloadHandler.text };
            }
        }

        static async UniTask<CloudAuthResult> AuthenticateAsync(string endpoint, string user, string pass, List<SaveEntry> seed = null)
        {
            var register = endpoint.EndsWith("register", StringComparison.Ordinal);
            var invalid = Validate(user, pass, register);
            if (invalid != null) return new CloudAuthResult { ok = false, error = invalid };
            if (!IsServerMode) return new CloudAuthResult { ok = false, error = "未填写账号服务器地址" };
            RawReply raw;
            if (IsSupabaseMode)
            {
                var rpc = register ? "lt_register" : "lt_login";
                var rpcBody = JsonUtility.ToJson(new SupabaseAuthRequest { p_user = user, p_secret = AuthDigest(user, pass) });
                raw = await PostAsync("/rest/v1/rpc/" + rpc, rpcBody, 12);
            }
            else
            {
                var body = JsonUtility.ToJson(new CloudAuthRequest { user = user, secret = AuthDigest(user, pass) });
                raw = await PostAsync(endpoint, body, 5);
            }
            if (!raw.transportOk) return new CloudAuthResult { ok = false, error = raw.error };
            CloudAuthReply reply;
            try { reply = JsonUtility.FromJson<CloudAuthReply>(raw.text); }
            catch (Exception ex) { return new CloudAuthResult { ok = false, error = "服务器响应无法解析：" + ex.Message }; }
            if (reply == null || !reply.ok || reply.account == null || string.IsNullOrEmpty(reply.token))
                return new CloudAuthResult { ok = false, code = reply != null && reply.code != null ? reply.code : "",
                    error = reply != null && !string.IsNullOrEmpty(reply.error) ? reply.error : "账号服务器返回失败" };
            // 首次注册共享账号：如果这台电脑本来就有同名同密码的本机离线账号，把它作为初始快照上传，
            // 这样从“本机离线模式”切到共享服务器不会丢掉已有进度；已有服务器数据的账号绝不覆盖。
            var seededLocalProgress = false;
            if (register && seed != null && seed.Count > 0 &&
                (reply.account.data == null || reply.account.data.Count == 0))
            {
                reply.account.data = seed;
                seededLocalProgress = true;
            }
            var imported = ImportServerAccount(reply, pass);
            if (imported.ok && seededLocalProgress)
            {
                imported.message = "注册成功，已将本机原有进度上传到共享服务器";
                NotifyLocalSave();
            }
            return imported;
        }

        public static UniTask<CloudAuthResult> RegisterAsync(string user, string pass)
        {
            // 只有本机已有同名且密码匹配的账号才作为迁移种子；全新电脑/密码不符时 seed=null，仍以服务器为准。
            var local = SaveStore.FindAccount(user);
            var seed = local != null && local.passHash == Account.Hash(pass, user) ? CopyEntries(local.data) : null;
            return AuthenticateAsync("/api/register", user, pass, seed);
        }

        public static UniTask<CloudAuthResult> LoginAsync(string user, string pass)
        {
            return AuthenticateAsync("/api/login", user, pass);
        }

        static CloudAuthResult ImportServerAccount(CloudAuthReply reply, string pass)
        {
            var user = reply.account.user;
            if (string.IsNullOrEmpty(user) || user != reply.account.user)
                return new CloudAuthResult { ok = false, error = "服务器账号数据无效" };
            session = null;
            uploadRunning = false;
            retryScheduled = false;
            suppressUpload = true;
            try
            {
                // 服务端账号是权威源：覆盖本机该账号缓存（其他本机离线账号保留），并写一份本机原子备份。
                // 只有服务器验证登录/注册成功后，才允许把预留管理员用户名写入管理员标志。
                // 离线本机注册同名账号走 Account.Register/CreateAccount，admin 始终为 false。
                SaveStore.ApplyCloudAccount(user, Account.Hash(pass, user), reply.account.created, reply.account.data, true,
                    IsSupabaseMode && AdminAccess.IsAdminUserName(user));
            }
            finally { suppressUpload = false; }
            session = new Session { user = user, token = reply.token, revision = reply.account.revision };
            saveVersion = 0;
            uploadedVersion = 0;
            LastError = "";
            LastStatus = "共享账号已连接：" + user + " · rev " + reply.account.revision + " · " + Address;
            PersistSession();
            Debug.Log("[CloudAccount] " + LastStatus + " data=" + (reply.account.data != null ? reply.account.data.Count : 0));
            return new CloudAuthResult { ok = true, message = "已从共享服务器同步账号" };
        }

        static void EndSessionLocally(bool notifyServer)
        {
            if (session == null) return;
            var old = session;
            session = null;
            ClearSessionPrefs();
            LastStatus = "已退出共享账号";
            if (notifyServer) SendLogout(old).Forget();
        }

        static void PersistSession()
        {
            if (session == null) return;
            var previousSuppress = suppressUpload;
            suppressUpload = true;
            try
            {
                // Tokens are stored only in this device's local save (like a browser session cookie), never in the repo.
                SaveStore.SetGlobalString(SessionUserKey, session.user);
                SaveStore.SetGlobalString(SessionTokenKey, session.token);
                SaveStore.SetGlobalString(SessionRevisionKey, session.revision.ToString());
                SaveStore.SetGlobalString(SessionEndpointKey, Address);
            }
            finally { suppressUpload = previousSuppress; }
        }

        static void ClearSessionPrefs()
        {
            var previousSuppress = suppressUpload;
            suppressUpload = true;
            try
            {
                if (SaveStore.GetGlobalString(SessionTokenKey, "").Length > 0)
                {
                    SaveStore.SetGlobalString(SessionUserKey, "");
                    SaveStore.SetGlobalString(SessionTokenKey, "");
                    SaveStore.SetGlobalString(SessionRevisionKey, "0");
                    SaveStore.SetGlobalString(SessionEndpointKey, "");
                }
            }
            finally { suppressUpload = previousSuppress; }
        }

        /// <summary>
        /// MainMenu.Start 调用：恢复进程重启前的云会话令牌，避免“本机仍记着已登录，但实际没有云会话、上传悄悄停止”。
        /// 令牌缺失/不匹配只降级为“云同步待重新验证”，绝不注销已登录的本地账号：
        /// 旧版曾在这里清空CurrentUser，导致游玩返回主菜单被踢回登录页、甚至云登录成功仍被这层遮罩拦住。
        /// 降级后本机账号、设置和后续单机进度照常保存；重新登录成功后再恢复上传。
        /// </summary>
        public static bool RestoreSessionOnStartup()
        {
            if (session != null && IsRemoteSessionActive) return true;
            if (!IsServerMode) return false;
            var localUser = SaveStore.CurrentUser;
            if (string.IsNullOrEmpty(localUser)) return false;
            var savedUser = SaveStore.GetGlobalString(SessionUserKey, "");
            var savedToken = SaveStore.GetGlobalString(SessionTokenKey, "");
            var savedEndpoint = SaveStore.GetGlobalString(SessionEndpointKey, "");
            if (savedUser == localUser && savedToken.Length > 0 && string.Equals(NormalizeAddress(savedEndpoint), Address, StringComparison.OrdinalIgnoreCase))
            {
                long rev;
                long.TryParse(SaveStore.GetGlobalString(SessionRevisionKey, "1"), out rev);
                session = new Session { user = localUser, token = savedToken, revision = rev > 0 ? rev : 1 };
                uploadRunning = false;
                retryScheduled = false;
                saveVersion = 0;
                uploadedVersion = 0;
                LastStatus = "已恢复云会话：" + localUser + " · rev " + session.revision;
                Debug.Log("[CloudAccount] " + LastStatus);
                return true;
            }
            LastError = "云同步待重新验证";
            LastStatus = "云同步已暂停：本机账号 " + localUser + " 仍可离线使用；请到设置退出登录后重新登录以恢复同步";
            Debug.LogWarning("[CloudAccount] " + LastStatus);
            return false;
        }

        static async UniTaskVoid SendLogout(Session old)
        {
            try
            {
                if (IsSupabaseMode)
                    await PostAsync("/rest/v1/rpc/lt_logout", JsonUtility.ToJson(new SupabaseLogoutRequest { p_token = old.token }), 8);
                else
                    await PostAsync("/api/logout", JsonUtility.ToJson(new CloudLogoutRequest { token = old.token }), 2);
            }
            catch { }
        }

        /// <summary>SaveStore.SaveNow 成功后调用：检测账号切换/退出，合并高频保存并串行上传到共享服务器。</summary>
        public static void NotifyLocalSave()
        {
            if (suppressUpload) return;
            if (session != null && !IsRemoteSessionActive)
            {
                EndSessionLocally(true);
                return;
            }
            if (session == null || !IsRemoteSessionActive) return;
            saveVersion++;
            if (!uploadRunning) UploadLoopAsync(session).Forget();
        }

        static async UniTaskVoid UploadLoopAsync(Session current)
        {
            uploadRunning = true;
            var progressed = false;
            try
            {
                while (session == current && IsRemoteSessionActive && uploadedVersion != saveVersion)
                {
                    var version = saveVersion;
                    var rec = SaveStore.FindAccount(current.user);
                    if (rec == null) break;
                    var copy = CopyEntries(rec.data);
                    RawReply raw;
                    if (IsSupabaseMode)
                    {
                        var rpcBody = JsonUtility.ToJson(new SupabaseSyncRequest
                        {
                            p_user = current.user,
                            p_token = current.token,
                            p_base_revision = current.revision,
                            p_data = copy
                        });
                        raw = await PostAsync("/rest/v1/rpc/lt_sync", rpcBody, 12);
                    }
                    else
                    {
                        var body = JsonUtility.ToJson(new CloudSyncRequest
                        {
                            user = current.user,
                            token = current.token,
                            baseRevision = current.revision,
                            data = copy
                        });
                        raw = await PostAsync("/api/sync", body, 6);
                    }
                    if (session != current) return;
                    if (!raw.transportOk)
                    {
                        LastError = raw.error;
                        LastStatus = "本机已保存，云端待重试";
                        Debug.LogWarning("[CloudAccount] " + raw.error);
                        ScheduleRetry(current);
                        break;
                    }
                    CloudSyncReply reply;
                    try { reply = JsonUtility.FromJson<CloudSyncReply>(raw.text); }
                    catch (Exception ex)
                    {
                        LastError = "同步响应解析失败：" + ex.Message;
                        ScheduleRetry(current);
                        break;
                    }
                    if (reply != null && reply.ok)
                    {
                        current.revision = reply.revision;
                        PersistSession();
                        uploadedVersion = version;
                        UploadCount++;
                        LastError = "";
                        LastStatus = "已同步 · rev " + reply.revision + " · " + DateTime.Now.ToString("HH:mm:ss");
                        progressed = true;
                        Debug.Log("[CloudAccount] 同步成功 " + current.user + " rev=" + reply.revision);
                        continue;
                    }
                    LastError = reply != null && !string.IsNullOrEmpty(reply.error) ? reply.error : "同步失败";
                    LastStatus = "同步失败：" + LastError;
                    Debug.LogWarning("[CloudAccount] " + LastStatus);
                    if (reply != null && reply.code == "conflict")
                    {
                        ConflictCount++;
                        // 停止本会话上传，但绝不注销本机账号。返回主菜单仍使用这个账号；本机未上传进度保留。
                        session = null;
                        ClearSessionPrefs();
                        LastError = "云端存档已在其他设备更新";
                        LastStatus = "云同步已暂停：本机进度已保留 · 云端有新版本 · 重新登录后同步";
                        if (GameManager.Instance != null) GameManager.Instance.Toast("云同步暂停：云端有新进度，本机进度仍保留；可继续离线游玩，重新登录后恢复同步");
                    }
                    else if (reply != null && reply.code == "unauthorized")
                    {
                        session = null;
                        ClearSessionPrefs();
                        LastError = "云端登录凭据已失效";
                        LastStatus = "云同步已暂停：登录凭据失效 · 本机账号与进度仍保留 · 请重新登录";
                        if (GameManager.Instance != null) GameManager.Instance.Toast("云同步暂停：登录凭据已失效，本机进度仍保留；请重新登录以恢复同步");
                    }
                    else ScheduleRetry(current);
                    break;
                }
            }
            finally
            {
                uploadRunning = false;
                if (progressed && session == current && IsRemoteSessionActive && uploadedVersion != saveVersion && !retryScheduled)
                    UploadLoopAsync(current).Forget();
            }
        }

        static void ScheduleRetry(Session current)
        {
            if (retryScheduled) return;
            retryScheduled = true;
            RetryAsync(current).Forget();
        }

        static async UniTaskVoid RetryAsync(Session current)
        {
            await UniTask.Delay(TimeSpan.FromSeconds(3), ignoreTimeScale: true);
            retryScheduled = false;
            if (session == current && IsRemoteSessionActive && uploadedVersion != saveVersion && !uploadRunning)
                UploadLoopAsync(current).Forget();
        }

        public static void ResetTransientForTests()
        {
            session = null;
            suppressUpload = false;
            uploadRunning = false;
            retryScheduled = false;
            saveVersion = uploadedVersion = 0;
            LastError = "";
            LastStatus = "本机离线账号模式";
        }

        static List<SaveEntry> CopyEntries(List<SaveEntry> source)
        {
            var copy = new List<SaveEntry>();
            if (source == null) return copy;
            for (var i = 0; i < source.Count; i++)
            {
                var e = source[i];
                if (e == null || string.IsNullOrEmpty(e.key)) continue;
                copy.Add(new SaveEntry { key = e.key, value = e.value ?? "" });
            }
            return copy;
        }
    }
}
