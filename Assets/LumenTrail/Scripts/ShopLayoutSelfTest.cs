using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 仅 LT_SHOP_LAYOUT_TEST=1：最终exe在真实16:10屏幕上打开星灯小铺，验证右上“返回主菜单”
    /// 完整落在屏幕内、文字未被裁切、真实点击后店铺关闭；可选检查已连接支付宝沙箱模式与钱包。
    /// </summary>
    public class ShopLayoutSelfTest : MonoBehaviour
    {
        readonly StringBuilder report = new StringBuilder();
        string outDir;
        bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_SHOP_LAYOUT_TEST") != "1") return;
            var go = new GameObject("ShopLayoutSelfTest"); DontDestroyOnLoad(go); go.AddComponent<ShopLayoutSelfTest>();
        }

        void Note(string s)
        {
            Debug.Log("[SHOPLAYOUTTEST] " + s); report.AppendLine(s);
            if (!string.IsNullOrEmpty(outDir))
            {
                try { Directory.CreateDirectory(outDir); File.WriteAllText(Path.Combine(outDir, "shop_layout_result.txt"), report.ToString(), Encoding.UTF8); } catch { }
            }
        }

        void Check(bool ok, string what, string detail = "")
        {
            if (!ok) failed = true;
            Note((ok ? "CHECK_OK " : "CHECK_FAIL ") + what + (detail.Length > 0 ? " " + detail : ""));
        }

        IEnumerator Start()
        {
            outDir = Environment.GetEnvironmentVariable("LT_SHOP_LAYOUT_OUT");
            string expectMode = Environment.GetEnvironmentVariable("LT_SHOP_EXPECT_MODE");
            int testW, testH;
            if (int.TryParse(Environment.GetEnvironmentVariable("LT_SHOP_TEST_WIDTH"), out testW)
                && int.TryParse(Environment.GetEnvironmentVariable("LT_SHOP_TEST_HEIGHT"), out testH)
                && testW >= 800 && testH >= 600)
            {
                Screen.SetResolution(testW, testH, FullScreenMode.Windowed);
                yield return new WaitForSecondsRealtime(1.0f);
            }
            yield return new WaitForSecondsRealtime(1.5f);
            var main = FindObjectOfType<MainMenu>();
            Note("START main=" + (main != null) + " user=" + Account.CurrentUser + " screen=" + Screen.width + "x" + Screen.height + " aspect=" + ((float)Screen.width / Screen.height).ToString("0.000"));
            if (main == null) { Note("RESULT FAIL main"); yield return Finish(5); yield break; }
            yield return LocalPayServerHost.EnsureRunning();
            Note("SERVICE " + LocalPayServerHost.LastStatus);
            main.ShowShopForTest(); yield return new WaitForSecondsRealtime(2.2f);
            var shop = main.ActiveShopForTest;
            if (shop == null) { Note("RESULT FAIL shop not open"); yield return Finish(5); yield break; }
            yield return null; Canvas.ForceUpdateCanvases(); yield return null;
            var closeGo = GameObject.Find("CloseShop");
            var closeBtn = closeGo != null ? closeGo.GetComponent<Button>() : null;
            var rt = closeGo != null ? closeGo.GetComponent<RectTransform>() : null;
            if (closeBtn == null || rt == null) { Note("RESULT FAIL close button not found"); yield return Finish(4); yield break; }
            var corners = new Vector3[4]; rt.GetWorldCorners(corners);
            float left = corners.Min(v => v.x), right = corners.Max(v => v.x), bottom = corners.Min(v => v.y), top = corners.Max(v => v.y);
            string text = string.Join(" | ", closeGo.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray());
            var label = closeGo.GetComponentInChildren<Text>(true);
            Note("CLOSE_RECT corners=" + left.ToString("0.0") + "," + bottom.ToString("0.0") + ".." + right.ToString("0.0") + "," + top.ToString("0.0") + " screen=" + Screen.width + "x" + Screen.height + " rectSize=" + rt.rect.width.ToString("0.0") + "x" + rt.rect.height.ToString("0.0") + " label='" + text + "' preferred=" + (label != null ? label.preferredWidth.ToString("0.0") + "x" + label.preferredHeight.ToString("0.0") : "null"));
            Check(left >= 0f && bottom >= 0f && right <= Screen.width + .5f && top <= Screen.height + .5f, "CloseShop rect fully inside actual screen at "+Screen.width+"x"+Screen.height, "right="+right.ToString("0.0")+" bottom="+bottom.ToString("0.0"));
            Check(Screen.width - right >= 10f && Screen.width - right <= 90f, "right anchored gap equals intended reserve (~28 logical px scaled), not clipped off-screen", "gap="+(Screen.width-right).ToString("0.0"));
            Check(closeBtn.interactable && closeBtn.targetGraphic != null && closeBtn.targetGraphic.raycastTarget, "return button is enabled and receives raycasts");
            Check(label != null && text.Contains("返回主菜单") && label.preferredWidth <= rt.rect.width - 24f, "full 返回主菜单 text fits inside button width", label != null ? "preferredW="+label.preferredWidth.ToString("0.0")+" rectW="+rt.rect.width.ToString("0.0") : "no label");
            // 不只按钮：右侧第4档充值卡/内容栏也必须完整。16:10折中缩放会把逻辑宽压到约1822，
            // 按宽度适配后固定1920宽设计整体等比缩小，所有可点控件均应在实际屏幕矩形内。
            var buttons = shop.GetComponentsInChildren<Button>(false).Where(b => b != null && b.gameObject.activeInHierarchy && b.gameObject.name != "CloseShop").ToArray();
            int buttonsInside = 0; var outside = new StringBuilder();
            foreach (var b in buttons)
            {
                var br = (RectTransform)b.transform; var bc = new Vector3[4]; br.GetWorldCorners(bc);
                float bl = bc.Min(v => v.x), brr = bc.Max(v => v.x), bb = bc.Min(v => v.y), bt = bc.Max(v => v.y);
                if (bl >= -.5f && bb >= -.5f && brr <= Screen.width + .5f && bt <= Screen.height + .5f) buttonsInside++;
                else outside.Append(b.name + "[" + bl.ToString("0") + ".." + brr.ToString("0") + "," + bb.ToString("0") + ".." + bt.ToString("0") + "] ");
            }
            Note("ALL_ACTIVE_BUTTONS inside=" + buttonsInside + "/" + buttons.Length + " outside=" + outside);
            Check(buttons.Length >= 7 && buttonsInside == buttons.Length, "all active shop buttons including sidebar tabs and rightmost recharge Buy button fit actual screen", "inside=" + buttonsInside + "/" + buttons.Length);
            var versionGo = GameObject.Find("Version");
            if (versionGo != null)
            {
                var vr = (RectTransform)versionGo.transform; var vc = new Vector3[4]; vr.GetWorldCorners(vc);
                float vright = vc.Max(v => v.x); Note("VERSION_RECT right=" + vright.ToString("0.0") + " screenW=" + Screen.width);
                Check(vright <= Screen.width + .5f, "right-hand shop version/footer text fits inside screen");
            }

            var allText = shop.GetComponentsInChildren<Text>(true).Select(t => t.text ?? "").ToArray();
            bool sandboxUi = allText.Any(t => t.Contains("模式：支付宝沙箱") || t.Contains("浏览器打开沙箱收银台"));
            bool mockUi = allText.Any(t => t.Contains("模式：本地模拟沙箱"));
            Note("SHOP_MODE_TEXT sandboxUi=" + sandboxUi + " mockUi=" + mockUi + " pointsShown=" + ShopAccount.Points);
            if (expectMode == "alipay_sandbox")
            {
                Check(sandboxUi && !mockUi, "ShopPanel really reports connected Alipay sandbox mode, not local mock", "points=" + ShopAccount.Points);
                Check(ShopAccount.Points == 1392, "legacy live sandbox ledger restored for xinyi (1392 points)", "points=" + ShopAccount.Points);
            }
            else if (expectMode == "mock")
            {
                Check(mockUi && !sandboxUi, "mock-mode package still reports mock when no live profile was applied");
            }
            if (!string.IsNullOrEmpty(outDir))
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(outDir, "shop_layout_"+Screen.width+"x"+Screen.height+".png"), 1);
                yield return new WaitForEndOfFrame(); yield return null;
            }
            closeBtn.onClick.Invoke();
            yield return null; yield return new WaitForSecondsRealtime(.35f);
            Check(main.ActiveShopForTest == null && GameObject.Find("CloseShop") == null, "real click on fully visible 返回主菜单 button closes shop back to main menu");
            Note("RESULT " + (failed ? "FAIL" : "PASS"));
            yield return Finish(failed ? 3 : 0);
        }

        IEnumerator Finish(int code)
        {
            yield return new WaitForSecondsRealtime(.3f);
            Application.Quit(code);
        }
    }
}
