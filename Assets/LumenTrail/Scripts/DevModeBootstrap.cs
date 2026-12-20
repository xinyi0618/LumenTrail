using UnityEngine;

namespace LumenTrail
{
    /// <summary>开发者模式自动挂载：任何场景启动都会创建一个常驻的 DevMode。</summary>
    public static class DevModeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (DevMode.Instance != null) return;

            var go = new GameObject("DevMode");
            go.AddComponent<DevMode>();
            Object.DontDestroyOnLoad(go);
        }
    }
}
