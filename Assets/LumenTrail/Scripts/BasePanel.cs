using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 面板基类（PPT 实战项目的「面板基类」）。
    /// 统一管理显示 / 隐藏 / 淡入淡出，子类只需实现 OnBuild。
    /// </summary>
    public abstract class BasePanel : MonoBehaviour
    {
        protected RectTransform root;
        CanvasGroup group;
        bool built;

        [Tooltip("显示时是否阻止底层 UI 交互")]
        public bool blockRaycast = true;

        /// <summary>面板唯一名称。</summary>
        public abstract string PanelName { get; }

        void Awake()
        {
            EnsureInit();
        }

        protected void EnsureInit()
        {
            if (built) return;

            root = GetComponent<RectTransform>();
            if (root == null) root = gameObject.AddComponent<RectTransform>();

            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();

            OnBuild();
            built = true;
        }

        /// <summary>子类在此构建 UI。</summary>
        protected abstract void OnBuild();

        /// <summary>显示面板。</summary>
        public virtual void Show()
        {
            EnsureInit();
            gameObject.SetActive(true);
            if (group != null)
            {
                group.alpha = 1f;
                group.blocksRaycasts = blockRaycast;
                group.interactable = true;
            }
            OnShow();
        }

        /// <summary>隐藏面板。</summary>
        public virtual void Hide()
        {
            if (group != null)
            {
                group.blocksRaycasts = false;
                group.interactable = false;
            }
            OnHide();
            gameObject.SetActive(false);
        }

        /// <summary>是否正在显示。</summary>
        public bool IsVisible { get { return gameObject.activeSelf; } }

        /// <summary>显示内容时的额外逻辑。</summary>
        protected virtual void OnShow() { }

        /// <summary>隐藏时的额外逻辑。</summary>
        protected virtual void OnHide() { }
    }

    /// <summary>
    /// UI 管理器（PPT 实战项目的「UI 管理器」）。
    /// 统一注册 / 获取 / 显示 / 隐藏面板，避免各处直接操作 GameObject。
    /// </summary>
    public class UiManager : MonoBehaviour
    {
        public static UiManager Instance { get; private set; }

        readonly Dictionary<string, BasePanel> panels = new Dictionary<string, BasePanel>();
        readonly List<BasePanel> ordered = new List<BasePanel>();

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>注册面板。</summary>
        public void Register(BasePanel panel)
        {
            if (panel == null) return;
            panels[panel.PanelName] = panel;
            if (!ordered.Contains(panel)) ordered.Add(panel);
        }

        /// <summary>获取面板。</summary>
        public T Get<T>(string name) where T : BasePanel
        {
            BasePanel p;
            if (panels.TryGetValue(name, out p)) return p as T;
            return null;
        }

        /// <summary>显示指定面板。</summary>
        public void Show(string name)
        {
            BasePanel p;
            if (panels.TryGetValue(name, out p)) p.Show();
        }

        /// <summary>隐藏指定面板。</summary>
        public void Hide(string name)
        {
            BasePanel p;
            if (panels.TryGetValue(name, out p)) p.Hide();
        }

        /// <summary>隐藏全部面板。</summary>
        public void HideAll()
        {
            foreach (var p in ordered)
                if (p != null) p.Hide();
        }

        /// <summary>创建一个标准面板对象（带 CanvasGroup 与全屏锚点）。</summary>
        public static RectTransform CreatePanel(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return rt;
        }
    }
}
