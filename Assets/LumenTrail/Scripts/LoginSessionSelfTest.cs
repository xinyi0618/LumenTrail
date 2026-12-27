using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LumenTrail
{
    /// <summary>
    /// 仅 LT_LOGIN_SELFTEST=1 的最终exe回归。使用本机模拟账号服务的临时存档：
    /// 1) timeScale=0 时真实登录成功提示仍按时收尾进入主菜单；
    /// 2) 上传遇到云端新版本冲突后不注销本地账号，真正返回主菜单不再弹登录；
    /// 3) 重新登录后恢复同一账号的云同步。正常启动绝不创建本对象。
    /// </summary>
    public class LoginSessionSelfTest : MonoBehaviour
    {
        string outDir;
        readonly StringBuilder report = new StringBuilder();
        bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_LOGIN_SELFTEST") != "1") return;
            var go = new GameObject("LoginSessionSelfTest"); DontDestroyOnLoad(go); go.AddComponent<LoginSessionSelfTest>();
        }

        void Note(string msg)
        {
            Debug.Log("[LOGINSELFTEST] " + msg);
            report.AppendLine(msg);
            if (!string.IsNullOrEmpty(outDir))
            {
                try { Directory.CreateDirectory(outDir); File.WriteAllText(Path.Combine(outDir, "login_selftest_result.txt"), report.ToString(), Encoding.UTF8); } catch { }
            }
        }

        void Check(bool cond, string what, string detail = "")
        {
            if (!cond) { failed = true; Note("CHECK_FAIL " + what + (detail.Length > 0 ? " " + detail : "")); }
            else Note("CHECK_OK " + what + (detail.Length > 0 ? " " + detail : ""));
        }

        IEnumerator Shot(string name)
        {
            if (string.IsNullOrEmpty(outDir)) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name + ".png"), 1);
            yield return new WaitForEndOfFrame(); yield return null;
        }

        IEnumerator ReloadMainMenu(Action<bool> done)
        {
            bool loaded = false;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> cb = (scene, mode) => { if (scene.name == MainMenu.SceneName) loaded = true; };
            SceneManager.sceneLoaded += cb;
            SceneFlow.Load(MainMenu.SceneName);
            float until = Time.realtimeSinceStartup + 10f;
            while (!loaded && Time.realtimeSinceStartup < until) yield return null;
            SceneManager.sceneLoaded -= cb;
            yield return new WaitForSecondsRealtime(1.0f);
            if (done != null) done(loaded);
        }

        IEnumerator Start()
        {
            outDir = Environment.GetEnvironmentVariable("LT_LOGIN_OUT");
            string mock = Environment.GetEnvironmentVariable("LT_LOGIN_MOCK_URL");
            if (string.IsNullOrEmpty(mock)) mock = "http://127.0.0.1:48001";
            string user = "xinyi";
            yield return new WaitForSecondsRealtime(1.0f);
            var main = FindObjectOfType<MainMenu>();
            var panel = FindObjectOfType<LoginPanel>();
            Note("START user='" + Account.CurrentUser + "' loggedIn=" + Account.IsLoggedIn + " panel=" + (panel != null) + " timescale=" + Time.timeScale + " mock=" + mock);
            if (main == null || panel == null || !panel.gameObject.activeInHierarchy) { Note("RESULT FAIL fresh profile did not show login"); yield return Finish(5); yield break; }

            // 复现旧版卡死条件：暂停返回后 timeScale=0，成功提示用 Invoke(0.5s) 永远等不到执行。
            Time.timeScale = 0f;
            panel.SubmitForSelfTest(user, "MockPass_272!", mock);
            float until = Time.realtimeSinceStartup + 10f;
            while (panel != null && panel.gameObject.activeSelf && Time.realtimeSinceStartup < until) yield return null;
            Check(panel == null || !panel.gameObject.activeInHierarchy, "unscaled login-success dismissal closes panel even at timeScale=0", "timescale=" + Time.timeScale + " realtimeElapsed=0.5s");
            Check(Time.timeScale == 0f, "regression reproduced under frozen scaled clock", "timescale=" + Time.timeScale);
            Check(Account.IsLoggedIn && Account.CurrentUser == user && CloudAccount.IsRemoteSessionActive && CloudAccount.ConnectedUser == user, "successful account sync really enters the account/menu state", "user=" + Account.CurrentUser + " remoteActive=" + CloudAccount.IsRemoteSessionActive + " cloudUser=" + CloudAccount.ConnectedUser);
            Check(CloudAccount.LastStatus.Contains("共享账号已连接"), "mock cloud login handshake succeeded", "status=" + CloudAccount.LastStatus);
            Check(main.RewardAdEntryLabelForTest.Contains("0/3"), "login callback refreshes Star Supply entry from logged-out label", "label=" + main.RewardAdEntryLabelForTest);
            // 收尾断言已完成；为截图把人为冻结的动画时钟恢复（正常首次启动原本就是1）。
            // 恢复后主菜单的进入动画可能触发保存，模拟服务会随即报告冲突；这是下面要验证的另一分支。
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(.65f);
            yield return Shot("login_01_synced_entered_with_timescale_zero");

            // 下一次本地保存触发上传。模拟账号服务（与用户日志同语义）返回 conflict。
            int uploadsBefore = CloudAccount.UploadCount;
            Account.SetInt("LoginSelfTest.ConflictProbe", 1);
            until = Time.realtimeSinceStartup + 10f;
            while (CloudAccount.IsRemoteSessionActive && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(.25f);
            Check(!CloudAccount.IsRemoteSessionActive && CloudAccount.LastError.Contains("其他设备更新"), "mock server conflict detected as designed", "status=" + CloudAccount.LastStatus + " err=" + CloudAccount.LastError + " uploadsBefore=" + uploadsBefore);
            Check(Account.IsLoggedIn && Account.CurrentUser == user && CloudAccount.NeedsReauthentication, "conflict pauses cloud sync but preserves local signed-in identity", "user=" + Account.CurrentUser + " needsReauth=" + CloudAccount.NeedsReauthentication);
            Check(Account.GetInt("LoginSelfTest.ConflictProbe", 0) == 1, "local unsynced progress remains readable after conflict");
            Check(!CloudAccount.RestoreSessionOnStartup() && Account.IsLoggedIn && Account.CurrentUser == user, "startup restore without valid token no longer clears CurrentUser", "user=" + Account.CurrentUser);
            yield return Shot("login_02_conflict_still_inside_account_before_return");

            // 走真正的旧bug路径：暂停/结算遗留timeScale0 → SceneFlow回主菜单，重跑MainMenu.Start。
            Time.timeScale = 0f;
            bool loaded = false;
            yield return ReloadMainMenu(delegate (bool ok) { loaded = ok; });
            var mainAfter = FindObjectOfType<MainMenu>();
            var activePanel = FindObjectOfType<LoginPanel>();
            Check(loaded && mainAfter != null, "real scene return to main menu completed");
            Check(Time.timeScale == 1f, "MainMenu.Start normalizes timescale for interactive UI", "timescale=" + Time.timeScale);
            Check(accountIs(user) && activePanel == null, "return to main menu after conflict keeps account and does not show login", "user=" + Account.CurrentUser + " activePanel=" + (activePanel != null));
            Check(CloudAccount.NeedsReauthentication && CloudAccount.LastStatus.Contains("本机账号"), "degraded state is explicit and local account retained", "status=" + CloudAccount.LastStatus);
            Note("AFTER_RETURN user=" + Account.CurrentUser + " loggedIn=" + Account.IsLoggedIn + " remoteActive=" + CloudAccount.IsRemoteSessionActive + " needsReauth=" + CloudAccount.NeedsReauthentication + " timescale=" + Time.timeScale);
            yield return Shot("login_03_conflict_return_menu_not_kicked");
            if (mainAfter != null) { mainAfter.ApplyTabForTest(MainMenu.Tab.Settings); yield return new WaitForSecondsRealtime(.45f); yield return Shot("login_04_settings_cloud_sync_degraded"); }

            // 用户在设置退出登录后重新登录同一账号（这里用真实回主菜单路径重建登录页）。
            Account.Logout(); yield return new WaitForSecondsRealtime(.2f);
            Check(!Account.IsLoggedIn && !CloudAccount.IsRemoteSessionActive, "explicit logout clears local identity for reauthentication");
            yield return ReloadMainMenu(delegate (bool ok) { loaded = ok; });
            var panel2 = FindObjectOfType<LoginPanel>();
            Check(loaded && panel2 != null && panel2.gameObject.activeInHierarchy, "fresh login panel available after explicit logout");
            if (panel2 == null) { Note("RESULT FAIL no login panel after logout"); yield return Finish(4); yield break; }

            Time.timeScale = 0f; // 再次验证：不依赖场景偶然把时标恢复成1
            panel2.SubmitForSelfTest(user, "MockPass_272!", mock);
            until = Time.realtimeSinceStartup + 10f;
            while (panel2 != null && panel2.gameObject.activeSelf && Time.realtimeSinceStartup < until) yield return null;
            Check(panel2 == null || !panel2.gameObject.activeInHierarchy, "second successful login also dismisses under timeScale=0");
            Check(Account.IsLoggedIn && Account.CurrentUser == user && CloudAccount.IsRemoteSessionActive && !CloudAccount.NeedsReauthentication, "re-login re-establishes active cloud session", "user=" + Account.CurrentUser + " remoteActive=" + CloudAccount.IsRemoteSessionActive + " rev=" + CloudAccount.Revision);
            Time.timeScale = 1f;
            var mainRelogin = FindObjectOfType<MainMenu>();
            Check(mainRelogin != null && mainRelogin.RewardAdEntryLabelForTest.Contains("0/3"), "re-login callback refreshes account-gated menu labels", mainRelogin != null ? "label=" + mainRelogin.RewardAdEntryLabelForTest : "main missing");

            int before2 = CloudAccount.UploadCount;
            Account.SetInt("LoginSelfTest.RecoveredSyncProbe", 1);
            until = Time.realtimeSinceStartup + 10f;
            while ((CloudAccount.UploadCount <= before2 || CloudAccount.IsUploadPending) && Time.realtimeSinceStartup < until) yield return null;
            yield return new WaitForSecondsRealtime(.2f);
            Check(CloudAccount.IsRemoteSessionActive && CloudAccount.UploadCount > before2 && CloudAccount.LastStatus.Contains("已同步"), "a following save uploads successfully after re-login", "status=" + CloudAccount.LastStatus + " uploads=" + CloudAccount.UploadCount);
            Check(!CloudAccount.IsUploadPending && CloudAccount.ConflictCount == 1 && !CloudAccount.NeedsReauthentication, "sync queue recovered and previous conflict was counted once", "pending=" + CloudAccount.IsUploadPending + " conflicts=" + CloudAccount.ConflictCount);
            yield return Shot("login_05_relogin_sync_recovered");
            Note("FINAL user=" + Account.CurrentUser + " remoteActive=" + CloudAccount.IsRemoteSessionActive + " revision=" + CloudAccount.Revision + " uploads=" + CloudAccount.UploadCount + " conflicts=" + CloudAccount.ConflictCount);
            yield return Finish(failed ? 3 : 0);
        }

        static bool accountIs(string user) { return Account.IsLoggedIn && Account.CurrentUser == user; }

        IEnumerator Finish(int code)
        {
            Note("RESULT " + (failed ? "FAIL" : "PASS") + " exit=" + code);
            yield return new WaitForSecondsRealtime(.35f);
            Application.Quit(code);
        }
    }
}
