using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>合作机关类型。</summary>
    public enum CoopKind
    {
        Resonance = 0,   // L1：双人共鸣石台（两人各站石台 → 光桥浮现）
        PlateDoor = 1,   // L2：双人踏板开门（两人各踩一块 → 门打开）
        Lift = 2,        // L3：双人升降台（一人踩踏板，另一人乘梯上升）
        SyncPortal = 3,  // L4：双人传送闸（一人踩开关，另一人用传送门）
        SyncLock = 4     // L5：双人同步锁（两人同时踩锁 → 熔岩暂停 8 秒）
    }

    /// <summary>一关的合作机关配置（每关一套，互不重复）。</summary>
    public class CoopDef
    {
        public CoopKind kind;
        public string title = "";
        public string hint = "";
        /// <summary>单人模式下显示的说明（机关对单人更宽松，不能把双人配合的要求套给单人）。</summary>
        public string soloHint = "";

        /// <summary>踏板 / 石台位置（关卡坐标，x 为格子数，y 为格子高度）。</summary>
        public Vector2[] switchPos;

        /// <summary>每块踏板的 switchId（与 switchPos 一一对应）。</summary>
        public int[] switchIds;

        /// <summary>需要同时踩住的踏板数（互锁组大小）。</summary>
        public int groupSize = 2;

        /// <summary>门 / 光桥 / 升降台 / 传送门的世界位置（关卡坐标）。</summary>
        public Vector2 targetPos;

        /// <summary>目标尺寸（宽度、高度，按格子）。</summary>
        public Vector2 targetSize = new Vector2(2f, 0.4f);

        /// <summary>升降台的上限高度（仅 Lift 用）。</summary>
        public float liftTopY;

        /// <summary>第 5 关暂停熔岩的时长。</summary>
        public float pauseSeconds = 8f;
    }
}
