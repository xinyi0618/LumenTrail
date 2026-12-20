using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LumenTrail;

namespace LumenTrail.EditorTools
{
    /// <summary>合作机关生成后的静态检查：位置合法性 / 齐全性。</summary>
    public static class CoopCheck
    {
        const string Report = "D:/UnityProjects/coop_check.txt";

        [MenuItem("Tools/LumenTrail/检查合作机关")]
        public static void Run()
        {
            var sb = new StringBuilder();
            var errors = 0;

            sb.AppendLine("=== 合作机关静态检查 ===");
            sb.AppendLine();

            for (var i = 0; i < 5; i++)
            {
                var path = "Assets/Scenes/LumenTrail_Level0" + (i + 1) + ".unity";
                if (!File.Exists(path))
                {
                    sb.AppendLine("!! 场景缺失 " + path);
                    errors++;
                    continue;
                }

                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

                sb.AppendLine("--- 第 " + (i + 1) + " 关 ---");

                var def = LevelCatalog.CoopFor(i);

                var seals = Object.FindObjectsOfType<CoopSeal>();
                var objs = Object.FindObjectsOfType<CoopObjective>();
                var pads = Object.FindObjectsOfType<CoopSwitchPad>();

                sb.AppendLine("  CoopSeal: " + seals.Length +
                              "  CoopObjective: " + objs.Length +
                              "  CoopSwitchPad: " + pads.Length);
                sb.AppendLine("  预期类型: " + def.kind + "  踏板数: " + def.switchPos.Length);

                if (seals.Length != 1) { sb.AppendLine("  !! CoopSeal 数量不是 1"); errors++; }
                if (objs.Length != 1) { sb.AppendLine("  !! CoopObjective 数量不是 1"); errors++; }
                if (pads.Length != def.switchPos.Length)
                {
                    sb.AppendLine("  !! 踏板数量不符，预期 " + def.switchPos.Length);
                    errors++;
                }

                if (objs.Length == 1)
                {
                    var o = objs[0];
                    if (o.kind != def.kind) { sb.AppendLine("  !! kind 不符"); errors++; }
                    else sb.AppendLine("  OK kind=" + o.kind);

                    if (def.kind == CoopKind.Resonance && o.bridge == null) { sb.AppendLine("  !! 缺光桥"); errors++; }
                    if (def.kind == CoopKind.PlateDoor && o.door == null) { sb.AppendLine("  !! 缺门"); errors++; }
                    if (def.kind == CoopKind.Lift && o.lift == null) { sb.AppendLine("  !! 缺升降台"); errors++; }
                    if (def.kind == CoopKind.SyncPortal && (o.portals == null || o.portals.Length == 0))
                    { sb.AppendLine("  !! 缺传送门引用"); errors++; }
                    if (def.kind == CoopKind.SyncLock && o.lava == null) { sb.AppendLine("  !! 缺熔岩引用"); errors++; }
                }

                // 踏板位置检查：是否在地面之上（不埋进地形）
                foreach (var pad in pads)
                {
                    var p = pad.transform.position;
                    var lx = p.x - LevelCatalog.OriginX;   // 还原关卡坐标

                    // 向下打射线找地面
                    var hit = Physics2D.Raycast(p + Vector3.up * 0.5f, Vector2.down, 6f);
                    var groundY = hit.collider != null ? hit.point.y : float.NaN;

                    sb.AppendLine("  踏板 id=" + pad.switchId + " 关卡x=" + lx.ToString("0.0") +
                                  " y=" + p.y.ToString("0.00") +
                                  " 下方地面y=" + (float.IsNaN(groundY) ? "无" : groundY.ToString("0.00")));

                    if (float.IsNaN(groundY))
                    {
                        sb.AppendLine("    !! 踏板下方没有地面，玩家踩不到");
                        errors++;
                    }
                    else if (Mathf.Abs(groundY - p.y) > 1.2f)
                    {
                        sb.AppendLine("    !! 踏板离地过高/过低（差 " +
                                      (p.y - groundY).ToString("0.00") + "）");
                        errors++;
                    }
                }

                // 目标物位置检查
                if (objs.Length == 1)
                {
                    var o = objs[0];
                    var tp = o.transform.position;
                    var overlaps = Physics2D.OverlapBoxAll(tp, new Vector2(1.2f, 1.2f), 0f);
                    var solid = 0;
                    foreach (var c in overlaps)
                        if (c != null && !c.isTrigger) solid++;

                    sb.AppendLine("  目标物位置 " + tp + " 重叠实体数: " + solid +
                                  (solid > 0 ? "（注意）" : "（OK）"));
                }

                sb.AppendLine();
            }

            sb.AppendLine("=== 结论: " + (errors == 0 ? "全部通过" : errors + " 项异常") + " ===");
            File.WriteAllText(Report, sb.ToString(), Encoding.UTF8);
            Debug.Log("[CoopCheck] 异常 " + errors);
        }
    }
}
