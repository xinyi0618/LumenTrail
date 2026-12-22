// LumenTrail self-hosted shared account server.
// Build on Windows (.NET Framework 4.x):
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:exe /out:LumenTrailAccountServer.exe /r:System.Web.Extensions.dll AccountServer.cs
// Run: LumenTrailAccountServer.exe [--port 47800] [--data accounts.json]
// This is a teaching/LAN server: HTTP is not encrypted; use it on a trusted LAN.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LumenTrail.AccountServer
{
    public class Entry
    {
        public string key = "";
        public string value = "";
    }

    public class StoredAccount
    {
        public string user = "";
        public string salt = "";
        public string passHash = "";
        public int created;
        public long revision = 1;
        public List<Entry> data = new List<Entry>();
    }

    public class Database
    {
        public int version = 1;
        public List<StoredAccount> accounts = new List<StoredAccount>();
    }

    public static class Program
    {
        const int DefaultPort = 47800;
        const string Version = "1.0.0";
        static readonly object Gate = new object();
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        static readonly Dictionary<string, string> Sessions = new Dictionary<string, string>();
        static Database db;
        static string dataFile;
        static string backupFile;
        static int port = DefaultPort;

        public static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            if (!ParseArgs(args)) return 2;
            try
            {
                LoadDatabase();
                var listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                Console.WriteLine("============================================================");
                Console.WriteLine("  LumenTrail 共享账号/云存档服务器  v" + Version);
                Console.WriteLine("============================================================");
                Console.WriteLine("数据文件: " + dataFile);
                Console.WriteLine("账号数: " + db.accounts.Count + "   监听端口: " + port);
                Console.WriteLine("游戏登录界面「账号服务器」可填:");
                Console.WriteLine("  本机:       127.0.0.1:" + port);
                foreach (var ip in LocalAddresses())
                    Console.WriteLine("  局域网其他电脑: " + ip + ":" + port);
                Console.WriteLine("留空则游戏维持原来的本机离线账号；填写后以此服务器为准。");
                Console.WriteLine("按 Ctrl+C 停止。HTTP 明文仅用于可信局域网/课堂演示。");
                Console.WriteLine("============================================================");
                while (true)
                {
                    var client = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(HandleClient, client);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[FATAL] " + ex.Message);
                return 1;
            }
        }

        static bool ParseArgs(string[] args)
        {
            dataFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "account_server_data.json");
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--help" || args[i] == "-h" || args[i] == "/?")
                {
                    Console.WriteLine("LumenTrailAccountServer [--port 47800] [--data <json file>]");
                    return false;
                }
                if (args[i] == "--port" && i + 1 < args.Length)
                {
                    int p;
                    if (!int.TryParse(args[++i], out p) || p < 1 || p > 65535)
                    {
                        Console.WriteLine("无效端口: " + args[i]);
                        return false;
                    }
                    port = p;
                }
                else if (args[i] == "--data" && i + 1 < args.Length)
                {
                    dataFile = Path.GetFullPath(args[++i]);
                }
            }
            backupFile = dataFile + ".bak";
            return true;
        }

        static IEnumerable<string> LocalAddresses()
        {
            var list = new List<string>();
            try
            {
                var host = Dns.GetHostName();
                var addresses = Dns.GetHostAddresses(host);
                for (var i = 0; i < addresses.Length; i++)
                {
                    if (addresses[i].AddressFamily != AddressFamily.InterNetwork) continue;
                    var s = addresses[i].ToString();
                    if (!list.Contains(s)) list.Add(s);
                }
            }
            catch { }
            if (list.Count == 0) list.Add("本机局域网 IP");
            return list;
        }

        // ---------------- storage ----------------

        static void LoadDatabase()
        {
            db = null;
            if (File.Exists(dataFile))
            {
                try { db = ParseDatabase(File.ReadAllText(dataFile, Encoding.UTF8)); }
                catch (Exception ex)
                {
                    Console.WriteLine("[WARN] 主数据文件读取失败: " + ex.Message);
                    db = null;
                }
            }
            if (db == null && File.Exists(backupFile))
            {
                try
                {
                    db = ParseDatabase(File.ReadAllText(backupFile, Encoding.UTF8));
                    Console.WriteLine("[WARN] 已从备份恢复账号数据: " + backupFile);
                    SaveDatabaseLocked();
                }
                catch (Exception ex) { Console.WriteLine("[WARN] 备份读取失败: " + ex.Message); db = null; }
            }
            if (db == null) db = new Database();
        }

        static Database ParseDatabase(string text)
        {
            var root = Json.DeserializeObject(text) as Dictionary<string, object>;
            if (root == null) throw new InvalidDataException("JSON 根为空");
            var result = new Database();
            result.version = ToInt(root.ContainsKey("version") ? root["version"] : 1, 1);
            var array = root.ContainsKey("accounts") ? root["accounts"] as IList : null;
            if (array != null)
            {
                foreach (var raw in array)
                {
                    var d = raw as Dictionary<string, object>;
                    if (d == null) continue;
                    var account = new StoredAccount();
                    account.user = Str(d, "user");
                    account.salt = Str(d, "salt");
                    account.passHash = Str(d, "passHash");
                    account.created = ToInt(d.ContainsKey("created") ? d["created"] : 0, 0);
                    account.revision = ToLong(d.ContainsKey("revision") ? d["revision"] : 1, 1);
                    if (account.revision < 1) account.revision = 1;
                    if (d.ContainsKey("data"))
                    {
                        var entries = d["data"] as IList;
                        if (entries != null)
                        {
                            foreach (var eo in entries)
                            {
                                var ed = eo as Dictionary<string, object>;
                                if (ed == null) continue;
                                var e = new Entry();
                                e.key = Str(ed, "key");
                                e.value = Str(ed, "value");
                                if (e.key.Length > 0) account.data.Add(e);
                            }
                        }
                    }
                    if (account.user.Length > 0) result.accounts.Add(account);
                }
            }
            return result;
        }

        static Dictionary<string, object> DatabaseToMap(Database value)
        {
            var root = new Dictionary<string, object>();
            root["version"] = value.version;
            var accounts = new List<object>();
            foreach (var a in value.accounts)
            {
                var d = new Dictionary<string, object>();
                d["user"] = a.user;
                d["salt"] = a.salt;
                d["passHash"] = a.passHash;
                d["created"] = a.created;
                d["revision"] = a.revision;
                var entries = new List<object>();
                foreach (var e in a.data)
                {
                    var ed = new Dictionary<string, object>();
                    ed["key"] = e.key;
                    ed["value"] = e.value;
                    entries.Add(ed);
                }
                d["data"] = entries;
                accounts.Add(d);
            }
            root["accounts"] = accounts;
            return root;
        }

        static void SaveDatabaseLocked()
        {
            var dir = Path.GetDirectoryName(dataFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = dataFile + ".tmp";
            File.WriteAllText(tmp, Json.Serialize(DatabaseToMap(db)), new UTF8Encoding(false));
            if (File.Exists(dataFile))
            {
                try { File.Replace(tmp, dataFile, backupFile); }
                catch
                {
                    File.Copy(dataFile, backupFile, true);
                    File.Delete(dataFile);
                    File.Move(tmp, dataFile);
                }
            }
            else File.Move(tmp, dataFile);
        }

        // ---------------- HTTP transport ----------------

        static int FindHeaderEnd(byte[] buffer, int length)
        {
            for (var i = 0; i + 3 < length; i++)
                if (buffer[i] == 13 && buffer[i + 1] == 10 && buffer[i + 2] == 13 && buffer[i + 3] == 10) return i;
            return -1;
        }

        static void HandleClient(object state)
        {
            var client = state as TcpClient;
            if (client == null) return;
            try
            {
                client.ReceiveTimeout = 5000;
                client.SendTimeout = 5000;
                using (var stream = client.GetStream())
                {
                    var buffer = new byte[2 * 1024 * 1024];
                    var length = 0;
                    var headerEnd = -1;
                    while (length < buffer.Length)
                    {
                        var n = stream.Read(buffer, length, buffer.Length - length);
                        if (n <= 0) break;
                        length += n;
                        headerEnd = FindHeaderEnd(buffer, length);
                        if (headerEnd >= 0) break;
                    }
                    if (headerEnd < 0) return;
                    var head = Encoding.ASCII.GetString(buffer, 0, headerEnd);
                    var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    if (lines.Length == 0) return;
                    var first = lines[0].Split(' ');
                    if (first.Length < 2) return;
                    var method = first[0];
                    var path = first[1].Split('?')[0];
                    var contentLength = 0;
                    for (var i = 1; i < lines.Length; i++)
                    {
                        if (lines[i].StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        {
                            int.TryParse(lines[i].Substring(15).Trim(), out contentLength);
                            break;
                        }
                    }
                    if (contentLength < 0 || contentLength > 1024 * 1024) return;
                    while (length < headerEnd + 4 + contentLength)
                    {
                        var n = stream.Read(buffer, length, headerEnd + 4 + contentLength - length);
                        if (n <= 0) break;
                        length += n;
                    }
                    var body = "";
                    var bodyStart = headerEnd + 4;
                    if (contentLength > 0 && length >= bodyStart + contentLength)
                        body = Encoding.UTF8.GetString(buffer, bodyStart, contentLength);
                    var json = Route(method, path, body);
                    var payload = Encoding.UTF8.GetBytes(json);
                    var responseHead = "HTTP/1.1 200 OK\r\nContent-Type: application/json; charset=utf-8\r\n" +
                                       "Content-Length: " + payload.Length + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
                    var headBytes = Encoding.ASCII.GetBytes(responseHead);
                    stream.Write(headBytes, 0, headBytes.Length);
                    stream.Write(payload, 0, payload.Length);
                    stream.Flush();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[WARN] 客户端处理异常: " + ex.Message);
            }
            finally
            {
                try { client.Close(); } catch { }
            }
        }

        // ---------------- API ----------------

        static string Route(string method, string path, string body)
        {
            try
            {
                if (method == "GET" && path == "/health")
                {
                    var health = new Dictionary<string, object>();
                    lock (Gate)
                    {
                        health["ok"] = true;
                        health["service"] = "LumenTrailAccountServer";
                        health["version"] = Version;
                        health["accounts"] = db.accounts.Count;
                    }
                    return Json.Serialize(health);
                }
                if (method != "POST") return Error("不支持的请求", "bad_request");
                var req = Json.DeserializeObject(body) as Dictionary<string, object>;
                if (req == null) return Error("请求 JSON 无效", "bad_request");
                if (path == "/api/register") return HandleRegister(req);
                if (path == "/api/login") return HandleLogin(req);
                if (path == "/api/sync") return HandleSync(req);
                if (path == "/api/logout") return HandleLogout(req);
                return Error("未知接口: " + path, "not_found");
            }
            catch (Exception ex)
            {
                Console.WriteLine("[ERROR] " + ex.Message);
                return Error("服务器内部错误: " + ex.Message, "server_error");
            }
        }

        static string HandleRegister(Dictionary<string, object> req)
        {
            var user = Str(req, "user").Trim();
            var secret = Str(req, "secret");
            if (user.Length < 2 || user.Length > 16) return Error("用户名需为 2-16 个字符", "invalid_user");
            if (user.Contains("|")) return Error("用户名不能包含 |", "invalid_user");
            if (secret.Length < 32) return Error("密码校验值无效", "invalid_pass");
            lock (Gate)
            {
                if (Find(user) != null) return Error("该用户名已在共享服务器存在", "user_exists");
                var account = new StoredAccount();
                account.user = user;
                account.salt = RandomHex(16);
                account.passHash = HashSecret(account.salt, secret);
                account.created = UnixNow();
                account.revision = 1;
                account.data = new List<Entry>();
                db.accounts.Add(account);
                SaveDatabaseLocked();
                var token = NewToken(user);
                Console.WriteLine("[REGISTER] " + user + " 已创建并保存，revision=1，账号总数=" + db.accounts.Count);
                return AuthResponse(account, token, "");
            }
        }

        static string HandleLogin(Dictionary<string, object> req)
        {
            var user = Str(req, "user").Trim();
            var secret = Str(req, "secret");
            lock (Gate)
            {
                var account = Find(user);
                if (account == null || HashSecret(account.salt, secret) != account.passHash)
                    return Error("用户名或密码错误", "invalid_credentials");
                var token = NewToken(user);
                Console.WriteLine("[LOGIN] " + user + " 已登录，revision=" + account.revision + "，数据条数=" + account.data.Count);
                return AuthResponse(account, token, "");
            }
        }

        static string HandleSync(Dictionary<string, object> req)
        {
            var user = Str(req, "user").Trim();
            var token = Str(req, "token");
            var baseRevision = ToLong(req.ContainsKey("baseRevision") ? req["baseRevision"] : 0, 0);
            lock (Gate)
            {
                if (!Authorized(user, token)) return Error("登录凭据无效或服务器已重启，请重新登录", "unauthorized");
                var account = Find(user);
                if (account == null) return Error("账号不存在", "not_found");
                if (baseRevision != account.revision)
                {
                    Console.WriteLine("[CONFLICT] " + user + " 客户端基线=" + baseRevision + "，服务器当前=" + account.revision + "；拒绝覆盖");
                    var conflict = new Dictionary<string, object>();
                    conflict["ok"] = false;
                    conflict["error"] = "云端存档已在其他设备更新，请重新登录同步最新数据";
                    conflict["code"] = "conflict";
                    conflict["revision"] = account.revision;
                    return Json.Serialize(conflict);
                }
                account.data = ParseEntries(req.ContainsKey("data") ? req["data"] : null);
                account.revision++;
                SaveDatabaseLocked();
                Console.WriteLine("[SYNC] " + user + " 原子保存成功，revision=" + account.revision + "，数据条数=" + account.data.Count);
                var ok = new Dictionary<string, object>();
                ok["ok"] = true;
                ok["error"] = "";
                ok["code"] = "";
                ok["revision"] = account.revision;
                return Json.Serialize(ok);
            }
        }

        static string HandleLogout(Dictionary<string, object> req)
        {
            var token = Str(req, "token");
            lock (Gate)
            {
                if (Sessions.ContainsKey(token)) Sessions.Remove(token);
            }
            var ok = new Dictionary<string, object>();
            ok["ok"] = true;
            ok["error"] = "";
            return Json.Serialize(ok);
        }

        static string AuthResponse(StoredAccount account, string token, string error)
        {
            var d = new Dictionary<string, object>();
            d["ok"] = true;
            d["error"] = error;
            d["code"] = "";
            d["token"] = token;
            d["account"] = AccountToMap(account);
            return Json.Serialize(d);
        }

        static Dictionary<string, object> AccountToMap(StoredAccount a)
        {
            var map = new Dictionary<string, object>();
            map["user"] = a.user;
            map["created"] = a.created;
            map["revision"] = a.revision;
            var entries = new List<object>();
            foreach (var e in a.data)
            {
                var ed = new Dictionary<string, object>();
                ed["key"] = e.key;
                ed["value"] = e.value;
                entries.Add(ed);
            }
            map["data"] = entries;
            return map;
        }

        static List<Entry> ParseEntries(object raw)
        {
            var result = new List<Entry>();
            var array = raw as IList;
            if (array == null) return result;
            foreach (var o in array)
            {
                var d = o as Dictionary<string, object>;
                if (d == null) continue;
                var e = new Entry();
                e.key = Str(d, "key");
                e.value = Str(d, "value");
                if (e.key.Length > 0) result.Add(e);
            }
            return result;
        }

        static StoredAccount Find(string user)
        {
            foreach (var a in db.accounts) if (a.user == user) return a;
            return null;
        }

        static bool Authorized(string user, string token)
        {
            string owner;
            return token.Length > 0 && Sessions.TryGetValue(token, out owner) && owner == user;
        }

        static string NewToken(string user)
        {
            var token = RandomHex(32);
            Sessions[token] = user;
            return token;
        }

        static string RandomHex(int bytes)
        {
            var data = new byte[bytes];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(data);
            var sb = new StringBuilder(bytes * 2);
            for (var i = 0; i < data.Length; i++) sb.Append(data[i].ToString("x2", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        static string HashSecret(string salt, string secret)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(salt + "::" + secret + "::LumenTrail"));
                var sb = new StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        static int UnixNow()
        {
            return (int)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
        }

        static string Error(string message, string code)
        {
            var d = new Dictionary<string, object>();
            d["ok"] = false;
            d["error"] = message;
            d["code"] = code;
            return Json.Serialize(d);
        }

        static string Str(Dictionary<string, object> d, string key)
        {
            object v;
            if (!d.TryGetValue(key, out v) || v == null) return "";
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        static int ToInt(object v, int fallback)
        {
            int n;
            return v != null && int.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }

        static long ToLong(object v, long fallback)
        {
            long n;
            return v != null && long.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : fallback;
        }
    }
}
