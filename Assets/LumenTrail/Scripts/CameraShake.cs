using Cinemachine;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 相机震动：使用 Cinemachine 虚拟相机上的 CinemachineBasicMultiChannelPerlin（Noise 阶段）。
    /// 不再直接改写 Main Camera 的 transform（那样会被 CinemachineBrain 每帧覆盖，导致冲突/抖动）。
    /// 衰减曲线：m_AmplitudeGain = magnitude * 4 * (timer / duration)^2（在 ShakeNoise 下实测峰值约 magnitude）。
    /// </summary>
    public class CameraShake : MonoBehaviour
    {
        public CinemachineBasicMultiChannelPerlin noise;

        float timer;
        float duration = 0.2f;
        float magnitude;

        void Awake()
        {
            if (noise == null) noise = ResolveNoise();
            if (noise != null) noise.m_AmplitudeGain = 0f;
        }

        CinemachineBasicMultiChannelPerlin ResolveNoise()
        {
            var vcam = FindObjectOfType<CinemachineVirtualCamera>();
            return vcam != null ? vcam.GetCinemachineComponent<CinemachineBasicMultiChannelPerlin>() : null;
        }

        /// <summary>触发震动。参数含义与原 CameraShake 一致：mag=幅度（世界单位），dur=持续时间（秒，不受 timeScale 影响）。</summary>
        public void Shake(float mag, float dur)
        {
            if (noise == null) noise = ResolveNoise();
            magnitude = Mathf.Max(magnitude, mag);
            duration = Mathf.Max(0.01f, dur);
            timer = duration;
            if (noise != null) noise.m_AmplitudeGain = magnitude * 4f;
        }

        void Update()
        {
            if (noise == null) return;

            if (timer <= 0f)
            {
                if (noise.m_AmplitudeGain != 0f) noise.m_AmplitudeGain = 0f;
                magnitude = 0f;
                return;
            }

            timer -= Time.unscaledDeltaTime;
            if (timer <= 0f)
            {
                noise.m_AmplitudeGain = 0f;
                magnitude = 0f;
                return;
            }

            var k = Mathf.Clamp01(timer / duration);
            noise.m_AmplitudeGain = magnitude * 4f * k * k;
        }
    }
}
