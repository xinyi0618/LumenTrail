using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 全局手感参数（Movement Tuning）。运行时由 HeroController 读取，
    /// 修改 Resources/Config/GameTuning.asset 即可调移动/跳跃/冲刺手感，无需改代码。
    /// 资源缺失时 HeroController 使用字段默认值，行为不变。
    /// </summary>
    [CreateAssetMenu(menuName = "LumenTrail/全局手感参数", fileName = "GameTuning")]
    public class GameTuning : ScriptableObject
    {
        [Header("水平移动")]
        public float maxSpeed = 9f;
        public float accel = 140f;
        public float airAccel = 100f;
        public float decel = 160f;
        public float airDecel = 70f;

        [Header("跳跃")]
        public float jumpVelocity = 17f;
        public float doubleJumpVelocity = 15.5f;
        public float tripleJumpVelocity = 14f;
        public float wallJumpVelocity = 16f;
        public float wallJumpPush = 11f;
        public float coyoteTime = 0.14f;
        public float jumpBuffer = 0.18f;
        public float fallMultiplier = 2.6f;
        public float lowJumpMultiplier = 4.2f;
        public float maxFallSpeed = 30f;

        [Header("冲刺")]
        public float dashSpeed = 24f;
        public float dashDuration = 0.14f;
        public float dashCooldown = 1f;

        [Header("蹬墙 / 重力")]
        public float wallSlideSpeed = 4f;
        public float wallCheckDistance = 0.3f;
        public float gravityScale = 4.4f;
        public float squashRecovery = 10f;
        public float featherFallSpeed = 2.5f;

        static GameTuning cached;
        static bool tried;

        public static GameTuning Current
        {
            get
            {
                if (!tried) { tried = true; cached = Resources.Load<GameTuning>("Config/GameTuning"); }
                return cached;
            }
        }
    }
}
