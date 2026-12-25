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
                // 这三位采用参考官方正脸/全身资料后重制的限色 2D 像素画，由 Tools/wuwa_pixelart_pipeline.py 维护；
                // 不得用旧程序化像素图覆盖（它们是真正的最终美术，不是临时缓存）。
                if (IsOfficialReferenceKey(key)) continue;
                var path = ResFolder + "/" + key + ".png";
                if (!force && AssetDatabase.LoadAssetAtPath<Sprite>(path) != null) continue;

                var sp = PixelArt.GetSprite(key);
                if (sp == null) continue;

                System.IO.File.WriteAllBytes(path, sp.texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                Configure(path, PixelArt.PPUForKey(key));
                n++;
            }

            EnsureReadable();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            if (n > 0) Debug.Log("[LumenTrail] 像素资源已烘焙：" + n + " 张");
        }

        public static bool IsOfficialReferenceKey(string key)
        {
            return key.StartsWith("hero_xingrong_") || key.StartsWith("hero_luxi_") || key.StartsWith("hero_feiye_");
        }

        /// <summary>二维像素重绘资源的导入设置：192×240、PPU192、Point 硬边，64 色/角色。</summary>
        public static void ConfigureWuwaReferenceSprites()
        {
            var n = 0;
            foreach (var id in new[] { "xingrong", "luxi", "feiye" })
            {
                foreach (var key in PixelArt.Keys)
                {
                    if (!key.StartsWith("hero_" + id + "_")) continue;
                    var path = ResFolder + "/" + key + ".png";
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (imp == null) continue;
                    imp.spritePixelsPerUnit = 192f;
                    imp.filterMode = FilterMode.Point;
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.isReadable = true;
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.wrapMode = TextureWrapMode.Clamp;
                    imp.maxTextureSize = 1024;
                    var st = new TextureImporterSettings();
                    imp.ReadTextureSettings(st);
                    st.spriteMeshType = SpriteMeshType.FullRect;
                    st.spriteAlignment = (int)SpriteAlignment.Center;
                    imp.SetTextureSettings(st);
                    imp.SaveAndReimport();
                    n++;
                }
            }
            Debug.Log("[ArtBaker] 2D限色像素重绘资源已配置：" + n + " 张（192×240 / PPU192 / Point / 64色）");
        }

        /// <summary>
        /// 关卡生成器要按「精灵真实不透明底边」把物件贴到地面上，必须能读到像素。
        /// 旧资源是 isReadable=0（读像素会抛异常并退回整张贴图底边，底部带透明边的物件因此悬空），
        /// 这里统一打开可读并重新导入。
        /// </summary>
        public static void EnsureReadable()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { ResFolder });
            var changed = 0;
            foreach (var g in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                if (!path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) continue;
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null || imp.isReadable) continue;
                imp.isReadable = true;
                imp.SaveAndReimport();
                changed++;
            }
            if (changed > 0) Debug.Log("[LumenTrail] 已开启像素资源可读：" + changed + " 张");
        }

        static void Configure(string path, float ppu)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = FilterMode.Point;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.isReadable = true;   // 生成器需要读像素求真实不透明底边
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
