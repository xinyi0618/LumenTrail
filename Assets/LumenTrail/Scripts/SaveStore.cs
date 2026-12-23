using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace LumenTrail
{
    [Serializable]
    public class SaveEntry
    {
        public string key;
        public string value;
    }

    [Serializable]
    public class AccountRecord
    {
        public string user;
        public string passHash;
        public int created;
        /// <summary>仅由 CloudAccount 成功登录预留管理员账号后写入；普通本机注册永远为 false。</summary>
        public bool admin;
        public List<SaveEntry> data = new List<SaveEntry>();
    }

    [Serializable]
    public class SaveData
    {
        public int version = SaveStore.Version;
        public string currentUser = "";
        public List<AccountRecord> accounts = new List<AccountRecord>();
        public List<SaveEntry> globals = new List<SaveEntry>();
    }

    /// <summary>
    /// JSON 文件存档（替代 PlayerPrefs）：
    ///   Windows: %USERPROFILE%/AppData/LocalLow/&lt;Company&gt;/&lt;Product&gt;/LumenTrail/save.json
    ///   - 所有账号、进度、设置写在一个可读的 JSON 文件里
    ///   - 每次修改即时落盘；写入用临时文件 + 原子替换，并保留上一份 .bak
    ///   - 主文件缺失/损坏时自动尝试 .bak；首次运行且没有 JSON 时自动迁移旧版 PlayerPrefs 数据（旧数据保留不删）
    /// </summary>
    public static class SaveStore
    {
        public const int Version = 1;
        const string BackupSuffix = ".bak";

        /// <summary>测试专用：把存档指到别的文件，避免污染真实玩家存档。正常游戏保持 null。</summary>
        public static string OverridePathForTests;

        static SaveData data;
        static bool loaded;

        public static string FilePath
        {
            get
            {
                if (!string.IsNullOrEmpty(OverridePathForTests)) return OverridePathForTests;
                return Path.Combine(Application.persistentDataPath, "LumenTrail", "save.json");
            }
        }

        public static string LastLoadMessage { get; private set; } = "";
        public static int SaveCount { get; private set; }
        public static int LoadCount { get; private set; }

        public static SaveData Data
        {
            get { EnsureLoaded(); return data; }
        }

        public static void EnsureLoaded()
        {
            if (loaded) return;
            LoadFromDisk();
        }

        static void LoadFromDisk()
        {
            loaded = true;
            data = null;
            var path = FilePath;
            // 程序名从 111 改为「跃光小径」后，Windows 的 persistentDataPath 也会换目录。
            // 首次启动新版本且新目录还没有存档时，把旧目录的存档整体复制过来，进度/设置不丢（旧文件保留）。
            if (string.IsNullOrEmpty(OverridePathForTests) && !File.Exists(path) && !File.Exists(path + BackupSuffix))
                TryMigrateFromOldProductFolder(path);

            if (File.Exists(path))
            {
                try
                {
                    data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path, Encoding.UTF8));
                    if (data == null) throw new InvalidDataException("JSON 解析结果为空");
                    Normalize(data);
                    LastLoadMessage = "已读取 " + path;
                    LoadCount++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[SaveStore] 主存档损坏，尝试 .bak：" + e.Message);
                    data = null;
                    LastLoadMessage = "主存档损坏，尝试备份";
                }
            }

            if (data == null && File.Exists(path + BackupSuffix))
            {
                try
                {
                    data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path + BackupSuffix, Encoding.UTF8));
                    if (data == null) throw new InvalidDataException("备份解析结果为空");
                    Normalize(data);
                    LastLoadMessage += " → 已从 .bak 恢复";
                    LoadCount++;
                    // 关键：先把损坏的主文件删掉再回写，否则 SaveNow 的 File.Replace 会把
                    // 刚恢复好的 .bak 换走、让损坏文件变成新的 .bak，下次再损坏就没法救了。
                    try { File.Delete(path); } catch { }
                    SaveNow();   // 把恢复的数据重新写回主文件
                    return;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[SaveStore] 备份也读不了：" + e.Message);
                    data = null;
                }
            }

            if (data == null)
            {
                // 没有 JSON：尝试从旧版 PlayerPrefs 迁移；若也没有旧数据则是全新玩家。
                if (TryMigrateLegacy(out var migrated))
                {
                    data = migrated;
                    Normalize(data);
                    LastLoadMessage = "首次运行：已把旧版 PlayerPrefs 存档迁移为 JSON";
                    SaveNow();
                    return;
                }

                data = new SaveData();
                LastLoadMessage = "全新的 JSON 存档";
            }

            Normalize(data);
        }

        static void TryMigrateFromOldProductFolder(string newPath)
        {
            try
            {
                var productDir = Path.GetDirectoryName(Application.persistentDataPath);
                if (string.IsNullOrEmpty(productDir)) return;
                var oldPath = Path.Combine(productDir, "111", "LumenTrail", "save.json");
                if (!File.Exists(oldPath) && !File.Exists(oldPath + BackupSuffix)) return;

                var newDir = Path.GetDirectoryName(newPath);
                if (!string.IsNullOrEmpty(newDir)) Directory.CreateDirectory(newDir);
                if (File.Exists(oldPath)) File.Copy(oldPath, newPath, true);
                if (File.Exists(oldPath + BackupSuffix)) File.Copy(oldPath + BackupSuffix, newPath + BackupSuffix, true);
                Debug.Log("[SaveStore] 已将旧存档目录 111 迁移到 " + newPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveStore] 旧存档目录 111 迁移失败：" + e.Message);
            }
        }

        static void Normalize(SaveData d)
        {
            if (d.accounts == null) d.accounts = new List<AccountRecord>();
            if (d.globals == null) d.globals = new List<SaveEntry>();
            d.accounts.RemoveAll(a => a == null || string.IsNullOrEmpty(a.user));
            foreach (var a in d.accounts)
            {
                if (a.data == null) a.data = new List<SaveEntry>();
                a.data.RemoveAll(e => e == null || string.IsNullOrEmpty(e.key));
                if (a.passHash == null) a.passHash = "";
            }
            d.globals.RemoveAll(e => e == null || string.IsNullOrEmpty(e.key));
            if (d.currentUser == null) d.currentUser = "";
            if (!string.IsNullOrEmpty(d.currentUser) && FindAccountIn(d, d.currentUser) == null) d.currentUser = "";
            if (d.version <= 0) d.version = Version;
        }

        /// <summary>把内存里的存档写回 JSON。写临时文件，再原子替换，旧文件自动成为 .bak。</summary>
        public static void SaveNow()
        {
            if (!loaded)
            {
                EnsureLoaded();
                return;
            }

            try
            {
                Normalize(data);
                var path = FilePath;
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                var json = JsonUtility.ToJson(data, true);
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));

                if (File.Exists(path))
                {
                    var bak = path + BackupSuffix;
                    try { File.Replace(tmp, path, bak); }
                    catch
                    {
                        // 某些文件系统不支持 Replace：退化为复制备份 + 替换
                        File.Copy(path, bak, true);
                        File.Delete(path);
                        File.Move(tmp, path);
                    }
                }
                else
                {
                    File.Move(tmp, path);
                }

                SaveCount++;
                // 若当前处于“共享账号服务器”会话，通知异步上传器（本机仍先原子落盘，断网可继续单机进行）。
                CloudAccount.NotifyLocalSave();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveStore] 写存档失败：" + e.Message);
            }
        }

        static AccountRecord FindAccountIn(SaveData d, string user)
        {
            if (d == null || d.accounts == null || string.IsNullOrEmpty(user)) return null;
            foreach (var a in d.accounts) if (a != null && a.user == user) return a;
            return null;
        }

        public static AccountRecord FindAccount(string user)
        {
            return FindAccountIn(Data, user);
        }

        /// <summary>
        /// 共享账号模式：服务器账号是权威源。写入本机缓存并设为当前用户，后续变更再异步上传。
        /// 不删除本机其他离线账号；由 CloudAccount 在 suppressUpload 保护下调用，避免回写造成回环。
        /// </summary>
        public static void ApplyCloudAccount(string user, string passHash, int created, List<SaveEntry> entries, bool makeCurrent, bool isAdmin = false)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(user)) return;
            var rec = FindAccountIn(data, user);
            if (rec == null)
            {
                rec = new AccountRecord { user = user };
                data.accounts.Add(rec);
            }
            rec.passHash = passHash ?? "";
            rec.created = created;
            rec.admin = isAdmin;
            rec.data = new List<SaveEntry>();
            if (entries != null)
            {
                foreach (var e in entries)
                {
                    if (e == null || string.IsNullOrEmpty(e.key)) continue;
                    rec.data.Add(new SaveEntry { key = e.key, value = e.value ?? "" });
                }
            }
            if (makeCurrent) data.currentUser = user;
            SaveNow();
        }

        public static string[] AllUserNames()
        {
            var list = new List<string>();
            foreach (var a in Data.accounts) if (a != null && !string.IsNullOrEmpty(a.user)) list.Add(a.user);
            return list.ToArray();
        }

        public static string CurrentUser
        {
            get { return Data.currentUser ?? ""; }
            set
            {
                var v = value ?? "";
                if (Data.currentUser == v) return;
                Data.currentUser = v;
                SaveNow();
            }
        }

        public static AccountRecord CreateAccount(string user, string passHash, int created)
        {
            if (FindAccount(user) != null) return null;
            var rec = new AccountRecord { user = user, passHash = passHash ?? "", created = created };
            Data.accounts.Add(rec);
            SaveNow();
            return rec;
        }

        public static bool RemoveAccount(string user)
        {
            var rec = FindAccount(user);
            if (rec == null) return false;
            Data.accounts.Remove(rec);
            if (Data.currentUser == user) Data.currentUser = "";
            SaveNow();
            return true;
        }

        // ---------------- 数值解析/写入（用 InvariantCulture，避免系统区域设置影响小数点）

        static string EntryGet(List<SaveEntry> list, string key)
        {
            if (list == null) return null;
            for (var i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].key == key) return list[i].value;
            return null;
        }

        static void EntrySet(List<SaveEntry> list, string key, string value)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (list == null) return;
            for (var i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].key == key)
                {
                    list[i].value = value ?? "";
                    return;
                }
            list.Add(new SaveEntry { key = key, value = value ?? "" });
        }

        // ---------------- 账号内数据

        public static int GetAccountInt(string user, string key, int def)
        {
            var rec = FindAccount(user);
            var raw = rec != null ? EntryGet(rec.data, key) : null;
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : def;
        }

        public static void SetAccountInt(string user, string key, int value)
        {
            var rec = FindAccount(user);
            if (rec == null) return;
            EntrySet(rec.data, key, value.ToString(CultureInfo.InvariantCulture));
            SaveNow();
        }

        public static float GetAccountFloat(string user, string key, float def)
        {
            var rec = FindAccount(user);
            var raw = rec != null ? EntryGet(rec.data, key) : null;
            return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
        }

        public static void SetAccountFloat(string user, string key, float value)
        {
            var rec = FindAccount(user);
            if (rec == null) return;
            EntrySet(rec.data, key, value.ToString("R", CultureInfo.InvariantCulture));
            SaveNow();
        }

        public static string GetAccountString(string user, string key, string def)
        {
            var rec = FindAccount(user);
            var raw = rec != null ? EntryGet(rec.data, key) : null;
            return raw ?? def;
        }

        public static void SetAccountString(string user, string key, string value)
        {
            var rec = FindAccount(user);
            if (rec == null) return;
            EntrySet(rec.data, key, value);
            SaveNow();
        }

        // ---------------- 全局设置（跨账号）

        public static int GetGlobalInt(string key, int def)
        {
            var raw = EntryGet(Data.globals, key);
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : def;
        }

        public static void SetGlobalInt(string key, int value)
        {
            EntrySet(Data.globals, key, value.ToString(CultureInfo.InvariantCulture));
            SaveNow();
        }

        public static float GetGlobalFloat(string key, float def)
        {
            var raw = EntryGet(Data.globals, key);
            return float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : def;
        }

        public static void SetGlobalFloat(string key, float value)
        {
            EntrySet(Data.globals, key, value.ToString("R", CultureInfo.InvariantCulture));
            SaveNow();
        }

        public static string GetGlobalString(string key, string def)
        {
            var raw = EntryGet(Data.globals, key);
            return raw ?? def;
        }

        public static void SetGlobalString(string key, string value)
        {
            EntrySet(Data.globals, key, value);
            SaveNow();
        }

        // ---------------- 旧版 PlayerPrefs 迁移

        static readonly string[] LegacyGlobalKeys =
        {
            "LumenTrail.Volume", "LumenTrail.BgmVolume", "LumenTrail.SfxVolume",
            "LumenTrail.Fullscreen", "LumenTrail.ResIdx", "LT.LastHost"
        };

        /// <summary>读取旧版 PlayerPrefs 数据生成 JSON；不会删除旧数据。没有任何旧数据时返回 false。</summary>
        static bool TryMigrateLegacy(out SaveData result)
        {
            result = null;
            try
            {
                var raw = PlayerPrefs.GetString("LT.Accounts", "");
                var current = PlayerPrefs.GetString("LT.CurrentUser", "");
                if (string.IsNullOrEmpty(raw) && string.IsNullOrEmpty(current)) return false;

                var d = new SaveData();
                var seen = new HashSet<string>();
                var users = new List<string>();
                if (!string.IsNullOrEmpty(raw))
                    foreach (var u in raw.Split('|'))
                        if (!string.IsNullOrEmpty(u) && seen.Add(u)) users.Add(u);
                if (!string.IsNullOrEmpty(current) && seen.Add(current)) users.Add(current);

                foreach (var u in users)
                {
                    var rec = new AccountRecord { user = u };
                    var passKey = "LT.U." + u + ".Pass";
                    if (PlayerPrefs.HasKey(passKey)) rec.passHash = PlayerPrefs.GetString(passKey, "");
                    var createdKey = "LT.U." + u + ".Created";
                    if (PlayerPrefs.HasKey(createdKey)) rec.created = PlayerPrefs.GetInt(createdKey, 0);

                    var stringKeys = new List<string> { "Char", "CharP2", "Level" };
                    for (var i = 0; i < 12; i++) { stringKeys.Add("Grade" + i); stringKeys.Add("Time" + i); }
                    foreach (var k in stringKeys)
                    {
                        var full = "LT.U." + u + "." + k;
                        if (PlayerPrefs.HasKey(full)) rec.data.Add(new SaveEntry { key = k, value = PlayerPrefs.GetInt(full, 0).ToString(CultureInfo.InvariantCulture) });
                    }
                    d.accounts.Add(rec);
                }

                foreach (var k in LegacyGlobalKeys)
                {
                    if (!PlayerPrefs.HasKey(k)) continue;
                    if (k == "LT.LastHost") d.globals.Add(new SaveEntry { key = k, value = PlayerPrefs.GetString(k, "") });
                    else if (k == "LumenTrail.Volume" || k == "LumenTrail.BgmVolume" || k == "LumenTrail.SfxVolume")
                        d.globals.Add(new SaveEntry { key = k, value = PlayerPrefs.GetFloat(k, 0f).ToString("R", CultureInfo.InvariantCulture) });
                    else d.globals.Add(new SaveEntry { key = k, value = PlayerPrefs.GetInt(k, 0).ToString(CultureInfo.InvariantCulture) });
                }

                d.currentUser = current;
                result = d;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SaveStore] 读取旧版 PlayerPrefs 失败：" + e.Message);
                result = null;
                return false;
            }
        }

        // ---------------- 测试辅助

        /// <summary>测试用：切换存档路径并重新加载（会清掉内存缓存）。</summary>
        public static void UsePathForTests(string path)
        {
            OverridePathForTests = path;
            loaded = false;
            data = null;
            LastLoadMessage = "";
            SaveCount = 0;
            LoadCount = 0;
        }

        public static void ResetForTests()
        {
            OverridePathForTests = null;
            loaded = false;
            data = null;
            LastLoadMessage = "";
            SaveCount = 0;
            LoadCount = 0;
        }
    }
}
