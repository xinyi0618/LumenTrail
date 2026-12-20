using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 合作机关的"开关踏板"：玩家站上去就向 CoopNet 报告状态。
    /// 联机时通过事件同步给另一端，从而支持「两人各踩一块」。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class CoopSwitchPad : MonoBehaviour
    {
        public int switchId;
        public SpriteRenderer indicator;
        public CoopObjective owner;

        bool occupied;

        void Awake()
        {
            if (indicator == null) indicator = GetComponent<SpriteRenderer>();
        }

        void Update()
        {
            if (indicator != null)
            {
                var on = CoopNet.IsLocalOn(switchId) || CoopNet.IsRemoteOn(switchId);
                indicator.color = on
                    ? new Color(0.45f, 1f, 0.60f, 1f)
                    : new Color(1f, 0.84f, 0.45f, 1f);
            }

            // 单人模式：站上去即可（不卡单人玩家）
            if (occupied && !GameManager.TwoPlayerMode && owner != null)
                owner.NotifySingleLocalPress(switchId);
        }

        void OnTriggerEnter2D(Collider2D c) { SetOccupied(c, true); }
        void OnTriggerStay2D(Collider2D c) { SetOccupied(c, true); }
        void OnTriggerExit2D(Collider2D c) { SetOccupied(c, false); }

        void SetOccupied(Collider2D c, bool on)
        {
            if (c.GetComponent<HeroController>() == null) return;
            if (occupied == on) return;

            occupied = on;
            CoopNet.SetLocal(switchId, on);
        }
    }
}
