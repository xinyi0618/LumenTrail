using System;
using UnityEditor;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 生成项目里实际使用的材质资源（.mat）：
    ///   Mat_PulseGlow  → 拾取物/光屑/灯芯 呼吸发光（LumenTrail/PulseGlow）
    ///   Mat_LavaFlow   → 第五关熔岩 流动纹理（LumenTrail/LavaFlow）
    ///   Mat_Starfield  → 相机背景 星空渐变（LumenTrail/Backdrop）
    /// 材质放在 Resources/Materials 下，运行时由 LumenFx 按名字加载。
    /// </summary>
    public static class VisualFxSetup
    {
        const string Folder = "Assets/LumenTrail/Resources/Materials";

        [MenuItem("Tools/LumenTrail/生成视觉材质")]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder("Assets/LumenTrail/Resources"))
                AssetDatabase.CreateFolder("Assets/LumenTrail", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/LumenTrail/Resources", "Materials");

            var ok = 0;

            ok += Make("Mat_PulseGlow", "LumenTrail/PulseGlow", m =>
            {
                m.SetColor("_Color", Color.white);
                m.SetFloat("_PulseSpeed", 2.4f);
                m.SetFloat("_PulseMin", 0.78f);
                m.SetFloat("_PulseMax", 1.35f);
                m.SetFloat("_Boost", 0.65f);
            });

            ok += Make("Mat_LavaFlow", "LumenTrail/LavaFlow", m =>
            {
                m.SetColor("_DeepColor", new Color(0.45f, 0.06f, 0.02f, 1f));
                m.SetColor("_HotColor", new Color(1.0f, 0.62f, 0.18f, 1f));
                m.SetColor("_EmberColor", new Color(1.0f, 0.90f, 0.55f, 1f));
                m.SetFloat("_FlowSpeed", 1.15f);
                m.SetFloat("_Scale", 1.35f);
            });

            ok += Make("Mat_Starfield", "LumenTrail/Backdrop", m =>
            {
                m.SetColor("_TopColor", new Color(0.055f, 0.068f, 0.165f, 1f));
                m.SetColor("_BottomColor", new Color(0.085f, 0.105f, 0.235f, 1f));
                m.SetColor("_NebulaColor", new Color(0.20f, 0.24f, 0.52f, 1f));
                m.SetFloat("_NebulaAmount", 0.35f);
                m.SetFloat("_StarAmount", 0.55f);
                m.SetFloat("_Twinkle", 1.2f);
            });

            ok += Make("Mat_GlowAura", "LumenTrail/GlowAura", m =>
            {
                m.SetColor("_Color", new Color(1f, 0.85f, 0.5f, 0.5f));
                m.SetFloat("_Falloff", 2.2f);
            });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VisualFx] 材质生成完成: " + ok + "/4");
        }

        static int Make(string name, string shaderName, Action<Material> cfg)
        {
            var sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogError("[VisualFx] 找不到着色器 " + shaderName);
                return 0;
            }

            var path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = sh;
            }

            cfg(m);
            EditorUtility.SetDirty(m);
            Debug.Log("[VisualFx] " + path + " -> " + shaderName);
            return 1;
        }
    }
}
