using System;
using System.Reflection;
using TMPro;
using IngameDebugConsole;
using UnityEngine;
using UnityEngine.EventSystems;

namespace LumenTrail
{
    /// <summary>
    /// Ingame Debug Console 的安静接入：运行时实例化包内原版预制体，正常游戏完全不显示浮动按钮/弹窗/日志窗。
    /// 只有主动按 F9 才展开/收起，再按 F9 收起。用于现场排查支付、浏览器、联机、热更，不参与任何玩法逻辑。
    /// 嵌在插件预制体中的调试专用 EventSystem 会被禁用并销毁，避免抢走游戏现有点击事件系统。
    /// </summary>
    public static class DiagnosticConsole
    {
        public static bool Installed { get { return Instance != null; } }
        public static bool IsOpen { get { return Manager != null && Manager.IsLogWindowVisible; } }
        internal static GameObject Instance;
        internal static DebugLogManager Manager;

        public static void Install()
        {
            if (Instance != null || DebugLogManager.Instance != null)
            {
                Manager = DebugLogManager.Instance;
                Instance = Manager != null ? Manager.gameObject : null;
                return;
            }
            var prefab = Resources.Load<GameObject>("IngameDebugConsole");
            if (prefab == null)
            {
                Debug.LogWarning("[Diagnostics] 未找到 IngameDebugConsole 资源；按 F9 的诊断控制台不可用。");
                return;
            }
            EnsureCjkFallback();
            var go = UnityEngine.Object.Instantiate(prefab);
            go.name = "DiagnosticConsole_F9";
            var manager = go.GetComponent<DebugLogManager>();
            if (manager == null)
            {
                UnityEngine.Object.Destroy(go);
                return;
            }
            // 原插件预制体自带 EventSystem（用于它的输入框）。游戏中已有主菜单 EventSystem；移除副本，避免两套输入模块。
            foreach (var es in go.GetComponentsInChildren<EventSystem>(true))
            {
                es.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(es.gameObject);
            }
            var mainEs = UnityEngine.Object.FindObjectOfType<EventSystem>();
            if (mainEs != null) EventSystem.current = mainEs;

            // 原预制体默认会常驻一个圆形日志按钮，并把按键设为反引号；这里改为完全静默、仅 F9 显式开关。
            var t = typeof(DebugLogManager);
            const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
            SetPrivate(t, manager, "startMinimized", true);
            SetPrivate(t, manager, "toggleWithKey", true);
            var visField = t.GetField("popupVisibility", F);
            if (visField != null) visField.SetValue(manager, Enum.ToObject(visField.FieldType, 2)); // PopupVisibility.Never
            SetPrivate(t, manager, "toggleKey", KeyCode.F9);
            manager.PopupEnabled = false;
            Instance = go;
            Manager = manager;
            Debug.Log("[Diagnostics] Ingame Debug Console ready: hidden by default, F9 toggles, popup=off, cjkFallback=" + (cjkFallback != null));
        }

        static void SetPrivate(Type type, object target, string field, object value)
        {
            var f = type.GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) f.SetValue(target, value);
        }

        static TMP_FontAsset cjkFallback;
        static void EnsureCjkFallback()
        {
            // 调试控制台用 TMP 显示日志；默认 LiberationSans 不含中文，会把每条中文日志变成大量缺字警告。
            // 仅为调试控制台的 TMP 添加随包的小体积 Noto Sans SC 子集（约0.6MB，含本项目日志全部字符），
            // 现有 UGUI Text 字体完全不动；不依赖玩家系统安装中文字体。
            if (cjkFallback != null) return;
            try
            {
                var cjkFont = Resources.Load<Font>("DiagnosticCjk");
                if (cjkFont == null) return;
                cjkFallback = TMP_FontAsset.CreateFontAsset(cjkFont);
                if (cjkFallback != null && TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(cjkFallback))
                    TMP_Settings.fallbackFontAssets.Add(cjkFallback);
            }
            catch (Exception ex) { Debug.LogWarning("[Diagnostics] TMP 中文后备字体不可用：" + ex.Message); }
        }
    }
}
