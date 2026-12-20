using System;
using UnityEngine;

#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using Photon.Realtime;
#endif

namespace LumenTrail
{
    /// <summary>
    /// Photon PUN2 联机后端。
    ///
    /// 设计要点：本类与 LanNetwork 保持完全相同的公开接口
    /// （StartHost / JoinGame / SendEvent / RemotePosition / HasRemote 等），
    /// 因此上层 UI（MainMenu）与 RemoteHero 无需任何改动即可切换后端。
    ///
    /// 编译条件：只有在工程中导入 Photon PUN2 SDK 并定义
    /// PHOTON_UNITY_NETWORKING 宏后，Photon 相关代码才会参与编译；
    /// 未导入时本类自动降级为空实现，不影响工程编译。
    /// </summary>
    public class PhotonNetworkManager : MonoBehaviour
    {
        public static PhotonNetworkManager Instance { get; private set; }

        public const string DefaultRoomName = "LumenTrail_Room";
        public const int MaxPlayersPerRoom = 2;

        public enum Role { None, Host, Client }

        public Role CurrentRole { get; private set; }
        public bool IsConnected { get; private set; }
        public string StatusMessage { get; private set; } = "未连接";
        public int LocalPlayerId { get; private set; }

        public Vector2 RemotePosition { get; private set; }
        public int RemoteFacing { get; private set; } = 1;
        public string RemotePose { get; private set; } = "idle";
        public float RemoteLastUpdate { get; private set; }
        public bool HasRemote { get; private set; }

        public event Action<string> OnRemoteEvent;

        HeroController hero;
        float sendTimer;
        const float SendInterval = 1f / 20f;   // 20Hz

#if PHOTON_UNITY_NETWORKING
        bool subscribed;

        /// <summary>初始化时把 AppID 写入 Photon 设置。</summary>
        void ApplyAppId()
        {
            PhotonNetwork.PhotonServerSettings.AppSettings.AppIdRealtime = PhotonConfig.AppId;
            PhotonNetwork.PhotonServerSettings.AppSettings.AppIdPun = PhotonConfig.AppId;
        }
#endif

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void BindHero(HeroController h)
        {
            hero = h;
        }

#if PHOTON_UNITY_NETWORKING

        // ============================ 已导入 Photon PUN2

        /// <summary>创建房间（主机）。</summary>
        public void StartHost(string playerName)
        {
            Subscribe();
            ApplyAppId();

            if (!PhotonNetwork.IsConnected)
            {
                PhotonNetwork.NickName = string.IsNullOrEmpty(playerName) ? "Host" : playerName;
                PhotonNetwork.ConnectUsingSettings();
                CurrentRole = Role.Host;
                StatusMessage = "正在连接 Photon...";
                return;
            }

            JoinOrCreateRoom();
        }

        /// <summary>加入房间（客户端）。</summary>
        public void JoinGame(string hostIp)
        {
            Subscribe();
            ApplyAppId();

            // Photon 用房间名而不是 IP，这里用传入的字符串当作房间名
            var room = string.IsNullOrEmpty(hostIp) ? DefaultRoomName : hostIp.Trim();

            if (!PhotonNetwork.IsConnected)
            {
                PhotonNetwork.NickName = "Client";
                PhotonNetwork.ConnectUsingSettings();
                CurrentRole = Role.Client;
                PendingRoom = room;
                StatusMessage = "正在连接 Photon...";
                return;
            }

            PhotonNetwork.JoinRoom(room);
            StatusMessage = "正在加入房间 " + room + "...";
        }

        string PendingRoom;

        void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;

            PhotonNetwork.NetworkingClient.StateChanged += OnStateChanged;
            PhotonNetwork.NetworkingClient.EventReceived += OnEventReceived;
        }

        void OnStateChanged(ClientState from, ClientState to)
        {
            if (to == ClientState.JoinedLobby)
            {
                StatusMessage = "已进入大厅";
                if (CurrentRole == Role.Host) JoinOrCreateRoom();
                else if (!string.IsNullOrEmpty(PendingRoom)) PhotonNetwork.JoinRoom(PendingRoom);
                else JoinOrCreateRoom();
            }
        }

        void JoinOrCreateRoom()
        {
            var opt = new RoomOptions
            {
                MaxPlayers = MaxPlayersPerRoom,
                IsVisible = true,
                IsOpen = true
            };

            PhotonNetwork.JoinOrCreateRoom(PendingRoom ?? DefaultRoomName, opt, TypedLobby.Default);
            StatusMessage = "正在创建/加入房间...";
        }

        void OnEventReceived(EventData data)
        {
            if (data.Code != PunEventCodes.State) return;

            // 位置
            var pos = (Vector2)data.CustomData;
            RemotePosition = pos;
            RemoteLastUpdate = Time.time;
            HasRemote = true;
        }

        void Update()
        {
            if (!PhotonNetwork.InRoom)
            {
                IsConnected = false;
                if (PhotonNetwork.NetworkClientState == ClientState.Disconnected)
                    StatusMessage = "未连接";
                return;
            }

            IsConnected = true;
            LocalPlayerId = PhotonNetwork.IsMasterClient ? 0 : 1;
            StatusMessage = "已连接（" + PhotonNetwork.CurrentRoom.PlayerCount + "/2）· 房间："
                            + PhotonNetwork.CurrentRoom.Name;

            // 定时同步位置
            sendTimer -= Time.deltaTime;
            if (sendTimer > 0f) return;
            sendTimer = SendInterval;

            if (hero == null || hero.IsDeadOrOver) return;

            var p = hero.transform.position;
            PhotonNetwork.RaiseEvent(
                PunEventCodes.State,
                new Vector2(p.x, p.y),
                new RaiseEventOptions { Receivers = ReceiverGroup.Others },
                new SendOptions { Reliability = false });
        }

        /// <summary>发送自定义事件（如通关）。</summary>
        public void SendEvent(string evt)
        {
            if (!PhotonNetwork.InRoom) return;

            PhotonNetwork.RaiseEvent(
                PunEventCodes.GameEvent,
                evt,
                new RaiseEventOptions { Receivers = ReceiverGroup.Others },
                new SendOptions { Reliability = true });
        }

        public string LocalIP()
        {
            return PhotonNetwork.IsConnected
                ? "Cloud（" + PhotonNetwork.CloudRegion + "）"
                : "未连接";
        }

        public void Shutdown()
        {
            if (PhotonNetwork.InRoom) PhotonNetwork.LeaveRoom();
            if (PhotonNetwork.IsConnected) PhotonNetwork.Disconnect();
            IsConnected = false;
            HasRemote = false;
            CurrentRole = Role.None;
            StatusMessage = "未连接";
        }

        static class PunEventCodes
        {
            public const byte State = 1;
            public const byte GameEvent = 2;
        }

#else

        // ============================ 未导入 Photon PUN2（降级空实现）

        public void StartHost(string playerName)
        {
            CurrentRole = Role.Host;
            StatusMessage = "未安装 Photon SDK";
            Debug.LogWarning("[Photon] 未检测到 Photon PUN2 SDK。请先导入 PUN2 并在 " +
                             "Player Settings > Scripting Define Symbols 中添加 PHOTON_UNITY_NETWORKING");
        }

        public void JoinGame(string hostIp)
        {
            CurrentRole = Role.Client;
            StatusMessage = "未安装 Photon SDK";
            Debug.LogWarning("[Photon] 未检测到 Photon PUN2 SDK。");
        }

        public void SendEvent(string evt) { }
        public string LocalIP() { return "未连接（缺 SDK）"; }

        public void Shutdown()
        {
            IsConnected = false;
            HasRemote = false;
            CurrentRole = Role.None;
            StatusMessage = "未连接";
        }

#endif
    }
}
