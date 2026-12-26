using HybridCLR.Installer;
using UnityEditor;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>一次性准备：把 HybridCLR 的修改版 libil2cpp 安装到项目 HybridCLRData（编辑器本体保持官方版本）。</summary>
    public static class HybridCLRSetup
    {
        public static void Install()
        {
            var c = new InstallerController();
            Debug.Log("[HotCode] HybridCLR package=" + c.PackageVersion + " installed=" + (c.InstalledLibil2cppVersion ?? "none") + " defaultHybrid=" + c.HybridclrLocalVersion + " defaultIl2cppPlus=" + c.Il2cppPlusLocalVersion);
            if (!c.HasInstalledHybridCLR())
            {
                c.InstallDefaultHybridCLR();
                c.WriteLocalVersion();
            }
            Debug.Log("[HotCode] HybridCLR installed=" + c.HasInstalledHybridCLR() + " version=" + c.InstalledLibil2cppVersion + " local=" + c.LocalVersionFile);
            if (!c.HasInstalledHybridCLR()) EditorApplication.Exit(1);
        }
    }
}
