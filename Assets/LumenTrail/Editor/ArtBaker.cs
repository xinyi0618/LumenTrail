using UnityEditor;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>把程序化像素图烘焙成 Resources 下的真实 Sprite 资源。</summary>
    public static class ArtBaker
    {
        const string Root = "Assets/LumenTrail";
        const string ResFolder = Root + "/Resources/LumenTrail";

        [MenuItem("Tools/LumenTrail/烘焙像素资源")]
        public static void BakeMenu()
        {
            BakeAll(true);
        }

        public static void BakeAll(bool force)
        {
            EnsureFolders();
            PixelArt.ClearCache();
            Art.ClearCache();

            var n = 0;
            foreach (var key in PixelArt.Keys)
            {
                var path = ResFolder + "/" + key + ".png";
                if (!force && AssetDatabase.LoadAssetAtPath<Sprite>(path) != null) continue;

                var sp = PixelArt.GetSprite(key);
                if (sp == null) continue;

                System.IO.File.WriteAllBytes(path, sp.texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                Configure(path);
                n++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (n > 0) Debug.Log("[LumenTrail] 像素资源已烘焙：" + n + " 张");
        }

        static void Configure(string path)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = PixelArt.PPU;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 512;

            var st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);
            st.spriteMeshType = SpriteMeshType.FullRect;
            st.spriteAlignment = (int)SpriteAlignment.Center;
            imp.SetTextureSettings(st);

            imp.SaveAndReimport();
        }

        static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "LumenTrail");
            if (!AssetDatabase.IsValidFolder(Root + "/Resources"))
                AssetDatabase.CreateFolder(Root, "Resources");
            if (!AssetDatabase.IsValidFolder(ResFolder))
                AssetDatabase.CreateFolder(Root + "/Resources", "LumenTrail");
        }

        public static Sprite Load(string key)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(ResFolder + "/" + key + ".png");
            return s != null ? s : PixelArt.GetSprite(key);
        }
    }
}
