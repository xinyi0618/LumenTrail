using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// Built-in 渲染管线的后处理（Post Processing Stack v2）：
    ///   - Bloom 泛光（让灯、光屑、光晕发亮）
    ///   - Vignette 暗角（压暗画面四周，聚焦中心）
    ///   - ColorGrading（ACES/Neutral 色调映射）
    /// 生成一个共享的全局 Profile，并给每个关卡的主相机挂 PostProcessLayer + 全局 PostProcessVolume。
    /// </summary>
    public static class PostFxSetup
    {
        public const string Folder = "Assets/LumenTrail/Resources/PostFX";
        public const string ProfilePath = Folder + "/LumenLevelPostFX.asset";
        public const string PackageResourcesPath = "Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset";

        [MenuItem("Tools/LumenTrail/重建后处理 Profile")]
        public static PostProcessProfile RebuildProfile()
        {
            if (!AssetDatabase.IsValidFolder("Assets/LumenTrail/Resources"))
                AssetDatabase.CreateFolder("Assets/LumenTrail", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/LumenTrail/Resources", "PostFX");

            if (File.Exists(ProfilePath)) AssetDatabase.DeleteAsset(ProfilePath);

            var profile = ScriptableObject.CreateInstance<PostProcessProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);

            // ---- Bloom：只让最亮的部分泛光。阈值 <1，像素画的灯/火花/亮星会有一圈柔光。
            var bloom = profile.AddSettings<Bloom>();
            bloom.enabled.value = true;
            bloom.intensity.value = 4.2f;
            bloom.threshold.value = 0.68f;
            bloom.softKnee.value = 0.6f;
            bloom.diffusion.value = 6.8f;
            bloom.anamorphicRatio.value = 0f;
            bloom.color.value = new Color(1f, 0.93f, 0.82f);
            bloom.fastMode.value = false;
            bloom.dirtIntensity.value = 0f;
            AssetDatabase.AddObjectToAsset(bloom, profile);

            // ---- Vignette：四周轻微暗角（深蓝黑，不压中心）。
            var vignette = profile.AddSettings<Vignette>();
            vignette.enabled.value = true;
            vignette.mode.value = VignetteMode.Classic;
            vignette.color.value = new Color(0.01f, 0.015f, 0.045f, 1f);
            vignette.center.value = new Vector2(0.5f, 0.5f);
            vignette.intensity.value = 0.30f;
            vignette.smoothness.value = 0.42f;
            vignette.roundness.value = 1f;
            vignette.rounded.value = false;
            AssetDatabase.AddObjectToAsset(vignette, profile);

            // ---- ColorGrading：HDR 模式下启用 Neutral 色调映射（柔和压缩高光，不偏色）。
            var grading = profile.AddSettings<ColorGrading>();
            grading.enabled.value = true;
            grading.gradingMode.value = GradingMode.HighDefinitionRange;
            grading.tonemapper.value = Tonemapper.Neutral;
            grading.postExposure.value = 0.10f;
            grading.contrast.value = 5f;
            grading.saturation.value = 6f;
            grading.temperature.value = 0f;
            grading.tint.value = 0f;
            AssetDatabase.AddObjectToAsset(grading, profile);

            // 关键：代码创建的 ParameterOverride 默认 overrideState=false，
            // Volume 混合时会忽略这些值（Bloom 强度会退回 0）。必须显式全部开启 override。
            bloom.SetAllOverridesTo(true);
            vignette.SetAllOverridesTo(true);
            grading.SetAllOverridesTo(true);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PostFX] Profile 已生成: " + ProfilePath + "  (Bloom intensity=" + bloom.intensity.value + ", Vignette intensity=" + vignette.intensity.value + ", ToneMapping=" + grading.tonemapper.value + ")");
            return profile;
        }

        public static PostProcessProfile EnsureProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(ProfilePath);
            if (profile == null) profile = RebuildProfile();
            return profile;
        }

        /// <summary>给主相机添加后处理层，并把 package 自带的 PostProcessResources 序列化到 m_Resources。</summary>
        public static PostProcessLayer AttachToCamera(GameObject camGo, PostProcessProfile profile)
        {
            var layer = camGo.AddComponent<PostProcessLayer>();
            var resources = AssetDatabase.LoadAssetAtPath<PostProcessResources>(PackageResourcesPath);
            if (resources == null) Debug.LogError("[PostFX] 找不到 PostProcessResources: " + PackageResourcesPath);

            // m_Resources 是 private [SerializeField]，用 SerializedObject 写。
            var so = new SerializedObject(layer);
            var resProp = so.FindProperty("m_Resources");
            if (resProp != null) resProp.objectReferenceValue = resources;
            else Debug.LogError("[PostFX] PostProcessLayer.m_Resources 字段不存在（包版本不匹配）");
            so.ApplyModifiedPropertiesWithoutUndo();

            layer.volumeTrigger = camGo.transform;
            layer.volumeLayer = -1;                 // 所有层
            layer.antialiasingMode = PostProcessLayer.Antialiasing.None;   // 像素画不要抗锯齿
            layer.stopNaNPropagation = true;
            layer.finalBlitToCameraTarget = false;
            EditorUtility.SetDirty(layer);

            // 全局 Volume（单独 GameObject 方便检查；isGlobal=true 不需要 Collider）
            var volGo = new GameObject("PostFX Volume");
            volGo.transform.SetParent(camGo.transform.parent, false);
            var vol = volGo.AddComponent<PostProcessVolume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.weight = 1f;
            vol.blendDistance = 0f;
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(vol);

            if (profile == null) Debug.LogError("[PostFX] profile 为空");
            return layer;
        }
    }
}
