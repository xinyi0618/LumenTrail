using System;

namespace LumenTrail
{
    /// <summary>一次 UniTask 并行加载流水线的可核验记录（只读快照，供 F11 面板与自动化测试查看）。</summary>
    public sealed class UniTaskLoadReport
    {
        public string sceneName = "";
        public bool completed;
        public bool cancelled;
        public bool audioTimedOut;
        public float totalMs;
        public float sceneMs;
        public float audioMs;
        public int audioTotal = 24;
        public int audioCachedBefore;
        public int audioRequestedNew;
        public int audioLoadedNew;
        public int audioMissing;
        public string error = "";
        public string audioError = "";

        public int AudioReady { get { return audioCachedBefore + audioLoadedNew; } }
    }

    /// <summary>UniTask 异步加载的轻量遥测：保留最近一次结果及成功/取消/超时次数。</summary>
    public static class UniTaskLoadTelemetry
    {
        public const string EngineLabel = "Cysharp UniTask 2.5.12";
        public static UniTaskLoadReport Active { get; private set; }
        public static UniTaskLoadReport Last { get; private set; }
        public static int Completed { get; private set; }
        public static int Cancelled { get; private set; }
        public static int TimedOut { get; private set; }
        public static int Failed { get; private set; }
        public static int AudioLoads { get; private set; }
        public static int AudioTimedOut { get; private set; }

        public static void Begin(UniTaskLoadReport report)
        {
            Active = report;
        }

        public static void Finish(UniTaskLoadReport report)
        {
            Active = null;
            Last = report;
            if (report == null) return;
            if (report.cancelled) Cancelled++;
            else if (!string.IsNullOrEmpty(report.error)) Failed++;
            else if (report.completed) Completed++;
            if (report.audioTimedOut) AudioTimedOut++;
            AudioLoads++;
            if (report.audioTimedOut)
                UnityEngine.Debug.LogWarning("[UniTask] 音频预热超时，已回退正常音频加载: " + report.sceneName);
            if (report.completed)
                UnityEngine.Debug.Log("[UniTask] 场景=" + report.sceneName + " 完成=" + report.totalMs.ToString("0") +
                    "ms 场景=" + report.sceneMs.ToString("0") + "ms 音频=" + report.audioMs.ToString("0") + "ms" +
                    " 音频就绪=" + report.AudioReady + "/" + report.audioTotal + "（新载 " + report.audioLoadedNew + "）");
        }
    }
}
