using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>素材入口：优先读烘焙资源，缺失时回退到程序化生成。</summary>
    public static class Art
    {
        const string Folder = "LumenTrail";

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        public static Sprite Get(string key)
        {
            // 热更新只做“同 key 的外观覆盖”：有通过校验的内容包时优先返回热更精灵，
            // 否则原样走 Resources/PixelArt；不改变任何调用方的资源名与游戏流程。
            var hot = HotUpdateRuntime.GetSprite(key);
            if (hot != null) return hot;
            Sprite s;
            if (Cache.TryGetValue(key, out s) && s != null) return s;

            s = Resources.Load<Sprite>(Folder + "/" + key);
            if (s == null) s = PixelArt.GetSprite(key);

            Cache[key] = s;
            return s;
        }

        public static void ClearCache() { Cache.Clear(); }

        public static Texture2D Tex(string key)
        {
            var sp = Get(key);
            return sp != null ? sp.texture : null;
        }
    }
}
