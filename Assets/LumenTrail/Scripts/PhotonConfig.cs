using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// Photon 配置常量。
    /// AppID 单独存放，便于统一修改，也避免散落在多个文件里。
    /// </summary>
    public static class PhotonConfig
    {
        /// <summary>Photon Realtime AppID（来自 dashboard.photonengine.com）。</summary>
        public const string AppId = "26c74b0f-35a9-4eec-9789-f50b9ba790fe";

        /// <summary>默认房间名（两人房）。</summary>
        public const string DefaultRoom = "LumenTrail_Room";

        /// <summary>房间最大人数。</summary>
        public const int MaxPlayers = 2;

        /// <summary>是否启用 Photon 后端（未安装 SDK 时自动降级为局域网 TCP）。</summary>
        public static bool IsAvailable
        {
            get
            {
#if PHOTON_UNITY_NETWORKING
                return true;
#else
                return false;
#endif
            }
        }
    }
}
