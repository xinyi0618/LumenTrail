using UnityEngine;

namespace LumenTrail
{
    /// <summary>角色数据库：四个角色的配色与能力参数，可在 Inspector 里调整。</summary>
    [CreateAssetMenu(menuName = "LumenTrail/角色数据库", fileName = "CharacterDatabase")]
    public class CharacterDatabase : ScriptableObject
    {
        public CharacterDef[] characters;
    }
}
