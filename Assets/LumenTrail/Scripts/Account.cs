using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 账号存档系统：每个账号独立保存进度（通关记录、最佳时间、解锁角色、成就统计）。
    /// 底层存储已从 PlayerPrefs 换成 JSON 文件（SaveStore），本类保持原有调用接口不变。
    /// 密码用 SHA256 + 盐做简单哈希（本地小游戏级别的保护，非生产级安全）。
    /// </summary>
    public static class Account
    {
        // ---------------- 账号管理

        public static string CurrentUser
        {
            get { return SaveStore.CurrentUser; }
            private set { SaveStore.CurrentUser = value ?? ""; }
        }

        public static bool IsLoggedIn { get { return !string.IsNullOrEmpty(CurrentUser); } }

        public static string[] AllUsers()
        {
            return SaveStore.AllUserNames();
        }

        public static bool Exists(string user)
        {
            if (string.IsNullOrEmpty(user)) return false;
            return SaveStore.FindAccount(user) != null;
        }

        /// <summary>注册账号。</summary>
        public static bool Register(string user, string pass, out string error)
        {
            error = null;

            if (string.IsNullOrWhiteSpace(user)) { error = "用户名不能为空"; return false; }
            if (user.Length < 3) { error = "用户名至少 3 个字符"; return false; }
            if (user.Length > 16) { error = "用户名最多 16 个字符"; return false; }
            if (user.Contains("|")) { error = "用户名不能包含 |"; return false; }
            if (string.IsNullOrEmpty(pass) || pass.Length < 3) { error = "密码至少 3 位"; return false; }

            if (Exists(user)) { error = "该账号已被注册"; return false; }

            var created = (int)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
            if (SaveStore.CreateAccount(user, Hash(pass, user), created) == null) { error = "注册失败"; return false; }
            return true;
        }

        /// <summary>登录。成功后会切换当前用户上下文。</summary>
        public static bool Login(string user, string pass, out string error)
        {
            error = null;

            var rec = SaveStore.FindAccount(user);
            if (rec == null) { error = "账号不存在"; return false; }

            if (rec.passHash != Hash(pass, user)) { error = "密码错误"; return false; }

            CurrentUser = user;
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
            if (!SaveStore.RemoveAccount(user)) { error = "删除失败"; return false; }
            return true;
        }

        internal static string Hash(string pass, string salt)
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

        // ---------------- 进度读写（自动带用户前缀，仅写入 JSON）

        public static int GetInt(string key, int def)
        {
            if (!IsLoggedIn) return def;
            return SaveStore.GetAccountInt(CurrentUser, key, def);
        }

        public static void SetInt(string key, int value)
        {
            if (!IsLoggedIn) return;
            SaveStore.SetAccountInt(CurrentUser, key, value);
        }

        /// <summary>累加一个整数进度/统计，并返回累加后的值（未登录返回 0）。</summary>
        public static int AddInt(string key, int delta)
        {
            if (!IsLoggedIn) return 0;
            var v = GetInt(key, 0) + delta;
            SetInt(key, v);
            return v;
        }

        public static float GetFloat(string key, float def)
        {
            if (!IsLoggedIn) return def;
            return SaveStore.GetAccountFloat(CurrentUser, key, def);
        }

        public static void SetFloat(string key, float value)
        {
            if (!IsLoggedIn) return;
            SaveStore.SetAccountFloat(CurrentUser, key, value);
        }

        public static string GetString(string key, string def)
        {
            if (!IsLoggedIn) return def;
            return SaveStore.GetAccountString(CurrentUser, key, def);
        }

        public static void SetString(string key, string value)
        {
            if (!IsLoggedIn) return;
            SaveStore.SetAccountString(CurrentUser, key, value);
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
            var n = 0;
            var all = CharacterCatalog.All();
            for (var i = 0; i < all.Length; i++)
                if (CharacterCatalog.IsUnlocked(i)) n++;
            return Mathf.Clamp(n, 1, all.Length);
        }
    }
}
