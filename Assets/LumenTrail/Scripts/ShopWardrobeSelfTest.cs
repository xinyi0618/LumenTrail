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
    /// 仅 LT_WARDROBE_SELFTEST=1 的最终exe验收：真实商店→小物杂货→点真实按钮切换三件已拥有的永久装饰，
    /// 检查偏好落盘/重开保留/称号角色页生效/绒月兔收起与携带在真实关卡的Sprite状态。
    /// 使用隔离临时存档与临时PayServer账本；正常启动不创建。
    /// </summary>
    public class ShopWardrobeSelfTest : MonoBehaviour
    {
        string outDir, role;
        readonly StringBuilder report = new StringBuilder();
        bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_WARDROBE_SELFTEST") != "1") return;
            var go = new GameObject("ShopWardrobeSelfTest"); DontDestroyOnLoad(go); go.AddComponent<ShopWardrobeSelfTest>();
        }

        void Note(string msg)
        {
            Debug.Log("[WARDROBESELFTEST] " + msg);
            report.AppendLine(msg);
            if (!string.IsNullOrEmpty(outDir))
            {
                try { Directory.CreateDirectory(outDir); File.WriteAllText(Path.Combine(outDir, "wardrobe_selftest_" + role + ".txt"), report.ToString(), Encoding.UTF8); } catch { }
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

        IEnumerator WaitReal(float sec) { yield return new WaitForSecondsRealtime(sec); }

        static string ButtonLabel(Button b)
        {
            var t = b != null ? b.GetComponentInChildren<Text>(true) : null;
            return t != null ? t.text : "";
        }

        ShopPanel OpenGoods(MainMenu main)
        {
            main.ShowShopForTest();
            return main.ActiveShopForTest;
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
            yield return new WaitForSecondsRealtime(1.1f);
            if (done != null) done(loaded);
        }

        IEnumerator EnterFirstLevel()
        {
            var main = FindObjectOfType<MainMenu>();
            main.ApplyTabForTest(MainMenu.Tab.Levels);
            yield return WaitReal(.35f);
            var start = GameObject.Find("StartBtn");
            var button = start != null ? start.GetComponent<Button>() : null;
            Check(button != null, "real main-menu Start button available for in-level check");
            if (button != null) button.onClick.Invoke();
            float until = Time.realtimeSinceStartup + 9f;
            while (GameManager.Instance == null && Time.realtimeSinceStartup < until) yield return null;
            Check(GameManager.Instance != null, "real gameplay scene loaded");
            yield return WaitReal(1.15f);
        }

        IEnumerator Start()
        {
            role = Environment.GetEnvironmentVariable("LT_WARDROBE_ROLE"); if (string.IsNullOrEmpty(role)) role = "first";
            outDir = Environment.GetEnvironmentVariable("LT_WARDROBE_OUT");
            yield return WaitReal(1.3f);
            var main = FindObjectOfType<MainMenu>();
            Note("START role=" + role + " user=" + Account.CurrentUser + " loggedIn=" + Account.IsLoggedIn + " main=" + (main != null) + " points=" + ShopAccount.Points + " cards=" + ShopAccount.ReviveCards);
            if (main == null || !Account.IsLoggedIn) { Note("RESULT FAIL main/login"); yield return Finish(5); yield break; }
            yield return LocalPayServerHost.EnsureRunning();
            Note("SERVICE status=" + LocalPayServerHost.LastStatus);
            main.ShowShopForTest(); yield return WaitReal(2.1f);
            var shop = main.ActiveShopForTest;
            if (shop == null) { Note("RESULT FAIL shop did not open"); yield return Finish(5); yield break; }
            shop.ShowGoodsTabForTest(); yield return WaitReal(.35f);
            Check(ShopAccount.OwnsCompanionBunny && ShopAccount.OwnsTitleMoon && ShopAccount.OwnsTitleStar, "isolated wallet owns bunny and both titles for switch test", "bunny=" + ShopAccount.OwnsCompanionBunny + " moon=" + ShopAccount.OwnsTitleMoon + " star=" + ShopAccount.OwnsTitleStar);
            int points0 = ShopAccount.Points, cards0 = ShopAccount.ReviveCards;

            if (role == "verify")
            {
                // 全新进程/新内存状态，同一临时存档：证明穿着偏好确实落盘，非同一对象里的临时字段。
                Check(ShopWardrobe.EquippedCompanionId == "" && ShopWardrobe.EquippedTitleId == "star", "restart restores bunny-off and star-title preferences from account save", "companion='" + ShopWardrobe.EquippedCompanionId + "' title='" + ShopWardrobe.EquippedTitleId + "'");
                Check(ButtonLabel(shop.GoodsActionButtonForTest(1)).Contains("携带绒月兔") && shop.GoodsTextForTest(1, "Owned").Contains("已收起"), "restart goods card shows bunny available to carry");
                Check(ButtonLabel(shop.GoodsActionButtonForTest(3)).Contains("佩戴中") && ButtonLabel(shop.GoodsActionButtonForTest(2)).Contains("切换佩戴"), "restart goods cards show star equipped and moon switchable");
                yield return Shot("wardrobe_06_after_restart_bunny_off_star_equipped");
                shop.GoodsActionButtonForTest(1).onClick.Invoke(); yield return WaitReal(.3f);
                Check(ShopWardrobe.EquippedCompanionId == "bunny" && ButtonLabel(shop.GoodsActionButtonForTest(1)).Contains("伴游中") && shop.GoodsTextForTest(1, "Owned").Contains("正在局内伴游"), "click real carry button toggles bunny on and updates owned status", "notice=" + shop.NoticeForTest);
                Check(ShopAccount.Points == points0 && ShopAccount.ReviveCards == cards0 && ShopAccount.OwnsCompanionBunny && ShopAccount.OwnsTitleStar, "carry toggle costs nothing and changes no ownership/points/revive cards");
                yield return Shot("wardrobe_07_bunny_carried_star_title");
                shop.CloseForTest(); yield return WaitReal(.35f);
                var mainVerify = FindObjectOfType<MainMenu>();
                mainVerify.ApplyTabForTest(MainMenu.Tab.Characters); yield return WaitReal(.4f);
                var badgeVerify = GameObject.Find("EquippedTitleBadge");
                string badgeVerifyText = badgeVerify != null ? string.Join(" | ", badgeVerify.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray()) : "";
                Check(badgeVerify != null && badgeVerify.activeInHierarchy && badgeVerifyText.Contains("星灯收藏家") && !badgeVerifyText.Contains("绒月旅人"), "restarted character page shows a dedicated visible title badge with persisted star title", badgeVerifyText);
                yield return Shot("wardrobe_09_restart_character_page_title_badge");
                yield return EnterFirstLevel();
                if (GameManager.Instance == null) { Note("RESULT FAIL no gameplay"); yield return Finish(4); yield break; }
                var comp = FindObjectOfType<ShopCompanion>(true);
                var sr = comp != null ? comp.transform.Find("ShopCompanionBunny") : null;
                var renderer = sr != null ? sr.GetComponent<SpriteRenderer>() : null;
                Check(comp != null && renderer != null && renderer.enabled, "carried bunny is actually visible in real level", "component=" + (comp != null) + " enabled=" + (renderer != null && renderer.enabled));
                Check(sr != null && sr.GetComponentsInChildren<Collider2D>(true).Length == 0 && sr.GetComponentsInChildren<Rigidbody2D>(true).Length == 0, "bunny sprite remains pure cosmetic with no collider or rigidbody of its own");
                yield return Shot("wardrobe_08_in_level_bunny_visible_after_relogin");
                Note("FINAL role=verify companion=" + ShopWardrobe.EquippedCompanionId + " title=" + ShopWardrobe.EquippedTitleId + " visible=" + (renderer != null && renderer.enabled) + " points=" + ShopAccount.Points + " cards=" + ShopAccount.ReviveCards);
                yield return Finish(failed ? 3 : 0); yield break;
            }

            // ---------- 第一次启动：实际点击商店按钮，验证默认态、切换、取消、恢复 ----------
            Check(ShopWardrobe.EquippedCompanionId == "bunny" && ShopWardrobe.EquippedTitleId == "moon" && ShopAccount.EquippedTitle == "绒月旅人", "legacy defaults: owned bunny carried, both titles owned defaults to moon", "companion=" + ShopWardrobe.EquippedCompanionId + " title=" + ShopWardrobe.EquippedTitleId);
            Check(ButtonLabel(shop.GoodsActionButtonForTest(1)).Contains("伴游中") && shop.GoodsTextForTest(1, "Owned").Contains("正在局内伴游"), "goods button/status for bunny are interactive equipped state", ButtonLabel(shop.GoodsActionButtonForTest(1)) + " / " + shop.GoodsTextForTest(1, "Owned"));
            Check(ButtonLabel(shop.GoodsActionButtonForTest(2)).Contains("佩戴中") && ButtonLabel(shop.GoodsActionButtonForTest(3)).Contains("切换佩戴"), "moon active / star switchable / both buttons real", ButtonLabel(shop.GoodsActionButtonForTest(2)) + " | " + ButtonLabel(shop.GoodsActionButtonForTest(3)));
            yield return Shot("wardrobe_01_all_three_owned_default_moon_bunny_active");

            // 米月旅人 -> 星灯收藏家：点另一称号卡片右侧按钮直接切换，不扣任何货币。
            shop.GoodsActionButtonForTest(3).onClick.Invoke(); yield return WaitReal(.3f);
            Check(ShopWardrobe.EquippedTitleId == "star" && ShopWardrobe.EquippedTitleName == "星灯收藏家" && shop.NoticeForTest.Contains("星灯收藏家"), "real click switches owned title moon -> star and reports it", "notice=" + shop.NoticeForTest);
            Check(ButtonLabel(shop.GoodsActionButtonForTest(3)).Contains("佩戴中") && ButtonLabel(shop.GoodsActionButtonForTest(2)).Contains("切换佩戴") && shop.GoodsTextForTest(3, "Owned").Contains("当前佩戴中"), "after switch star card shows active, moon card offers switch");
            Check(ShopAccount.Points == points0 && ShopAccount.ReviveCards == cards0 && ShopAccount.OwnsTitleMoon && ShopAccount.OwnsTitleStar, "title switch changes no wallet balance/ownership");
            yield return Shot("wardrobe_02_switched_to_star_title");

            // 点当前佩戴中的称号：取下，不佩戴；再点另一个恢复佩戴，证明可取消/可来回切。
            shop.GoodsActionButtonForTest(3).onClick.Invoke(); yield return WaitReal(.3f);
            Check(ShopWardrobe.EquippedTitleId == "" && ShopAccount.EquippedTitle == "" && shop.NoticeForTest.Contains("取下") && shop.GoodsTextForTest(3, "Owned").Contains("可切换佩戴") && shop.GoodsTextForTest(2, "Owned").Contains("可切换佩戴"), "clicking equipped title toggles it off without losing ownership", "notice=" + shop.NoticeForTest);
            shop.GoodsActionButtonForTest(2).onClick.Invoke(); yield return WaitReal(.3f);
            Check(ShopWardrobe.EquippedTitleId == "moon" && ShopWardrobe.EquippedTitleName == "绒月旅人", "real click can switch star -> none -> moon");
            shop.GoodsActionButtonForTest(3).onClick.Invoke(); yield return WaitReal(.3f);
            Check(ShopWardrobe.EquippedTitleId == "star", "real click switches moon -> star again for final persisted state");

            // 绒月兔：点当前携带按钮收起，纯外观偏好，不退款/不丢所有权。
            shop.GoodsActionButtonForTest(1).onClick.Invoke(); yield return WaitReal(.3f);
            Check(ShopWardrobe.EquippedCompanionId == "" && !ShopWardrobe.IsCompanionEquipped("bunny") && shop.NoticeForTest.Contains("已收起"), "real click收起 bunny and notice confirms no longer follows", "notice=" + shop.NoticeForTest);
            Check(ButtonLabel(shop.GoodsActionButtonForTest(1)).Contains("携带绒月兔") && shop.GoodsTextForTest(1, "Owned").Contains("已收起"), "after收起 button offers carry and status says hidden");
            Check(ShopAccount.OwnsCompanionBunny && ShopAccount.Points == points0 && ShopAccount.ReviveCards == cards0 && ShopWardrobe.EquippedTitleId == "star", "hiding bunny keeps owned wallet and independent star title unchanged");
            Note("AFTER_BUTTONS companion='" + ShopWardrobe.EquippedCompanionId + "' title='" + ShopWardrobe.EquippedTitleId + "' points=" + ShopAccount.Points + " cards=" + ShopAccount.ReviveCards);
            yield return Shot("wardrobe_03_bunny_off_star_title_equipped");

            // 关店后角色页应立刻用新称号；不是只改商店按钮文字。
            shop.CloseForTest(); yield return WaitReal(.4f);
            main = FindObjectOfType<MainMenu>();
            main.ApplyTabForTest(MainMenu.Tab.Characters); yield return WaitReal(.45f);
            bool starOnCard = main.GetComponentsInChildren<Text>(true).Any(t => t != null && t.text.Contains("星灯收藏家"));
            bool oldMoonOnCard = main.GetComponentsInChildren<Text>(true).Any(t => t != null && t.text.Contains("绒月旅人"));
            Check(starOnCard && !oldMoonOnCard, "character page immediately shows selected star title and not old moon title", "star=" + starOnCard + " oldMoon=" + oldMoonOnCard);
            var badge = GameObject.Find("EquippedTitleBadge");
            string badgeText = badge != null ? string.Join(" | ", badge.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray()) : "";
            Check(badge != null && badge.activeInHierarchy && badgeText.Contains("星灯收藏家") && badgeText.Contains("我 的 称 号") && badgeText.Contains("小物杂货可切换"), "prominent dedicated title badge shows selected title and where to switch it", badgeText);
            yield return Shot("wardrobe_04_character_page_star_title_after_switch");

            // 真的入关：已拥有但收起→组件仍只作纯装饰，SpriteRenderer必须关闭。
            yield return EnterFirstLevel();
            if (GameManager.Instance == null) { Note("RESULT FAIL no gameplay"); yield return Finish(4); yield break; }
            var compOff = FindObjectOfType<ShopCompanion>(true);
            var srOff = compOff != null ? compOff.transform.Find("ShopCompanionBunny") : null;
            var rendererOff = srOff != null ? srOff.GetComponent<SpriteRenderer>() : null;
            Check(compOff != null && rendererOff != null && !rendererOff.enabled, "real level hides bunny renderer after收起 even though ownership remains", "component=" + (compOff != null) + " enabled=" + (rendererOff != null && rendererOff.enabled));
            Check(srOff != null && srOff.GetComponentsInChildren<Collider2D>(true).Length == 0 && srOff.GetComponentsInChildren<Rigidbody2D>(true).Length == 0, "bunny sprite child has no collider/rigidbody of its own; only hero elsewhere carries physics");
            Check(ShopAccount.Points == points0 && ShopAccount.ReviveCards == cards0 && ShopWardrobe.EquippedTitleId == "star", "entering level invents no charge and preserves selected title");
            yield return Shot("wardrobe_05_in_level_bunny_hidden_after_off");

            bool loaded = false; yield return ReloadMainMenu(delegate (bool ok) { loaded = ok; });
            Check(loaded && FindObjectOfType<MainMenu>() != null, "returned to main menu after in-level check");
            Note("FINAL role=first companion='" + ShopWardrobe.EquippedCompanionId + "' title='" + ShopWardrobe.EquippedTitleId + "' points=" + ShopAccount.Points + " cards=" + ShopAccount.ReviveCards + " (next fresh process must restore these)");
            yield return Finish(failed ? 3 : 0);
        }

        IEnumerator Finish(int code)
        {
            Note("RESULT " + (failed ? "FAIL" : "PASS") + " role=" + role + " exit=" + code);
            yield return new WaitForSecondsRealtime(.35f);
            Application.Quit(code);
        }
    }
}
