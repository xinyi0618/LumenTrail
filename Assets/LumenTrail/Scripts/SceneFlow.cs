using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 统一场景切换入口：用 SceneManager.LoadSceneAsync 异步加载 + 全屏进度条。
    /// 所有 UI 按钮 / 重开 / 回主菜单的 LoadScene 都走这里。
    /// </summary>
    public static class SceneFlow
    {
        static bool busy;

        public static bool IsLoading { get { return busy; } }

        public static void Load(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            if (busy) return;   // 加载期间忽略重复点击
            busy = true;

            var go = new GameObject("SceneFlow");
            Object.DontDestroyOnLoad(go);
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
        RectTransform fill;
        Text percent;

        public void Begin(string sceneName)
        {
            BuildOverlay();
            StartCoroutine(Run(sceneName));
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

            var hint = UiKit.Rect(bg, "Hint");
            UiKit.Place(hint, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(900f, 30f));
            UiKit.Label(hint, "提灯人，马上就到下一段路", 18, UiKit.TextDim, TextAnchor.MiddleCenter);
        }

        IEnumerator Run(string sceneName)
        {
            if (!Application.CanStreamedLevelBeLoaded(sceneName))
            {
                Debug.LogWarning("[SceneFlow] 场景不在 Build Settings: " + sceneName);
                SceneFlow.Release();
                Destroy(gameObject);
                yield break;
            }

            var op = SceneManager.LoadSceneAsync(sceneName);
            if (op == null)
            {
                SceneFlow.Release();
                Destroy(gameObject);
                yield break;
            }

            op.allowSceneActivation = false;

            while (op.progress < 0.9f)
            {
                SetProgress(Mathf.Clamp01(op.progress / 0.9f));
                yield return null;
            }

            SetProgress(1f);
            yield return new WaitForSecondsRealtime(0.18f);

            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;

            SceneFlow.Release();
            Destroy(gameObject);
        }

        void SetProgress(float p)
        {
            if (fill != null) fill.sizeDelta = new Vector2(Mathf.Lerp(0f, 560f, p), 0f);
            if (percent != null) percent.text = Mathf.RoundToInt(p * 100f) + "%";
        }
    }
}
