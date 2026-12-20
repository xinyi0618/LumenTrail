using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 双人合作机关的网络状态。
    ///
    /// 联机模式下每个客户端只控制自己的角色（另一端是 RemoteHero 镜像，没有碰撞），
    /// 所以「两人同时踩住两块板」必须靠事件同步：
    ///   本地踩上 → SetLocal(id,true) → 广播 "cs:id:1"
    ///   远端收到 → SetRemote(id,true)
    ///   判断时 IsOn(id) = local || remote
    /// </summary>
    public static class CoopNet
    {
        public const int MaxSwitches = 16;

        static readonly bool[] local = new bool[MaxSwitches];
        static readonly bool[] remote = new bool[MaxSwitches];

        /// <summary>每次进入关卡时清空（GameManager.Awake 调用）。</summary>
        public static void Reset()
        {
            for (var i = 0; i < MaxSwitches; i++)
            {
                local[i] = false;
                remote[i] = false;
            }
        }

        /// <summary>本地玩家踩上/离开某块踏板。仅在状态变化时广播。</summary>
        public static void SetLocal(int id, bool on)
        {
            if (id < 0 || id >= MaxSwitches) return;
            if (local[id] == on) return;

            local[id] = on;

            if (GameManager.TwoPlayerMode && LanNetwork.Instance != null)
                LanNetwork.Instance.SendEvent("cs:" + id + ":" + (on ? "1" : "0"));
        }

        /// <summary>收到远端的踏板状态（不再转发，避免死循环）。</summary>
        public static void SetRemote(int id, bool on)
        {
            if (id < 0 || id >= MaxSwitches) return;
            remote[id] = on;
        }

        /// <summary>该踏板是否被任意一方踩住。</summary>
        public static bool IsOn(int id)
        {
            if (id < 0 || id >= MaxSwitches) return false;
            return local[id] || remote[id];
        }

        public static bool IsLocalOn(int id)
        {
            if (id < 0 || id >= MaxSwitches) return false;
            return local[id];
        }

        public static bool IsRemoteOn(int id)
        {
            if (id < 0 || id >= MaxSwitches) return false;
            return remote[id];
        }

        /// <summary>
        /// 解析 "cs:&lt;id&gt;:&lt;0|1&gt;" 事件。返回 true 表示已消费该事件。
        /// </summary>
        public static bool HandleEvent(string evt)
        {
            if (string.IsNullOrEmpty(evt)) return false;
            if (!evt.StartsWith("cs:")) return false;

            var parts = evt.Split(':');
            if (parts.Length < 3) return true;

            int id, v;
            if (int.TryParse(parts[1], out id) && int.TryParse(parts[2], out v))
                SetRemote(id, v != 0);

            return true;
        }
    }
}
