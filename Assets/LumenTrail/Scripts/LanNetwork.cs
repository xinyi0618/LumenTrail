using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 局域网联机（Photon 风格的房间架构）。
    ///
    /// 设计上刻意模仿 Photon PUN 的语义，便于将来无缝切换到真正的 Photon：
    ///   · 房间名（RoomName）而非裸 IP
    ///   · MasterClient 概念（房主）
    ///   · 20Hz 状态同步 + 插值
    ///   · 心跳与超时检测
    ///   · 事件通道（RaiseEvent 语义）
    ///
    /// 协议（纯文本，换行分隔）：
    ///   HELLO|room|playerName          握手，客户端请求进房
    ///   WELCOME|playerId|room          房主确认
    ///   REJECT|reason                  拒绝进房
    ///   S|x|y|facing|pose|hp           状态同步（20Hz）
    ///   E|eventName                    事件
    ///   PING / PONG                    心跳
    ///   BYE                            主动离开
    /// </summary>
    public class LanNetwork : MonoBehaviour
    {
        public static LanNetwork Instance { get; private set; }

        public const int DefaultPort = 47777;

        /// <summary>
        /// 本机测试模式：允许连 127.0.0.1，并用第二个端口，
        /// 便于在一台电脑上双开测试联机。
        /// 第二个实例读环境变量 LT_TEST_CLIENT=1 启用。
        /// </summary>
        public static bool LocalTestMode
        {
            get
            {
                return System.Environment.GetEnvironmentVariable("LT_TEST_CLIENT") == "1";
            }
        }

        /// <summary>实际使用的端口（测试模式客户端不变，房主也不变，靠不同 exe 实例区分）。</summary>
        public int Port { get { return DefaultPort; } }
        public const string DefaultRoom = "LumenTrail";

        public enum Role { None, Host, Client }

        public Role CurrentRole { get; private set; }
        /// <summary>是否已连接（由 connected 字段驱动）。</summary>
        public bool IsConnected { get { return connected && handshaked; } }
        public string StatusMessage { get; private set; } = "未连接";
        public int LocalPlayerId { get; private set; }
        public string RoomName { get; private set; } = DefaultRoom;
        public string PlayerName { get; private set; } = "Player";

        /// <summary>是否为房主（对应 Photon 的 IsMasterClient）。</summary>
        public bool IsMasterClient { get { return CurrentRole == Role.Host; } }

        /// <summary>房间内玩家数。</summary>
        public int PlayerCount { get { return IsConnected ? 2 : (CurrentRole == Role.Host ? 1 : 0); } }

        public Vector2 RemotePosition { get; private set; }
        public int RemoteFacing { get; private set; } = 1;
        public string RemotePose { get; private set; } = "idle";
        public int RemoteHearts { get; private set; } = 3;
        public float RemoteLastUpdate { get; private set; }
        public bool HasRemote { get { return remoteReady; } }

        public event Action<string> OnRemoteEvent;
        public event Action<int> OnRemoteJoined;
        public event Action OnRemoteLeft;

        public int PingMs { get; private set; }

        TcpListener listener;
        TcpClient client;
        NetworkStream stream;
        Thread acceptThread;
        Thread readThread;
        readonly object sendLock = new object();

        HeroController hero;
        volatile bool connected;
        volatile bool remoteReady;
        float sendTimer;
        float pingTimer;
        float lastRecvTime;
        bool pendingPing;
        float pingSentTime;

        const float SendInterval = 1f / 20f;    // 20Hz 状态同步
        const float PingInterval = 2f;          // 2 秒一次心跳
        const float TimeoutSeconds = 8f;        // 8 秒无数据判定断线
        const float HandshakeTimeout = 5f;      // 握手超时

        volatile bool handshaked;
        float handshakeTimer;

        /// <summary>后台线程用的时间戳（不能访问 Time.time）。</summary>
        long lastRecvRealTime;

        readonly Queue<string> inbox = new Queue<string>();
        readonly object inboxLock = new object();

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

        public void BindHero(HeroController h) { hero = h; }

        /// <summary>当前 IP（供房主展示给客人）。</summary>
        /// <summary>
        /// 获取本机的局域网 IPv4 地址。
        /// 优先级：物理网卡（WLAN/以太网） > 其他；跳过 VirtualBox/VMware/Hyper-V 虚拟网卡。
        /// </summary>
        public string LocalIP()
        {
            try
            {
                var physical = new System.Collections.Generic.List<string>();
                var fallback = new System.Collections.Generic.List<string>();

                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;

                    var niName = (ni.Name + " " + ni.Description).ToLowerInvariant();

                    // 虚拟网卡标记
                    var isVirtual = niName.Contains("virtualbox")
                                 || niName.Contains("vmware")
                                 || niName.Contains("hyper-v")
                                 || niName.Contains("vethernet")
                                 || niName.Contains("tap-")
                                 || niName.Contains("tun");

                    foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var s = addr.Address.ToString();
                        if (!IsPrivateLan(s)) continue;

                        if (isVirtual) fallback.Add(s);
                        else physical.Add(s);
                    }
                }

                if (physical.Count > 0) return physical[0];
                if (fallback.Count > 0) return fallback[0];

                // 最后再尝试 DNS
                var host = Dns.GetHostEntry(Dns.GetHostName());
                foreach (var ip in host.AddressList)
                {
                    if (ip.AddressFamily != AddressFamily.InterNetwork) continue;
                    var s = ip.ToString();
                    if (IsPrivateLan(s)) return s;
                }
            }
            catch { }

            return "127.0.0.1";
        }

        /// <summary>所有可用局域网 IP（供 UI 展示，让用户挑选正确的那个）。</summary>
        public string[] AllLocalIPs()
        {
            var list = new System.Collections.Generic.List<string>();

            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;

                    foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var s = addr.Address.ToString();
                        if (IsPrivateLan(s) && !list.Contains(s)) list.Add(s);
                    }
                }
            }
            catch { }

            return list.ToArray();
        }

        /// <summary>判断是否为常见局域网私有地址。</summary>
        static bool IsPrivateLan(string ip)
        {
            if (string.IsNullOrEmpty(ip)) return false;
            if (ip.StartsWith("127.")) return false;
            if (ip.StartsWith("169.254.")) return false;

            var parts = ip.Split('.');
            if (parts.Length != 4) return false;

            int a, b;
            if (!int.TryParse(parts[0], out a)) return false;
            if (!int.TryParse(parts[1], out b)) return false;

            // 10.x.x.x
            if (a == 10) return true;
            // 172.16 ~ 172.31
            if (a == 172 && b >= 16 && b <= 31) return true;
            // 192.168.x.x
            if (a == 192 && b == 168) return true;

            return false;
        }

        // ======================================================== 房主

        public void StartHost(string roomOrName)
        {
            Shutdown();

            PlayerName = string.IsNullOrEmpty(roomOrName) ? "Host" : roomOrName;
            RoomName = string.IsNullOrEmpty(roomOrName) ? DefaultRoom : roomOrName;
            CurrentRole = Role.Host;
            LocalPlayerId = 0;

            try
            {
                listener = new TcpListener(IPAddress.Any, DefaultPort);
                listener.Start();

                acceptThread = new Thread(AcceptLoop) { IsBackground = true };
                acceptThread.Start();

                StatusMessage = "房间已创建，等待玩家加入…";
                Debug.Log("[LAN] 房主已启动，端口 " + DefaultPort + "，房间 " + RoomName);
            }
            catch (Exception e)
            {
                StatusMessage = "创建房间失败：" + e.Message;
                Debug.LogError("[LAN] " + e.Message);
                CurrentRole = Role.None;
            }
        }

        void AcceptLoop()
        {
            while (listener != null)
            {
                try
                {
                    var c = listener.AcceptTcpClient();
                    c.NoDelay = true;

                    // 只允许一对一房间：已有玩家时明确拒绝第三台电脑，绝不覆盖正在运行的连接。
                    if (connected)
                    {
                        try
                        {
                            var reject = Encoding.UTF8.GetBytes("REJECT|房间已满（最多 2 人）\n");
                            var rs = c.GetStream();
                            rs.Write(reject, 0, reject.Length);
                            rs.Flush();
                        }
                        catch { }
                        try { c.Close(); } catch { }
                        continue;
                    }

                    // 新客人接入：重置上一次握手的残留状态，重新走 HELLO/WELCOME。
                    handshaked = false;
                    handshakeTimer = 0f;
                    pendingPing = false;
                    remoteReady = false;
                    client = c;
                    stream = c.GetStream();

                    // 先启动读取线程，再置连接标志，
                    // 避免 Update 抢在读取线程启动前发心跳。
                    readThread = new Thread(ReadLoop) { IsBackground = true };
                    readThread.Start();

                    // 注意：后台线程不能访问 Time.time，改用 Stopwatch
                    lastRecvRealTime = System.Diagnostics.Stopwatch.GetTimestamp();
                    connected = true;

                    StatusMessage = "玩家已加入";
                    Debug.Log("[LAN] 客户端已连接：" + c.Client.RemoteEndPoint);

                    SendRaw("WELCOME|1|" + RoomName);
                }
                catch (SocketException) { break; }
                catch (Exception e)
                {
                    Debug.LogWarning("[LAN] accept: " + e.Message);
                    break;
                }
            }
        }

        // ======================================================== 客户端

        public void JoinGame(string hostIpOrRoom)
        {
            Shutdown();

            var addr = string.IsNullOrEmpty(hostIpOrRoom)
                ? SaveStore.GetGlobalString("LT.LastHost", "")
                : hostIpOrRoom.Trim();

            // 空地址直接拒绝，避免连回自己
            if (string.IsNullOrEmpty(addr))
            {
                StatusMessage = "请先填写房主的 IP 地址";
                CurrentRole = Role.None;
                return;
            }

            // 连自己 = 没有另一台机器，给出明确提示（本机测试模式放行）
            if (!LocalTestMode &&
                (addr == "127.0.0.1" || addr == "localhost" || addr == LocalIP()))
            {
                StatusMessage = "这是本机地址，请填写队友电脑的 IP（单机测试请看说明）";
                CurrentRole = Role.None;
                return;
            }

            PlayerName = "Client";
            RoomName = DefaultRoom;
            CurrentRole = Role.Client;
            LocalPlayerId = 1;

            try
            {
                client = new TcpClient();
                client.NoDelay = true;

                var result = client.BeginConnect(addr, DefaultPort, null, null);
                if (!result.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(4)))
                {
                    StatusMessage = "连接超时，请检查 IP 与防火墙";
                    CurrentRole = Role.None;
                    try { client.Close(); } catch { }
                    return;
                }

                client.EndConnect(result);
                stream = client.GetStream();
                connected = true;
                lastRecvTime = Time.time;

                SaveStore.SetGlobalString("LT.LastHost", addr);

                SendRaw("HELLO|" + RoomName + "|" + PlayerName);

                readThread = new Thread(ReadLoop) { IsBackground = true };
                readThread.Start();

                StatusMessage = "已连接到 " + addr;
                Debug.Log("[LAN] 已连接主机 " + addr);
            }
            catch (Exception e)
            {
                StatusMessage = "连接失败：" + e.Message;
                Debug.LogWarning("[LAN] " + e.Message);
                CurrentRole = Role.None;
                connected = false;
            }
        }

        // ======================================================== 收发

        void ReadLoop()
        {
            var buffer = new byte[4096];
            var sb = new StringBuilder();

            while (connected)
            {
                try
                {
                    if (stream == null || !stream.CanRead) break;

                    var n = stream.Read(buffer, 0, buffer.Length);
                    if (n <= 0) break;

                    var chunk = Encoding.UTF8.GetString(buffer, 0, n);
                    sb.Append(chunk);

                    while (true)
                    {
                        var text = sb.ToString();
                        var idx = text.IndexOf('\n');
                        if (idx < 0) break;

                        var line = text.Substring(0, idx).Trim();
                        sb.Remove(0, idx + 1);

                        if (line.Length == 0) continue;

                        lock (inboxLock) inbox.Enqueue(line);
                    }
                }
                catch (Exception)
                {
                    break;
                }
            }

            if (connected)
            {
                connected = false;
                StatusMessage = "对方已断开";
            }
        }

        void Update()
        {
            // 处理收到的消息（主线程）
            while (true)
            {
                string msg;
                lock (inboxLock)
                {
                    if (inbox.Count == 0) break;
                    msg = inbox.Dequeue();
                }
                Parse(msg);
            }

            if (!connected) return;

            // 握手完成前不发心跳和状态，避免抢跑
            if (!handshaked)
            {
                handshakeTimer += Time.deltaTime;
                if (handshakeTimer > HandshakeTimeout)
                {
                    connected = false;
                    StatusMessage = "握手超时";
                    Debug.LogWarning("[LAN] 握手超时");
                }
                return;
            }

            // 超时检测
            if (Time.time - lastRecvTime > TimeoutSeconds)
            {
                connected = false;
                StatusMessage = "连接超时";
                Debug.LogWarning("[LAN] 超过 " + TimeoutSeconds + " 秒无数据，判定断线");
                return;
            }

            // 心跳
            pingTimer -= Time.deltaTime;
            if (pingTimer <= 0f)
            {
                pingTimer = PingInterval;
                pendingPing = true;
                pingSentTime = Time.time;
                SendRaw("PING");
            }

            // 状态同步
            sendTimer -= Time.deltaTime;
            if (sendTimer > 0f) return;
            sendTimer = SendInterval;

            SendState();
        }

        void SendState()
        {
            if (hero == null || !connected) return;
            if (hero.IsDeadOrOver) return;

            var gm = GameManager.Instance;
            var hp = gm != null ? gm.Hearts : 3;

            var pose = hero.State.ToString().ToLower();
            var msg = "S|" +
                      hero.transform.position.x.ToString("0.00") + "|" +
                      hero.transform.position.y.ToString("0.00") + "|" +
                      hero.FacingSign + "|" +
                      pose + "|" + hp + "|" + (gm != null ? gm.MaxHearts : 3);

            SendRaw(msg);
        }

        public void SendRaw(string msg)
        {
            if (!connected || stream == null) return;

            try
            {
                lock (sendLock)
                {
                    var bytes = Encoding.UTF8.GetBytes(msg + "\n");
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LAN] 发送失败: " + e.Message);
                connected = false;
                StatusMessage = "连接已断开";
            }
        }

        /// <summary>发送游戏事件（对应 Photon 的 RaiseEvent）。</summary>
        public void SendEvent(string evt)
        {
            SendRaw("E|" + evt);
        }

        // ======================================================== 解析

        void Parse(string msg)
        {
            var parts = msg.Split('|');

            switch (parts[0])
            {
                case "S":
                    if (parts.Length >= 6)
                    {
                        float x, y;
                        int facing, hp;
                        if (float.TryParse(parts[1], out x) &&
                            float.TryParse(parts[2], out y) &&
                            int.TryParse(parts[3], out facing))
                        {
                            RemotePosition = new Vector2(x, y);
                            RemoteFacing = facing;
                            RemotePose = parts[4];

                            if (int.TryParse(parts[5], out hp))
                            {
                                RemoteHearts = hp;

                                // 共享血量同步：以房主（MasterClient）为准
                                var gm = GameManager.Instance;
                                var remoteMax = 0;
                                if (parts.Length >= 7) int.TryParse(parts[6], out remoteMax);
                                if (gm != null && GameManager.TwoPlayerMode)
                                {
                                    if (IsMasterClient)
                                    {
                                        // 房主收到客人的血量：以房主本地为准，不覆盖
                                    }
                                    else
                                    {
                                        // 客人接收房主的血量：直接跟随
                                        gm.SyncHeartsFromHost(hp, remoteMax);
                                    }
                                }
                            }

                            RemoteLastUpdate = Time.time;
                            remoteReady = true;
                            lastRecvTime = Time.time;
                        }
                    }
                    break;

                case "E":
                    lastRecvTime = Time.time;
                    if (parts.Length >= 2 && OnRemoteEvent != null)
                        OnRemoteEvent(parts[1]);
                    break;

                case "PING":
                    lastRecvTime = Time.time;
                    SendRaw("PONG");
                    break;

                case "PONG":
                    lastRecvTime = Time.time;
                    if (pendingPing)
                    {
                        PingMs = Mathf.RoundToInt((Time.time - pingSentTime) * 1000f);
                        pendingPing = false;
                    }
                    break;

                case "WELCOME":
                    lastRecvTime = Time.time;
                    connected = true;
                    handshaked = true;
                    handshakeTimer = 0f;
                    StatusMessage = "已进入房间";
                    if (OnRemoteJoined != null) OnRemoteJoined(1);
                    break;

                case "HELLO":
                    // 房主收到客人握手，标记完成
                    lastRecvTime = Time.time;
                    connected = true;
                    handshaked = true;
                    handshakeTimer = 0f;
                    StatusMessage = "玩家已加入（" + (parts.Length >= 2 ? parts[1] : "客人") + "）";
                    if (OnRemoteJoined != null) OnRemoteJoined(1);
                    break;

                case "REJECT":
                    StatusMessage = parts.Length >= 2 ? "被拒绝：" + parts[1] : "被拒绝";
                    connected = false;
                    break;

                case "BYE":
                    connected = false;
                    remoteReady = false;
                    StatusMessage = "对方已离开";
                    if (OnRemoteLeft != null) OnRemoteLeft();
                    break;
            }
        }

        // ======================================================== 关闭

        public void Shutdown()
        {
            try
            {
                if (connected) SendRaw("BYE");
            }
            catch { }

            connected = false;
            remoteReady = false;
            handshaked = false;
            handshakeTimer = 0f;

            try { if (stream != null) stream.Close(); } catch { }
            try { if (client != null) client.Close(); } catch { }
            try { if (listener != null) listener.Stop(); } catch { }

            stream = null;
            client = null;
            listener = null;
            acceptThread = null;
            readThread = null;

            CurrentRole = Role.None;
            StatusMessage = "未连接";

            lock (inboxLock) inbox.Clear();
        }
    }
}
