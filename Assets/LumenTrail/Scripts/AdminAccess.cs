using System;

namespace LumenTrail
{
    /// <summary>
    /// 管理员账号权限：
    ///   · 普通注册/离线账号 admin=false，不能开启开发者模式，也不能使用 F2~F10。
    ///   · 只有云端登录成功并确认用户名是管理员预留账号时，CloudAccount 才给本机账号缓存写入 admin=true。
    ///   · 本机离线注册同名账号不会带 admin 标志，因此不能靠离线注册“管理员”绕过。
    ///   · 管理员账号的云端存档已写入全关卡通关评级，五关与四名角色默认全部解锁。
    /// </summary>
    public static class AdminAccess
    {
        public const string AdminUserName = "LumenAdmin";

        public static bool IsAdminUserName(string user)
        {
            return !string.IsNullOrEmpty(user) && string.Equals(user.Trim(), AdminUserName, StringComparison.Ordinal);
        }

        public static bool IsCurrentUserAdmin
        {
            get
            {
                if (!Account.IsLoggedIn) return false;
                var rec = SaveStore.FindAccount(SaveStore.CurrentUser);
                return rec != null && rec.admin && IsAdminUserName(rec.user);
            }
        }

        public static string WelcomeText(string user)
        {
            return IsCurrentUserAdmin
                ? "管理员登录：" + user + "　F1 开发者模式已启用，五关与全部角色已解锁"
                : "欢迎，" + user;
        }
    }
}
