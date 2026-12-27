using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using Coffee.UIEffects;
using Coffee.UIExtensions;
using IngameDebugConsole;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 仅当显式设置 LT_POLISH_SELFTEST=1 时运行的最终 exe 冒烟脚本；正常启动完全不创建、不执行。
    /// 用途：在 IL2CPP 成品中确认 PrimeTween、UIEffect、UIParticle、F9 诊断控制台真实加载并工作。
    /// </summary>
    public class UiPolishSelfTest : MonoBehaviour
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_POLISH_SELFTEST") != "1") return;
            var go = new GameObject("UiPolishSelfTest_EnvGated"); DontDestroyOnLoad(go); go.AddComponent<UiPolishSelfTest>();
        }
        static string Shot(string dir, string name) { ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"), 1); return name; }

        IEnumerator Start()
        {
            string dir = Environment.GetEnvironmentVariable("LT_POLISH_DIR") ?? Application.persistentDataPath;
            Directory.CreateDirectory(dir);
            var sb = new StringBuilder();
            sb.AppendLine("BUILT_EXE_PLUGIN_SELFTEST " + Application.version + " unity=" + Application.unityVersion + " platform=" + Application.platform + " dataPath=" + Application.dataPath);
            SceneManager.LoadScene("MainMenu");
            yield return new WaitForSecondsRealtime(1.8f);
            foreach (var lp in FindObjectsOfType<LoginPanel>(true)) lp.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(.35f);
            var menu = FindObjectOfType<MainMenu>();
            int activeEs = 0; foreach (var es in FindObjectsOfType<EventSystem>(true)) if (es.gameObject.activeInHierarchy) activeEs++;
            sb.AppendLine("MAIN theme=" + HotUpdateRuntime.ActiveVersion + " overrides=" + HotUpdateRuntime.OverrideCount + " menu=" + (menu != null) + " diagnosticsInstalled=" + DiagnosticConsole.Installed + " consoleOpen=" + DiagnosticConsole.IsOpen + " popupEnabled=" + (DiagnosticConsole.Manager != null ? DiagnosticConsole.Manager.PopupEnabled.ToString() : "n/a") + " activeEventSystems=" + activeEs);
            Shot(dir, "exe_01_main"); yield return new WaitForSecondsRealtime(.25f);

            menu.ApplyTabForTest(MainMenu.Tab.Codex);
            yield return new WaitForSecondsRealtime(.22f);
            sb.AppendLine("CODEX_AT_220MS revealGroups=" + GameObject.Find("CodexBox").GetComponentsInChildren<CanvasGroup>(true).Length + " (mid-reveal expected alpha<1 if PrimeTween active)");
            yield return new WaitForSecondsRealtime(1.1f);
            var box = GameObject.Find("CodexBox");
            var groups = box.GetComponentsInChildren<CanvasGroup>(true); float minA = 1f, maxErr = 0f; foreach (var g in groups) { minA = Mathf.Min(minA, g.alpha); maxErr = Mathf.Max(maxErr, Mathf.Abs(g.transform.localScale.x - 1f)); }
            int gray = 0; foreach (var fx in box.GetComponentsInChildren<UIEffect>(true)) if (fx.toneFilter == ToneFilter.Grayscale) gray++;
            var sc = box.GetComponentInChildren<ScrollRect>(true); var ba = box.GetComponentInChildren<Scrollbar>(true);
            sb.AppendLine("CODEX_SETTLED groups=" + groups.Length + " minAlpha=" + minA.ToString("F3") + " maxScaleErr=" + maxErr.ToString("F4") + " grayscaleLocked=" + gray + " scrollVertical=" + (sc != null && sc.vertical) + " rail=" + (ba != null && ba.handleRect != null));
            Shot(dir, "exe_02_codex_settled"); yield return new WaitForSecondsRealtime(.35f);

            var shop = ShopPanel.Open(menu.transform, delegate { }, delegate { });
            yield return new WaitForSecondsRealtime(1.30f);
            var canvas = GameObject.Find("ShopCanvas"); var effects = canvas.GetComponentsInChildren<UIEffect>(true); UIEffect rim = null; foreach (var fx in effects) if (fx.edgeMode == EdgeMode.Shiny || fx.edgeMode == EdgeMode.None) { if (fx.GetComponent<Graphic>() != null) rim = fx; }
            int cardAlpha = 0; foreach (Transform t in canvas.transform) if (t.name == "Content") foreach (Transform ch in t.Find("Page")) if (ch.name.StartsWith("Recharge")) cardAlpha++;
            sb.AppendLine("SHOP rootAlpha=" + canvas.GetComponent<CanvasGroup>().alpha.ToString("F3") + " revealCanvasGroups=" + canvas.GetComponentsInChildren<CanvasGroup>(true).Length + " rechargeCards=" + cardAlpha + " uiEffectCount=" + effects.Length);
            Shot(dir, "exe_03_shop_settled"); yield return new WaitForSecondsRealtime(.3f);

            // 仅改内存镜像以触发真实 RefreshHeader 到账分支；不写账本文件、不请求服务。
            var tShop = typeof(ShopPanel); var wallet = tShop.GetField("wallet", F).GetValue(shop); var pill = (RectTransform)tShop.GetField("walletPill", F).GetValue(shop);
            var pf = wallet.GetType().GetField("points"); int old = (int)pf.GetValue(wallet); tShop.GetField("lastShownPoints", F).SetValue(shop, old); pf.SetValue(wallet, old + 10); tShop.GetMethod("RefreshHeader", F).Invoke(shop, null);
            var burst = pill.Find("UiRewardSparkle"); var ui = burst != null ? burst.GetComponent<UIParticle>() : null; var ps = burst != null ? burst.Find("SparkParticles")?.GetComponent<ParticleSystem>() : null;
            yield return null; yield return null;
            sb.AppendLine("REWARD header=" + ((Text)tShop.GetField("headerPoints", F).GetValue(shop)).text + " pulseScale=" + pill.localScale.x.ToString("F3") + " burst=" + (burst != null) + " ui=" + (ui != null) + " psAlive=" + (ps != null ? ps.particleCount : -1) + " burstChildren=" + (burst != null ? burst.childCount : -1));
            Shot(dir, "exe_04_reward_spark"); yield return new WaitForSecondsRealtime(.30f);
            yield return new WaitForSecondsRealtime(1.35f);
            sb.AppendLine("REWARD_AFTER_1_65S burstExists=" + (pill.Find("UiRewardSparkle") != null) + " pulseScale=" + pill.localScale.x.ToString("F3"));

            if (DiagnosticConsole.Manager != null)
            {
                DiagnosticConsole.Manager.ShowLogWindow();
                yield return new WaitForSecondsRealtime(.45f);
                sb.AppendLine("DEBUG_SHOWN open=" + DiagnosticConsole.IsOpen + " popupEnabled=" + DiagnosticConsole.Manager.PopupEnabled);
                Shot(dir, "exe_05_debug_console"); yield return new WaitForSecondsRealtime(.35f);
                DiagnosticConsole.Manager.HideLogWindow(); yield return new WaitForSecondsRealtime(.25f);
                sb.AppendLine("DEBUG_HIDDEN open=" + DiagnosticConsole.IsOpen);
            }
            // ---- LAN page: actual validation Toast must stay below P2 panel and above footer.
            Destroy(shop.gameObject);
            yield return new WaitForSecondsRealtime(.25f);
            menu.ApplyTabForTest(MainMenu.Tab.Lan);
            yield return new WaitForSecondsRealtime(1.05f);
            typeof(MainMenu).GetMethod("ShowToast", F).Invoke(menu, new object[] { "请输入房主告诉你的 4 位数字房间号（1000~9999）" });
            yield return new WaitForSecondsRealtime(.22f);
            var p2 = GameObject.Find("P2Panel").GetComponent<RectTransform>();
            var toast = GameObject.Find("Toast").GetComponent<RectTransform>();
            var hint = p2.Find("P2Hint").GetComponent<Text>();
            var toastText = toast.GetComponentInChildren<Text>(true);
            float scale = Screen.width / 1920f;
            Func<RectTransform, string> b = r => { var c = new Vector3[4]; r.GetWorldCorners(c); return string.Format("x={0:F0}..{1:F0} y={2:F0}..{3:F0}", c[0].x / scale, c[2].x / scale, (Screen.height - c[2].y) / scale, (Screen.height - c[0].y) / scale); };
            sb.AppendLine("LAN p2=" + b(p2) + " toast=" + b(toast) + " fontSize=" + toastText.fontSize + " prefW=" + toastText.preferredWidth.ToString("F0") + " prefH=" + toastText.preferredHeight.ToString("F0") + " p2Hint='" + hint.text + "'");
            Shot(dir, "exe_06_lan_invalid_toast"); yield return new WaitForSecondsRealtime(.35f);
            // ---- Levels page: locked-level warning must not cover the start button.
            int locked = -1;
            for (int i = 0; i < LevelCatalog.LevelCount; i++) if (!LevelCatalog.Unlocked(i)) { locked = i; break; }
            if (locked >= 0)
            {
                typeof(MainMenu).GetField("selLevel", F).SetValue(menu, locked);
                menu.ApplyTabForTest(MainMenu.Tab.Levels);
                yield return new WaitForSecondsRealtime(1.05f);
                var start = GameObject.Find("StartBtn").GetComponent<Button>();
                start.onClick.Invoke();
                yield return new WaitForSecondsRealtime(.22f);
                sb.AppendLine("LEVELS start=" + b(start.GetComponent<RectTransform>()) + " toast=" + b(toast) + " fontSize=" + toastText.fontSize + " prefW=" + toastText.preferredWidth.ToString("F0") + " prefH=" + toastText.preferredHeight.ToString("F0") + " text='" + toastText.text + "'");
                Shot(dir, "exe_07_levels_locked_warning"); yield return new WaitForSecondsRealtime(.35f);
            }
            else sb.AppendLine("LEVELS skipped: all levels unlocked in this test profile");
            File.WriteAllText(Path.Combine(dir, "built_plugin_selftest.txt"), sb.ToString(), Encoding.UTF8);
            Application.Quit(0);
        }
    }
}
