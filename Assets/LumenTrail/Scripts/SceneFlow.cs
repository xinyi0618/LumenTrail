using System;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 统一场景切换入口：用 SceneManager.LoadSceneAsync 异步加载 + 全屏进度条。
    /// 所有 UI 按钮 / 重开 / 回主菜单的 LoadScene 都走这里。
    /// Cysharp UniTask 2.5.12 异步流水线：场景加载、24 个音频的并行预热与最短过场节拍同时启动，
    /// 用 UniTask.WhenAll 收束；超时/销毁可取消，结果写入 UniTaskLoadTelemetry（F11 可查看）。
    /// </summary>
    public static class SceneFlow
    {
        static bool busy;
        static bool announced;

        public static bool IsLoading { get { return busy; } }

        public static void Load(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            if (busy) return;   // 加载期间忽略重复点击
            busy = true;
            if (!announced)
            {
                announced = true;
                Debug.Log("[SceneFlow] UniTask 异步场景加载已启用（com.cysharp.unitask 2.5.12）");
            }

            var go = new GameObject("SceneFlow");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<SceneFlowRunner>().Begin(sceneName);
        }

        internal static void Release()
        {
            busy = false;
        }
    }

    /// <summary>加载中的过渡界面（DontDestroyOnLoad，切场景时不会销毁）。</summary>
    public class SceneFlowRunner : MonoBehaviour
    {
        public const float MinDisplaySeconds = 0.18f;
        /// <summary>音频并行预热超时（秒）；超时仅放弃预热，场景仍继续加载。自动化测试可临时设为 0 验证回退。</summary>
        public static float AudioPreloadTimeoutSeconds = 3f;

        RectTransform fill;
        Text percent;
        Text pipelineText;

        public void Begin(string sceneName)
        {
            BuildOverlay();
            RunAsync(sceneName).Forget();
        }

        void BuildOverlay()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;   // 盖在所有 HUD / 弹窗之上

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            gameObject.AddComponent<GraphicRaycaster>();   // 拦截加载中的点击

            var bg = UiKit.Rect(transform, "Bg");
            UiKit.Stretch(bg);
            UiKit.Image(bg, new Color(0.03f, 0.04f, 0.09f, 1f));

            var glow = UiKit.Rect(bg, "Glow");
            UiKit.Place(glow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 30f), new Vector2(900f, 200f));
            UiKit.Glow(glow, new Color(0.35f, 0.5f, 0.9f, 0.25f));

            var title = UiKit.Rect(bg, "Title");
            UiKit.Place(title, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(900f, 56f));
            UiKit.Label(title, "正在点亮前路…", 34, UiKit.Gold, TextAnchor.MiddleCenter, FontStyle.Bold);

            var bar = UiKit.Rect(bg, "Bar");
            UiKit.Place(bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -32f), new Vector2(560f, 18f));
            UiKit.Image(bar, new Color(0.14f, 0.17f, 0.26f, 1f));

            fill = UiKit.Rect(bar, "Fill");
            fill.anchorMin = new Vector2(0f, 0f);
            fill.anchorMax = new Vector2(0f, 1f);
            fill.pivot = new Vector2(0f, 0.5f);
            fill.anchoredPosition = Vector2.zero;
            fill.sizeDelta = new Vector2(0f, 0f);
            UiKit.Image(fill, UiKit.Gold);

            var pct = UiKit.Rect(bg, "Percent");
            UiKit.Place(pct, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -72f), new Vector2(300f, 30f));
            percent = UiKit.Label(pct, "0%", 20, UiKit.TextDim, TextAnchor.MiddleCenter);

            var pipeline = UiKit.Rect(bg, "UniTaskPipeline");
            UiKit.Place(pipeline, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -192f), new Vector2(1160f, 112f));
            pipelineText = UiKit.Label(pipeline, "", 19, new Color(0.66f, 0.82f, 1f, 0.94f), TextAnchor.MiddleCenter, FontStyle.Normal);
            pipelineText.lineSpacing = 1.2f;
            UpdatePipeline(0f, null, "准备并行任务…");

            var hint = UiKit.Rect(bg, "Hint");
            UiKit.Place(hint, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -292f), new Vector2(900f, 30f));
            UiKit.Label(hint, "提灯人，马上就到下一段路", 18, UiKit.TextDim, TextAnchor.MiddleCenter);
        }

        async UniTaskVoid RunAsync(string sceneName)
        {
            var token = this.GetCancellationTokenOnDestroy();
            var report = new UniTaskLoadReport { sceneName = sceneName };
            UniTaskLoadTelemetry.Begin(report);
            var totalWatch = System.Diagnostics.Stopwatch.StartNew();
            var audioProgress = new Sound.AudioPreloadProgress();
            try
            {
                if (!Application.CanStreamedLevelBeLoaded(sceneName))
                {
                    report.error = "场景不在 Build Settings";
                    Debug.LogWarning("[SceneFlow] 场景不在 Build Settings: " + sceneName);
                    return;
                }

                var op = SceneManager.LoadSceneAsync(sceneName);
                if (op == null)
                {
                    report.error = "无法开始异步加载";
                    Debug.LogWarning("[SceneFlow] 无法开始异步加载: " + sceneName);
                    return;
                }

                op.allowSceneActivation = false;
                // 过场节拍从场景开始加载时就独立计时。Unity 在 LoadSceneAsync 激活前不推进 Resources.LoadAsync，
                // 所以先激活新场景，再保持过场遮罩、同帧发出 24 路音频 ResourceRequest，由 UniTask.WhenAll 等音频与节拍一起完成。
                var minDisplayTask = UniTask.Delay(TimeSpan.FromSeconds(MinDisplaySeconds), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, token);
                var gateWatch = System.Diagnostics.Stopwatch.StartNew();
                while (op.progress < 0.9f)
                {
                    SetProgress(Mathf.Clamp01(op.progress / 0.9f));
                    UpdatePipeline(Mathf.Clamp01(op.progress / 0.9f), null, "场景加载中 · 预备并行音频预热…");
                    await UniTask.Yield(PlayerLoopTiming.Update, token);
                }
                SetProgress(1f);
                UpdatePipeline(1f, audioProgress, "场景载入完成，激活下一场景并预热音频…");
                op.allowSceneActivation = true;
                while (!op.isDone) await UniTask.Yield(PlayerLoopTiming.Update, token);
                report.sceneMs = (float)totalWatch.Elapsed.TotalMilliseconds;

                using (var audioCts = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    if (AudioPreloadTimeoutSeconds <= 0f) audioCts.Cancel();
                    else audioCts.CancelAfter(TimeSpan.FromSeconds(AudioPreloadTimeoutSeconds));
                    var audioTask = Sound.PreloadAllAsync(audioProgress, audioCts.Token);
                    UpdatePipeline(1f, audioProgress, "新场景已激活 · UniTask.WhenAll 等待音频预热与过场节拍…");

                    var joined = UniTask.WhenAll(audioTask, minDisplayTask);
                    try
                    {
                        while (joined.Status == UniTaskStatus.Pending)
                        {
                            UpdatePipeline(1f, audioProgress, "新场景已激活 · 24 路音频预热与过场节拍并行进行中");
                            await UniTask.Yield(PlayerLoopTiming.Update, token);
                        }
                        await joined;
                    }
                    catch (OperationCanceledException) when (!token.IsCancellationRequested)
                    {
                        // 只有音频预热自己的超时令牌被触发：记录并回退到 Sound.Play 的同步按需加载，不阻塞切场。
                        report.audioTimedOut = true;
                        report.audioMs = (float)totalWatch.Elapsed.TotalMilliseconds - report.sceneMs;
                        Debug.LogWarning("[SceneFlow] 音频预热超时（" + AudioPreloadTimeoutSeconds.ToString("0.0") + "s），回退同步加载；场景继续");
                        var remain = MinDisplaySeconds - (float)gateWatch.Elapsed.TotalSeconds;
                        if (remain > 0f) await UniTask.Delay(TimeSpan.FromSeconds(remain), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, token);
                    }
                    catch (Exception ex) when (!token.IsCancellationRequested)
                    {
                        report.audioError = ex.GetType().Name + ": " + ex.Message;
                        report.audioMs = (float)totalWatch.Elapsed.TotalMilliseconds - report.sceneMs;
                        Debug.LogWarning("[SceneFlow] 音频预热异常，回退同步加载；场景继续: " + report.audioError);
                        var remain = MinDisplaySeconds - (float)gateWatch.Elapsed.TotalSeconds;
                        if (remain > 0f) await UniTask.Delay(TimeSpan.FromSeconds(remain), DelayType.UnscaledDeltaTime, PlayerLoopTiming.Update, token);
                    }

                    if (report.audioMs <= 0f) report.audioMs = audioProgress.ElapsedMs;
                    report.audioTotal = audioProgress.Total > 0 ? audioProgress.Total : 24;
                    report.audioCachedBefore = audioProgress.CachedBefore;
                    report.audioRequestedNew = audioProgress.Started;
                    report.audioLoadedNew = audioProgress.LoadedNew;
                    report.audioMissing = audioProgress.Missing;
                    UpdatePipeline(1f, audioProgress, report.audioTimedOut ? "音频预热超时 → 已回退按需加载" : "全部就绪 · 关闭过场并进入游戏");
                }

                report.completed = true;
            }
            catch (OperationCanceledException)
            {
                // 加载器在加载途中被销毁：令牌自动取消，后续不再触达已销毁的进度条。
                report.cancelled = true;
                Debug.Log("[SceneFlow] 异步加载随加载器销毁而取消");
            }
            catch (Exception ex)
            {
                // 异常不留在 UniTaskVoid：记录堆栈并一定释放 busy，避免后续点击永远无响应。
                report.error = ex.GetType().Name + ": " + ex.Message;
                Debug.LogException(ex);
            }
            finally
            {
                // 取消/失败时也保留已经启动过的音频任务快照，F11 诊断能看到是哪一项出了状况。
                if (report.audioTotal == 0 && audioProgress.Total > 0)
                {
                    report.audioTotal = audioProgress.Total;
                    report.audioCachedBefore = audioProgress.CachedBefore;
                    report.audioRequestedNew = audioProgress.Started;
                    report.audioLoadedNew = audioProgress.LoadedNew;
                    report.audioMissing = audioProgress.Missing;
                }
                report.totalMs = (float)totalWatch.Elapsed.TotalMilliseconds;
                UniTaskLoadTelemetry.Finish(report);
                SceneFlow.Release();
                if (this != null) Destroy(gameObject);
            }
        }

        void UpdatePipeline(float scene01, Sound.AudioPreloadProgress audio, string note)
        {
            if (pipelineText == null) return;
            var done = audio != null ? audio.Finished : 0;
            var total = audio != null ? audio.Total : 24;
            pipelineText.text = UniTaskLoadTelemetry.EngineLabel + " · UniTask.WhenAll 并行加载\n" +
                "场景 " + Mathf.RoundToInt(scene01 * 100f) + "%　｜　音频预热 " + done + "/" + total +
                "　｜　最短过场 " + MinDisplaySeconds.ToString("0.00") + "s\n" + note;
        }

        void SetProgress(float p)
        {
            if (fill != null) fill.sizeDelta = new Vector2(Mathf.Lerp(0f, 560f, p), 0f);
            if (percent != null) percent.text = Mathf.RoundToInt(p * 100f) + "%";
        }
    }
}
