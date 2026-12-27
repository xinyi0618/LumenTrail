using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 局域网合作关卡的共享世界状态（只在 TwoPlayerMode + 已连接时由 GameManager 在进关后创建）：
    ///   · 光屑 / 灯芯：每个物件用同一份场景位置生成稳定 ID；客人先请求，房主确认后两端各移除、各记一次。
    ///   · 普通敌人：任一端真实击败后按同一 ID 通知；对端若还活着就执行一次真正击败（不重复计数、不回发）。
    ///   · 首领：房主权威模拟与扣踩踏数；客人只显示房主快照，踩踏作为请求交给房主决定，不再各自打各自的首领。
    /// 单人模式不会创建本组件，原流程完全不受影响。幸运方块 Pickup / LuckyReveal 的显示代码未在本类中触碰。
    /// </summary>
    public class LanWorldSync : MonoBehaviour
    {
        public static LanWorldSync Instance { get; private set; }

        LanNetwork net;
        bool ready;

        readonly Dictionary<string, LumenDust> dustById = new Dictionary<string, LumenDust>();
        readonly Dictionary<LumenDust, string> dustIdByObject = new Dictionary<LumenDust, string>();
        readonly Dictionary<string, Wick> wickById = new Dictionary<string, Wick>();
        readonly Dictionary<Wick, string> wickIdByObject = new Dictionary<Wick, string>();
        readonly Dictionary<string, BeetleEnemy> beetleById = new Dictionary<string, BeetleEnemy>();
        readonly Dictionary<string, MothEnemy> mothById = new Dictionary<string, MothEnemy>();
        readonly Dictionary<BeetleEnemy, string> beetleIdByObject = new Dictionary<BeetleEnemy, string>();
        readonly Dictionary<MothEnemy, string> mothIdByObject = new Dictionary<MothEnemy, string>();

        readonly HashSet<string> collectedDust = new HashSet<string>();
        readonly HashSet<string> collectedWick = new HashSet<string>();
        readonly HashSet<string> pendingDust = new HashSet<string>();
        readonly HashSet<string> pendingWick = new HashSet<string>();

        BossEnemy boss;
        string bossId = "";
        float bossSendTimer;
        float bossHeartbeatAt;
        string lastBossSnapshot = "";

        public int KnownDustCount { get { return dustById.Count; } }
        public int KnownWickCount { get { return wickById.Count; } }
        public int CollectedDustCount { get { return collectedDust.Count; } }
        public int CollectedWickCount { get { return collectedWick.Count; } }
        public int KnownBeetleCount { get { return beetleById.Count; } }
        public int KnownMothCount { get { return mothById.Count; } }
        public int KnownBossCount { get { return boss != null ? 1 : 0; } }
        public bool IsReady { get { return ready; } }
        internal LumenDust DustAt(int index) { LumenDust d; return dustById.TryGetValue("d" + index, out d) ? d : null; }
        internal Wick WickAt(int index) { Wick w; return wickById.TryGetValue("w" + index, out w) ? w : null; }
        internal BeetleEnemy BeetleAt(int index) { BeetleEnemy b; return beetleById.TryGetValue("b" + index, out b) ? b : null; }
        internal MothEnemy MothAt(int index) { MothEnemy m; return mothById.TryGetValue("m" + index, out m) ? m : null; }
        internal BossEnemy AuthorityBoss { get { return boss; } }

        /// <summary>仅在双人且已连接时调用。映射一旦建立就按同一场景的初始位置排序，两端 ID 一致。</summary>
        public static void Initialize(GameManager gm)
        {
            if (!GameManager.TwoPlayerMode) return;
            var lan = LanNetwork.Instance;
            if (lan == null || !lan.IsConnected) return;
            if (Instance != null) return;
            var go = new GameObject("LanWorldSync");
            if (gm != null) go.transform.SetParent(gm.transform, false);
            go.AddComponent<LanWorldSync>();
        }

        void Awake()
        {
            Instance = this;
            net = LanNetwork.Instance;
            BuildStableIds();
            ready = net != null;
            if (ready)
                Debug.Log("[LANWorld] ready role=" + net.CurrentRole + " dust=" + dustById.Count + " wick=" + wickById.Count
                          + " beetle=" + beetleById.Count + " moth=" + mothById.Count + " boss=" + (boss != null ? 1 : 0));
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            ready = false;
        }

        static List<T> Ordered<T>(T[] input, Func<T, Vector3> anchor) where T : Component
        {
            var list = new List<T>();
            if (input != null) for (int i = 0; i < input.Length; i++) if (input[i] != null) list.Add(input[i]);
            list.Sort(delegate(T a, T b)
            {
                Vector3 pa = anchor(a), pb = anchor(b);
                int c = Mathf.RoundToInt(pa.x * 100f).CompareTo(Mathf.RoundToInt(pb.x * 100f));
                if (c != 0) return c;
                c = Mathf.RoundToInt(pa.y * 100f).CompareTo(Mathf.RoundToInt(pb.y * 100f));
                if (c != 0) return c;
                return string.CompareOrdinal(a.name, b.name);
            });
            return list;
        }

        void BuildStableIds()
        {
            var dust = Ordered(FindObjectsOfType<LumenDust>(true), delegate(LumenDust d) { return d.NetworkAnchor; });
            for (int i = 0; i < dust.Count; i++) { string id = "d" + i; dustById[id] = dust[i]; dustIdByObject[dust[i]] = id; }

            var wicks = Ordered(FindObjectsOfType<Wick>(true), delegate(Wick w) { return w.NetworkAnchor; });
            for (int i = 0; i < wicks.Count; i++) { string id = "w" + i; wickById[id] = wicks[i]; wickIdByObject[wicks[i]] = id; }

            var beetles = Ordered(FindObjectsOfType<BeetleEnemy>(true), delegate(BeetleEnemy b) { return b.NetworkAnchor; });
            for (int i = 0; i < beetles.Count; i++) { string id = "b" + i; beetleById[id] = beetles[i]; beetleIdByObject[beetles[i]] = id; }

            var moths = Ordered(FindObjectsOfType<MothEnemy>(true), delegate(MothEnemy m) { return m.NetworkAnchor; });
            for (int i = 0; i < moths.Count; i++) { string id = "m" + i; mothById[id] = moths[i]; mothIdByObject[moths[i]] = id; }

            var bosses = Ordered(FindObjectsOfType<BossEnemy>(true), delegate(BossEnemy b) { return b.transform.position; });
            if (bosses.Count > 0) { boss = bosses[0]; bossId = "boss0"; }
        }

        void Send(string evt)
        {
            if (net == null || !net.IsConnected) return;
            net.SendEvent(evt);
        }

        // ============================================================ 光屑 / 灯芯

        public static bool TryCollectDust(LumenDust dust)
        {
            var s = Instance;
            if (s == null || !s.ready || dust == null || s.net == null || !s.net.IsConnected) return false;
            string id;
            if (!s.dustIdByObject.TryGetValue(dust, out id)) return false;
            if (s.net.IsMasterClient)
            {
                s.HostApproveDust(id, dust);
                return true;
            }
            if (s.collectedDust.Contains(id) || !s.pendingDust.Add(id)) return true;
            s.Send("w:dr:" + id);
            return true;
        }

        void HostApproveDust(string id, LumenDust requested)
        {
            if (requested == null) dustById.TryGetValue(id, out requested);
            if (collectedDust.Add(id) && requested != null && requested.IsAvailable) requested.ApplyAuthoritativeCollect();
            // 重复请求也必须确认：可能是房主刚刚先拿到同一件，客人本地还未收到移除通知。
            Send("w:da:" + id);
        }

        void ConfirmDustFromHost(string id)
        {
            if (!collectedDust.Add(id)) return;
            pendingDust.Remove(id);
            LumenDust d;
            if (dustById.TryGetValue(id, out d) && d != null && d.IsAvailable) d.ApplyAuthoritativeCollect();
        }

        public static bool TryCollectWick(Wick wick)
        {
            var s = Instance;
            if (s == null || !s.ready || wick == null || s.net == null || !s.net.IsConnected) return false;
            string id;
            if (!s.wickIdByObject.TryGetValue(wick, out id)) return false;
            if (s.net.IsMasterClient)
            {
                s.HostApproveWick(id, wick);
                return true;
            }
            if (s.collectedWick.Contains(id) || !s.pendingWick.Add(id)) return true;
            s.Send("w:wr:" + id);
            return true;
        }

        void HostApproveWick(string id, Wick requested)
        {
            if (requested == null) wickById.TryGetValue(id, out requested);
            if (collectedWick.Add(id) && requested != null && requested.IsAvailable) requested.ApplyAuthoritativeCollect();
            Send("w:wa:" + id);
        }

        void ConfirmWickFromHost(string id)
        {
            if (!collectedWick.Add(id)) return;
            pendingWick.Remove(id);
            Wick w;
            if (wickById.TryGetValue(id, out w) && w != null && w.IsAvailable) w.ApplyAuthoritativeCollect();
        }

        // ============================================================ 普通敌人：一次性击败通知

        public void NotifyEnemyDefeated(string kind, Component enemy)
        {
            if (!ready || enemy == null) return;
            string id = null;
            if (kind == "beetle")
            {
                var b = enemy as BeetleEnemy; if (b != null) beetleIdByObject.TryGetValue(b, out id);
            }
            else if (kind == "moth")
            {
                var m = enemy as MothEnemy; if (m != null) mothIdByObject.TryGetValue(m, out id);
            }
            if (!string.IsNullOrEmpty(id)) Send("w:k:" + id);
        }

        void ApplyEnemyDefeat(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (id[0] == 'b')
            {
                BeetleEnemy b; if (beetleById.TryGetValue(id, out b) && b != null) b.ApplyNetworkDefeat();
            }
            else if (id[0] == 'm')
            {
                MothEnemy m; if (mothById.TryGetValue(id, out m) && m != null) m.ApplyNetworkDefeat();
            }
        }

        // ============================================================ 首领：房主权威、客人镜像

        public static bool IsGuestReplicaMode
        {
            get
            {
                var n = LanNetwork.Instance;
                return GameManager.TwoPlayerMode && n != null && n.IsConnected && n.CurrentRole == LanNetwork.Role.Client;
            }
        }
        public static bool IsGuestReplica { get { return IsGuestReplicaMode; } }

        public static bool RequestBossStomp(BossEnemy target)
        {
            var s = Instance;
            if (s == null || !s.ready || target == null || target != s.boss) return false;
            s.Send("w:bh:" + s.bossId);
            return true;
        }

        void HostGuestStompRequest(string id)
        {
            if (id != bossId || boss == null) return;
            boss.ApplyGuestStompRequest();
            SendBossSnapshotNow();
        }

        void SendBossSnapshotNow()
        {
            if (boss == null || net == null || !net.IsConnected || !net.IsMasterClient) return;
            lastBossSnapshot = boss.BuildNetworkSnapshot();
            Send("w:bs:" + bossId + ":" + lastBossSnapshot.Replace('|', ':'));
            bossSendTimer = 0.05f;
            bossHeartbeatAt = Time.unscaledTime + 0.5f;
        }

        void ApplyBossSnapshot(string id, string[] p)
        {
            if (boss == null || id != bossId || p.Length < 9) return;
            int rem, guardMs, cast, dead, xm, ym;
            if (!int.TryParse(p[3], out rem) || !int.TryParse(p[4], out guardMs) || !int.TryParse(p[5], out cast)
                || !int.TryParse(p[6], out dead) || !int.TryParse(p[7], out xm) || !int.TryParse(p[8], out ym)) return;
            boss.ApplyNetworkSnapshot(rem, guardMs / 1000f, cast != 0, dead != 0, new Vector2(xm / 1000f, ym / 1000f));
        }

        void Update()
        {
            if (!ready || net == null || !net.IsConnected) return;
            if (!net.IsMasterClient || boss == null) return;
            bossSendTimer -= Time.unscaledDeltaTime;
            if (bossSendTimer > 0f) return;
            bossSendTimer = 0.05f; // 20Hz，与角色状态同频；有人踩踏时另有立即快照。
            string snap = boss.BuildNetworkSnapshot();
            if (snap != lastBossSnapshot || Time.unscaledTime >= bossHeartbeatAt)
            {
                lastBossSnapshot = snap;
                bossHeartbeatAt = Time.unscaledTime + 0.5f;
                Send("w:bs:" + bossId + ":" + snap.Replace('|', ':'));
            }
        }

        // ============================================================ 事件入口

        public static bool HandleEvent(string evt)
        {
            if (string.IsNullOrEmpty(evt) || !evt.StartsWith("w:")) return false;
            var s = Instance;
            if (s == null || !s.ready || s.net == null) return true;
            var p = evt.Split(':');
            if (p.Length < 3) return true;
            try
            {
                switch (p[1])
                {
                    case "dr": if (s.net.IsMasterClient) s.HostApproveDust(p[2], null); break;
                    case "da": if (!s.net.IsMasterClient) s.ConfirmDustFromHost(p[2]); break;
                    case "wr": if (s.net.IsMasterClient) s.HostApproveWick(p[2], null); break;
                    case "wa": if (!s.net.IsMasterClient) s.ConfirmWickFromHost(p[2]); break;
                    case "k": s.ApplyEnemyDefeat(p[2]); break;
                    case "bh": if (s.net.IsMasterClient) s.HostGuestStompRequest(p[2]); break;
                    case "bs": if (!s.net.IsMasterClient) s.ApplyBossSnapshot(p[2], p); break;
                }
            }
            catch (Exception e) { Debug.LogWarning("[LANWorld] event " + evt + " failed: " + e.Message); }
            return true;
        }
    }
}
