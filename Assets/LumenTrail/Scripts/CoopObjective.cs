using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 【合作机关目标】每关一个，涵盖 5 种不同机制：
    ///   Resonance   (L1) 两人各站一块共鸣石台 → 光桥浮现
    ///   PlateDoor   (L2) 两人各踩一块踏板   → 终点前的门开启
    ///   Lift        (L3) 一人踩踏板         → 升降台通电，另一人可乘梯上高塔
    ///   SyncPortal  (L4) 一人踩开关         → 传送门分别启用，另一人传过宽沟
    ///   SyncLock    (L5) 两人同时踩锁       → 熔岩暂停一段时间
    ///
    /// 完成后点亮 CoopSeal（合作印记），灯塔才会允许通关。
    /// 单人模式下这些机关同样可用（只需自己站上去），不卡关。
    /// </summary>
    public class CoopObjective : MonoBehaviour
    {
        [Header("类型")]
        public CoopKind kind = CoopKind.Resonance;

        [Header("踏板开关")]
        public int[] switchIds;
        public int groupSize = 2;

        [Header("联动目标")]
        public CoopDoor door;          // L2 / L1 光桥也可以借用门的表现
        public LightBridge bridge;     // L1
        public CoopLift lift;          // L3
        public Portal[] portals;       // L4
        public RisingLava lava;        // L5

        [Header("参数")]
        public float pauseSeconds = 8f;
        public float soloHoldTime = 5f;   // 单人模式下开关保持时长

        bool activated;
        float soloTimer;
        int soloPressedId = -1;
        bool soloLatched;
        LavaGate lavaGate;
        bool soloLockHeld;

        void Update()
        {
            // 第五关同步锁在单人模式下单独处理：每「重新踩下」一次，熔岩暂停 8 秒。
            // 不能套用其它机关的「离开后 5 秒宽限 + 只认上升沿」逻辑，否则暂停结束后快速再踩会被吞掉。
            if (!GameManager.TwoPlayerMode && kind == CoopKind.SyncLock)
            {
                UpdateSoloSyncLock();
                return;
            }

            var active = false;

            if (!GameManager.TwoPlayerMode)
            {
                // ---- 单人模式：只要任意一块踏板被踩住就算通过
                //      （本地 CoopNet 状态即可，不需要走两人同步）
                var anyLocal = CheckAnyLocal() || soloPressedId >= 0;
                // 单人模式：第一至第四关机关踩过一次后就保持开启，
                // 不要求孤身玩家一边踩踏板一边赶在 5 秒宽限内操作/穿过（双人模式不走这里）。
                if (anyLocal) soloLatched = true;
                active = anyLocal || soloLatched;

                if (soloPressedId >= 0)
                {
                    soloTimer -= Time.deltaTime;
                    if (soloTimer <= 0f) soloPressedId = -1;
                }
            }
            else
            {
                // ---- 双人模式：必须组内所有踏板同时被踩住
                active = CheckGroup();
            }

            if (active == activated) return;
            activated = active;

            Apply(active);

            if (active) UnlockSeal();
        }

        /// <summary>单人模式：任意一块踏板被本地踩住即通过。</summary>
        bool CheckAnyLocal()
        {
            if (switchIds == null || switchIds.Length == 0) return false;

            for (var i = 0; i < switchIds.Length; i++)
                if (CoopNet.IsLocalOn(switchIds[i])) return true;

            return false;
        }

        bool CheckGroup()
        {
            if (switchIds == null || switchIds.Length == 0) return false;

            // 按 groupSize 取前 groupSize 个
            var need = Mathf.Min(groupSize, switchIds.Length);
            for (var i = 0; i < need; i++)
                if (!CoopNet.IsOn(switchIds[i])) return false;

            return true;
        }

        /// <summary>单人模式下被踩到（由 CoopSwitchPad 调用）。</summary>
        public void NotifySingleLocalPress(int id)
        {
            if (GameManager.TwoPlayerMode) return;

            soloPressedId = id;
            soloTimer = soloHoldTime;
        }

        /// <summary>
        /// 第五关单人同步锁：以「实际站上踏板」的上升沿为一次触发。
        /// 每次重新踩下都保证暂停 8 秒（不受单人 5 秒宽限、也不受其它机关的 latch 影响）；
        /// 暂停进行中再次踩下不会叠加计时；暂停结束后需要先离开再重新踩下才会再次暂停。
        /// </summary>
        void UpdateSoloSyncLock()
        {
            if (lavaGate == null)
            {
                lavaGate = FindObjectOfType<LavaGate>();
                if (lavaGate == null && lava != null) lavaGate = lava.GetComponent<LavaGate>();
            }

            var held = CheckAnyLocal();
            activated = held;

            if (held && !soloLockHeld && lavaGate != null)
            {
                // ignoreCooldown=true：单人没有第二个玩家帮忙拖住熔岩，重新踩下就应立刻生效
                if (lavaGate.SetPaused(true, true))
                {
                    UnlockSeal();
                    var fx = ParticleFx.Instance;
                    if (fx != null) fx.Beam(transform.position, new Color(0.6f, 0.9f, 1f));
                    Sound.Play("door");
                }
            }

            soloLockHeld = held;
        }

        void Apply(bool on)
        {
            switch (kind)
            {
                case CoopKind.Resonance:
                    // 光桥只属于双人合作机关；单人踩石台直接点亮印记即可，不再生成一条用不到的横条。
                    if (bridge != null) bridge.SetOn(on && GameManager.TwoPlayerMode);
                    if (door != null) door.SetOpen(on);
                    break;

                case CoopKind.PlateDoor:
                    if (door != null) door.SetOpen(on);
                    break;

                case CoopKind.Lift:
                    if (lift != null) lift.SetEnabled(on);
                    break;

                case CoopKind.SyncPortal:
                    if (portals != null)
                        foreach (var p in portals)
                            if (p != null) p.enabled = on;
                    break;

                case CoopKind.SyncLock:
                    if (lava != null && on)
                    {
                        // LavaGate 与 RisingLava 是两个不同的对象，必须查找真正的 LavaGate 组件
                        if (lavaGate == null) lavaGate = FindObjectOfType<LavaGate>();
                        if (lavaGate == null) lavaGate = lava.GetComponent<LavaGate>();
                        if (lavaGate != null) lavaGate.SetPaused(true);
                    }
                    break;
            }

            var fx = ParticleFx.Instance;
            if (fx != null && on)
                fx.Beam(transform.position, new Color(0.6f, 0.9f, 1f));

            Sound.Play(on ? "door" : "ui");
        }

        void UnlockSeal()
        {
            if (CoopSeal.Instance != null) CoopSeal.Instance.Unlock();
        }
    }
}
