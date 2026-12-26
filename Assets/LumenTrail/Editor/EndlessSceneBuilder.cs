#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LumenTrail.EditorTools
{
    /// <summary>生成独立无尽跑酷场景并登记到 Build Settings（世界、角色、UI 均由 EndlessRunner 运行时搭建）。</summary>
    public static class EndlessSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/LumenTrail_Endless.unity";

        [MenuItem("Tools/LumenTrail/生成无尽跑酷场景")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("EndlessRunner");
            go.AddComponent<EndlessRunner>();
            EditorSceneManager.SaveScene(scene, ScenePath);

            var list = new List<EditorBuildSettingsScene>();
            var exists = false;
            foreach (var s in EditorBuildSettings.scenes)
            {
                if (s.path == ScenePath) { exists = true; list.Add(new EditorBuildSettingsScene(ScenePath, true)); }
                else list.Add(s);
            }
            if (!exists) list.Add(new EditorBuildSettingsScene(ScenePath, true));
            // 主菜单必须排第一位；其余保持既有顺序，无尽场景放在最后。
            list.Sort(delegate(EditorBuildSettingsScene a, EditorBuildSettingsScene b)
            {
                if (a.path.Contains("MainMenu")) return -1;
                if (b.path.Contains("MainMenu")) return 1;
                if (a.path == ScenePath && b.path != ScenePath) return 1;
                if (b.path == ScenePath && a.path != ScenePath) return -1;
                return string.CompareOrdinal(a.path, b.path);
            });
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[EndlessSceneBuilder] 已生成 " + ScenePath + "，Build Settings 场景数=" + EditorBuildSettings.scenes.Length);
        }
    }
}
#endif
