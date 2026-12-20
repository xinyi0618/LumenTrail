using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 双人配合机关：需要两个玩家同时站在指定位置才开启。
    /// 用于"森林冰火人"式的协作关卡。
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class CoopPlate : MonoBehaviour
    {
        public int plateIndex = 1;
        public KeyDoor targetDoor;
        public CarrierPlatform targetCarrier;
        public SpriteRenderer indicator;

        bool occupied;
        static int pressedCount;

        void Awake()
        {
            if (indicator == null) indicator = GetComponent<SpriteRenderer>();
        }

        void OnTriggerEnter2D(Collider2D c) { TryEnter(c); }
        void OnTriggerStay2D(Collider2D c) { TryEnter(c); }
        void OnTriggerExit2D(Collider2D c) { TryExit(c); }

        void TryEnter(Collider2D c)
        {
            var hero = c.GetComponent<HeroController>();
            if (hero == null) return;
            if (occupied) return;

            occupied = true;
            CoopState.Press(plateIndex);
            Refresh();
        }

        void TryExit(Collider2D c)
        {
            var hero = c.GetComponent<HeroController>();
            if (hero == null) return;
            if (!occupied) return;

            occupied = false;
            CoopState.Release(plateIndex);
            Refresh();
        }

        void Refresh()
        {
            if (indicator != null)
                indicator.color = occupied ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.85f, 0.5f);

            if (CoopState.AllPressed)
            {
                if (targetDoor != null) targetDoor.ForceOpen();
                if (targetCarrier != null) targetCarrier.StartMoving();
            }
        }
    }

    /// <summary>协作状态：记录哪些踏板被踩住。</summary>
    public static class CoopState
    {
        public const int RequiredPlates = 2;
        static readonly bool[] pressed = new bool[RequiredPlates + 1];

        public static void Press(int index)
        {
            if (index < 0 || index >= pressed.Length) return;
            pressed[index] = true;
        }

        public static void Release(int index)
        {
            if (index < 0 || index >= pressed.Length) return;
            pressed[index] = false;
        }

        public static void Reset()
        {
            for (var i = 0; i < pressed.Length; i++) pressed[i] = false;
        }

        public static bool AllPressed
        {
            get
            {
                for (var i = 1; i < pressed.Length; i++)
                    if (!pressed[i]) return false;
                return true;
            }
        }
    }
}
