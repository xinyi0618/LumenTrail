using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 首次运行生成 Resources/Config 下的三个 ScriptableObject 资产：
    /// CharacterDatabase.asset / LevelDatabase.asset / GameTuning.asset。
    /// 已存在时保留（可以在 Inspector 里改参数），不覆盖。
    /// </summary>
    public static class ConfigBuilder
    {
        public const string Dir = "Assets/LumenTrail/Resources/Config";

        [MenuItem("Tools/LumenTrail/生成 ScriptableObject 配置")]
        public static void Ensure()
        {
            if (!AssetDatabase.IsValidFolder("Assets/LumenTrail/Resources"))
                AssetDatabase.CreateFolder("Assets/LumenTrail", "Resources");
            if (!AssetDatabase.IsValidFolder(Dir))
                AssetDatabase.CreateFolder("Assets/LumenTrail/Resources", "Config");

            var charPath = Dir + "/CharacterDatabase.asset";
            if (AssetDatabase.LoadAssetAtPath<CharacterDatabase>(charPath) == null)
            {
                var db = ScriptableObject.CreateInstance<CharacterDatabase>();
                db.characters = CharacterCatalog.Defaults();
                AssetDatabase.CreateAsset(db, charPath);
                Debug.Log("[Config] 生成 CharacterDatabase（" + db.characters.Length + " 角色）");
            }

            var levelPath = Dir + "/LevelDatabase.asset";
            if (AssetDatabase.LoadAssetAtPath<LevelDatabase>(levelPath) == null)
            {
                var db = ScriptableObject.CreateInstance<LevelDatabase>();
                db.levels = LevelCatalog.Defaults();
                AssetDatabase.CreateAsset(db, levelPath);
                Debug.Log("[Config] 生成 LevelDatabase（" + db.levels.Length + " 关）");
            }

            var tunePath = Dir + "/GameTuning.asset";
            if (AssetDatabase.LoadAssetAtPath<GameTuning>(tunePath) == null)
            {
                var tune = ScriptableObject.CreateInstance<GameTuning>();
                AssetDatabase.CreateAsset(tune, tunePath);
                Debug.Log("[Config] 生成 GameTuning");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        /// <summary>把 LevelCatalog.Defaults() 的最新关卡数据同步回可编辑的 LevelDatabase.asset（重建场景前调用）。</summary>
        [MenuItem("Tools/LumenTrail/关卡数据同步（Defaults → LevelDatabase）")]
        public static void RefreshLevelDatabase()
        {
            Ensure();
            var levelPath = Dir + "/LevelDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<LevelDatabase>(levelPath);
            if (db == null) return;
            db.levels = LevelCatalog.Defaults();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            Debug.Log("[Config] LevelDatabase 已同步最新关卡默认值（" + db.levels.Length + " 关）");
        }
    }
}
