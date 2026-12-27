using System;
using System.IO;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>广告创意元数据（领域模型）；不依赖 UnityEngine.UI 或网络，可单独做资料校验。</summary>
    [Serializable]
    public sealed class RewardAdCreative
    {
        public string id = "";
        public string title = "";
        public string subtitle = "";
        public string reelLabel = "";
        public string fileName = "";
        public string thumbnailName = "";
        public float durationSeconds = 15f;
        public int rewardCards = 1;
    }

    /// <summary>
    /// 可插拔广告提供器（Provider/Strategy）。本次实现只读取随包原创本地演示广告；
    /// 以后接真实激励视频SDK时实现同一接口即可，轮播/播放校验/奖励账本完全不改。
    /// </summary>
    public interface IRewardAdProvider
    {
        int Count { get; }
        RewardAdCreative GetCreative(int index);
        string GetMediaPath(RewardAdCreative creative);
        string GetThumbnailPath(RewardAdCreative creative);
    }

    /// <summary>内置本地演示广告目录：三条各15秒，按 ReadOnly 列表顺序轮流播放。</summary>
    public sealed class BundledRewardAdProvider : IRewardAdProvider
    {
        readonly RewardAdCreative[] creatives =
        {
            new RewardAdCreative { id = "frost_letter", title = "霜境来信", subtitle = "霜绯 · 雪巫剑姬",
                reelLabel = "霜境映像 壹 / 叁", fileName = "ad_01_frost_letter.mp4", thumbnailName = "ad_01_frost_letter.jpg",
                durationSeconds = 15f, rewardCards = 1 },
            new RewardAdCreative { id = "rail_to_dawn", title = "破晓星轨", subtitle = "无尽疾行 · 向榜首发问",
                reelLabel = "星轨映像 贰 / 叁", fileName = "ad_02_rail_to_dawn.mp4", thumbnailName = "ad_02_rail_to_dawn.jpg",
                durationSeconds = 15f, rewardCards = 1 },
            new RewardAdCreative { id = "lantern_triptych", title = "三幕灯火", subtitle = "一程三境 · 主题巡礼",
                reelLabel = "灯火映像 叁 / 叁", fileName = "ad_03_lantern_triptych.mp4", thumbnailName = "ad_03_lantern_triptych.jpg",
                durationSeconds = 15f, rewardCards = 1 }
        };

        public int Count { get { return creatives.Length; } }
        public RewardAdCreative GetCreative(int index) { return creatives[Mathf.Abs(index) % creatives.Length]; }

        public string AdsDirectory
        {
            get { return Path.Combine(Path.Combine(Application.streamingAssetsPath, "Ads")); }
        }
        public string GetMediaPath(RewardAdCreative c) { return Path.Combine(AdsDirectory, c.fileName); }
        public string GetThumbnailPath(RewardAdCreative c) { return Path.Combine(AdsDirectory, c.thumbnailName); }
    }

    public enum RewardAdPhase
    {
        Idle,
        Playing,
        CompletedAwaitingReward,
        RewardGranted,
        RewardDeferred,
        CancelledNoReward,
        DailyLimit,
        /// <summary>今日已领满后仍完整看完了本条；只完成欣赏与轮播，不进入领奖分支。</summary>
        WatchedNoReward
    }

    /// <summary>一次观看尝试；使用递增 SessionId，旧回调不能作用于新会话。</summary>
    public sealed class RewardAdSession
    {
        public int sessionId;
        public int creativeIndex;
        public RewardAdCreative creative;
        public double maxObservedSeconds;
        public bool completed;
        public bool cancelled;
        /// <summary>开始播放时服务器/本地记录是否仍有今日领奖资格；到上限仍允许观看，但为false。</summary>
        public bool rewardEligible;
        public RewardAdSession(int id, int idx, RewardAdCreative c) { sessionId = id; creativeIndex = idx; creative = c; }
    }

    /// <summary>
    /// 广告轮播与观看状态机（纯逻辑，可测试）：必须由 VideoPlayer 的真实播放进度推进到15秒末尾才完成；
    /// 取消只记录 CancelledNoReward，不产生任何“可领奖”信号；只有完成才轮换到下一条。
    /// </summary>
    public sealed class RewardAdFlow
    {
        readonly IRewardAdProvider provider;
        int nextIndex;
        int nextSessionId = 1;
        public readonly float RequiredSeconds;

        public RewardAdFlow(IRewardAdProvider provider, float requiredSeconds = 15f, int initialIndex = 0)
        {
            this.provider = provider;
            RequiredSeconds = requiredSeconds;
            if (provider.Count > 0) nextIndex = ((initialIndex % provider.Count) + provider.Count) % provider.Count;
            Phase = RewardAdPhase.Idle;
        }

        public RewardAdPhase Phase { get; private set; }
        public RewardAdSession Session { get; private set; }
        public int NextIndex { get { return nextIndex; } }
        public int CompletedCount { get; private set; }
        public int CancelledCount { get; private set; }
        public int GrantedCount { get; private set; }
        public RewardAdCreative PeekNext() { return provider.GetCreative(nextIndex); }

        public RewardAdSession BeginNext(bool rewardEligible = true)
        {
            if (Phase == RewardAdPhase.Playing || Phase == RewardAdPhase.CompletedAwaitingReward) return null;
            var c = provider.GetCreative(nextIndex);
            Session = new RewardAdSession(nextSessionId++, nextIndex, c) { rewardEligible = rewardEligible };
            Phase = RewardAdPhase.Playing;
            return Session;
        }

        /// <summary>仅报告真实回放时间；UI计时器不能调用它制造奖励。</summary>
        public bool ReportPlaybackProgress(double seconds)
        {
            if (Phase != RewardAdPhase.Playing || Session == null) return false;
            if (seconds > Session.maxObservedSeconds) Session.maxObservedSeconds = seconds;
            if (seconds >= RequiredSeconds - 0.06) return Complete();
            return false;
        }

        /// <summary>VideoPlayer已确实播到最后一帧/loop完成时进入唯一可领奖状态。</summary>
        public bool Complete()
        {
            if (Phase != RewardAdPhase.Playing || Session == null) return false;
            Session.completed = true;
            // 领满后不禁看：完整观看同样计完成并轮播，但没有资格时永远不进入可领奖状态。
            Phase = Session.rewardEligible ? RewardAdPhase.CompletedAwaitingReward : RewardAdPhase.WatchedNoReward;
            CompletedCount++;
            // 只有真正看完才切到下一条；中途退出不会跳过当前创意。
            nextIndex = (nextIndex + 1) % provider.Count;
            return true;
        }

        public bool CancelNoReward()
        {
            if (Phase != RewardAdPhase.Playing || Session == null) return false;
            Session.cancelled = true;
            Phase = RewardAdPhase.CancelledNoReward;
            CancelledCount++;
            return true;
        }

        public bool MarkRewardGranted(int sessionId)
        {
            if (Phase != RewardAdPhase.CompletedAwaitingReward || Session == null || Session.sessionId != sessionId) return false;
            GrantedCount++;
            Phase = RewardAdPhase.RewardGranted;
            return true;
        }

        public bool MarkRewardDeferred(int sessionId)
        {
            if (Phase != RewardAdPhase.CompletedAwaitingReward || Session == null || Session.sessionId != sessionId) return false;
            Phase = RewardAdPhase.RewardDeferred;
            return true;
        }

        public bool MarkDailyLimit(int sessionId)
        {
            if (Session == null || Session.sessionId != sessionId) return false;
            Phase = RewardAdPhase.DailyLimit;
            return true;
        }
    }
}
