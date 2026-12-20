using UnityEngine;
using UnityEngine.Audio;

namespace LumenTrail
{
    /// <summary>
    /// AudioMixer 入口：加载 Resources/Audio/LumenTrailMixer（Master → BGM / SFX 三个组），
    /// 暴露参数 MasterVolume / BgmVolume / SfxVolume 控制音量。
    /// 找不到 Mixer 资产时回退到旧的 AudioListener.volume 控制，不影响游戏。
    /// </summary>
    public static class LumenAudio
    {
        static AudioMixer mixer;
        static AudioMixerGroup bgmGroup, sfxGroup;
        static bool tried;

        public static AudioMixerGroup BgmGroup { get { Ensure(); return bgmGroup; } }
        public static AudioMixerGroup SfxGroup { get { Ensure(); return sfxGroup; } }

        public static void Ensure()
        {
            if (tried) return;
            tried = true;
            mixer = Resources.Load<AudioMixer>("Audio/LumenTrailMixer");
            if (mixer == null) return;

            var bg = mixer.FindMatchingGroups("BGM");
            var sf = mixer.FindMatchingGroups("SFX");
            if (bg.Length > 0) bgmGroup = bg[0];
            if (sf.Length > 0) sfxGroup = sf[0];

            // 音量完全交给 Mixer：把旧的全局 AudioListener 音量恢复为 1，避免双重衰减
            AudioListener.volume = 1f;
            ApplySaved();
        }

        /// <summary>把 JSON 存档（全局设置）里保存的三个音量应用到 Mixer 的暴露参数。</summary>
        public static void ApplySaved()
        {
            Ensure();
            SetMaster(SaveStore.GetGlobalFloat("LumenTrail.Volume", 0.8f));
            SetBgm(SaveStore.GetGlobalFloat("LumenTrail.BgmVolume", 0.75f));
            SetSfx(SaveStore.GetGlobalFloat("LumenTrail.SfxVolume", 0.85f));
        }

        static float ToDb(float v)
        {
            return v <= 0.0001f ? -80f : Mathf.Clamp(Mathf.Log10(v) * 20f, -80f, 0f);
        }

        public static void SetMaster(float v)
        {
            Ensure();
            if (mixer != null) mixer.SetFloat("MasterVolume", ToDb(v));
            else AudioListener.volume = Mathf.Clamp01(v);
        }

        public static void SetBgm(float v)
        {
            Ensure();
            if (mixer != null) mixer.SetFloat("BgmVolume", ToDb(v));
        }

        public static void SetSfx(float v)
        {
            Ensure();
            if (mixer != null) mixer.SetFloat("SfxVolume", ToDb(v));
        }

        /// <summary>返回当前 Mixer 暴露参数的值（用于自检/调试），失败返回 false。</summary>
        public static bool GetExposed(string name, out float value)
        {
            Ensure();
            value = 0f;
            return mixer != null && mixer.GetFloat(name, out value);
        }
    }
}
