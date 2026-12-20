using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 关卡安全区规则：
    /// - 检查点周围一定范围内不能有地刺
    /// - 弹簧正上方不能有地刺（弹上去必吃伤害）
    /// - 出生点周围必须干净
    /// 由 LevelBuilder 在生成后调用，自动清理冲突物。
    /// </summary>
    public static class SafeZones
    {
        /// <summary>检查点保护半径（水平）</summary>
        public const float CheckpointRadiusX = 2.5f;

        /// <summary>检查点保护半径（垂直，向上多留一些，因为会被弹起）</summary>
        public const float CheckpointRadiusUp = 4.0f;
        public const float CheckpointRadiusDown = 1.0f;

        /// <summary>弹簧上方保护高度</summary>
        public const float SpringClearHeight = 6.0f;

        /// <summary>弹簧水平保护半宽</summary>
        public const float SpringClearHalfWidth = 1.2f;

        /// <summary>
        /// 判断某个地刺位置是否与检查点冲突。
        /// </summary>
        public static bool ConflictWithCheckpoint(Vector2 spikeWorld, Vector2 cpWorld)
        {
            var dx = Mathf.Abs(spikeWorld.x - cpWorld.x);
            if (dx > CheckpointRadiusX) return false;

            // 检查点在 y，地刺如果在检查点上方很多也算冲突（玩家会被弹上去）
            var dy = spikeWorld.y - cpWorld.y;
            if (dy > CheckpointRadiusUp) return false;
            if (dy < -CheckpointRadiusDown) return false;

            return true;
        }

        /// <summary>
        /// 判断某个地刺是否落在弹簧上方。
        /// </summary>
        public static bool ConflictWithSpring(Vector2 spikeWorld, Vector2 springWorld)
        {
            var dx = Mathf.Abs(spikeWorld.x - springWorld.x);
            if (dx > SpringClearHalfWidth) return false;

            var dy = spikeWorld.y - springWorld.y;
            return dy > -0.5f && dy < SpringClearHeight;
        }

        /// <summary>
        /// 把地刺从冲突位置挪到一个安全位置（向右找空地）。
        /// 返回新的世界坐标。
        /// </summary>
        public static Vector2 RelocateSpike(Vector2 spikeWorld, Vector2[] checkpoints, Vector2[] springs,
            Vector2[] allSpikes, float levelLength)
        {
            // 往右/左各试几格
            var candidates = new[]
            {
                new Vector2(spikeWorld.x + 3f, spikeWorld.y),
                new Vector2(spikeWorld.x - 3f, spikeWorld.y),
                new Vector2(spikeWorld.x + 5f, spikeWorld.y),
                new Vector2(spikeWorld.x - 5f, spikeWorld.y)
            };

            foreach (var c in candidates)
            {
                var ok = true;

                foreach (var cp in checkpoints)
                    if (ConflictWithCheckpoint(c, cp)) { ok = false; break; }

                if (ok)
                    foreach (var sp in springs)
                        if (ConflictWithSpring(c, sp)) { ok = false; break; }

                if (ok)
                    foreach (var other in allSpikes)
                        if (other != spikeWorld && Vector2.Distance(c, other) < 1.5f) { ok = false; break; }

                if (ok) return c;
            }

            // 实在没地方就上移一格避开
            return new Vector2(spikeWorld.x, spikeWorld.y + 2f);
        }
    }
}
