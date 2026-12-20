using Cinemachine;
using UnityEditor;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 生成/加载 Cinemachine 相机震动用的 NoiseSettings 资产：
    /// Resources/Camera/ShakeNoise.asset，Position 噪声（高低两个频率混合）+ 无旋转噪声。
    /// 资产不存在时创建；已存在时保留手调值。
    /// </summary>
    public static class CinematicSetup
    {
        public const string Folder = "Assets/LumenTrail/Resources/Camera";
        public const string NoisePath = Folder + "/ShakeNoise.asset";

        [MenuItem("Tools/LumenTrail/生成 Cinemachine 噪声资产")]
        public static void Run() { EnsureShakeNoise(); }

        public static NoiseSettings EnsureShakeNoise()
        {
            if (!AssetDatabase.IsValidFolder("Assets/LumenTrail/Resources"))
                AssetDatabase.CreateFolder("Assets/LumenTrail", "Resources");
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/LumenTrail/Resources", "Camera");

            var existing = AssetDatabase.LoadAssetAtPath<NoiseSettings>(NoisePath);
            if (existing != null) return existing;

            var noise = ScriptableObject.CreateInstance<NoiseSettings>();

            // 低频摆动 + 高频抖动两层叠加，位置噪声（Perlin 输出 ±0.5×Amplitude）
            noise.PositionNoise = new[]
            {
                new NoiseSettings.TransformNoiseParams
                {
                    X = new NoiseSettings.NoiseParams { Frequency = 11f, Amplitude = 1.2f },
                    Y = new NoiseSettings.NoiseParams { Frequency = 11f, Amplitude = 1.2f },
                    Z = new NoiseSettings.NoiseParams { Frequency = 11f, Amplitude = 0f }
                },
                new NoiseSettings.TransformNoiseParams
                {
                    X = new NoiseSettings.NoiseParams { Frequency = 26f, Amplitude = 0.45f },
                    Y = new NoiseSettings.NoiseParams { Frequency = 26f, Amplitude = 0.45f },
                    Z = new NoiseSettings.NoiseParams { Frequency = 26f, Amplitude = 0f }
                }
            };
            noise.OrientationNoise = new NoiseSettings.TransformNoiseParams[0];

            AssetDatabase.CreateAsset(noise, NoisePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Cinematic] 生成 ShakeNoise.asset");
            return noise;
        }
    }
}
