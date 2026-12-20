using System;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 账号存档系统：每个账号独立保存进度（通关记录、最佳时间、解锁角色）。
    /// 密码用 SHA256 + 盐做简单哈希（本地小游戏级别的保护，非生产级安全）。
    /// </summary>
    public static class Account
    {
        const string KEY_ACCOUNTS = "LT.Accounts";       // 所有账号列表
        const string KEY_CURRENT = "LT.CurrentUser";     // 当前登录账号

        static string Prefix(string user, string key)
        {
            return "LT.U." + user + "." + key;
        }

        // ---------------- 账号管理

        public static string CurrentUser
        {
            get { return PlayerPrefs.GetString(KEY_CURRENT, ""); }
            private set
            {
                if (string.IsNullOrEmpty(value)) PlayerPrefs.DeleteKey(KEY_CURRENT);
                else PlayerPrefs.SetString(KEY_CURRENT, value);
                PlayerPrefs.Save();
            }
        }

        public static bool IsLoggedIn { get { return !string.IsNullOrEmpty(CurrentUser); } }

        public static string[] AllUsers()
        {
            var raw = PlayerPrefs.GetString(KEY_ACCOUNTS, "");
            if (string.IsNullOrEmpty(raw)) return new string[0];
            return raw.Split('|');
        }

        public static bool Exists(string user)
        {
            if (string.IsNullOrEmpty(user)) return false;
            foreach (var u in AllUsers())
                if (u == user) return true;
            return false;
        }

        /// <summary>注册账号。</summary>
        public static bool Register(string user, string pass, out string error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(user)) { error = "用户名不能为空"; return false; }
            if (user.Length < 2) { error = "用户名至少 2 个字符"; return false; }
            if (user.Length > 16) { error = "用户名最多 16 个字符"; return false; }
            if (user.Contains("|")) { error = "用户名不能包含 |"; return false; }
            if (string.IsNullOrEmpty(pass) || pass.Length < 3) { error = "密码至少 3 位"; return false; }

            if (Exists(user)) { error = "该用户名已存在"; return false; }

            var list = PlayerPrefs.GetString(KEY_ACCOUNTS, "");
            list = string.IsNullOrEmpty(list) ? user : list + "|" + user;
            PlayerPrefs.SetString(KEY_ACCOUNTS, list);

            PlayerPrefs.SetString(Prefix(user, "Pass"), Hash(pass, user));
            PlayerPrefs.SetInt(Prefix(user, "Created"), (int)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds);

            PlayerPrefs.Save();
            return true;
        }

        /// <summary>登录。成功后会切换当前用户上下文。</summary>
        public static bool Login(string user, string pass, out string error)
        {
            error = null;

            if (!Exists(user)) { error = "账号不存在"; return false; }

            var stored = PlayerPrefs.GetString(Prefix(user, "Pass"), "");
            if (stored != Hash(pass, user)) { error = "密码错误"; return false; }

            CurrentUser = user;
            PlayerPrefs.Save();
            return true;
        }

        public static void Logout()
        {
            CurrentUser = "";
        }

        public static bool DeleteAccount(string user, out string error)
        {
            error = null;
            if (!Exists(user)) { error = "账号不存在"; return false; }

            var list = AllUsers();
            var kept = new System.Collections.Generic.List<string>();
            foreach (var u in list) if (u != user) kept.Add(u);

            PlayerPrefs.SetString(KEY_ACCOUNTS, string.Join("|", kept.ToArray()));

            // 清除该账号的进度
            for (var i = 0; i < LevelCatalog.LevelCount; i++)
            {
                PlayerPrefs.DeleteKey(Prefix(user, "Grade" + i));
                PlayerPrefs.DeleteKey(Prefix(user, "Time" + i));
            }
            PlayerPrefs.DeleteKey(Prefix(user, "Pass"));
            PlayerPrefs.DeleteKey(Prefix(user, "Created"));
            PlayerPrefs.DeleteKey(Prefix(user, "Char"));

            if (CurrentUser == user) CurrentUser = "";
            PlayerPrefs.Save();
            return true;
        }

        static string Hash(string pass, string salt)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = Encoding.UTF8.GetBytes(salt + "::" + pass + "::LumenTrail");
                var hash = sha.ComputeHash(bytes);
                var sb = new StringBuilder();
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        // ---------------- 进度读写（自动带用户前缀）

        public static int GetInt(string key, int def)
        {
            if (!IsLoggedIn) return def;
            return PlayerPrefs.GetInt(Prefix(CurrentUser, key), def);
        }

        public static void SetInt(string key, int value)
        {
            if (!IsLoggedIn) return;
            PlayerPrefs.SetInt(Prefix(CurrentUser, key), value);
            PlayerPrefs.Save();
        }

        public static float GetFloat(string key, float def)
        {
            if (!IsLoggedIn) return def;
            return PlayerPrefs.GetFloat(Prefix(CurrentUser, key), def);
        }

        public static void SetFloat(string key, float value)
        {
            if (!IsLoggedIn) return;
            PlayerPrefs.SetFloat(Prefix(CurrentUser, key), value);
            PlayerPrefs.Save();
        }

        public static string GetString(string key, string def)
        {
            if (!IsLoggedIn) return def;
            return PlayerPrefs.GetString(Prefix(CurrentUser, key), def);
        }

        public static void SetString(string key, string value)
        {
            if (!IsLoggedIn) return;
            PlayerPrefs.SetString(Prefix(CurrentUser, key), value);
            PlayerPrefs.Save();
        }

        // ---------------- 进度统计

        public static int ClearedCount()
        {
            var n = 0;
            for (var i = 0; i < LevelCatalog.LevelCount; i++)
                if (LevelCatalog.Grade(i) > 0) n++;
            return n;
        }

        /// <summary>已解锁角色数量（阿跃 + 已通关数）。</summary>
        public static int UnlockedCharacters()
        {
            var n = 1;
            for (var i = 0; i < LevelCatalog.LevelCount; i++)
                if (LevelCatalog.Grade(i) > 0) n++;
            return Mathf.Clamp(n, 1, CharacterCatalog.All().Length);
        }
    }
}
