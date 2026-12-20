using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace LumenTrail
{
    /// <summary>
    /// 登录流程诊断：在真实运行环境中检查每个环节。
    /// </summary>
    public class LoginDiagnose : MonoBehaviour
    {
        public string reportPath = "D:/UnityProjects/login_diag.txt";

        readonly StringBuilder sb = new StringBuilder();
        float timer = 1.5f;
        bool done;
        int frame;

        void Start()
        {
            sb.AppendLine("=== 登录流程诊断 ===");
            sb.AppendLine("场景: " + SceneManager.GetActiveScene().name);
            sb.AppendLine();

            // JSON 存档
            sb.AppendLine("[SaveStore]");
            sb.AppendLine("  File = " + SaveStore.FilePath);
            sb.AppendLine("  Exists = " + System.IO.File.Exists(SaveStore.FilePath) + "  Bytes = " + (System.IO.File.Exists(SaveStore.FilePath) ? new System.IO.FileInfo(SaveStore.FilePath).Length : 0));
            sb.AppendLine("  LoadNote = " + SaveStore.LastLoadMessage);
            sb.AppendLine();

            // Account 状态
            sb.AppendLine("[Account]");
            sb.AppendLine("  IsLoggedIn = " + Account.IsLoggedIn);
            sb.AppendLine("  CurrentUser = '" + Account.CurrentUser + "'");
            sb.AppendLine("  AllUsers = " + Account.AllUsers().Length + " 个");
            sb.AppendLine("  存档路径 = " + SaveStore.FilePath);
            sb.AppendLine();
        }

        void Update()
        {
            if (done) return;

            frame++;
            timer -= Time.deltaTime;
            if (timer > 0f) return;

            done = true;

            // 检查面板
            sb.AppendLine("[" + frame + " 帧后]");

            var panels = FindObjectsOfType<LoginPanel>(true);
            sb.AppendLine("  LoginPanel 实例: " + panels.Length);

            var allCanvases = FindObjectsOfType<Canvas>(true);
            sb.AppendLine("  Canvas 总数（含未激活）: " + allCanvases.Length);

            foreach (var c in allCanvases)
            {
                var go = c.gameObject;
                sb.AppendLine("    " + c.name +
                              "  active=" + go.activeInHierarchy +
                              "  order=" + c.sortingOrder +
                              "  enabled=" + c.enabled);

                if (c.name == "LoginCanvas")
                {
                    var inputs = c.GetComponentsInChildren<InputField>(true);
                    var buttons = c.GetComponentsInChildren<Button>(true);
                    var texts = c.GetComponentsInChildren<Text>(true);
                    sb.AppendLine("      输入框=" + inputs.Length + " 按钮=" + buttons.Length + " 文本=" + texts.Length);

                    foreach (var t in texts)
                        if (!string.IsNullOrEmpty(t.text))
                            sb.AppendLine("      Text: '" + t.text + "'");
                }
            }

            // MainMenu 状态
            var menu = FindObjectOfType<MainMenu>();
            sb.AppendLine();
            sb.AppendLine("  MainMenu 实例: " + (menu != null));

            if (menu != null)
            {
                var menuGo = menu.gameObject;
                sb.AppendLine("  MainMenu GameObject active: " + menuGo.activeInHierarchy);
            }

            // 结论
            sb.AppendLine();
            sb.AppendLine("[结论]");
            var loginExist = panels.Length > 0;
            if (Account.IsLoggedIn)
                sb.AppendLine("  已登录（不需要登录面板）→ 用户: " + Account.CurrentUser);
            else if (loginExist)
                sb.AppendLine("  未登录且登录面板已创建 → 应该能看到");
            else
                sb.AppendLine("  !! 未登录但没有登录面板 → ShowLogin 没被调用");

            try { System.IO.File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8); } catch { }
            Debug.Log("[LoginDiagnose] 完成");

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            UnityEditor.EditorApplication.Exit(0);
#else
            Application.Quit();
#endif
        }
    }
}
