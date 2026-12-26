using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>一键打包 Windows 可执行文件。</summary>
    public static class BuildPlayer
    {
        const string OutputDir = "D:/UnityProjects/LumenTrail_Coop_Build";
        const string ExeName = "LumenTrail.exe";

        [MenuItem("Tools/LumenTrail/打包 Windows 版本")]
        public static void Run()
        {
            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s.enabled) scenes.Add(s.path);
            }

            if (scenes.Count == 0)
            {
                Debug.LogError("[Build] Build Settings 中没有启用任何场景");
                EditorApplication.Exit(1);
                return;
            }

            // 主菜单必须在第一位
            scenes.Sort((a, b) =>
            {
                if (a.Contains("MainMenu")) return -1;
                if (b.Contains("MainMenu")) return 1;
                return string.CompareOrdinal(a, b);
            });

            Debug.Log("[Build] 场景顺序：\n  " + string.Join("\n  ", scenes.ToArray()));

            // 最终构建使用 IL2CPP + HybridCLR：先生成桥接/裁剪元数据，热更程序集 LumenTrail.HotCode 不进 AOT。
            HotCodeBuild.ConfigureProject();
            HybridCLR.Commands.PrebuildCommand.GenerateAll();
            // HybridCLR 的 StripAOT 步骤会临时打开“只生成 C++ 解决方案”，必须在真正打包前强制恢复，
            // 否则 BuildPipeline 会返回 Success 但只留下 .sln/工程目录而没有可执行文件。
            EditorUserBuildSettings.buildScriptsOnly = false;
            UnityEditor.WindowsStandalone.UserBuildSettings.createSolution = false;

            var options = new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = OutputDir + "/" + ExeName,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;

            Debug.Log("[Build] 结果: " + summary.result +
                      "  大小: " + (summary.totalSize / 1024f / 1024f).ToString("0.0") + " MB" +
                      "  耗时: " + summary.totalTime.TotalSeconds.ToString("0.0") + " 秒" +
                      "  错误: " + summary.totalErrors);

            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("[Build] 打包失败");
                EditorApplication.Exit(1);
            }
        }
    }
}
