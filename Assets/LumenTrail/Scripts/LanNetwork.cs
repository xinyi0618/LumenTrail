using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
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
    ///   …|HOT|version                  握手附加字段：双方已应用的热更新版本（1.0.1 内置 / 1.0.5~1.0.7）；缺省视为旧版，禁止开局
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
        /// <summary>4 位房间号广播发现端口（UDP，只发局域网广播，不发公网）。</summary>
        public const int DiscoveryPort = 47778;
        const string RoomMagic = "LUMEN_TRAIL_ROOM_V1";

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
        /// <summary>房主的 4 位房间号；未创建房间时为空。</summary>
        public string RoomCode { get { return CurrentRole == Role.Host && IsFourDigitCode(RoomName) ? RoomName : ""; } }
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

        /// <summary>本机当前已应用的热更新版本（内置 1.0.1 或已安装热更层）；联机双方必须一致，避免一半人看圣诞/跨年另一半还是旧贴图。</summary>
        public string LocalHotVersion { get { HotUpdateRuntime.EnsureLoaded(); return HotUpdateRuntime.ActiveVersion; } }
        /// <summary>握手时对方声明的热更新版本；空串表示对方客户端太旧，没有 HOT 字段。</summary>
        public string RemoteHotVersion { get; private set; } = "";
        /// <summary>本局由房主统一选定的两名角色（房主自己 + 被分配的玩家2）。两端都使用这一份名单。</summary>
        public int HostCharacterIndex { get; private set; } = -1;
        public int GuestCharacterIndex { get; private set; } = -1;

        /// <summary>房主在联机页改玩家2角色：立即更新权威名单并下发，不等下一帧轮询。</summary>
        public void SetGuestCharacterFromHost(int idx)
        {
            if (CurrentRole != Role.Host) return;
            int max = CharacterCatalog.All().Length - 1;
            HostCharacterIndex = Mathf.Clamp(CharacterCatalog.CurrentIndex, 0, max);
            GuestCharacterIndex = Mathf.Clamp(idx, 0, max);
            CharacterCatalog.Player2Index = GuestCharacterIndex;
            if (IsConnected) SendEvent("cr:" + HostCharacterIndex + ":" + GuestCharacterIndex);
        }

        /// <summary>客人在联机页选玩家2角色：作为请求发给房主，房主接受后仍以房主广播的名单为准。</summary>
        public void RequestGuestCharacter(int idx)
        {
            if (CurrentRole != Role.Client) return;
            int max = CharacterCatalog.All().Length - 1;
            GuestCharacterIndex = Mathf.Clamp(idx, 0, max);
            if (IsConnected) SendEvent("crq:" + GuestCharacterIndex);
        }
        /// <summary>握手后双方热更版本不一致（包括对方是旧版本未上报）：LAN 面板显示红色提示并禁止开局。</summary>
        public bool HotVersionMismatch { get { return IsConnected && RemoteHotVersion != LocalHotVersion; } }
        public bool HotVersionSynced { get { return IsConnected && RemoteHotVersion == LocalHotVersion; } }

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
        volatile bool roomBeaconRunning;
        Thread roomBeaconThread;
        UdpClient roomBeaconSender;
        volatile bool roomResponderRunning;
        Thread roomResponderThread;
        UdpClient roomResponder;
        const string RoomQueryMagic = "LUMEN_TRAIL_FIND_V2";

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                // 退出游戏时也停止后台发现线程，避免对象销毁后线程仍访问 Instance/RoomName。
                Shutdown();
                Instance = null;
            }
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

        /// <summary>
        /// 写入房间发现数据包的候选地址：实体网卡优先、虚拟网卡备选。
        /// 客户端先连接“实际回复到达的源地址”，失败后才依次尝试这里的候选，避免多网卡主机被带向不可达的虚拟地址。
        /// 绝不把 127.0.0.1 / APIPA 发给另一台电脑。
        /// </summary>
        static string[] HostCandidateIPs()
        {
            var physical = new List<string>();
            var fallback = new List<string>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var niName = (ni.Name + " " + ni.Description).ToLowerInvariant();
                    var isVirtual = niName.Contains("virtualbox") || niName.Contains("vmware") || niName.Contains("hyper-v")
                                 || niName.Contains("vethernet") || niName.Contains("tap-") || niName.Contains("tun");
                    foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var s = addr.Address.ToString();
                        if (!IsPrivateLan(s)) continue;
                        var dst = isVirtual ? fallback : physical;
                        if (!dst.Contains(s)) dst.Add(s);
                    }
                }
            }
            catch { }
            foreach (var s in fallback) if (!physical.Contains(s)) physical.Add(s);
            return physical.ToArray();
        }

        byte[] BuildRoomBeaconPayload()
        {
            // 前三段与旧版完全兼容；第四段是本次新增的候选地址列表，旧客户端会忽略未知字段。
            return Encoding.UTF8.GetBytes(RoomMagic + "|" + RoomName + "|" + DefaultPort + "|" + string.Join(",", HostCandidateIPs()));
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

        /// <summary>兼容旧调用：未给 4 位合法房间号时自动生成一个（1000~9999）。</summary>
        public void StartHost(string roomOrName)
        {
            StartHostWithCode(IsFourDigitCode(roomOrName) ? roomOrName.Trim() : GenerateRoomCode());
        }

        /// <summary>创建房间并广播 4 位房间号；同一局域网的玩家只需输入房间号即可被发现。</summary>
        public void StartHostWithCode(string code)
        {
            Shutdown();
            if (!IsFourDigitCode(code)) code = GenerateRoomCode();

            PlayerName = "Host";
            RoomName = code.Trim();
            CurrentRole = Role.Host;
            LocalPlayerId = 0;
            HostCharacterIndex = CharacterCatalog.CurrentIndex;
            GuestCharacterIndex = CharacterCatalog.Player2Index;

            try
            {
                listener = new TcpListener(IPAddress.Any, DefaultPort);
                listener.Start();

                acceptThread = new Thread(AcceptLoop) { IsBackground = true };
                acceptThread.Start();
                StartRoomResponder();
                StartRoomBeacon();

                StatusMessage = "房间 " + RoomName + " 已创建，等待队友输入房间号加入…";
                Debug.Log("[LAN] 房主已启动，TCP " + DefaultPort + "，4位房间号 " + RoomName + "，UDP 发现 " + DiscoveryPort + "，候选地址 " + string.Join(",", HostCandidateIPs()));
            }
            catch (Exception e)
            {
                StatusMessage = "创建房间失败：" + e.Message;
                Debug.LogError("[LAN] " + e.Message);
                CurrentRole = Role.None;
            }
        }

        public static string GenerateRoomCode()
        {
            var buf = new byte[4];
            using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider()) rng.GetBytes(buf);
            uint v = BitConverter.ToUInt32(buf, 0) % 9000u;
            return (1000 + (int)v).ToString();
        }

        public static bool IsFourDigitCode(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.Length != 4) return false;
            for (int i = 0; i < 4; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        // ======================================================== 4 位房间号 UDP 发现（仅局域网广播）

        void StartRoomBeacon()
        {
            try
            {
                roomBeaconSender = new UdpClient();
                roomBeaconSender.EnableBroadcast = true;
                roomBeaconRunning = true;
                roomBeaconThread = new Thread(RoomBeaconLoop) { IsBackground = true };
                roomBeaconThread.Start();
            }
            catch (Exception e) { Debug.LogWarning("[LAN] 房间号广播启动失败：" + e.Message); }
        }

        void RoomBeaconLoop()
        {
            while (roomBeaconRunning)
            {
                try { BroadcastRoomBeacon(BuildRoomBeaconPayload()); }
                catch (Exception e) { if (roomBeaconRunning) Debug.LogWarning("[LAN] 房间号广播发送失败：" + e.Message); }
                Thread.Sleep(350);
            }
        }

        void BroadcastRoomBeacon(byte[] payload)
        {
            var sender = roomBeaconSender;
            if (sender == null || !roomBeaconRunning) return;
            var targets = BroadcastTargets();
            for (int i = 0; i < targets.Count; i++)
            {
                try { sender.Send(payload, payload.Length, targets[i]); }
                catch (SocketException)
                {
                    // 某个虚拟网卡/广播地址不可达不能阻断其它网卡；继续尝试下一目标。
                }
                catch (ObjectDisposedException) { return; }
            }
        }

        /// <summary>
        /// 房主同时监听局域网查询。客户端从临时端口主动发 UDP 查询，房主单播回复到这个临时端口：
        /// Windows 防火墙会对“客户端先发出的 UDP”建立状态允许回包，因此不必再依赖客户端能接收陌生的入站广播。
        /// 绑定失败（例如端口被其它程序独占）时只禁用主动应答，原有被动广播仍继续工作。
        /// </summary>
        void StartRoomResponder()
        {
            try
            {
                roomResponder = new UdpClient();
                roomResponder.ExclusiveAddressUse = false;
                roomResponder.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                roomResponder.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                roomResponder.Client.ReceiveTimeout = 250;
                roomResponderRunning = true;
                roomResponderThread = new Thread(RoomResponderLoop) { IsBackground = true };
                roomResponderThread.Start();
                Debug.Log("[LAN] 房间号主动查询应答已启动：UDP " + DiscoveryPort);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[LAN] 房间号主动查询应答绑定失败（仍使用广播发现）：" + e.Message);
                try { if (roomResponder != null) roomResponder.Close(); } catch { }
                roomResponder = null;
                roomResponderRunning = false;
            }
        }

        void RoomResponderLoop()
        {
            while (roomResponderRunning && roomResponder != null)
            {
                try
                {
                    IPEndPoint remote = null;
                    var data = roomResponder.Receive(ref remote);
                    if (data == null || remote == null) continue;
                    var text = Encoding.UTF8.GetString(data);
                    var p = text.Split('|');
                    if (p.Length >= 2 && p[0] == RoomQueryMagic && p[1] == RoomName && CurrentRole == Role.Host)
                    {
                        var reply = BuildRoomBeaconPayload();
                        roomResponder.Send(reply, reply.Length, remote);
                        Debug.Log("[LAN] 已响应房间 " + RoomName + " 的主动查询：" + remote);
                    }
                }
                catch (SocketException se)
                {
                    if (!roomResponderRunning) break;
                    if (se.SocketErrorCode == SocketError.TimedOut || se.SocketErrorCode == SocketError.WouldBlock || se.SocketErrorCode == SocketError.ConnectionReset) continue;
                    Debug.LogWarning("[LAN] 房间号查询监听暂时中断：" + se.Message);
                    Thread.Sleep(80);
                }
                catch (ObjectDisposedException) { break; }
                catch (Exception e)
                {
                    if (!roomResponderRunning) break;
                    Debug.LogWarning("[LAN] 房间号查询回复失败：" + e.Message);
                    Thread.Sleep(80);
                }
            }
        }

        static List<IPEndPoint> BroadcastTargets()
        {
            var list = new List<IPEndPoint>();
            var seen = new HashSet<string>();
            Action<IPAddress> add = delegate(IPAddress ip)
            {
                if (ip == null || seen.Contains(ip.ToString())) return;
                seen.Add(ip.ToString()); list.Add(new IPEndPoint(ip, DiscoveryPort));
            };
            add(IPAddress.Broadcast);
            // 同机双开/LT_TEST_CLIENT 自动化时也能被本机回环上的监听端收到；不影响真实局域网广播。
            // 仅联机自检可显式关闭回环，以验证纯网卡广播/单播路径。
            if (Environment.GetEnvironmentVariable("LT_LAN_SELFTEST_NO_LOOPBACK") != "1") add(IPAddress.Loopback);
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    if (Environment.GetEnvironmentVariable("LT_LAN_SELFTEST_PHYSICAL_ONLY") == "1")
                    {
                        var label = (ni.Name + " " + ni.Description).ToLowerInvariant();
                        if (label.Contains("virtualbox") || label.Contains("vmware") || label.Contains("hyper-v") || label.Contains("vethernet")) continue;
                    }
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                        byte[] ip = ua.Address.GetAddressBytes(); byte[] mask = ua.IPv4Mask.GetAddressBytes();
                        if (ip.Length != 4 || mask.Length != 4) continue;
                        byte[] bc = new byte[4]; for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | (byte)~mask[i]);
                        add(new IPAddress(bc));
                    }
                }
            }
            catch { }
            return list;
        }

        static void AddRoomReplyCandidate(IPAddress source, string message, List<string> found)
        {
            var p = message.Split('|');
            if (p.Length < 3 || p[0] != RoomMagic) return;
            Action<string> add = delegate(string s)
            {
                IPAddress ip;
                if (!IPAddress.TryParse(s, out ip) || ip.AddressFamily != AddressFamily.InterNetwork) return;
                if (ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.Broadcast) || ip.Equals(IPAddress.None)) return;
                if (ip.Equals(IPAddress.Loopback) && !LocalTestMode) return;
                var text = ip.ToString();
                if (!found.Contains(text)) found.Add(text);
            };
            // 实际把回复送到这个临时端口的源地址应优先尝试；随后才是房主在包内声明的各网卡地址。
            if (source != null) add(source.ToString());
            if (p.Length >= 4)
            {
                var advertised = p[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < advertised.Length; i++) add(advertised[i].Trim());
            }
        }

        /// <summary>
        /// 主动向各本机网卡的广播地址发“谁有房间号 X？”查询，房主从绑定端口单播回复。
        /// 从临时端口发查询，回复属于已发 UDP 的回包，可显著减少客户端入站防火墙/陌生广播接收造成的误判。
        /// </summary>
        static void QueryRoomHosts(string code, float timeoutSeconds, List<string> found)
        {
            var sockets = new List<UdpClient>();
            var targets = new List<IPEndPoint>();
            try
            {
                var query = Encoding.UTF8.GetBytes(RoomQueryMagic + "|" + code);
                Action<IPAddress, IPEndPoint> addChannel = delegate(IPAddress local, IPEndPoint target)
                {
                    try
                    {
                        var sock = new UdpClient(new IPEndPoint(local, 0));
                        sock.EnableBroadcast = true;
                        sockets.Add(sock); targets.Add(target);
                    }
                    catch (Exception e) { Debug.LogWarning("[LAN] 本机地址 " + local + " 无法发起房间查询：" + e.Message); }
                };
                bool physicalOnly = Environment.GetEnvironmentVariable("LT_LAN_SELFTEST_PHYSICAL_ONLY") == "1";
                try
                {
                    foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (ni.OperationalStatus != OperationalStatus.Up) continue;
                        if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                        var label = (ni.Name + " " + ni.Description).ToLowerInvariant();
                        if (physicalOnly && (label.Contains("virtualbox") || label.Contains("vmware") || label.Contains("hyper-v") || label.Contains("vethernet"))) continue;
                        foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        {
                            if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;
                            if (ua.Address.Equals(IPAddress.Loopback)) continue;
                            byte[] ip = ua.Address.GetAddressBytes(); byte[] mask = ua.IPv4Mask.GetAddressBytes();
                            if (ip.Length != 4 || mask.Length != 4) continue;
                            byte[] bc = new byte[4]; for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | (byte)~mask[i]);
                            addChannel(ua.Address, new IPEndPoint(new IPAddress(bc), DiscoveryPort));
                        }
                    }
                }
                catch { }
                // 同机双开：回环通道单独绑定127.0.0.1，不借助虚拟网卡也能稳定发现；普通异机联机不会进入这里。
                if (LocalTestMode && Environment.GetEnvironmentVariable("LT_LAN_SELFTEST_NO_LOOPBACK") != "1")
                    addChannel(IPAddress.Loopback, new IPEndPoint(IPAddress.Loopback, DiscoveryPort));
                if (sockets.Count == 0) return;

                // 每个本机网卡用独立 UDP 套接字绑定自己的源地址再发广播。
                // 不能依赖一个未绑定的套接字替多网卡选路，否则可能把查询发到虚拟网卡的广播域并只在错误的地址上收到回复。
                var until = DateTime.UtcNow.AddSeconds(timeoutSeconds);
                while (DateTime.UtcNow < until && found.Count == 0)
                {
                    for (int i = 0; i < targets.Count; i++)
                    {
                        try { sockets[i].Send(query, query.Length, targets[i]); }
                        catch (SocketException) { }
                    }
                    var listenUntil = DateTime.UtcNow.AddMilliseconds(240);
                    while (DateTime.UtcNow < listenUntil && found.Count == 0)
                    {
                        bool gotPacket = false;
                        for (int i = 0; i < sockets.Count && found.Count == 0; i++)
                        {
                            try
                            {
                                while (sockets[i].Available > 0)
                                {
                                    IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                                    var data = sockets[i].Receive(ref ep);
                                    if (data == null || ep == null) continue;
                                    gotPacket = true;
                                    var msg = Encoding.UTF8.GetString(data);
                                    var p = msg.Split('|');
                                    if (p.Length >= 3 && p[0] == RoomMagic && p[1] == code)
                                    {
                                        AddRoomReplyCandidate(ep.Address, msg, found);
                                        Debug.Log("[LAN] 房间号 " + code + " 主动查询收到回复：" + ep.Address + " UDP来自端口 " + ep.Port + "（本机查询源地址 " + ((IPEndPoint)sockets[i].Client.LocalEndPoint).Address + "）");
                                        if (found.Count > 0) return;
                                    }
                                }
                            }
                            catch (SocketException se)
                            {
                                if (se.SocketErrorCode == SocketError.WouldBlock || se.SocketErrorCode == SocketError.ConnectionReset) continue;
                            }
                        }
                        if (!gotPacket) Thread.Sleep(12);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[LAN] 主动查询房间失败：" + e.Message); }
            finally { for (int i = 0; i < sockets.Count; i++) { try { sockets[i].Close(); } catch { } } }
        }

        /// <summary>先主动查询（新协议，回包更可靠），再短时监听旧式房间广播（向后兼容 / 查询应答绑定失败时兜底）。</summary>
        static List<string> DiscoverRoomHostCandidates(string code, float timeoutSeconds)
        {
            var found = new List<string>();
            var activeBudget = Math.Min(2.2f, timeoutSeconds * 0.75f);
            QueryRoomHosts(code, activeBudget, found);
            if (found.Count > 0) return found;
            var legacyBudget = Math.Max(0.6f, timeoutSeconds - activeBudget);
            var legacy = DiscoverRoomHostIp(code, legacyBudget);
            if (!string.IsNullOrEmpty(legacy)) found.Add(legacy);
            return found;
        }

        /// <summary>监听局域网 UDP 广播，按 4 位房间号解析出房主当前网卡 IP（不访问公网/域名）。</summary>
        static string DiscoverRoomHostIp(string code, float timeoutSeconds)
        {
            UdpClient udp = null;
            try
            {
                udp = new UdpClient();
                udp.ExclusiveAddressUse = false;
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
                udp.Client.ReceiveTimeout = 160;
                var until = DateTime.UtcNow.AddSeconds(timeoutSeconds);
                while (DateTime.UtcNow < until)
                {
                    try
                    {
                        IPEndPoint ep = null; byte[] data = udp.Receive(ref ep);
                        if (data == null || ep == null) continue;
                        string msg = Encoding.UTF8.GetString(data);
                        string[] p = msg.Split('|');
                        if (p.Length >= 3 && p[0] == RoomMagic && p[1] == code)
                        {
                            Debug.Log("[LAN] 房间号 " + code + " 发现房主：" + ep.Address + " UDP来自端口 " + ep.Port);
                            return ep.Address.ToString();
                        }
                    }
                    catch (SocketException se)
                    {
                        if (se.SocketErrorCode != SocketError.TimedOut && se.SocketErrorCode != SocketError.WouldBlock) continue;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[LAN] 房间号搜索失败：" + e.Message); }
            finally { try { if (udp != null) udp.Close(); } catch { } }
            return null;
        }

        /// <summary>玩家侧：输入 4 位房间号 → 局域网 UDP 发现房主 IP → 走原有 TCP 连接/握手。</summary>
        public void JoinByRoomCode(string roomCode)
        {
            string code = (roomCode ?? "").Trim();
            if (!IsFourDigitCode(code))
            {
                StatusMessage = "请输入 4 位数字房间号（1000~9999）";
                CurrentRole = Role.None;
                return;
            }
            Shutdown();
            StatusMessage = "正在同一局域网寻找房间 " + code + "…";
            Debug.Log("[LAN] 正在按房间号 " + code + " 搜索房主（UDP " + DiscoveryPort + "，主动查询 + 广播兼容）");
            var hosts = DiscoverRoomHostCandidates(code, 3.0f);
            if (hosts.Count == 0)
            {
                StatusMessage = "未发现房间 " + code + "（UDP 47778 无响应）：双方先运行防火墙放行脚本；已放行仍失败，请检查 Wi-Fi 是否开启了 AP/客户端隔离";
                CurrentRole = Role.None;
                Debug.LogWarning("[LAN] 房间号 " + code + " 发现失败：主动查询与广播监听都没有收到房主回复。请在双方电脑放行 UDP 47778，并检查路由器客户端隔离。");
                return;
            }
            Debug.Log("[LAN] 房间 " + code + " 候选房主地址（按尝试顺序）：" + string.Join(" → ", hosts.ToArray()));
            for (int i = 0; i < hosts.Count; i++)
            {
                JoinGame(hosts[i]);
                if (connected && CurrentRole == Role.Client)
                {
                    Debug.Log("[LAN] 房间 " + code + " TCP 连接成功：" + hosts[i]);
                    return;
                }
                Debug.LogWarning("[LAN] 房间 " + code + " 地址 " + hosts[i] + " 未建立连接：" + StatusMessage);
            }
            StatusMessage = "已发现房间 " + code + "，但 TCP 47777 连不上：请在房主电脑运行随包“启用局域网联机防火墙.bat”，并确认路由器未开启 AP 隔离";
            Debug.LogWarning("[LAN] 发现房主但所有候选 TCP 连接失败：" + string.Join(",", hosts.ToArray()) + "。入站 TCP 47777 需在房主电脑放行。");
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
            RemoteHotVersion = "";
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

            SendRaw("WELCOME|1|" + RoomName + "|HOT|" + LocalHotVersion + "|CHAR|" + HostCharacterIndex + "|GUEST|" + GuestCharacterIndex);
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
            RemoteHotVersion = "";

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
                if (!result.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(2)))
                {
                    StatusMessage = "房主电脑未响应 TCP 47777（连接超时）";
                    CurrentRole = Role.None;
                    try { client.Close(); } catch { }
                    return;
                }

                client.EndConnect(result);
                stream = client.GetStream();
                connected = true;
                lastRecvTime = Time.time;

                SaveStore.SetGlobalString("LT.LastHost", addr);

            SendRaw("HELLO|" + RoomName + "|" + PlayerName + "|HOT|" + LocalHotVersion);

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
            // 房主菜单里换人（含联机页“玩家2角色”）后，下一帧同步给客人；角色上限/外观/远端镜像都只用这份名单。
            if (CurrentRole == Role.Host)
            {
                int h = CharacterCatalog.CurrentIndex, g = CharacterCatalog.Player2Index;
                if (h != HostCharacterIndex || g != GuestCharacterIndex)
                {
                    HostCharacterIndex = h;
                    GuestCharacterIndex = g;
                    if (IsConnected) SendEvent("cr:" + h + ":" + g);
                }
            }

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
                    if (parts.Length >= 2)
                    {
                        // 角色名单更新由房主发出："cr:<房主角色索引>:<玩家2角色索引>"。先更新网络权威字段，再让界面处理。
                        if (parts[1].StartsWith("cr:"))
                        {
                            var cp = parts[1].Split(':');
                            int hi, gi;
                            if (cp.Length >= 3 && int.TryParse(cp[1], out hi) && int.TryParse(cp[2], out gi))
                            {
                                int max = CharacterCatalog.All().Length - 1;
                                HostCharacterIndex = Mathf.Clamp(hi, 0, max);
                                GuestCharacterIndex = Mathf.Clamp(gi, 0, max);
                                if (CurrentRole == Role.Client) CharacterCatalog.Player2Index = GuestCharacterIndex;
                            }
                        }
                        else if (parts[1].StartsWith("crq:") && CurrentRole == Role.Host)
                        {
                            var cp = parts[1].Split(':');
                            int requested;
                            if (cp.Length >= 2 && int.TryParse(cp[1], out requested) && requested >= 0 && requested < CharacterCatalog.All().Length && CharacterCatalog.IsUnlocked(requested))
                            {
                                int max = CharacterCatalog.All().Length - 1;
                                HostCharacterIndex = Mathf.Clamp(CharacterCatalog.CurrentIndex, 0, max);
                                GuestCharacterIndex = requested;
                                CharacterCatalog.Player2Index = requested;
                                SendEvent("cr:" + HostCharacterIndex + ":" + GuestCharacterIndex);
                            }
                        }
                        if (OnRemoteEvent != null) OnRemoteEvent(parts[1]);
                    }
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
                    RemoteHotVersion = HotFromParts(parts);
                    HostCharacterIndex = IntFromParts(parts, "CHAR", HostCharacterIndex);
                    GuestCharacterIndex = IntFromParts(parts, "GUEST", GuestCharacterIndex);
                    CharacterCatalog.Player2Index = GuestCharacterIndex;
                    StatusMessage = "已进入房间";
                    if (OnRemoteJoined != null) OnRemoteJoined(1);
                    break;

                case "HELLO":
                    // 房主收到客人握手，标记完成
                    lastRecvTime = Time.time;
                    connected = true;
                    handshaked = true;
                    handshakeTimer = 0f;
                    RemoteHotVersion = HotFromParts(parts);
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

        /// <summary>从握手字段 HELLO|room|name|HOT|ver 或 WELCOME|id|room|HOT|ver 里取出版本号；旧版没有则返回空串。</summary>
        static string HotFromParts(string[] parts)
        {
            if (parts == null) return "";
            for (int i = 0; i + 1 < parts.Length; i++)
                if (parts[i] == "HOT") return parts[i + 1] ?? "";
            return "";
        }

        static int IntFromParts(string[] parts, string key, int fallback)
        {
            if (parts == null) return fallback;
            for (int i = 0; i + 1 < parts.Length; i++)
                if (parts[i] == key)
                {
                    int v;
                    if (int.TryParse(parts[i + 1], out v)) return Mathf.Clamp(v, 0, CharacterCatalog.All().Length - 1);
                }
            return fallback;
        }

        // ======================================================== 关闭

        public void Shutdown()
        {
            roomResponderRunning = false;
            try { if (roomResponder != null) roomResponder.Close(); } catch { }
            roomResponder = null;
            roomResponderThread = null;
            roomBeaconRunning = false;
            try { if (roomBeaconSender != null) roomBeaconSender.Close(); } catch { }
            roomBeaconSender = null;
            roomBeaconThread = null;
            try
            {
                if (connected) SendRaw("BYE");
            }
            catch { }

            connected = false;
            remoteReady = false;
            handshaked = false;
            handshakeTimer = 0f;
            RemoteHotVersion = "";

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
