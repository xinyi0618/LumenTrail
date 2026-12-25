using System.IO;
using UnityEditor;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>一次性/幂等：同步月相角色到 CharacterDatabase，并烘焙新角色更高精度像素资源。</summary>
    public static class PremiumShopSetup
    {
        public static void Run()
        {
            var path = "Assets/LumenTrail/Resources/Config/CharacterDatabase.asset";
            var db = AssetDatabase.LoadAssetAtPath<CharacterDatabase>(path);
            if (db == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                db = ScriptableObject.CreateInstance<CharacterDatabase>();
                AssetDatabase.CreateAsset(db, path);
            }
            db.characters = CharacterCatalog.Defaults();
            EditorUtility.SetDirty(db);
            AssetDatabase.SaveAssets();
            CharacterCatalog.RefreshCache();
            Debug.Log("[PremiumSetup] CharacterDatabase synced: " + db.characters.Length + " characters");
            ArtBaker.BakeAll(false);
            ArtBaker.ConfigureWuwaReferenceSprites();
            AnimatorBuilder.BuildPremiumOverrides();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            foreach (var key in new[] { "hero_xingrong_signature_0", "hero_luxi_signature_0", "hero_feiye_signature_0", "companion_bunny" })
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/LumenTrail/Resources/LumenTrail/" + key + ".png");
                Debug.Log("[PremiumSetup] " + key + " => " + (sp == null ? "MISSING" : sp.rect.width + "x" + sp.rect.height + " ppu=" + sp.pixelsPerUnit));
            }
            EditorApplication.Exit(0);
        }
    }
}
