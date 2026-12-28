using System.IO;
using UnityEditor;
using UnityEngine;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 导出八个角色全部姿态帧（站立/蹲/蹲行/滑铲/落地/过渡帧/空中抱膝/急停）的原始像素 PNG，
    /// 仅用于制作对照图与人工检查，不参与游戏运行。输出目录可用环境变量 LT_POSE_PREVIEW_DIR 覆盖。
    /// </summary>
    public static class PosePreviewTool
    {
        [MenuItem("Tools/LumenTrail/导出姿态预览")]
        public static void Run()
        {
            var dir = System.Environment.GetEnvironmentVariable("LT_POSE_PREVIEW_DIR");
            if (string.IsNullOrEmpty(dir)) dir = "D:/UnityProjects/pose_preview";
            Directory.CreateDirectory(dir);
            PixelArt.ClearCache();

            string[] poses =
            {
                "idle_0", "run_0", "run_1", "run_2", "run_3",
                "crouchin", "crouch_0", "crouch_1",
                "crouchwalk_0", "crouchwalk_1", "crouchwalk_2", "crouchwalk_3",
                "standup", "slidein", "slide_0", "slide_1",
                "landing_0", "landing_1",
                "airtuck_0", "airtuck_1",
                "skid_0", "skid_1", "skid_2"
            };

            var n = 0;
            foreach (var c in CharacterCatalog.All())
            {
                foreach (var p in poses)
                {
                    var key = c.SpritePrefix + p;
                    var sp = PixelArt.GetSprite(key);
                    if (sp == null) { Debug.LogError("[PosePreview] 生成失败: " + key); continue; }
                    File.WriteAllBytes(dir + "/" + key + ".png", sp.texture.EncodeToPNG());
                    n++;
                }
            }
            Debug.Log("[PosePreview] 导出完成: " + n + " 张 -> " + dir);
        }
    }
}
