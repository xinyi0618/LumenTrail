using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LumenTrail;

namespace LumenTrail.EditorTools
{
    /// <summary>登录诊断启动器。</summary>
    public static class LoginDiagLauncher
    {
        [MenuItem("Tools/LumenTrail/诊断登录")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity", OpenSceneMode.Single);

            var go = new GameObject("LoginDiagnose");
            go.AddComponent<LoginDiagnose>();

            EditorSceneManager.MarkSceneDirty(scene);
            var tmp = "Assets/Scenes/_LoginDiag.unity";
            EditorSceneManager.SaveScene(scene, tmp);
            EditorSceneManager.OpenScene(tmp, OpenSceneMode.Single);

            EditorApplication.isPlaying = true;
        }
    }
}
