using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 难度曲线配置。五关由易到难，每关的敌人密度、尖刺密度、机关复杂度递增。
    /// 生成器读取这里的参数做统一缩放，避免手工维护每关数组出错。
    /// </summary>
    public static class DifficultyCurve
    {
        /// <summary>每关难度系数（1.0 = 基准）</summary>
        public static readonly float[] Factor = { 1.0f, 1.35f, 1.7f, 2.1f, 2.6f };

        /// <summary>每关额外的尖刺（按系数追加）</summary>
        public static int ExtraSpikes(int levelIndex)
        {
            switch (levelIndex)
            {
                case 0: return 0;   // 教学关：只保留最基础的
                case 1: return 2;
                case 2: return 3;
                case 3: return 4;
                case 4: return 6;
                default: return 0;
            }
        }

        /// <summary>每关额外的甲虫</summary>
        public static int ExtraBeetles(int levelIndex)
        {
            switch (levelIndex)
            {
                case 0: return 0;
                case 1: return 1;
                case 2: return 2;
                case 3: return 3;
                case 4: return 4;
                default: return 0;
            }
        }

        /// <summary>每关额外的灯蛾</summary>
        public static int ExtraMoths(int levelIndex)
        {
            switch (levelIndex)
            {
                case 0: return 0;
                case 1: return 1;
                case 2: return 1;
                case 3: return 2;
                case 4: return 3;
                default: return 0;
            }
        }

        /// <summary>敌人移动速度倍率（越后面越快）</summary>
        public static float EnemySpeed(int levelIndex)
        {
            switch (levelIndex)
            {
                case 0: return 0.85f;
                case 1: return 1.0f;
                case 2: return 1.15f;
                case 3: return 1.3f;
                case 4: return 1.5f;
                default: return 1f;
            }
        }

        /// <summary>灯蛾领地大小（越后面越大越难缠）</summary>
        public static float MothLeash(int levelIndex)
        {
            switch (levelIndex)
            {
                case 0: return 4.0f;
                case 1: return 4.8f;
                case 2: return 5.4f;
                case 3: return 6.0f;
                case 4: return 6.8f;
                default: return 5f;
            }
        }

        /// <summary>关卡名称后缀说明</summary>
        public static string DifficultyLabel(int levelIndex)
        {
            switch (levelIndex)
            {
                case 0: return "★☆☆☆☆  入门";
                case 1: return "★★☆☆☆  简单";
                case 2: return "★★★☆☆  普通";
                case 3: return "★★★★☆  困难";
                case 4: return "★★★★★  极难";
                default: return "";
            }
        }
    }
}
