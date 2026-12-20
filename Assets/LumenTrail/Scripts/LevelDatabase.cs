using UnityEngine;

namespace LumenTrail
{
    /// <summary>关卡数据库：五关的地形、平台、敌人、收集品与机关配置，可在 Inspector 里调整。</summary>
    [CreateAssetMenu(menuName = "LumenTrail/关卡数据库", fileName = "LevelDatabase")]
    public class LevelDatabase : ScriptableObject
    {
        public LevelDef[] levels;
    }
}
