using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 窗口分辨率 / 全屏设置的统一入口：立即应用并持久化。
    /// 旧逻辑只在“当前不是全屏”时才调用 SetResolution，而且从不把已保存设置应用到启动窗口；
    /// 因此默认全屏（或界面显示已关全屏、实际仍是全屏）时改分辨率不会生效，重启也不恢复。
    /// </summary>
    public static class ScreenSettings
    {
        public const string ResKey = "LumenTrail.ResIdx";
        public const string FullscreenKey = "LumenTrail.Fullscreen";

        public static readonly int[] Widths = { 1920, 1600, 1280, 2560 };
        public static readonly int[] Heights = { 1080, 900, 720, 1440 };

        static bool applied;

        public static int SavedIndex
        {
            get { return Mathf.Clamp(SaveStore.GetGlobalInt(ResKey, 0), 0, Widths.Length - 1); }
        }

        public static bool SavedFullscreen
        {
            get { return SaveStore.GetGlobalInt(FullscreenKey, 1) == 1; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForDomain()
        {
            applied = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyOnLaunch()
        {
            if (Application.isEditor) return;   // 编辑器里不擅自改 Game 视图窗口；Player 启动时生效
            ApplySavedOnce();
        }

        /// <summary>每个进程启动后只应用一次已保存的窗口设置（返回主菜单时不会重置窗口）。</summary>
        public static void ApplySavedOnce()
        {
            if (applied) return;
            applied = true;
            Apply(SavedFullscreen, SavedIndex);
        }

        static void Apply(bool fullscreen, int idx)
        {
            idx = Mathf.Clamp(idx, 0, Widths.Length - 1);
            if (fullscreen)
            {
                var w = Screen.currentResolution.width > 0 ? Screen.currentResolution.width : Display.main.systemWidth;
                var h = Screen.currentResolution.height > 0 ? Screen.currentResolution.height : Display.main.systemHeight;
                Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
                Debug.Log("[Screen] 应用全屏 " + w + "x" + h + "（窗口分辨率记忆 " + Widths[idx] + "x" + Heights[idx] + "）");
            }
            else
            {
                Screen.SetResolution(Widths[idx], Heights[idx], FullScreenMode.Windowed);
                Debug.Log("[Screen] 应用窗口分辨率 " + Widths[idx] + "x" + Heights[idx]);
            }
        }

        /// <summary>切换全屏：立即切换窗口模式并保存；“关全屏”会恢复上一次选择的窗口分辨率。</summary>
        public static void SetFullscreen(bool on)
        {
            SaveStore.SetGlobalInt(FullscreenKey, on ? 1 : 0);
            Apply(on, SavedIndex);
        }

        /// <summary>
        /// 选择窗口分辨率：立即应用并保存。即使当前在全屏，也会直接切到对应窗口，
        /// 并把全屏开关同步为关（不再出现“选了没反应 / 开关与真实窗口不一致”）。
        /// </summary>
        public static void ChooseResolution(int idx)
        {
            idx = Mathf.Clamp(idx, 0, Widths.Length - 1);
            SaveStore.SetGlobalInt(ResKey, idx);
            SaveStore.SetGlobalInt(FullscreenKey, 0);
            Screen.SetResolution(Widths[idx], Heights[idx], FullScreenMode.Windowed);
            Debug.Log("[Screen] 选择窗口分辨率 " + Widths[idx] + "x" + Heights[idx] + "（已切到窗口模式）");
        }
    }
}
