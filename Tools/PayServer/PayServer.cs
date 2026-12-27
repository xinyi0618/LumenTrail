// LumenTrailPayServer — local sandbox payment/wallet backend for the Moonphase shop.
// Build (.NET Framework 4.x):
//   csc /target:exe /out:LumenTrailPayServer.exe /r:System.Web.Extensions.dll PayServer.cs AlipaySandbox.cs
// Run: LumenTrailPayServer.exe [--config pay_config.json] [--port 47810] [--mode mock|alipay_sandbox]
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace LumenTrail.PayServer
{
    public class WalletData
    {
        public string user = "";
        public int points;
        public List<string> ownedCharacters = new List<string>();
        public int reviveCards;
        public bool companionBunny;
        public bool titleMoon;
        public bool titleStar;
        public bool first6Claimed;
        public int revision = 1;
    }

    public class OrderData
    {
        public string orderId = "";
        public string user = "";
        public string productId = "";
        public string requestId = "";
        public string title = "";
        public int amountFen;
        public int basePoints;
        public int bonusPoints;
        public int totalPoints;
        public string status = "pending";
        public string createdAt = "";
        public string paidAt = "";
        public string tradeNo = "";
        public int pointsAdded;
        public bool firstGift;
    }

    public class BuyReceipt
    {
        public string requestId = "";
        public string user = "";
        public string sku = "";
    }

    public class ConsumeReceipt
    {
        public string requestId = "";
        public string user = "";
    }

    /// <summary>看完一条本地演示广告的领奖回执；每日上限按服务器本地日期和该账号的回执计数，跨登录持久化。</summary>
    public class AdRewardReceipt
    {
        public string requestId = "";
        public string user = "";
        public string day = "";
        public string createdAt = "";
    }

    /// <summary>无尽星轨的全服榜单记录：同一 PayServer 实例的所有玩家共享，按服务端算分保留每人最佳。</summary>
    public class LeaderboardEntry
    {
        public string user = "";
        public int score;
        public int distance;
        public int dust;
        public int lightPoints;
        public string characterId = "";
        public int runs;
        public string updatedAt = "";
    }

    public class PayDatabase
    {
        public int version = 1;
        public List<WalletData> wallets = new List<WalletData>();
        public List<OrderData> orders = new List<OrderData>();
        public List<BuyReceipt> handledBuys = new List<BuyReceipt>();
        public List<ConsumeReceipt> handledConsumes = new List<ConsumeReceipt>();
        public List<AdRewardReceipt> adRewards = new List<AdRewardReceipt>();
        public List<LeaderboardEntry> leaderboard = new List<LeaderboardEntry>();
    }

    public class ProductDef
    {
        public string id = "";
        public int amountFen;
        public int basePoints;
        public int bonusPoints;
        public string title = "";
    }

    public class HttpResponse
    {
        public int status = 200;
        public string type = "application/json; charset=utf-8";
        public string body = "";
    }

    public static class PayServer
    {
        // Health 的 api 是客户端/随包服务兼容性契约：旧版只返回 version=1.0.0、没有 api，
        // 也没有全服榜路由。游戏据此识别占用端口的旧进程并自动在相邻空闲端口启动新版随包服务。
        const string Version = "1.2.0";
        const int ApiLevel = 3;
        const int DailyAdRewardLimit = 3;
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        static readonly object Gate = new object();
        static PayConfig cfg;
        static PayDatabase db;
        static string dataPath;
        static string backupPath;
        static string baseDir;

        static readonly ProductDef[] Products =
        {
            new ProductDef { id="recharge_6", amountFen=600, basePoints=60, bonusPoints=0, title="跃光小径 · 6元月相小袋（首充赠星绒）" },
            new ProductDef { id="recharge_188", amountFen=1880, basePoints=188, bonusPoints=0, title="跃光小径 · 18.8元月相锦囊" },
            new ProductDef { id="recharge_30", amountFen=3000, basePoints=300, bonusPoints=30, title="跃光小径 · 30元月相宝瓶" },
            new ProductDef { id="recharge_68", amountFen=6800, basePoints=680, bonusPoints=80, title="跃光小径 · 68元月相宝匣" }
        };

        static int exitWithPid = -1;

        public static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            baseDir = AppDomain.CurrentDomain.BaseDirectory;
            try
            {
                if (!LoadConfig(args)) return 2;
                LoadData();
                if (cfg.mode == "alipay_sandbox")
                {
                    if (string.IsNullOrEmpty(cfg.appId)) throw new Exception("alipay_sandbox 模式缺少 appId");
                    if (!File.Exists(Resolve(cfg.merchantPrivateKeyFile))) throw new Exception("缺少商户私钥：" + Resolve(cfg.merchantPrivateKeyFile));
                    if (!File.Exists(Resolve(cfg.alipayPublicKeyFile))) throw new Exception("缺少支付宝沙箱公钥：" + Resolve(cfg.alipayPublicKeyFile));
                    // 试签一次，提前发现 PEM/签名算法问题。
                    AlipaySandbox.SignRsa2("LumenTrailPayServer-BootCheck", Resolve(cfg.merchantPrivateKeyFile));
                }
                Console.WriteLine("============================================================");
                Console.WriteLine("  LumenTrailPayServer  v" + Version + "   (" + cfg.mode + ")");
                Console.WriteLine("============================================================");
                Console.WriteLine("监听: http://" + cfg.bind + ":" + cfg.port + "/");
                Console.WriteLine("数据: " + dataPath);
                Console.WriteLine("模式: " + (cfg.mode == "mock"
                    ? "本地模拟沙箱（课堂演示：收银台页点确认付款即可）"
                    : "支付宝沙箱（RSA2 签名，浏览器的收银台为支付宝沙箱网关，付款后服务端主动查询核验）"));
                if (cfg.mode == "alipay_sandbox")
                    Console.WriteLine("请确认沙箱应用 appId=" + cfg.appId + " 的网关回调/买家账号；公网 notify 可用时填 notifyUrl 或反代 publicBaseUrl。");
                else
                    Console.WriteLine("提示：浏览器收银台只用于本地演示；真实支付宝沙箱请切 --mode alipay_sandbox 并填 pay_config.json 密钥。");
                Console.WriteLine("按 Ctrl+C 停止。HTTP 不加密，仅用于课堂/本机可信网络。");
                Console.WriteLine("============================================================");

                var listener = new TcpListener(ParseBind(cfg.bind), cfg.port);
                listener.Start();
                // 游戏通过 LocalPayServerHost 自动拉起本服务时，会传入 --exit-with-pid <游戏进程号>。
                // 游戏正常关闭或崩溃后，本进程也随之退出，不再继续占用 PayServer 文件夹导致覆盖/重新解压失败。
                if (exitWithPid > 0)
                {
                    var watcher = new Thread(delegate()
                    {
                        try { System.Diagnostics.Process.GetProcessById(exitWithPid).WaitForExit(); } catch { }
                        try { Environment.Exit(0); } catch { }
                    });
                    watcher.IsBackground = true;
                    watcher.Start();
                    Console.WriteLine("本服务由游戏自动拉起（游戏 PID " + exitWithPid + "），游戏关闭后自动退出。");
                }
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

        static IPAddress ParseBind(string bind)
        {
            if (string.IsNullOrEmpty(bind) || bind == "0.0.0.0" || bind == "*") return IPAddress.Any;
            if (bind == "localhost") return IPAddress.Loopback;
            IPAddress parsed;
            return IPAddress.TryParse(bind, out parsed) ? parsed : IPAddress.Any;
        }
        static string Resolve(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            return Path.IsPathRooted(path) ? path : Path.Combine(baseDir, path);
        }
        static string Now() { return DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture); }
        static string RandomHex(int bytes)
        {
            var b = new byte[bytes];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(b);
            var sb = new StringBuilder(bytes * 2);
            foreach (var x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }
        static bool LoadConfig(string[] args)
        {
            var path = Path.Combine(baseDir, "pay_config.json");
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--help" || args[i] == "-h" || args[i] == "/?")
                {
                    Console.WriteLine("LumenTrailPayServer [--config pay_config.json] [--port 47810] [--mode mock|alipay_sandbox] [--data pay_data.json]");
                    return false;
                }
                if (args[i] == "--config" && i + 1 < args.Length) path = Resolve(args[++i]);
            }
            if (File.Exists(path))
            {
                cfg = Json.Deserialize<PayConfig>(File.ReadAllText(path, Encoding.UTF8));
            }
            else
            {
                cfg = new PayConfig();
                Console.WriteLine("[WARN] 未找到配置文件，使用默认 mock 配置：" + path);
            }
            if (cfg == null) cfg = new PayConfig();
            for (var i = 0; i < args.Length; i++)
            {
                if (args[i] == "--port" && i + 1 < args.Length) int.TryParse(args[++i], out cfg.port);
                else if (args[i] == "--mode" && i + 1 < args.Length) cfg.mode = args[++i];
                else if (args[i] == "--data" && i + 1 < args.Length) cfg.dataFile = args[++i];
                else if (args[i] == "--bind" && i + 1 < args.Length) cfg.bind = args[++i];
                else if (args[i] == "--public" && i + 1 < args.Length) cfg.publicBaseUrl = args[++i];
                else if (args[i] == "--exit-with-pid" && i + 1 < args.Length) int.TryParse(args[++i], out exitWithPid);
            }
            if (cfg.mode != "mock" && cfg.mode != "alipay_sandbox") { Console.WriteLine("mode 只能是 mock 或 alipay_sandbox"); return false; }
            if (cfg.port <= 0 || cfg.port > 65535) cfg.port = 47810;
            if (string.IsNullOrEmpty(cfg.publicBaseUrl)) cfg.publicBaseUrl = "http://127.0.0.1:" + cfg.port;
            cfg.publicBaseUrl = cfg.publicBaseUrl.TrimEnd('/');
            dataPath = Resolve(string.IsNullOrEmpty(cfg.dataFile) ? "pay_data.json" : cfg.dataFile);
            backupPath = dataPath + ".bak";
            return true;
        }
        static void LoadData()
        {
            try
            {
                if (File.Exists(dataPath))
                    db = Json.Deserialize<PayDatabase>(File.ReadAllText(dataPath, Encoding.UTF8));
            }
            catch (Exception ex) { Console.WriteLine("[WARN] 读取数据失败，将保留坏文件并从空账本启动：" + ex.Message); try { File.Copy(dataPath, dataPath + ".corrupt." + DateTime.Now.Ticks, true); } catch { } }
            if (db == null) db = new PayDatabase();
            if (db.wallets == null) db.wallets = new List<WalletData>();
            if (db.orders == null) db.orders = new List<OrderData>();
            if (db.handledBuys == null) db.handledBuys = new List<BuyReceipt>();
            if (db.handledConsumes == null) db.handledConsumes = new List<ConsumeReceipt>();
            if (db.adRewards == null) db.adRewards = new List<AdRewardReceipt>();
            if (db.leaderboard == null) db.leaderboard = new List<LeaderboardEntry>();
        }
        static void SaveLocked()
        {
            var text = Json.Serialize(db);
            var tmp = dataPath + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(dataPath))
            {
                try { File.Replace(tmp, dataPath, backupPath); } catch { File.Copy(dataPath, backupPath, true); File.Delete(dataPath); File.Move(tmp, dataPath); }
            }
            else File.Move(tmp, dataPath);
        }
        static Dictionary<string, object> Map(object o) { return o as Dictionary<string, object>; }
        static string Str(Dictionary<string, object> d, string key)
        {
            return d != null && d.ContainsKey(key) && d[key] != null ? Convert.ToString(d[key], CultureInfo.InvariantCulture) : "";
        }
        static int ToInt(object v) { try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); } catch { return 0; } }
        static Dictionary<string, object> Error(string msg, string code)
        {
            var m = new Dictionary<string, object>(); m["ok"] = false; m["error"] = msg; m["code"] = code; return m;
        }
        static HttpResponse JsonReply(object o, int status = 200) { return new HttpResponse { status = status, type = "application/json; charset=utf-8", body = Json.Serialize(o) }; }
        static HttpResponse HtmlReply(string html, int status = 200) { return new HttpResponse { status = status, type = "text/html; charset=utf-8", body = html }; }

        static WalletData GetWalletLocked(string user, bool create)
        {
            foreach (var w in db.wallets) if (w.user == user) return w;
            if (!create) return null;
            var n = new WalletData(); n.user = user; db.wallets.Add(n); return n;
        }
        static Dictionary<string, object> WalletMap(WalletData w, string error = "", string code = "")
        {
            var m = new Dictionary<string, object>();
            m["ok"] = string.IsNullOrEmpty(error); m["error"] = error ?? ""; m["code"] = code ?? "";
            m["points"] = w.points; m["ownedCharacters"] = w.ownedCharacters.ToArray();
            m["reviveCards"] = w.reviveCards; m["ownsCompanionBunny"] = w.companionBunny;
            m["ownsTitleMoon"] = w.titleMoon; m["ownsTitleStar"] = w.titleStar;
            m["first6Claimed"] = w.first6Claimed; m["revision"] = w.revision;
            return m;
        }
        static Dictionary<string, object> OrderMap(OrderData o, bool includeWallet, string error = "")
        {
            var m = new Dictionary<string, object>();
            m["ok"] = string.IsNullOrEmpty(error); m["error"] = error ?? ""; m["code"] = "";
            m["orderId"] = o.orderId; m["status"] = o.status; m["productId"] = o.productId;
            m["amountFen"] = o.amountFen; m["points"] = o.basePoints; m["bonus"] = o.bonusPoints; m["totalPoints"] = o.totalPoints;
            m["tradeNo"] = o.tradeNo; m["pointsAdded"] = o.pointsAdded; m["firstGift"] = o.firstGift;
            m["mode"] = cfg.mode;
            if (includeWallet)
            {
                WalletData w;
                lock (Gate) w = GetWalletLocked(o.user, true);
                m["wallet"] = WalletMap(w);
            }
            return m;
        }
        static ProductDef Product(string id)
        {
            foreach (var p in Products) if (p.id == id) return p;
            return null;
        }

        // ---------------- HTTP transport ----------------
        static int HeaderEnd(byte[] b, int len)
        {
            for (var i = 0; i + 3 < len; i++) if (b[i] == 13 && b[i + 1] == 10 && b[i + 2] == 13 && b[i + 3] == 10) return i;
            return -1;
        }
        static void HandleClient(object state)
        {
            var client = state as TcpClient; if (client == null) return;
            try
            {
                client.ReceiveTimeout = 5000; client.SendTimeout = 8000;
                using (var stream = client.GetStream())
                {
                    var buffer = new byte[2 * 1024 * 1024]; var len = 0; var he = -1;
                    while (len < buffer.Length)
                    {
                        var n = stream.Read(buffer, len, buffer.Length - len); if (n <= 0) break; len += n;
                        he = HeaderEnd(buffer, len); if (he >= 0) break;
                    }
                    if (he < 0) { client.Close(); return; }
                    var head = Encoding.ASCII.GetString(buffer, 0, he);
                    var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
                    var first = lines[0].Split(' ');
                    if (first.Length < 2) { client.Close(); return; }
                    var method = first[0].ToUpperInvariant(); var target = first[1];
                    var q = target.IndexOf('?'); var path = q >= 0 ? target.Substring(0, q) : target; var query = q >= 0 ? target.Substring(q + 1) : "";
                    var contentLength = 0; var contentType = "";
                    for (var i = 1; i < lines.Length; i++)
                    {
                        if (lines[i].StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(lines[i].Substring(15).Trim(), out contentLength);
                        else if (lines[i].StartsWith("Content-Type:", StringComparison.OrdinalIgnoreCase)) contentType = lines[i].Substring(13).Trim();
                    }
                    if (contentLength < 0 || contentLength > 1024 * 1024) { client.Close(); return; }
                    while (len < he + 4 + contentLength)
                    {
                        var n = stream.Read(buffer, len, buffer.Length - len); if (n <= 0) break; len += n;
                    }
                    var body = "";
                    if (contentLength > 0 && len >= he + 4 + contentLength) body = Encoding.UTF8.GetString(buffer, he + 4, contentLength);
                    HttpResponse response;
                    try { response = Process(method, path, query, body, contentType); }
                    catch (Exception ex) { response = JsonReply(Error("服务端错误：" + ex.Message, "server_error"), 500); Console.WriteLine("[ERROR] " + path + " : " + ex); }
                    var payload = Encoding.UTF8.GetBytes(response.body ?? "");
                    var reason = response.status == 200 ? "OK" : response.status == 404 ? "Not Found" : response.status == 400 ? "Bad Request" : "Error";
                    var headOut = "HTTP/1.1 " + response.status + " " + reason + "\r\nContent-Type: " + response.type +
                                  "\r\nContent-Length: " + payload.Length + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n";
                    var hb = Encoding.ASCII.GetBytes(headOut);
                    stream.Write(hb, 0, hb.Length); stream.Write(payload, 0, payload.Length); stream.Flush();
                }
            }
            catch (Exception ex) { Console.WriteLine("[WARN] " + ex.Message); }
            finally { try { client.Close(); } catch { } }
        }

        static Dictionary<string, string> ParseUrlEncoded(string s)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(s)) return d;
            foreach (var pair in s.Split('&'))
            {
                if (pair.Length == 0) continue;
                var eq = pair.IndexOf('=');
                var k = eq >= 0 ? pair.Substring(0, eq) : pair;
                var v = eq >= 0 ? pair.Substring(eq + 1) : "";
                d[Uri.UnescapeDataString(k.Replace('+', ' '))] = Uri.UnescapeDataString(v.Replace('+', ' '));
            }
            return d;
        }
        static string QueryValue(string query, string key)
        {
            var d = ParseUrlEncoded(query); return d.ContainsKey(key) ? d[key] : "";
        }
        static Dictionary<string, object> ReadJson(string body)
        {
            if (string.IsNullOrEmpty(body)) return null;
            return Json.DeserializeObject(body) as Dictionary<string, object>;
        }

        // ---------------- route ----------------
        static HttpResponse Process(string method, string path, string query, string body, string contentType)
        {
            if (method == "GET" && path == "/health")
            {
                var m = new Dictionary<string, object>();
                m["ok"] = true; m["service"] = "LumenTrailPayServer"; m["version"] = Version; m["api"] = ApiLevel;
                m["capabilities"] = new string[] { "wallet", "shop", "orders", "revive", "leaderboard_v1", "ad_reward_v1" };
                m["mode"] = cfg.mode; m["sandbox"] = true;
                return JsonReply(m);
            }
            if (method == "GET" && path == "/mock/pay" && cfg.mode == "mock") return MockPayPage(QueryValue(query, "order"));
            if (method == "POST" && path == "/mock/pay/confirm" && cfg.mode == "mock") return MockPayConfirm(body);
            if (method == "POST" && path == "/api/alipay/notify") return AlipayNotify(body);
            if (method == "GET" && path == "/pay/return") return PayReturn(QueryValue(query, "out_trade_no"));
            if (method != "POST") return JsonReply(Error("不支持的请求", "bad_request"), 400);
            var req = ReadJson(body);
            if (req == null) return JsonReply(Error("请求 JSON 无效", "bad_request"), 400);
            if (path == "/api/wallet") return HandleWallet(req);
            if (path == "/api/shop/buy") return HandleBuy(req);
            if (path == "/api/revive/consume") return HandleReviveConsume(req);
            if (path == "/api/orders/create") return HandleCreateOrder(req);
            if (path == "/api/orders/query") return HandleQueryOrder(req);
            if (path == "/api/mock/pay") return HandleMockPay(req);
            if (path == "/api/ads/status") return HandleAdRewardStatus(req);
            if (path == "/api/ads/revive-reward") return HandleAdReviveReward(req);
            if (path == "/api/endless/top" || path == "/api/leaderboard/top") return HandleLeaderboardTop(req);
            if (path == "/api/endless/submit" || path == "/api/leaderboard/submit") return HandleLeaderboardSubmit(req);
            return JsonReply(Error("未知接口: " + path, "not_found"), 404);
        }

        static string SafeUser(string raw)
        {
            var u = (raw ?? "").Trim();
            if (u.Length < 2 || u.Length > 32) return "";
            if (u.IndexOf('|') >= 0 || u.IndexOf('\n') >= 0 || u.IndexOf('\r') >= 0) return "";
            return u;
        }

        // ---------------- 无尽星轨 · 全服排行榜（与钱包同库持久化） ----------------
        static string SafeCharacterId(string raw)
        {
            var v = (raw ?? "").Trim();
            if (v.Length > 24) v = v.Substring(0, 24);
            var sb = new StringBuilder();
            foreach (var ch in v) if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-') sb.Append(ch);
            return sb.ToString();
        }

        static void SortLeaderboardLocked()
        {
            if (db.leaderboard == null) db.leaderboard = new List<LeaderboardEntry>();
            db.leaderboard.Sort(delegate(LeaderboardEntry a, LeaderboardEntry b)
            {
                var c = b.score.CompareTo(a.score);
                if (c != 0) return c;
                c = b.distance.CompareTo(a.distance);
                if (c != 0) return c;
                c = b.dust.CompareTo(a.dust);
                if (c != 0) return c;
                c = b.lightPoints.CompareTo(a.lightPoints);
                if (c != 0) return c;
                c = string.CompareOrdinal(a.updatedAt ?? "", b.updatedAt ?? "");
                if (c != 0) return c;
                return string.CompareOrdinal(a.user ?? "", b.user ?? "");
            });
        }

        static int LeaderboardRankLocked(string user)
        {
            for (var i = 0; i < db.leaderboard.Count; i++) if (db.leaderboard[i].user == user) return i + 1;
            return 0;
        }

        static Dictionary<string, object> LeaderboardRow(LeaderboardEntry e, int rank)
        {
            var m = new Dictionary<string, object>();
            m["rank"] = rank; m["user"] = e.user; m["score"] = e.score; m["distance"] = e.distance;
            m["dust"] = e.dust; m["lightPoints"] = e.lightPoints; m["characterId"] = e.characterId ?? "";
            m["runs"] = e.runs; m["updatedAt"] = e.updatedAt ?? "";
            return m;
        }

        static HttpResponse HandleLeaderboardTop(Dictionary<string, object> req)
        {
            var limit = ToInt(req.ContainsKey("limit") ? req["limit"] : 50);
            if (limit < 1) limit = 20;
            if (limit > 100) limit = 100;
            var me = SafeUser(Str(req, "user"));
            var rows = new List<object>();
            int total, myRank = 0; Dictionary<string, object> mine = null;
            lock (Gate)
            {
                SortLeaderboardLocked();
                total = db.leaderboard.Count;
                var n = Math.Min(limit, total);
                for (var i = 0; i < n; i++) rows.Add(LeaderboardRow(db.leaderboard[i], i + 1));
                if (me.Length > 0)
                {
                    myRank = LeaderboardRankLocked(me);
                    if (myRank > 0) mine = LeaderboardRow(db.leaderboard[myRank - 1], myRank);
                }
            }
            var m = new Dictionary<string, object>();
            m["ok"] = true; m["error"] = ""; m["code"] = ""; m["total"] = total;
            m["entries"] = rows.ToArray(); m["myRank"] = myRank; m["mine"] = mine;
            m["serverTime"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            return JsonReply(m);
        }

        static HttpResponse HandleLeaderboardSubmit(Dictionary<string, object> req)
        {
            var user = SafeUser(Str(req, "user"));
            if (user.Length == 0) return JsonReply(Error("用户名无效（2~32字符，且不含竖线/换行）", "invalid_user"), 400);
            var distance = ToInt(req.ContainsKey("distance") ? req["distance"] : 0);
            var dust = ToInt(req.ContainsKey("dust") ? req["dust"] : 0);
            var lightPoints = ToInt(req.ContainsKey("lightPoints") ? req["lightPoints"] : 0);
            if (distance < 0 || dust < 0 || lightPoints < 0) return JsonReply(Error("距离/收集数量不能为负", "invalid_score"), 400);
            if (distance > 50000000) return JsonReply(Error("距离超出合理范围", "invalid_score"), 400);
            if (dust > 1000000 || lightPoints > 1000000) return JsonReply(Error("收集数量超出合理范围", "invalid_score"), 400);
            // 不信任客户端上传的 score：只认同由服务端按 距离+光屑×10+光点×50 算出的积分。
            var canonical = (long)distance + (long)dust * 10L + (long)lightPoints * 50L;
            if (canonical > int.MaxValue) return JsonReply(Error("积分超出范围", "invalid_score"), 400);
            var cid = SafeCharacterId(Str(req, "characterId"));
            var now = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            int rank, total; bool improved = false; LeaderboardEntry stored = null;
            lock (Gate)
            {
                stored = null;
                for (var i = 0; i < db.leaderboard.Count; i++) if (db.leaderboard[i].user == user) { stored = db.leaderboard[i]; break; }
                if (stored == null)
                {
                    stored = new LeaderboardEntry(); stored.user = user; stored.runs = 0; db.leaderboard.Add(stored);
                }
                stored.runs++;
                if (canonical > stored.score)
                {
                    stored.score = (int)canonical; stored.distance = distance; stored.dust = dust;
                    stored.lightPoints = lightPoints; stored.characterId = cid; stored.updatedAt = now;
                    improved = true;
                }
                else if (string.IsNullOrEmpty(stored.updatedAt))
                {
                    stored.updatedAt = now;
                }
                SortLeaderboardLocked();
                rank = LeaderboardRankLocked(user); total = db.leaderboard.Count;
                SaveLocked();
            }
            Console.WriteLine("[ENDLESS] " + user + " score=" + canonical + " (d=" + distance + ",dust=" + dust + ",light=" + lightPoints + ") improved=" + improved + " rank=" + rank + "/" + total);
            var m = new Dictionary<string, object>();
            m["ok"] = true; m["error"] = ""; m["code"] = ""; m["improved"] = improved; m["rank"] = rank; m["total"] = total;
            m["score"] = stored.score; m["entry"] = LeaderboardRow(stored, rank); m["serverTime"] = now;
            return JsonReply(m);
        }

        static HttpResponse HandleWallet(Dictionary<string, object> req)
        {
            var user = SafeUser(Str(req, "user"));
            if (user.Length == 0) return JsonReply(Error("用户名无效", "invalid_user"), 400);
            lock (Gate)
            {
                WalletData existed = GetWalletLocked(user, false);
                if (existed == null) { existed = GetWalletLocked(user, true); SaveLocked(); }
                return JsonReply(WalletMap(existed));
            }
        }

        static HttpResponse HandleBuy(Dictionary<string, object> req)
        {
            var user = SafeUser(Str(req, "user")); var sku = Str(req, "sku"); var rid = Str(req, "requestId");
            if (user.Length == 0) return JsonReply(Error("用户名无效", "invalid_user"), 400);
            if (rid.Length < 6) rid = "auto-" + Guid.NewGuid().ToString("N");
            lock (Gate)
            {
                foreach (var done in db.handledBuys)
                    if (done.requestId == rid)
                    {
                        if (done.user != user || done.sku != sku) return JsonReply(Error("requestId 已用于其它订单", "idempotency_conflict"), 409);
                        var ww = GetWalletLocked(user, true);
                        var rr = new Dictionary<string, object>(); rr["ok"] = true; rr["error"] = ""; rr["code"] = ""; rr["sku"] = sku; rr["status"] = "ok"; rr["wallet"] = WalletMap(ww);
                        return JsonReply(rr);
                    }
                var w = GetWalletLocked(user, true);
                var price = 0; var code = ""; var msg = "";
                switch (sku)
                {
                    case "char_luxi": price = 188; if (w.ownedCharacters.Contains("luxi")) { code = "already_owned"; msg = "已拥有露汐「潮音歌姬」"; } break;
                    case "char_feiye": price = 188; if (w.ownedCharacters.Contains("feiye")) { code = "already_owned"; msg = "已拥有夜祈「星愿偶师」"; } break;
                    case "char_shuangfei": price = 188; if (w.ownedCharacters.Contains("shuangfei")) { code = "already_owned"; msg = "已拥有霜绯「雪巫剑姬」"; } break;
                    case "revive_10": price = 60; if (w.reviveCards > 980) { code = "inventory_cap"; msg = "复活卡持有已达上限"; } break;
                    case "companion_bunny": price = 48; if (w.companionBunny) { code = "already_owned"; msg = "已拥有星屑旅伴·绒月兔"; } break;
                    case "title_moon": price = 28; if (w.titleMoon) { code = "already_owned"; msg = "已拥有称号·绒月旅人"; } break;
                    case "title_star": price = 38; if (w.titleStar) { code = "already_owned"; msg = "已拥有称号·星灯收藏家"; } break;
                    default: code = "unknown_sku"; msg = "没有这个商品"; break;
                }
                if (code.Length == 0 && w.points < price) { code = "insufficient_points"; msg = "月相不足，还差 " + (price - w.points) + " 月相"; }
                if (code.Length > 0) return JsonReply(Error(msg, code), 200);

                w.points -= price;
                if (sku == "char_luxi") w.ownedCharacters.Add("luxi");
                else if (sku == "char_feiye") w.ownedCharacters.Add("feiye");
                else if (sku == "char_shuangfei") w.ownedCharacters.Add("shuangfei");
                else if (sku == "revive_10") w.reviveCards += 10;
                else if (sku == "companion_bunny") w.companionBunny = true;
                else if (sku == "title_moon") w.titleMoon = true;
                else if (sku == "title_star") w.titleStar = true;
                w.revision++;
                db.handledBuys.Add(new BuyReceipt { requestId = rid, user = user, sku = sku });
                SaveLocked();
                Console.WriteLine("[BUY] " + user + " 购买 " + sku + " 花 " + price + " 月相，余额 " + w.points);
                var r = new Dictionary<string, object>(); r["ok"] = true; r["error"] = ""; r["code"] = ""; r["sku"] = sku; r["status"] = "ok"; r["wallet"] = WalletMap(w);
                return JsonReply(r);
            }
        }

        /// <summary>
        /// 玩家在关卡里确认使用一张复活卡：服务端账本原子扣 1 张，不再是只改客户端本地显示。
        /// requestId 幂等：同一请求重试只返回当前钱包、不重复扣卡；不同用户复用同一个 id 拒绝。
        /// </summary>
        static HttpResponse HandleReviveConsume(Dictionary<string, object> req)
        {
            var user = SafeUser(Str(req, "user")); var rid = Str(req, "requestId");
            if (user.Length == 0) return JsonReply(Error("用户名无效", "invalid_user"), 400);
            if (rid.Length < 6 || rid.Length > 80) return JsonReply(Error("缺少有效的复活卡使用请求编号", "bad_request"), 400);
            lock (Gate)
            {
                foreach (var done in db.handledConsumes)
                    if (done.requestId == rid)
                    {
                        if (done.user != user) return JsonReply(Error("requestId 已用于其它用户", "idempotency_conflict"), 409);
                        var ww = GetWalletLocked(user, true);
                        var rr = new Dictionary<string, object>();
                        rr["ok"] = true; rr["error"] = ""; rr["code"] = ""; rr["status"] = "ok"; rr["wallet"] = WalletMap(ww);
                        return JsonReply(rr);
                    }
                var w = GetWalletLocked(user, true);
                if (w.reviveCards <= 0)
                {
                    var no = Error("复活卡已用完", "no_revive_cards");
                    no["wallet"] = WalletMap(w);
                    return JsonReply(no, 200);
                }
                w.reviveCards--;
                w.revision++;
                db.handledConsumes.Add(new ConsumeReceipt { requestId = rid, user = user });
                SaveLocked();
                Console.WriteLine("[USE] " + user + " 使用复活卡 1 张，剩余 " + w.reviveCards + " 张");
                var r = new Dictionary<string, object>();
                r["ok"] = true; r["error"] = ""; r["code"] = ""; r["status"] = "ok"; r["wallet"] = WalletMap(w);
                return JsonReply(r);
            }
        }

        static int AdRewardCountOnDayLocked(string user, string day)
        {
            var n = 0;
            for (var i = 0; i < db.adRewards.Count; i++)
                if (db.adRewards[i].user == user && db.adRewards[i].day == day) n++;
            return n;
        }

        static Dictionary<string, object> AdRewardFields(WalletData w, int claimed, bool rewarded, bool repeated, bool ok, string error, string code)
        {
            var m = new Dictionary<string, object>();
            m["ok"] = ok; m["error"] = error ?? ""; m["code"] = code ?? ""; m["status"] = ok ? "ok" : "rejected";
            m["rewarded"] = rewarded; m["rewardCards"] = rewarded ? 1 : 0; m["repeated"] = repeated;
            m["claimedToday"] = claimed; m["dailyLimit"] = DailyAdRewardLimit; m["remainingToday"] = Math.Max(0, DailyAdRewardLimit - claimed);
            if (w != null) m["wallet"] = WalletMap(w);
            return m;
        }

        /// <summary>只读查询：用于在播放前告知剩余名额；日期以PayServer所在机器的本地自然日为准。</summary>
        static HttpResponse HandleAdRewardStatus(Dictionary<string, object> req)
        {
            var user = SafeUser(Str(req, "user"));
            if (user.Length == 0) return JsonReply(Error("用户名无效", "invalid_user"), 400);
            lock (Gate)
            {
                var day = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                var claimed = AdRewardCountOnDayLocked(user, day);
                var w = GetWalletLocked(user, false);
                return JsonReply(AdRewardFields(w, claimed, false, false, true, "", ""));
            }
        }

        /// <summary>
        /// 客户端在视频真实播放到末尾后才调用。每条请求只能发一次卡（requestId幂等），每账号每天最多3张；
        /// 上限由服务端账本持久执行，重新登录/换设备/重启服务都不能绕过。
        /// </summary>
        static HttpResponse HandleAdReviveReward(Dictionary<string, object> req)
        {
            var user = SafeUser(Str(req, "user")); var rid = Str(req, "requestId");
            if (user.Length == 0) return JsonReply(Error("用户名无效", "invalid_user"), 400);
            if (rid.Length < 6 || rid.Length > 80) return JsonReply(Error("缺少有效的广告领奖请求编号", "bad_request"), 400);
            lock (Gate)
            {
                var today = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                foreach (var done in db.adRewards)
                    if (done.requestId == rid)
                    {
                        if (done.user != user) return JsonReply(Error("requestId 已用于其它用户", "idempotency_conflict"), 409);
                        var ww = GetWalletLocked(user, true);
                        var claimedRepeat = AdRewardCountOnDayLocked(user, today);
                        return JsonReply(AdRewardFields(ww, claimedRepeat, true, true, true, "", ""));
                    }
                var w = GetWalletLocked(user, true);
                var claimed = AdRewardCountOnDayLocked(user, today);
                if (claimed >= DailyAdRewardLimit)
                    return JsonReply(AdRewardFields(w, claimed, false, false, false, "今日广告奖励已领满3张，明天再来", "daily_limit"));
                if (w.reviveCards >= 999)
                    return JsonReply(AdRewardFields(w, claimed, false, false, false, "复活卡持有已达上限", "inventory_cap"));
                w.reviveCards++;
                w.revision++;
                db.adRewards.Add(new AdRewardReceipt { requestId = rid, user = user, day = today, createdAt = Now() });
                claimed++;
                SaveLocked();
                Console.WriteLine("[AD] " + user + " 完整观看广告，复活卡 +1，今日 " + claimed + "/" + DailyAdRewardLimit + "，持有 " + w.reviveCards);
                return JsonReply(AdRewardFields(w, claimed, true, false, true, "", ""));
            }
        }

        static string NewOrderIdLocked()
        {
            for (var i = 0; i < 8; i++)
            {
                var id = "LT" + DateTime.UtcNow.ToString("yyMMddHHmmss", CultureInfo.InvariantCulture) + RandomHex(4);
                var exists = false; foreach (var o in db.orders) if (o.orderId == id) { exists = true; break; }
                if (!exists) return id;
            }
            return "LT" + Guid.NewGuid().ToString("N").Substring(0, 22);
        }
        static OrderData FindOrderLocked(string orderId)
        {
            foreach (var o in db.orders) if (o.orderId == orderId) return o;
            return null;
        }
        static string PayUrlFor(OrderData o)
        {
            if (cfg.mode == "mock") return cfg.publicBaseUrl + "/mock/pay?order=" + Uri.EscapeDataString(o.orderId);
            return AlipaySandbox.PagePayUrl(cfg, o.orderId, o.amountFen, o.title);
        }
        static HttpResponse HandleCreateOrder(Dictionary<string, object> req)
        {
            var user = SafeUser(Str(req, "user")); var pid = Str(req, "productId"); var rid = Str(req, "requestId");
            if (user.Length == 0) return JsonReply(Error("用户名无效", "invalid_user"), 400);
            var p = Product(pid); if (p == null) return JsonReply(Error("未知充值档位", "unknown_product"), 400);
            if (rid.Length < 6) rid = "auto-" + Guid.NewGuid().ToString("N");
            lock (Gate)
            {
                foreach (var old in db.orders)
                    if (old.requestId == rid)
                    {
                        if (old.user != user || old.productId != pid) return JsonReply(Error("requestId 已用于其它订单", "idempotency_conflict"), 200);
                        var mp = OrderMap(old, false); mp["payUrl"] = PayUrlFor(old); return JsonReply(mp);
                    }
                var o = new OrderData();
                o.orderId = NewOrderIdLocked(); o.user = user; o.productId = p.id; o.requestId = rid; o.title = p.title;
                o.amountFen = p.amountFen; o.basePoints = p.basePoints; o.bonusPoints = p.bonusPoints; o.totalPoints = p.basePoints + p.bonusPoints;
                o.createdAt = Now(); o.status = "pending";
                string payUrl;
                try { payUrl = PayUrlFor(o); }
                catch (Exception ex) { return JsonReply(Error("生成支付宝沙箱支付链接失败：" + ex.Message, "alipay_sign_error"), 200); }
                db.orders.Add(o); SaveLocked();
                Console.WriteLine("[ORDER] " + user + " 创建 " + p.id + " ¥" + (p.amountFen / 100m).ToString("0.00") + " → " + o.totalPoints + " 月相  " + o.orderId + " (" + cfg.mode + ")");
                var m = OrderMap(o, false); m["payUrl"] = payUrl; return JsonReply(m);
            }
        }
        static bool MarkPaidLocked(OrderData o, string tradeNo)
        {
            if (o.status == "paid") return true;
            if (o.status != "pending") return false;
            o.status = "paid"; o.paidAt = Now(); o.tradeNo = tradeNo ?? "";
            o.pointsAdded = o.totalPoints;
            var w = GetWalletLocked(o.user, true);
            w.points += o.totalPoints;
            if (o.productId == "recharge_6" && !w.first6Claimed)
            {
                w.first6Claimed = true; o.firstGift = true;
                if (!w.ownedCharacters.Contains("xingrong")) w.ownedCharacters.Add("xingrong");
            }
            w.revision++;
            SaveLocked();
            Console.WriteLine("[PAID] " + o.orderId + " " + o.user + " +" + o.totalPoints + " 月相" + (o.firstGift ? " + 首充角色星绒" : "") + " trade=" + o.tradeNo);
            return true;
        }
        static HttpResponse HandleQueryOrder(Dictionary<string, object> req)
        {
            var user = SafeUser(Str(req, "user")); var oid = Str(req, "orderId");
            if (user.Length == 0 || oid.Length == 0) return JsonReply(Error("缺少订单参数", "bad_request"), 400);
            OrderData snapshot = null; bool queryNeeded = false;
            lock (Gate)
            {
                var o = FindOrderLocked(oid);
                if (o == null || o.user != user) return JsonReply(Error("订单不存在", "not_found"), 404);
                if (o.status == "pending" && cfg.mode == "alipay_sandbox") { queryNeeded = true; snapshot = new OrderData { orderId = o.orderId, amountFen = o.amountFen, user = o.user }; }
                else return JsonReply(OrderMap(o, true));
            }
            if (queryNeeded)
            {
                var q = AlipaySandbox.QueryTrade(cfg, snapshot.orderId);
                lock (Gate)
                {
                    var o = FindOrderLocked(oid);
                    if (o == null) return JsonReply(Error("订单不存在", "not_found"), 404);
                    if (q.transportOk && q.tradePaid && string.Equals(q.totalAmount, (o.amountFen / 100m).ToString("0.00", CultureInfo.InvariantCulture), StringComparison.Ordinal))
                    {
                        MarkPaidLocked(o, q.tradeNo);
                        return JsonReply(OrderMap(o, true));
                    }
                    var m = OrderMap(o, true);
                    if (!string.IsNullOrEmpty(q.error)) m["queryError"] = q.error;
                    return JsonReply(m);
                }
            }
            lock (Gate)
            {
                var o = FindOrderLocked(oid);
                return o != null ? JsonReply(OrderMap(o, true)) : JsonReply(Error("订单不存在", "not_found"), 404);
            }
        }
        static HttpResponse HandleMockPay(Dictionary<string, object> req)
        {
            if (cfg.mode != "mock") return JsonReply(Error("当前是支付宝沙箱模式，不能使用课堂模拟确认", "mock_disabled"), 400);
            var oid = Str(req, "orderId"); if (oid.Length == 0) return JsonReply(Error("缺少 orderId", "bad_request"), 400);
            lock (Gate)
            {
                var o = FindOrderLocked(oid); if (o == null) return JsonReply(Error("订单不存在", "not_found"), 404);
                MarkPaidLocked(o, "MOCK-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
                return JsonReply(OrderMap(o, true));
            }
        }
        static HttpResponse MockPayPage(string oid)
        {
            if (cfg.mode != "mock") return JsonReply(Error("仅 mock 模式可打开模拟收银台", "mock_disabled"), 400);
            OrderData snap = null;
            lock (Gate) { var o = FindOrderLocked(oid); if (o != null) snap = new OrderData { orderId = o.orderId, productId = o.productId, title = o.title, amountFen = o.amountFen, totalPoints = o.totalPoints, status = o.status }; }
            if (snap == null) return HtmlReply(Page("模拟沙箱收银台", "<h1>订单不存在</h1><p>请返回游戏重新创建。</p>"), 404);
            if (snap.status == "paid") return HtmlReply(Page("模拟沙箱 · 已付款", "<h1>✓ 已付款</h1><p>月相已经到账，请返回游戏。</p>"));
            var html = "<div class='cashier'><div class='badge'>LumenTrail · LOCAL SANDBOX CASHIER</div>" +
                       "<h1>☾ 月相充值 · 模拟支付宝沙箱</h1>" +
                       "<div class='amount'>¥" + (snap.amountFen / 100m).ToString("0.00", CultureInfo.InvariantCulture) + "</div>" +
                       "<p class='product'>" + Html(snap.title) + "</p>" +
                       "<p class='meta'>订单号：" + Html(snap.orderId) + "<br>到账：☾ " + snap.totalPoints + " 月相</p>" +
                       "<form method='POST' action='/mock/pay/confirm'><input type='hidden' name='order' value='" + Html(snap.orderId) + "'/>" +
                       "<button type='submit'>模拟沙箱 · 确认已付款</button></form>" +
                       "<p class='note'>这是课堂/本机模拟收银台，不是支付宝官方页面，不会输入支付宝账号或密码。<br>要测试真实支付宝沙箱，请把 pay_config.json 的 mode 改为 alipay_sandbox 并填入沙箱 AppID/密钥。</p></div>";
            return HtmlReply(Page("模拟沙箱收银台", html));
        }
        static HttpResponse MockPayConfirm(string body)
        {
            if (cfg.mode != "mock") return HtmlReply(Page("模拟沙箱", "<h1>当前已切换为真实支付宝沙箱模式</h1>"), 400);
            var form = ParseUrlEncoded(body); var oid = form.ContainsKey("order") ? form["order"] : "";
            lock (Gate)
            {
                var o = FindOrderLocked(oid); if (o == null) return HtmlReply(Page("模拟沙箱", "<h1>订单不存在</h1>"), 404);
                MarkPaidLocked(o, "MOCK-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
                return HtmlReply(Page("模拟沙箱 · 支付成功", "<div class='cashier'><div class='badge'>LUMEN TRAIL · SANDBOX</div><h1>✓ 模拟付款成功</h1><p class='product'>" + Html(o.title) + "</p><p class='meta'>已到账：☾ " + o.totalPoints + " 月相</p><p class='note'>请返回游戏查看余额；游戏轮询到账后会自动打开新到账的月相与角色。</p></div>"));
            }
        }
        static HttpResponse PayReturn(string oid)
        {
            OrderData snap = null;
            lock (Gate) { var o = FindOrderLocked(oid); if (o != null) snap = new OrderData { orderId = o.orderId, status = o.status, title = o.title, totalPoints = o.totalPoints }; }
            if (snap == null) return HtmlReply(Page("支付返回", "<h1>请返回游戏</h1><p>没有找到该订单。请回到游戏重新查询。</p>"));
            if (cfg.mode == "alipay_sandbox" && snap.status == "pending")
            {
                var q = AlipaySandbox.QueryTrade(cfg, snap.orderId);
                lock (Gate)
                {
                    var o = FindOrderLocked(snap.orderId);
                    if (o != null && q.transportOk && q.tradePaid && string.Equals(q.totalAmount, (o.amountFen / 100m).ToString("0.00", CultureInfo.InvariantCulture), StringComparison.Ordinal))
                        MarkPaidLocked(o, q.tradeNo);
                }
            }
            lock (Gate) { var o = FindOrderLocked(oid); if (o != null) snap.status = o.status; }
            var paid = snap.status == "paid";
            return HtmlReply(Page("支付宝沙箱 · 支付返回", "<div class='cashier'><div class='badge'>ALIPAY SANDBOX RETURN</div><h1>" + (paid ? "✓ 支付成功" : "支付结果核验中") + "</h1><p class='meta'>订单号：" + Html(snap.orderId) + "<br>当前状态：" + Html(snap.status) + "</p><p class='note'>请关闭此页并返回 LumenTrail；游戏会主动向服务端核验付款结果，到账以服务器核验为准。</p></div>"));
        }
        static HttpResponse AlipayNotify(string body)
        {
            if (cfg.mode != "alipay_sandbox") return new HttpResponse { type = "text/plain; charset=utf-8", body = "failure" };
            var form = ParseUrlEncoded(body);
            string err;
            if (!AlipaySandbox.VerifyNotify(cfg, form, out err)) { Console.WriteLine("[NOTIFY-REJECT] " + err); return new HttpResponse { type = "text/plain; charset=utf-8", body = "failure" }; }
            var oid = form.ContainsKey("out_trade_no") ? form["out_trade_no"] : "";
            var ts = form.ContainsKey("trade_status") ? form["trade_status"] : "";
            var total = form.ContainsKey("total_amount") ? form["total_amount"] : "";
            var tradeNo = form.ContainsKey("trade_no") ? form["trade_no"] : "";
            lock (Gate)
            {
                var o = FindOrderLocked(oid);
                if (o == null) return new HttpResponse { type = "text/plain; charset=utf-8", body = "failure" };
                if ((ts == "TRADE_SUCCESS" || ts == "TRADE_FINISHED") && string.Equals(total, (o.amountFen / 100m).ToString("0.00", CultureInfo.InvariantCulture), StringComparison.Ordinal))
                    MarkPaidLocked(o, tradeNo);
            }
            return new HttpResponse { type = "text/plain; charset=utf-8", body = "success" };
        }

        static string Html(string s) { return WebUtility.HtmlEncode(s ?? ""); }
        static string Page(string title, string content)
        {
            return "<!doctype html><html><head><meta charset='utf-8'/><title>" + Html(title) + "</title><style>" +
                   "body{margin:0;background:#0a0b18;color:#f5f2ff;font-family:'Microsoft YaHei',sans-serif;display:flex;justify-content:center;align-items:center;min-height:100vh;background-image:radial-gradient(circle at 30% 20%,#3d3272 0%,transparent 45%),radial-gradient(circle at 70% 80%,#704162 0%,transparent 45%);}" +
                   ".cashier{width:520px;max-width:88vw;background:rgba(20,20,42,.94);border:1px solid #d6a9ff66;border-radius:26px;padding:38px 44px;box-shadow:0 20px 70px #0009;}" +
                   ".badge{font-size:12px;letter-spacing:2px;color:#bfa7ff;margin-bottom:18px}h1{font-size:30px;color:#ffe2ad;margin:0 0 16px}" +
                   ".amount{font-size:56px;font-weight:bold;color:#fff2cd;margin:12px 0}.product{font-size:18px;color:#e8e4ff;line-height:1.5}.meta{font-size:14px;color:#b8b7d6;line-height:1.8}" +
                   ".note{font-size:12px;color:#8f8bb5;line-height:1.7;margin-top:24px}button{margin-top:24px;width:100%;padding:16px 20px;border:0;border-radius:14px;background:linear-gradient(135deg,#ffe2a8,#f6adc6);color:#27192f;font-size:20px;font-weight:bold;cursor:pointer;font-family:inherit}" +
                   "</style></head><body>" + content + "</body></html>";
        }
    }
}
