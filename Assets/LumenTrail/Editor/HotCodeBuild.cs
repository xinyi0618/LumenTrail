using System;
using System.IO;
using HybridCLR;
using HybridCLR.Commands;
using HybridCLR.Settings;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 代码热更构建入口（HybridCLR）：
    ///  - 配置 LumenTrail.HotCode 为唯一热更程序集；基础包用 IL2CPP，热更 DLL 不进 AOT。
    ///  - CompileRuleAndExport 输出一份可发布的 LumenTrail.HotCode.dll（不重新构建 exe）。
    ///  - GenerateAll 生成 HybridCLR 所需桥接、裁剪和补充元数据。
    /// </summary>
    public static class HotCodeBuild
    {
        public const string HotAsm = "LumenTrail.HotCode";
        public const string HotAsmPath = "Assets/LumenTrail/HotCode/LumenTrail.HotCode.asmdef";

        public static void ConfigureProject()
        {
            var s = HybridCLRSettings.instance;
            s.enable = true;
            s.useGlobalIl2cpp = false;
            s.hotUpdateAssemblyDefinitions = new AssemblyDefinitionAsset[] { AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(HotAsmPath) };
            // HybridCLR 会把 hotUpdateAssemblyDefinitions 与 hotUpdateAssemblies 合并；两者都填同名会被判重复。
            s.hotUpdateAssemblies = new string[0];
            s.preserveHotUpdateAssemblies = new string[0];
            s.externalHotUpdateAssembliyDirs = new string[0];
            HybridCLRSettings.Save();

            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCompilerConfiguration(BuildTargetGroup.Standalone, Il2CppCompilerConfiguration.Release);
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
            AssetDatabase.SaveAssets();
            Debug.Log("[HotCodeBuild] HybridCLR enabled; hot assembly=" + HotAsm + "; backend=" + PlayerSettings.GetScriptingBackend(BuildTargetGroup.Standalone) + "; data=" + SettingsUtil.HybridCLRDataDir);
        }

        public static void GenerateAllForWindows()
        {
            ConfigureProject();
            PrebuildCommand.GenerateAll();
            Debug.Log("[HotCodeBuild] GenerateAll complete. hot dll dir=" + SettingsUtil.GetHotUpdateDllsOutputDirByTarget(BuildTarget.StandaloneWindows64));
        }

        /// <summary>编译当前 HotRules.cs 为热更 DLL，复制到 LT_HOTCODE_EXPORT 指定的路径。</summary>
        public static void CompileRuleAndExport()
        {
            ConfigureProject();
            string outDir = SettingsUtil.GetHotUpdateDllsOutputDirByTarget(BuildTarget.StandaloneWindows64);
            CompileDllCommand.CompileDll(outDir, BuildTarget.StandaloneWindows64, false);
            string src = Path.Combine(outDir, HotAsm + ".dll");
            if (!File.Exists(src)) { Debug.LogError("[HotCodeBuild] missing compiled " + src); EditorApplication.Exit(1); return; }
            string dst = Environment.GetEnvironmentVariable("LT_HOTCODE_EXPORT");
            if (!string.IsNullOrEmpty(dst))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dst));
                File.Copy(src, dst, true);
                Debug.Log("[HotCodeBuild] exported " + dst + " bytes=" + new FileInfo(dst).Length);
            }
            var raw = File.ReadAllBytes(src);
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var h = sha.ComputeHash(raw); var sb = new System.Text.StringBuilder();
                foreach (var b in h) sb.Append(b.ToString("x2"));
                Debug.Log("[HotCodeBuild] compiled " + HotAsm + ".dll bytes=" + raw.Length + " sha256=" + sb);
            }
        }
    }
}
