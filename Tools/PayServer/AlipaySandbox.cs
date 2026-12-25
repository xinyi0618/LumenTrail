// Alipay sandbox (openapi RSA2) helper for LumenTrailPayServer.
// Pure .NET Framework 4.x: PEM PKCS#1/PKCS#8/SFKI import, RS2 request signing, response verification.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Web.Script.Serialization;

namespace LumenTrail.PayServer
{
    public class PayConfig
    {
        public string mode = "mock"; // mock = local sandbox simulator for课堂; alipay_sandbox = real Alipay openapi sandbox
        public int port = 47810;
        public string bind = "127.0.0.1";
        public string dataFile = "pay_data.json";
        public string publicBaseUrl = "http://127.0.0.1:47810";
        public string gateway = "https://openapi-sandbox.dl.alipaydev.com/gateway.do";
        public string appId = "";
        public string sellerId = "";
        public string merchantPrivateKeyFile = "pay_keys/app_private_key.pem";
        public string alipayPublicKeyFile = "pay_keys/alipay_public_key.pem";
        public string notifyUrl = "";
        public string returnUrl = "";
        public int queryTimeoutSeconds = 10;
    }

    public class QueryResult
    {
        public bool transportOk;
        public bool tradePaid;
        public string tradeStatus = "";
        public string tradeNo = "";
        public string totalAmount = "";
        public string raw = "";
        public string error = "";
    }

    public static class AlipaySandbox
    {
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        static readonly object CertGate = new object();
        static bool trustAll;

        public static void ConfigureTls(bool acceptUntrustedForSandbox)
        {
            if (!acceptUntrustedForSandbox || trustAll) return;
            trustAll = true;
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            ServicePointManager.ServerCertificateValidationCallback += (s, cert, chain, errors) => true;
        }

        public static string SignRsa2(string content, string privateKeyPemPath)
        {
            var parameters = ImportPrivate(PemToDer(File.ReadAllText(privateKeyPemPath)));
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.ImportParameters(parameters);
                var sig = rsa.SignData(Encoding.UTF8.GetBytes(content), CryptoConfig.MapNameToOID("SHA256"));
                return Convert.ToBase64String(sig);
            }
        }

        public static bool VerifyRsa2(string content, string signBase64, string publicKeyPemPath)
        {
            if (string.IsNullOrEmpty(signBase64)) return false;
            var parameters = ImportPublic(PemToDer(File.ReadAllText(publicKeyPemPath)));
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.ImportParameters(parameters);
                return rsa.VerifyData(Encoding.UTF8.GetBytes(content), CryptoConfig.MapNameToOID("SHA256"), Convert.FromBase64String(signBase64));
            }
        }

        static string FormatAmount(int fen) { return (fen / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); }
        static string NowStamp() { return DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture); }

        static string Canonical(Dictionary<string, string> p, bool includeSignType = false)
        {
            var keys = new List<string>(p.Keys);
            keys.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (var k in keys)
            {
                // 请求加签：只排除 sign，sign_type=RSA2 必须参与（支付宝网关实际验签串含它）。
                // 异步通知 / 同步响应验签：sign 与 sign_type 都不参与。
                if (k == "sign" || (k == "sign_type" && !includeSignType)) continue;
                var v = p[k] ?? "";
                if (v.Length == 0) continue;
                if (sb.Length > 0) sb.Append("&");
                sb.Append(k).Append("=").Append(v);
            }
            return sb.ToString();
        }

        public static Dictionary<string, string> BuildPagePayParams(PayConfig cfg, string orderId, int amountFen, string subject)
        {
            var biz = new Dictionary<string, object>();
            biz["out_trade_no"] = orderId;
            biz["product_code"] = "FAST_INSTANT_TRADE_PAY";
            biz["total_amount"] = FormatAmount(amountFen);
            biz["subject"] = subject;
            var p = new Dictionary<string, string>();
            p["app_id"] = cfg.appId;
            p["method"] = "alipay.trade.page.pay";
            p["format"] = "JSON";
            p["charset"] = "utf-8";
            p["sign_type"] = "RSA2";
            p["timestamp"] = NowStamp();
            p["version"] = "1.0";
            // notify_url 必须是支付宝服务器可访问的公网地址；单机沙箱没有隧道时不要发送
            // localhost 假回调，支付结果由 /api/orders/query 主动查单 + RSA2 验签确认。
            if (!string.IsNullOrEmpty(cfg.notifyUrl)) p["notify_url"] = cfg.notifyUrl;
            if (!string.IsNullOrEmpty(cfg.returnUrl)) p["return_url"] = cfg.returnUrl;
            p["biz_content"] = Json.Serialize(biz);
            p["sign"] = SignRsa2(Canonical(p, true), cfg.merchantPrivateKeyFile);
            return p;
        }

        public static string PagePayUrl(PayConfig cfg, string orderId, int amountFen, string subject)
        {
            var p = BuildPagePayParams(cfg, orderId, amountFen, subject);
            var sb = new StringBuilder(cfg.gateway);
            if (sb.ToString().IndexOf('?') < 0) sb.Append("?"); else sb.Append("&");
            var first = true;
            foreach (var kv in p)
            {
                if (!first) sb.Append("&");
                first = false;
                sb.Append(kv.Key).Append("=").Append(Uri.EscapeDataString(kv.Value ?? ""));
            }
            return sb.ToString();
        }

        public static QueryResult QueryTrade(PayConfig cfg, string orderId)
        {
            var result = new QueryResult();
            try
            {
                if (cfg == null || string.IsNullOrEmpty(cfg.appId)) throw new Exception("pay_config.json 未配置 appId");
                var p = new Dictionary<string, string>();
                p["app_id"] = cfg.appId;
                p["method"] = "alipay.trade.query";
                p["format"] = "JSON";
                p["charset"] = "utf-8";
                p["sign_type"] = "RSA2";
                p["timestamp"] = NowStamp();
                p["version"] = "1.0";
                p["biz_content"] = "{\"out_trade_no\":\"" + orderId + "\"}";
                p["sign"] = SignRsa2(Canonical(p, true), cfg.merchantPrivateKeyFile);
                var form = FormUrlEncoded(p);
                ConfigureTls(false);
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                var req = (HttpWebRequest)WebRequest.Create(cfg.gateway.IndexOf("http", StringComparison.OrdinalIgnoreCase) == 0 ? cfg.gateway : "https://" + cfg.gateway);
                req.Method = "POST";
                req.Proxy = null;
                req.KeepAlive = false;
                req.ServicePoint.Expect100Continue = false;
                req.Timeout = Math.Max(3, cfg.queryTimeoutSeconds) * 1000;
                req.ReadWriteTimeout = req.Timeout;
                req.ContentType = "application/x-www-form-urlencoded; charset=utf-8";
                var body = Encoding.UTF8.GetBytes(form);
                req.ContentLength = body.Length;
                using (var s = req.GetRequestStream()) s.Write(body, 0, body.Length);
                string raw;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    raw = sr.ReadToEnd();
                result.raw = raw;
                result.transportOk = true;
                var root = Json.DeserializeObject(raw) as Dictionary<string, object>;
                if (root == null) throw new Exception("支付宝 query 响应不是 JSON");
                var node = root.ContainsKey("alipay_trade_query_response") ? root["alipay_trade_query_response"] as Dictionary<string, object> : null;
                if (node == null) throw new Exception("响应缺少 alipay_trade_query_response");
                result.tradeStatus = Str(node, "trade_status");
                result.tradeNo = Str(node, "trade_no");
                result.totalAmount = Str(node, "total_amount");
                var code = Str(node, "code");
                var sign = Str(root, "sign");
                // 对实际返回签名验签（若配置了支付宝沙箱公钥）。不信任任何未签名或验签失败的返回。
                if (string.IsNullOrEmpty(sign))
                {
                    result.error = "支付宝 query 响应缺少 sign";
                    return result;
                }
                if (!VerifyResponseSignature(raw, "alipay_trade_query_response", sign, cfg.alipayPublicKeyFile))
                {
                    result.error = "支付宝 query 响应验签失败";
                    return result;
                }
                if (code != "10000") { result.error = "支付宝查询未成功：" + Str(node, "msg") + " " + Str(node, "sub_msg"); result.transportOk = true; return result; }
                result.tradePaid = result.tradeStatus == "TRADE_SUCCESS" || result.tradeStatus == "TRADE_FINISHED";
            }
            catch (Exception ex) { result.error = ex.Message; }
            return result;
        }

        static string FormUrlEncoded(Dictionary<string, string> p)
        {
            var keys = new List<string>(p.Keys);
            keys.Sort(StringComparer.Ordinal);
            var sb = new StringBuilder();
            foreach (var k in keys)
            {
                var v = p[k] ?? "";
                if (v.Length == 0) continue;
                if (sb.Length > 0) sb.Append("&");
                sb.Append(Uri.EscapeDataString(k)).Append("=").Append(Uri.EscapeDataString(v));
            }
            return sb.ToString();
        }

        static bool VerifyResponseSignature(string raw, string nodeName, string sign, string publicKeyPem)
        {
            var q = "\"" + nodeName + "\"";
            var i = raw.IndexOf(q, StringComparison.Ordinal);
            if (i < 0) return false;
            i = raw.IndexOf(':', i + q.Length);
            if (i < 0) return false;
            var start = raw.IndexOf('{', i + 1);
            if (start < 0) return false;
            var end = FindObjectEnd(raw, start);
            if (end < 0) return false;
            return VerifyRsa2(raw.Substring(start, end - start + 1), sign, publicKeyPem);
        }

        static int FindObjectEnd(string s, int start)
        {
            var depth = 0; var inStr = false; var esc = false;
            for (var i = start; i < s.Length; i++)
            {
                var c = s[i];
                if (inStr)
                {
                    if (esc) esc = false;
                    else if (c == '\\') esc = true;
                    else if (c == '"') inStr = false;
                    continue;
                }
                if (c == '"') { inStr = true; continue; }
                if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return i;
            }
            return -1;
        }

        static string Str(Dictionary<string, object> d, string k)
        {
            return d != null && d.ContainsKey(k) && d[k] != null ? Convert.ToString(d[k]) : "";
        }

        public static bool VerifyNotify(PayConfig cfg, Dictionary<string, string> form, out string error)
        {
            error = "";
            var sign = form.ContainsKey("sign") ? form["sign"] : "";
            if (string.IsNullOrEmpty(sign)) { error = "缺少 sign"; return false; }
            if (!form.ContainsKey("sign_type") || form["sign_type"] != "RSA2") { error = "sign_type 非 RSA2"; return false; }
            if (!string.Equals(form.ContainsKey("app_id") ? form["app_id"] : "", cfg.appId, StringComparison.Ordinal)) { error = "app_id 不匹配"; return false; }
            if (!string.IsNullOrEmpty(cfg.sellerId) && form.ContainsKey("seller_id") && form["seller_id"] != cfg.sellerId) { error = "seller_id 不匹配"; return false; }
            var canonical = Canonical(form);
            try
            {
                if (!VerifyRsa2(canonical, sign, cfg.alipayPublicKeyFile)) { error = "notify 验签失败"; return false; }
            }
            catch (Exception ex) { error = "验签异常：" + ex.Message; return false; }
            return true;
        }

        // ============================================================ PEM / DER / RSA
        static byte[] PemToDer(string pem)
        {
            if (string.IsNullOrEmpty(pem)) throw new Exception("PEM 内容为空");
            var sb = new StringBuilder();
            using (var sr = new StringReader(pem))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (line.Length == 0 || line.StartsWith("-----")) continue;
                    sb.Append(line);
                }
            }
            return Convert.FromBase64String(sb.ToString());
        }

        class Tlv { public byte tag; public byte[] val; }
        static Tlv ReadTlv(byte[] d, ref int pos)
        {
            if (pos >= d.Length) throw new Exception("DER 越界");
            var t = new Tlv(); t.tag = d[pos++];
            if (pos >= d.Length) throw new Exception("DER 长度缺失");
            var len = (int)d[pos++];
            if ((len & 0x80) != 0)
            {
                var n = len & 0x7f; if (n <= 0 || n > 4) throw new Exception("DER 长度不支持");
                len = 0; for (var i = 0; i < n; i++) len = (len << 8) | d[pos++];
            }
            if (len < 0 || pos + len > d.Length) throw new Exception("DER 长度越界");
            var v = new byte[len]; Array.Copy(d, pos, v, 0, len); pos += len; t.val = v; return t;
        }
        static byte[] Trim(byte[] v)
        {
            var i = 0; while (i < v.Length - 1 && v[i] == 0) i++;
            var r = new byte[v.Length - i]; Array.Copy(v, i, r, 0, r.Length); return r;
        }
        static RSAParameters ReadPkcs1(byte[] seqValue)
        {
            int p = 0;
            var ver = ReadTlv(seqValue, ref p); // version
            var n = Trim(ReadTlv(seqValue, ref p).val); var e = Trim(ReadTlv(seqValue, ref p).val);
            var d = Trim(ReadTlv(seqValue, ref p).val); var pm = Trim(ReadTlv(seqValue, ref p).val);
            var q = Trim(ReadTlv(seqValue, ref p).val); var dp = Trim(ReadTlv(seqValue, ref p).val);
            var dq = Trim(ReadTlv(seqValue, ref p).val); var iq = Trim(ReadTlv(seqValue, ref p).val);
            var r = new RSAParameters(); r.Modulus = n; r.Exponent = e; r.D = d; r.P = pm; r.Q = q; r.DP = dp; r.DQ = dq; r.InverseQ = iq;
            return r;
        }
        static RSAParameters ImportPrivate(byte[] der)
        {
            int p = 0;
            var outer = ReadTlv(der, ref p);
            if (outer.tag != 0x30) throw new Exception("私钥 DER 非 SEQUENCE");
            int q = 0;
            var first = ReadTlv(outer.val, ref q);
            if (first.tag != 0x02) throw new Exception("私钥首字段非 INTEGER");
            var second = ReadTlv(outer.val, ref q);
            if (second.tag == 0x30)
            {
                // PKCS#8: INTEGER 0, AlgorithmIdentifier, OCTET STRING { RSAPrivateKey }
                var oct = ReadTlv(outer.val, ref q);
                if (oct.tag != 0x04) throw new Exception("PKCS#8 缺少 OCTET STRING");
                int p2 = 0; var inner = ReadTlv(oct.val, ref p2);
                if (inner.tag != 0x30) throw new Exception("PKCS#8 内层非 SEQUENCE");
                return ReadPkcs1(inner.val);
            }
            if (second.tag == 0x02)
            {
                // PKCS#1: 回退到从 version 起把完整值喂给参数解析器
                int p3 = 0; ReadTlv(der, ref p3); // skip outer
                // 重新拼出从 first 开始的字段序列：用原 outer.val 即可（version 已读位置无效，必须重新解析）
                int q3 = 0; var first2 = ReadTlv(outer.val, ref q3); var second2 = ReadTlv(outer.val, ref q3);
                return ReadPkcs1AfterVersion(outer.val);
            }
            throw new Exception("不支持的 RSA 私钥格式");
        }
        static RSAParameters ReadPkcs1AfterVersion(byte[] seqValue)
        {
            // seqValue 是 PKCS#1 内容：version,d,n,e,p,q,dp,dq,iq
            int p = 0; ReadTlv(seqValue, ref p); var second = ReadTlv(seqValue, ref p);
            // 构造标准 PKCS#1 内容给 ReadPkcs1 需要 version 作为 INTEGER；这里直接再读 n,e,d...
            // second 是 modulus；无法回退指针，简单重新构造：将外层包裹作为独立 DER。
            var ms = new MemoryStream();
            // DER length writer
            var body = seqValue;
            ms.WriteByte(0x30);
            if (body.Length < 128) ms.WriteByte((byte)body.Length);
            else { ms.WriteByte(0x82); ms.WriteByte((byte)(body.Length >> 8)); ms.WriteByte((byte)(body.Length & 0xff)); }
            ms.Write(body, 0, body.Length);
            int p2 = 0; var outer = ReadTlv(ms.ToArray(), ref p2);
            return ReadPkcs1(outer.val);
        }

        static RSAParameters ImportPublic(byte[] der)
        {
            int p = 0; var outer = ReadTlv(der, ref p);
            if (outer.tag != 0x30) throw new Exception("公钥 DER 非 SEQUENCE");
            int q = 0; var first = ReadTlv(outer.val, ref q);
            byte[] rsaSeq;
            if (first.tag == 0x30)
            {
                // SubjectPublicKeyInfo: AlgId + BIT STRING
                var bit = ReadTlv(outer.val, ref q);
                if (bit.tag != 0x03 || bit.val.Length < 2) throw new Exception("SPKI 缺少 BIT STRING");
                var inner = new byte[bit.val.Length - 1]; Array.Copy(bit.val, 1, inner, 0, inner.Length);
                int q2 = 0; var innerSeq = ReadTlv(inner, ref q2);
                if (innerSeq.tag != 0x30) throw new Exception("SPKI 内层非 SEQUENCE");
                rsaSeq = innerSeq.val;
            }
            else if (first.tag == 0x02) rsaSeq = outer.val;
            else throw new Exception("不支持的公钥格式");
            int p3 = 0;
            // 跳过可能存在的版本（PKCS#1 public 没有 version）
            var a = ReadTlv(rsaSeq, ref p3);
            var b = ReadTlv(rsaSeq, ref p3);
            RSAParameters r;
            if (a.tag == 0x02 && b.tag == 0x02 && p3 >= rsaSeq.Length)
            {
                r = new RSAParameters(); r.Modulus = Trim(a.val); r.Exponent = Trim(b.val); return r;
            }
            throw new Exception("RSA 公钥字段不完整");
        }
    }
}
