using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>仅环境变量 LT_LAN_PROBE=host|client 启用的联机自检；正常启动完全不会创建，不参与用户联机逻辑。</summary>
    public class LanSelfTest : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void IsolatedSave()
        {
            // 仅自动验收：每个进程使用各自复制的临时存档，绝不改写玩家的角色选择/进度/余额。
            string save = Environment.GetEnvironmentVariable("LT_TEST_SAVE_PATH");
            if (!string.IsNullOrEmpty(save)) SaveStore.OverridePathForTests = save;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string p = Environment.GetEnvironmentVariable("LT_LAN_PROBE");
            if (p != "host" && p != "client") return;
            var go = new GameObject("LanSelfTest"); DontDestroyOnLoad(go); go.AddComponent<LanSelfTest>();
        }
        IEnumerator Start()
        {
            string role = Environment.GetEnvironmentVariable("LT_LAN_PROBE");
            string room = Environment.GetEnvironmentVariable("LT_LAN_ROOM") ?? "2054";
            SceneManager.LoadScene("MainMenu");
            yield return new WaitForSecondsRealtime(role == "host" ? 2.0f : 4.0f);
            foreach (var lp in FindObjectsOfType<LoginPanel>(true)) lp.gameObject.SetActive(false);
            var menu = FindObjectOfType<MainMenu>();
            if (menu != null) menu.ApplyTabForTest(MainMenu.Tab.Lan);
            yield return new WaitForSecondsRealtime(.35f);
            int testIdx;
            if (role == "host")
            {
                if (int.TryParse(Environment.GetEnvironmentVariable("LT_TEST_HOST_CHAR"), out testIdx)) CharacterCatalog.CurrentIndex = testIdx;
                if (int.TryParse(Environment.GetEnvironmentVariable("LT_TEST_P2_CHAR"), out testIdx)) CharacterCatalog.Player2Index = testIdx;
            }
            else
            {
                if (int.TryParse(Environment.GetEnvironmentVariable("LT_TEST_OWN_CHAR"), out testIdx)) CharacterCatalog.CurrentIndex = testIdx;
            }
            var net = LanNetwork.Instance;
            Debug.Log("[LANPROBE] begin role=" + role + " room=" + room + " net=" + (net != null) + " ip=" + (net != null ? net.LocalIP() : "") + " ips=" + string.Join(",", net.AllLocalIPs()));
            if (role == "host") net.StartHostWithCode(room); else net.JoinByRoomCode(room);
            Debug.Log("[LANPROBE] after action role=" + net.CurrentRole + " connected=" + net.IsConnected + " status=" + net.StatusMessage + " remoteHot=" + net.RemoteHotVersion);
            for (int i = 0; i < 40 && !net.IsConnected; i++) yield return new WaitForSecondsRealtime(.25f);
            if (net.IsConnected)
            {
                string dir = Environment.GetEnvironmentVariable("LT_LAN_OUT");
                if (!string.IsNullOrEmpty(dir)) { Directory.CreateDirectory(dir); ScreenCapture.CaptureScreenshot(Path.Combine(dir, role + "_connected.png"), 1); }
                net.SendEvent("selftest-from-" + role);
            }
            else
            {
                yield return new WaitForSecondsRealtime(.3f);
                string dirFail = Environment.GetEnvironmentVariable("LT_LAN_OUT");
                if (!string.IsNullOrEmpty(dirFail))
                {
                    Directory.CreateDirectory(dirFail);
                    ScreenCapture.CaptureScreenshot(Path.Combine(dirFail, role + "_failed.png"), 1);
                    var st = GameObject.Find("Status");
                    var stText = st != null ? st.GetComponent<Text>() : null;
                    if (stText != null) Debug.Log("[LANPROBE] failure-status textHeight=" + stText.preferredHeight.ToString("F0") + " width=" + stText.rectTransform.rect.width.ToString("F0") + " status='" + net.StatusMessage + "'");
                }
            }
            // 两个自检进程都先记录“连接有效”的结果；房主多留一小段，确保客人不会先被诊断程序自身的退出误判为断开。
            yield return new WaitForSecondsRealtime(.8f);
            Debug.Log("[LANPROBE] result role=" + role + " connected=" + net.IsConnected + " isHost=" + net.IsMasterClient + " status=" + net.StatusMessage + " remoteHot=" + net.RemoteHotVersion + " ping=" + net.PingMs + " playerCount=" + net.PlayerCount);
            if (net.IsConnected && Environment.GetEnvironmentVariable("LT_WORLD_SELFTEST") == "1")
            {
                if (role == "host")
                {
                    yield return new WaitForSecondsRealtime(.35f);
                    net.SendEvent("start:0");
                    MainMenu.LaunchLan(0);
                }
                yield break; // 后续由关卡中的 LanWorldSelfTest 驱动并退出
            }
            if (role == "host") yield return new WaitForSecondsRealtime(1.5f);
            Application.Quit(net.IsConnected ? 0 : 2);
        }
    }
}
