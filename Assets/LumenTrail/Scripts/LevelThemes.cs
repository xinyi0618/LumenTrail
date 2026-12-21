using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 五关的独特元素配置（独立于主 LevelDef，避免动到已有数据）。
    /// 每关一种专属机制，互不重复。
    /// </summary>
    public static class LevelThemes
    {
        /// <summary>
        /// 第一关：藤蔓。
        /// 已停用——攀爬逻辑存在 bug（重力切换与跳跃状态冲突），改用其他机制。
        /// 返回空数组即不在场景中生成。
        /// </summary>
        public static Vector2[] Vines(int levelIndex)
        {
            return new Vector2[0];
        }

        /// <summary>
        /// 第一关：教学用移动平台（替换掉有 bug 的藤蔓）。
        /// 让玩家先学会「踩上移动平台」这个基础操作。
        /// </summary>
        public static CarrierDef[] TeachingPlatforms(int levelIndex)
        {
            if (levelIndex != 0) return new CarrierDef[0];

            return new[]
            {
                new CarrierDef
                {
                    start = new Vector2(14f, 4f),
                    path = new[] { Vector2.zero, new Vector2(0f, 4f) },
                    speed = 1.6f, stopTime = 1.5f
                },
                new CarrierDef
                {
                    start = new Vector2(30f, 3f),
                    path = new[] { Vector2.zero, new Vector2(6f, 0f) },
                    speed = 1.8f, stopTime = 1.2f
                },
                new CarrierDef
                {
                    start = new Vector2(45f, 4f),
                    path = new[] { Vector2.zero, new Vector2(0f, 5f), new Vector2(4f, 5f) },
                    speed = 1.7f, stopTime = 1.3f
                }
            };
        }

        /// <summary>第二关：风区（位置 + 方向 + 尺寸）</summary>
        public static WindDef[] Winds(int levelIndex)
        {
            if (levelIndex != 1) return new WindDef[0];

            return new[]
            {
                new WindDef { pos = new Vector2(18f, 8f),  size = new Vector2(8f, 10f),  dir = new Vector2(1f, 0f),  strength = 9f },
                new WindDef { pos = new Vector2(38f, 8f),  size = new Vector2(9f, 12f),  dir = new Vector2(-1f, 0f), strength = 8f },
                new WindDef { pos = new Vector2(56f, 10f), size = new Vector2(10f, 10f), dir = new Vector2(0f, 1f),  strength = 12f },
                new WindDef { pos = new Vector2(72f, 7f),  size = new Vector2(8f, 9f),   dir = new Vector2(1f, 0f),  strength = 10f }
            };
        }

        /// <summary>第三关：崩塌平台（位置）</summary>
        /// <summary>
        /// 第三关：崩塌平台（位置）。
        /// 注意：必须避开 LevelCatalog 里 Level3 的静态平台坐标，
        /// 否则崩塌后下面还有实体平台，玩家不会掉下去。
        /// 这里的坐标都是"空隙"位置。
        /// </summary>
        public static Vector2[] CrumblingPlatforms(int levelIndex)
        {
            if (levelIndex != 2) return new Vector2[0];

            return new[]
            {
                new Vector2(18f, 11f),   // 塔前空隙
                new Vector2(23f, 15f),
                new Vector2(29f, 20f),
                new Vector2(32f, 25f),
                new Vector2(42f, 14f),
                new Vector2(47f, 19f),
                new Vector2(57f, 17f)
            };
        }

        /// <summary>第四关：传送门（成对，索引 0-1 一对，2-3 一对）</summary>
        public static Vector2[] Portals(int levelIndex)
        {
            if (levelIndex != 3) return new Vector2[0];

            return new[]
            {
                new Vector2(16f, 8f),  new Vector2(24f, 10f),   // 一对
                new Vector2(44f, 9f),  new Vector2(52f, 12f),   // 一对
                new Vector2(72f, 10f), new Vector2(80f, 12f)    // 一对
            };
        }

        /// <summary>第五关：上升熔岩</summary>
        public static bool HasRisingLava(int levelIndex)
        {
            return levelIndex == 4;
        }

        // 熔岩参数（第五关地形高度 1-7，最高平台 y≈17）
        // 设计目标：有压迫感但可通过。
        // 起点在地面下方，缓慢上涨，最终停在 y=3（低于大多数地面，只封住深坑）
        public static float LavaStartY(int levelIndex) { return -6f; }

        /// <summary>每秒上升的世界单位数。0.05/秒：顶点面升到镜头下沿约 42 秒，约 130 秒淹到地面，约 180 秒升到上限。</summary>
        public static float LavaRiseSpeed(int levelIndex) { return 0.05f; }

        /// <summary>熔岩上限高度：停在 3，只淹没低洼区，不堵死主路。</summary>
        public static float LavaMaxY(int levelIndex) { return 3f; }
    }

    public class WindDef
    {
        public Vector2 pos;
        public Vector2 size;
        public Vector2 dir;
        public float strength;
    }
}
