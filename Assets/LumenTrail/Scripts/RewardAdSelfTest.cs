using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 仅 LT_AD_SELFTEST=1 的最终exe验收：真实主菜单→打开补给站→真实VideoPlayer播放→中途退出→完整看完领奖→每日上限→第二进程续验。
    /// 不参与正常游戏逻辑；挑战奖励只写入临时复制的账本，不碰玩家真实数据。
    /// </summary>
    public class RewardAdSelfTest : MonoBehaviour
    {
        string outDir, role;
        readonly StringBuilder report = new StringBuilder();
        bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Environment.GetEnvironmentVariable("LT_AD_SELFTEST") != "1") return;
            var go = new GameObject("RewardAdSelfTest"); DontDestroyOnLoad(go); go.AddComponent<RewardAdSelfTest>();
        }

        void Note(string msg)
        {
            string s = msg;
            Debug.Log("[ADSELFTEST] " + s);
            report.AppendLine(s);
            if (!string.IsNullOrEmpty(outDir))
            {
                try { Directory.CreateDirectory(outDir); File.WriteAllText(Path.Combine(outDir, "ad_selftest_" + role + ".txt"), report.ToString(), Encoding.UTF8); } catch { }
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
            Directory.CreateDirectory(outDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(outDir, name + ".png"), 1);
            Note("SHOT " + name);
            // Let the capture finish reading the current visual state; callers may change pages only after this returns.
            yield return new WaitForEndOfFrame();
            yield return null;
        }

        IEnumerator WaitReal(float sec) { yield return new WaitForSecondsRealtime(sec); }

        IEnumerator Start()
        {
            role = Environment.GetEnvironmentVariable("LT_AD_ROLE"); if (string.IsNullOrEmpty(role)) role = "first";
            outDir = Environment.GetEnvironmentVariable("LT_AD_OUT");
            int expected = 0; int.TryParse(Environment.GetEnvironmentVariable("LT_AD_EXPECT_CLAIMED"), out expected);
            int expectedCards = 5; int.TryParse(Environment.GetEnvironmentVariable("LT_AD_EXPECT_CARDS"), out expectedCards);
            yield return WaitReal(1.2f);
            foreach (var lp in FindObjectsOfType<LoginPanel>(true)) lp.gameObject.SetActive(false);
            var main = FindObjectOfType<MainMenu>();
            Note("START role=" + role + " user=" + Account.CurrentUser + " loggedIn=" + Account.IsLoggedIn + " main=" + (main != null));
            if (main == null || !Account.IsLoggedIn) { Note("RESULT FAIL no main/login"); Application.Quit(5); yield break; }
            yield return LocalPayServerHost.EnsureRunning();
            Note("SERVICE endpoint=" + ShopApi.Endpoint + " status=" + LocalPayServerHost.LastStatus);
            yield return Shot(role + "_00_mainmenu_ad_entry");
            main.ShowRewardAdStation();
            yield return WaitReal(1.9f);
            var station = RewardAdStation.Instance; var flow = station != null ? station.Flow : null;
            if (station == null || flow == null || !station.IsOpen) { Note("RESULT FAIL station not open"); Application.Quit(5); yield break; }
            Note("OPEN flow.next=" + flow.NextIndex + " nextTitle=" + flow.PeekNext().title + " claimed=" + station.ClaimedDisplayed + " cards=" + ShopAccount.ReviveCards + " provider=" + new BundledRewardAdProvider().GetType().Name + " creatives=" + new BundledRewardAdProvider().Count);
            if (expected == 3)
            {
                // 第二次独立启动、新本地缓存：已领满仍可真实看，但整个过程不发卡、不写pending、不增加次数。
                Check(station.ClaimedDisplayed == 3, "second-login persisted claimed=3", "actual=" + station.ClaimedDisplayed);
                Check(ShopAccount.ReviveCards == expectedCards, "second-login wallet unchanged", "actual=" + ShopAccount.ReviveCards + " expected=" + expectedCards);
                Check(flow.NextIndex == 0 && station.IsPlayerVisible == false, "second-login opens in hub, no auto playback");
                yield return Shot(role + "_hub_persisted_limit");
                Check(station.HubPrimaryInteractableForTest && station.HubPrimaryLabelForTest.Contains("仍可看"), "at-limit hub keeps a usable watch button", "label=" + station.HubPrimaryLabelForTest);
                station.OnHubWatch();
                yield return WaitReal(.35f);
                Check(station.IsConfirmVisible && !station.IsPlayerVisible && !station.IsNoticeVisible && station.CurrentCreative != null && station.CurrentCreative.id == "frost_letter", "at-limit click opens confirmation for next rotation, not a dead-end popup");
                yield return Shot(role + "_limit_confirm_watch_without_reward");
                station.BeginConfirmedPlayback();
                float until2 = Time.realtimeSinceStartup + 6f;
                while ((!station.VideoPrepared || !station.VideoPlaying) && Time.realtimeSinceStartup < until2) yield return null;
                Check(station.VideoPlaying && flow.Phase == RewardAdPhase.Playing && !station.CurrentSessionRewardEligible, "actual at-limit VideoPlayer starts in watching-only mode", "phase=" + flow.Phase + " eligible=" + station.CurrentSessionRewardEligible);
                yield return WaitReal(3.0f);
                Check(station.LastPlaybackSeconds >= 2.5f && flow.Session != null && !flow.Session.rewardEligible, "at-limit playback really advances with reward ineligible", "watched=" + station.LastPlaybackSeconds.ToString("0.00"));
                yield return Shot(role + "_limit_watching_no_reward");
                int sid2 = flow.Session.sessionId;
                float deadline2 = Time.realtimeSinceStartup + 24f;
                while (Time.realtimeSinceStartup < deadline2 && flow.Phase == RewardAdPhase.Playing && flow.Session != null && flow.Session.sessionId == sid2) yield return null;
                yield return WaitReal(.25f);
                Check(flow.Phase == RewardAdPhase.WatchedNoReward && flow.Session != null && flow.Session.maxObservedSeconds >= 14.94, "at-limit video genuinely reached end without entering claimable state", "phase=" + flow.Phase + " watched=" + (flow.Session != null ? flow.Session.maxObservedSeconds.ToString("0.00") : "none"));
                Check(station.LastResultWasNoRewardView && station.ResultPrimaryInteractableForTest && station.LastReply == null, "no-reward completion result is shown and next viewing remains available", "label=" + station.ResultPrimaryLabelForTest);
                Check(flow.NextIndex == 1 && flow.CompletedCount == 1 && flow.GrantedCount == 0 && ShopAccount.ReviveCards == expectedCards && station.ClaimedDisplayed == 3 && !RewardAdAccount.HasPendingClaim, "at-limit full watch rotates but adds no card/no count/no pending", "next=" + flow.NextIndex + " completed=" + flow.CompletedCount + " granted=" + flow.GrantedCount + " cards=" + ShopAccount.ReviveCards + " claimed=" + station.ClaimedDisplayed);
                yield return Shot(role + "_limit_result_watched_no_reward");
                Note("NO_REWARD_WATCH_COMPLETED role=" + role + " id=frost_letter watched=" + flow.Session.maxObservedSeconds.ToString("0.000") + " nextIndex=" + flow.NextIndex + " cards=" + ShopAccount.ReviveCards + " claimed=" + station.ClaimedDisplayed + " pending=" + RewardAdAccount.HasPendingClaim);
                Note("RESULT " + (failed ? "FAIL" : "PASS") + " role=" + role);
                yield return WaitReal(.3f); Application.Quit(failed ? 3 : 0); yield break;
            }

            Check(station.ClaimedDisplayed == expected, "fresh account local daily progress", "actual=" + station.ClaimedDisplayed + " expected=" + expected);
            Check(ShopAccount.ReviveCards == expectedCards, "authoritative baseline revive cards", "actual=" + ShopAccount.ReviveCards + " expected=" + expectedCards);
            Check(flow.NextIndex == 0 && flow.PeekNext().id == "frost_letter", "rotation starts at 01 frost creative", "title=" + flow.PeekNext().title);
            yield return Shot(role + "_01_hub_before");

            // ---- 1) 明确提醒 + 中途退出无奖励 + 退出确认暂停 + 继续观看恢复
            station.OnHubWatch(); yield return WaitReal(.25f);
            Check(station.CurrentCreative != null && station.CurrentCreative.id == "frost_letter" && flow.Phase == RewardAdPhase.Idle && !station.IsPlayerVisible, "confirm page before playback, no session/reward yet");
            yield return Shot(role + "_02_confirm_warning");
            station.BeginConfirmedPlayback();
            float until = Time.realtimeSinceStartup + 6f;
            while ((!station.VideoPrepared || !station.VideoPlaying) && Time.realtimeSinceStartup < until) yield return null;
            Check(station.VideoPrepared && station.VideoPlaying, "actual VideoPlayer prepared and playing");
            Note("VIDEO_PROBE name=" + station.CurrentCreative.title + " reportedLength=" + station.ObservedVideoLength.ToString("0.000") + " frames=" + station.ObservedFrameCount);
            yield return WaitReal(3.15f);
            float watched = station.LastPlaybackSeconds;
            Check(watched >= 2.6f && watched < 5.5f && flow.Phase == RewardAdPhase.Playing, "real progress after ~3s", "watched=" + watched.ToString("0.00"));
            yield return Shot(role + "_03_during_video_countdown");
            station.RequestExit(); yield return WaitReal(.22f);
            float pausedAt = station.LastPlaybackSeconds;
            Check(station.IsExitPromptVisible && station.IsPlayerVisible, "mid-exit prompts and pauses player", "watched=" + pausedAt.ToString("0.00"));
            yield return Shot(role + "_04_exit_warning");
            yield return WaitReal(.55f);
            Check(Math.Abs(station.LastPlaybackSeconds - pausedAt) < .12f, "progress frozen while exit prompt open", "before=" + pausedAt.ToString("0.00") + " after=" + station.LastPlaybackSeconds.ToString("0.00"));
            station.ContinueWatchingAfterPrompt(); yield return WaitReal(1.05f);
            Check(station.LastPlaybackSeconds > pausedAt + .55f && !station.IsExitPromptVisible && flow.Phase == RewardAdPhase.Playing, "continue watching resumes real playback", "now=" + station.LastPlaybackSeconds.ToString("0.00"));
            station.RequestExit(); yield return WaitReal(.18f);
            station.ConfirmExitWithoutReward(); yield return WaitReal(.35f);
            Check(flow.Phase == RewardAdPhase.CancelledNoReward && station.LastNoticeTitle == "已退出广告 · 本次没有奖励" && station.IsNoticeVisible, "confirm exit -> explicit no-reward notice", "phase=" + flow.Phase + " title=" + station.LastNoticeTitle);
            Check(flow.NextIndex == 0 && station.ClaimedDisplayed == 0 && ShopAccount.ReviveCards == expectedCards && !RewardAdAccount.HasPendingClaim, "mid-exit adds no card/no count/no pending claim", "cards=" + ShopAccount.ReviveCards + " claimed=" + station.ClaimedDisplayed + " next=" + flow.NextIndex);
            yield return Shot(role + "_05_cancelled_no_reward");
            yield return WaitReal(.2f); station.DismissNotice(); yield return WaitReal(.25f);

            // ---- 2) 连看3条，必须每条真实播放到末尾→服务端各发1张→视频顺序0,1,2轮流
            string[] expectIds = { "frost_letter", "rail_to_dawn", "lantern_triptych" };
            string[] expectFiles = { "01_frost", "02_rail", "03_lantern" };
            for (int i = 0; i < 3; i++)
            {
                station.OnHubWatch(); yield return WaitReal(.25f);
                Check(station.CurrentCreative != null && station.CurrentCreative.id == expectIds[i] && flow.NextIndex == i, "watch #" + (i + 1) + " presents rotation creative " + expectIds[i], "nextIndex=" + flow.NextIndex);
                if (i == 0) yield return Shot(role + "_06_confirm_choice");
                station.BeginConfirmedPlayback();
                until = Time.realtimeSinceStartup + 6f;
                while ((!station.VideoPrepared || !station.VideoPlaying) && Time.realtimeSinceStartup < until) yield return null;
                int session = flow.Session.sessionId; bool midShot = false;
                float deadline = Time.realtimeSinceStartup + 24f;
                while (Time.realtimeSinceStartup < deadline && flow.Session != null && flow.Session.sessionId == session && flow.Phase != RewardAdPhase.RewardGranted && flow.Phase != RewardAdPhase.RewardDeferred && flow.Phase != RewardAdPhase.DailyLimit) 
                {
                    if (!midShot && station.LastPlaybackSeconds >= 8.2f && station.VideoPlaying)
                    {
                        yield return Shot(role + "_playing_" + expectFiles[i]); midShot = true;
                    }
                    yield return null;
                }
                // after completed, ClaimAfterCompletionAsync may still be delivering; wait until no longer busy
                deadline = Time.realtimeSinceStartup + 8f;
                while (station.IsBusy && Time.realtimeSinceStartup < deadline) yield return null;
                yield return WaitReal(.28f);
                int ci = i + 1;
                Check(flow.Phase == RewardAdPhase.RewardGranted, "video #" + ci + " real playback completed and reward granted", "phase=" + flow.Phase + " watched=" + station.LastPlaybackSeconds.ToString("0.00"));
                Check(station.LastReply != null && station.LastReply.ok && station.LastReply.rewarded && station.LastReply.rewardCards == 1, "server reply rewards exactly 1 card", station.LastReply != null ? "code=" + station.LastReply.code + " rewarded=" + station.LastReply.rewarded : "null");
                Check(ShopAccount.ReviveCards == expectedCards + ci && station.ClaimedDisplayed == ci, "after video #" + ci + " cards/count incremented once", "cards=" + ShopAccount.ReviveCards + " claimed=" + station.ClaimedDisplayed + "/3");
                Check(flow.NextIndex == (i + 1) % 3, "rotation advances after completion", "nextIndex=" + flow.NextIndex + " nextTitle=" + flow.PeekNext().title);
                Note("PLAYBACK_DONE #" + ci + " length=" + station.ObservedVideoLength.ToString("0.000") + " frames=" + station.ObservedFrameCount + " watched=" + station.LastPlaybackSeconds.ToString("0.00") + " reply.repeated=" + (station.LastReply != null && station.LastReply.repeated));
                yield return Shot(role + "_reward_" + (i + 1) + "_received");
                yield return WaitReal(.25f);
                if (i < 2) { station.OnResultPrimary(); yield return WaitReal(.2f); }
            }
            Check(ShopAccount.ReviveCards == expectedCards + 3 && RewardAdAccount.ClaimedToday == 3 && !RewardAdAccount.HasPendingClaim, "three completed ads => exactly three cards, no pending", "cards=" + ShopAccount.ReviveCards + " claimed=" + RewardAdAccount.ClaimedToday);
            Check(station.ResultPrimaryInteractableForTest && station.ResultPrimaryLabelForTest.Contains("无奖励"), "after third reward the continue button is still usable in no-reward mode", "label=" + station.ResultPrimaryLabelForTest);

            // ---- 3) 今日已领满后仍能观看：确认页/播放器/结果页均明确无奖励；真实播完不发卡、不建pending、不推进领奖计数
            station.OnResultPrimary(); yield return WaitReal(.35f);
            Check(station.IsHubVisible && station.HubPrimaryInteractableForTest && station.HubPrimaryLabelForTest.Contains("仍可看"), "at-limit hub remains usable for watching", "label=" + station.HubPrimaryLabelForTest);
            yield return Shot(role + "_07_hub_daily_limit_still_watchable");
            station.OnHubWatch(); yield return WaitReal(.35f);
            Check(station.IsConfirmVisible && !station.IsPlayerVisible && !station.IsNoticeVisible && station.CurrentCreative != null && station.CurrentCreative.id == "frost_letter", "at-limit click opens explicit no-reward confirmation for next creative", "next=" + flow.NextIndex + " current=" + (station.CurrentCreative != null ? station.CurrentCreative.id : "null"));
            yield return Shot(role + "_08_limit_confirm_no_reward");
            station.BeginConfirmedPlayback();
            float untilLimit = Time.realtimeSinceStartup + 6f;
            while ((!station.VideoPrepared || !station.VideoPlaying) && Time.realtimeSinceStartup < untilLimit) yield return null;
            Check(station.VideoPlaying && flow.Phase == RewardAdPhase.Playing && flow.Session != null && !flow.Session.rewardEligible && flow.Session.creativeIndex == 0, "at-limit VideoPlayer really plays next rotation with rewardEligible=false", "phase=" + flow.Phase + " eligible=" + station.CurrentSessionRewardEligible + " index=" + (flow.Session != null ? flow.Session.creativeIndex : -1));
            yield return WaitReal(3.0f);
            Check(station.LastPlaybackSeconds >= 2.5f, "at-limit playback progress advances", "watched=" + station.LastPlaybackSeconds.ToString("0.00"));
            yield return Shot(role + "_09_limit_playing_no_reward");
            int sidLimit = flow.Session.sessionId;
            float limitDeadline = Time.realtimeSinceStartup + 24f;
            while (Time.realtimeSinceStartup < limitDeadline && flow.Phase == RewardAdPhase.Playing && flow.Session != null && flow.Session.sessionId == sidLimit) yield return null;
            yield return WaitReal(.3f);
            Check(flow.Phase == RewardAdPhase.WatchedNoReward && flow.Session != null && flow.Session.sessionId == sidLimit && flow.Session.maxObservedSeconds >= 14.94, "at-limit viewing completes through real playback and never enters claimable phase", "phase=" + flow.Phase + " watched=" + (flow.Session != null ? flow.Session.maxObservedSeconds.ToString("0.00") : "none"));
            Check(station.LastResultWasNoRewardView && station.ResultPrimaryInteractableForTest && station.LastReply == null, "at-limit result explicitly shows watched-no-reward and allows continuing", "label=" + station.ResultPrimaryLabelForTest);
            Check(flow.NextIndex == 1 && flow.CompletedCount == 4 && flow.GrantedCount == 3 && RewardAdAccount.ClaimedToday == 3 && station.ClaimedDisplayed == 3 && ShopAccount.ReviveCards == expectedCards + 3 && !RewardAdAccount.HasPendingClaim, "at-limit completed watch rotates but creates no claim/no card/no pending", "next=" + flow.NextIndex + " completed=" + flow.CompletedCount + " granted=" + flow.GrantedCount + " cards=" + ShopAccount.ReviveCards + " claimed=" + station.ClaimedDisplayed + " pending=" + RewardAdAccount.HasPendingClaim);
            yield return Shot(role + "_10_limit_result_watched_no_reward");
            Note("NO_REWARD_WATCH_COMPLETED role=" + role + " id=frost_letter watched=" + flow.Session.maxObservedSeconds.ToString("0.000") + " nextIndex=" + flow.NextIndex + " cards=" + ShopAccount.ReviveCards + " claimed=" + station.ClaimedDisplayed + " pending=" + RewardAdAccount.HasPendingClaim);
            Note("FINAL role=" + role + " claimed=" + RewardAdAccount.ClaimedToday + "/3 cards=" + ShopAccount.ReviveCards + " nextIndex=" + flow.NextIndex + " completed=" + flow.CompletedCount + " cancelled=" + flow.CancelledCount + " granted=" + flow.GrantedCount);
            Note("RESULT " + (failed ? "FAIL" : "PASS") + " role=" + role);
            yield return WaitReal(.4f); Application.Quit(failed ? 3 : 0);
        }
    }
}
