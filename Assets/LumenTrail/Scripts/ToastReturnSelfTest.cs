using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 仅 LT_TOAST_SELFTEST=1 的最终exe回归：验证主菜单初始没有空ToastPanel，
    /// 非空提示仍正常显示/淡出，空字符串被忽略；真实进关→暂停面板“返回主菜单”→新主菜单无空辉光框。
    /// </summary>
    public class ToastReturnSelfTest : MonoBehaviour
    {
        readonly StringBuilder report = new StringBuilder();
        string outDir;
        bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_TOAST_SELFTEST") != "1") return;
            var go = new GameObject("ToastReturnSelfTest"); DontDestroyOnLoad(go); go.AddComponent<ToastReturnSelfTest>();
        }

        void Note(string s)
        {
            Debug.Log("[TOASTSELFTEST] " + s); report.AppendLine(s);
            if (!string.IsNullOrEmpty(outDir))
            {
                try { Directory.CreateDirectory(outDir); File.WriteAllText(Path.Combine(outDir, "toast_selftest_result.txt"), report.ToString(), Encoding.UTF8); } catch { }
            }
        }

        void Check(bool ok, string what, string detail = "")
        {
            if (!ok) failed = true;
            Note((ok ? "CHECK_OK " : "CHECK_FAIL ") + what + (detail.Length > 0 ? " " + detail : ""));
        }

        IEnumerator Shot(string name)
        {
            if (string.IsNullOrEmpty(outDir)) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name + ".png"), 1);
            yield return new WaitForEndOfFrame(); yield return null;
        }

        IEnumerator WaitReal(float sec) { yield return new WaitForSecondsRealtime(sec); }

        static ToastPanel FindToast() { return FindObjectsOfType<ToastPanel>(true).FirstOrDefault(); }

        static string TextOf(Component c)
        {
            if (c == null) return "";
            return string.Join(" | ", c.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray());
        }

        IEnumerator Start()
        {
            outDir = Environment.GetEnvironmentVariable("LT_TOAST_OUT");
            yield return WaitReal(1.25f);
            var main = FindObjectOfType<MainMenu>();
            var toast = FindToast();
            Note("START main=" + (main != null) + " toastPanel=" + (toast != null) + " active=" + (toast != null && toast.gameObject.activeInHierarchy) + " unscaled=" + Time.unscaledTime.ToString("0.00"));
            if (main == null || toast == null) { Note("RESULT FAIL bootstrap"); yield return Finish(5); yield break; }
            Check(!toast.gameObject.activeInHierarchy && !toast.IsVisible, "fresh main menu ToastPanel exists but is hidden (no empty rounded glow bar)", "active=" + toast.gameObject.activeInHierarchy + " text='" + TextOf(toast) + "'");
            yield return Shot("toast_return_01_menu_idle_no_empty_box");

            // 正确的文字提示必须继续正常显示并自动淡出；修复不能把功能一起禁掉。
            main.ShowPanelToast("提示自检：这是一条正常文字");
            yield return null;
            Check(toast.IsVisible && toast.gameObject.activeInHierarchy && TextOf(toast).Contains("这是一条正常文字"), "non-empty UiManager toast still shows real text", "text=" + TextOf(toast));
            yield return WaitReal(.16f);
            yield return Shot("toast_return_02_nonempty_real_text_toast_works");
            yield return WaitReal(2.8f);
            Check(!toast.IsVisible && !toast.gameObject.activeInHierarchy, "real non-empty toast still auto-fades and hides", "active=" + toast.gameObject.activeInHierarchy);

            // 任何调用方传空字符串/空白都不允许点亮底板。
            main.ShowPanelToast(""); yield return null;
            Check(!toast.IsVisible, "empty toast request stays hidden");
            main.ShowPanelToast("  　"); yield return null;
            Check(!toast.IsVisible, "whitespace-only toast request stays hidden");
            Note("AFTER_EMPTY_GUARD active=" + toast.gameObject.activeInHierarchy + " alpha=" + (toast.GetComponent<CanvasGroup>() != null ? toast.GetComponent<CanvasGroup>().alpha.ToString("0.00") : "n/a"));

            // 真实进关，再从游戏内暂停菜单的实际“返回主菜单”按钮退出。
            main.ApplyTabForTest(MainMenu.Tab.Levels); yield return WaitReal(.3f);
            var startGo = GameObject.Find("StartBtn");
            var startBtn = startGo != null ? startGo.GetComponent<Button>() : null;
            Check(startBtn != null, "real Start button available");
            if (startBtn == null) { Note("RESULT FAIL no start button"); yield return Finish(4); yield break; }
            startBtn.onClick.Invoke();
            float until = Time.realtimeSinceStartup + 9f;
            while (GameManager.Instance == null && Time.realtimeSinceStartup < until) yield return null;
            Check(GameManager.Instance != null, "actual level loaded");
            if (GameManager.Instance == null) { Note("RESULT FAIL level"); yield return Finish(4); yield break; }
            yield return WaitReal(2.05f);

            var gm = GameManager.Instance;
            gm.TogglePause(); yield return WaitReal(.3f);
            Check(gm.IsPaused, "actual pause menu opened in level");
            Button returnBtn = null;
            foreach (var b in FindObjectsOfType<Button>(true))
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                string label = TextOf(b);
                if (label.Contains("返回主菜单")) { returnBtn = b; break; }
            }
            Check(returnBtn != null, "real in-game pause button '返回主菜单' found");
            if (returnBtn == null) { Note("RESULT FAIL return button"); yield return Finish(4); yield break; }
            Note("PAUSE_RETURN button='" + TextOf(returnBtn) + "' gmPaused=" + gm.IsPaused);
            bool loaded = false;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> cb = (scene, mode) => { if (scene.name == MainMenu.SceneName) loaded = true; };
            SceneManager.sceneLoaded += cb;
            returnBtn.onClick.Invoke();
            until = Time.realtimeSinceStartup + 10f;
            while (!loaded && Time.realtimeSinceStartup < until) yield return null;
            SceneManager.sceneLoaded -= cb;
            Check(loaded, "SceneFlow returned to MainMenu after real pause-menu button click");
            yield return WaitReal(.18f);

            var main2 = FindObjectOfType<MainMenu>();
            var panels2 = FindObjectsOfType<ToastPanel>(true);
            var toast2 = panels2.FirstOrDefault();
            Note("AFTER_RETURN main=" + (main2 != null) + " panels=" + panels2.Length + " active=" + (toast2 != null && toast2.gameObject.activeInHierarchy) + " alpha=" + (toast2 != null && toast2.GetComponent<CanvasGroup>() != null ? toast2.GetComponent<CanvasGroup>().alpha.ToString("0.00") : "n/a") + " timescale=" + Time.timeScale);
            Check(main2 != null && main2 != main, "new main menu instance loaded");
            Check(panels2.Length == 1 && toast2 != null && !toast2.gameObject.activeInHierarchy && !toast2.IsVisible, "after real level exit no empty ToastPanel or glow box is active", "panels=" + panels2.Length + " active=" + (toast2 != null && toast2.gameObject.activeInHierarchy));
            Check(string.IsNullOrEmpty(TextOf(toast2).Trim()), "hidden panel contains no stray message text");
            yield return Shot("toast_return_03_after_real_pause_exit_no_empty_box");
            // 旧bug会持续约2.1真实秒；返回后多采样几次确认不是恰好在淡出发黑之间。
            yield return WaitReal(.5f);
            Check(toast2 != null && !toast2.gameObject.activeInHierarchy, "still no empty glow half a second after return");
            yield return WaitReal(.75f);
            Check(toast2 != null && !toast2.gameObject.activeInHierarchy, "still no empty glow around1.25 seconds after return (old ghost lasted~2.1s)");
            yield return Shot("toast_return_04_after_return_still_clean");
            Note("RESULT " + (failed ? "FAIL" : "PASS"));
            yield return Finish(failed ? 3 : 0);
        }

        IEnumerator Finish(int code)
        {
            yield return new WaitForSecondsRealtime(.35f);
            Application.Quit(code);
        }
    }
}
