using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LumenTrail;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 关卡几何校验：在编辑器里打开每个场景，用物理射线检查所有物件是否真的贴在地面上。
    /// 覆盖：地刺、弹簧、木箱、钥匙门、检查点、灯塔、压力板、铁球、甲虫、传送门、光屑/灯芯可达性。
    /// </summary>
    public static class GeoCheck
    {
        const string Report = "D:/UnityProjects/geo_check.txt";

        // 各精灵"不透明底边相对中心"的世界偏移（由 Resources 里的 PNG 实测得到）
        static readonly Dictionary<string, float> Bottom = new Dictionary<string, float>
        {
            { "spike",        -0.375f },   // 32x24，底边无透明
            { "spring_2",     -0.3125f },  // 32x20
            { "crate",        -0.5f },
            { "door_closed",  -0.75f },    // 32x48
            { "lantern_0",    -0.34375f }, // 32x32，底部 5px 透明
            { "lantern_1",    -0.34375f },
            { "beacon_off",   -1.0f },     // 40x64
            { "platform_thin_m", 0.21875f }, // 32x32，顶部 9px 有内容
        };

        [MenuItem("Tools/LumenTrail/几何校验")]
        public static void Run()
        {
            var sb = new StringBuilder();
            var errors = 0;
            var warnings = 0;

            sb.AppendLine("=== 关卡几何校验 ===");
            sb.AppendLine();

            for (var i = 0; i < 5; i++)
            {
                var path = "Assets/Scenes/LumenTrail_Level0" + (i + 1) + ".unity";
                if (!File.Exists(path)) { sb.AppendLine("!! 缺场景 " + path); errors++; continue; }

                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Physics2D.SyncTransforms();

                sb.AppendLine("--- 第 " + (i + 1) + " 关 ---");

                // ---------- 地刺：底边必须落在地表上
                foreach (var sp in Object.FindObjectsOfType<SpikeHazard>())
                {
                    var p = sp.transform.position;
                    var bottom = p.y + Bottom["spike"];
                    var ground = GroundBelow(p.x, bottom + 0.4f, 1.2f);
                    var line = "  地刺 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " 底边=" + bottom.ToString("0.000") + " 地面=" + ground.ToString("0.000");
                    var diff = bottom - ground;
                    if (Mathf.Abs(diff) > 0.02f)
                    {
                        sb.AppendLine(line + "  !! 偏差 " + diff.ToString("+0.000;-0.000"));
                        errors++;
                    }
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 弹簧
                foreach (var s in Object.FindObjectsOfType<SpringPad>())
                {
                    var p = s.transform.position;
                    var bottom = p.y + Bottom["spring_2"];
                    var ground = GroundBelow(p.x, bottom + 0.4f, 1.2f);
                    var diff = bottom - ground;
                    var line = "  弹簧 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " 底边=" + bottom.ToString("0.000") + " 地面=" + ground.ToString("0.000");
                    if (Mathf.Abs(diff) > 0.02f) { sb.AppendLine(line + "  !! 偏差 " + diff.ToString("+0.000;-0.000")); errors++; }
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 钥匙门
                foreach (var d in Object.FindObjectsOfType<KeyDoor>())
                {
                    var p = d.transform.position;
                    var bottom = p.y + Bottom["door_closed"];
                    var ground = GroundBelow(p.x, bottom + 0.4f, 1.2f);
                    var diff = bottom - ground;
                    var line = "  钥匙门 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " 底边=" + bottom.ToString("0.000") + " 地面=" + ground.ToString("0.000");
                    if (Mathf.Abs(diff) > 0.02f) { sb.AppendLine(line + "  !! 偏差 " + diff.ToString("+0.000;-0.000")); errors++; }
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 检查点
                foreach (var c in Object.FindObjectsOfType<Checkpoint>())
                {
                    var p = c.transform.position;
                    var bottom = p.y + Bottom["lantern_0"];
                    var ground = GroundBelow(p.x, bottom + 0.4f, 1.2f);
                    var diff = bottom - ground;
                    var line = "  检查点" + c.index + " x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " 底边=" + bottom.ToString("0.000") + " 地面=" + ground.ToString("0.000");
                    if (Mathf.Abs(diff) > 0.02f) { sb.AppendLine(line + "  !! 偏差 " + diff.ToString("+0.000;-0.000")); errors++; }
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 灯塔
                foreach (var b in Object.FindObjectsOfType<Beacon>())
                {
                    var p = b.transform.position;
                    var bottom = p.y + Bottom["beacon_off"];
                    var ground = GroundBelow(p.x, bottom + 0.4f, 2.5f);
                    var diff = bottom - ground;
                    var line = "  灯塔 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " 底边=" + bottom.ToString("0.000") + " 地面=" + ground.ToString("0.000");
                    if (Mathf.Abs(diff) > 0.02f) { sb.AppendLine(line + "  !! 偏差 " + diff.ToString("+0.000;-0.000")); errors++; }
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 木箱：不能嵌进地形
                foreach (var cr in Object.FindObjectsOfType<Crate>())
                {
                    var p = cr.transform.position;
                    var halfH = cr.transform.localScale.y * 0.5f;
                    var bottom = p.y - halfH;
                    var ground = GroundBelow(p.x, bottom + 0.4f, 1.5f);
                    var diff = bottom - ground;
                    var line = "  木箱 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " 底边=" + bottom.ToString("0.000") + " 地面=" + ground.ToString("0.000");
                    if (Mathf.Abs(diff) > 0.25f) { sb.AppendLine(line + "  !! 偏差 " + diff.ToString("+0.000;-0.000")); errors++; }
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 甲虫：不能出生在实心里，也不能被合作光桥/机关压住
                foreach (var bt in Object.FindObjectsOfType<BeetleEnemy>())
                {
                    var p = bt.transform.position;
                    var overlaps = Physics2D.OverlapBoxAll(p, new Vector2(0.7f, 0.6f), 0f);
                    var bad = false;
                    foreach (var ov in overlaps)
                    {
                        if (ov == null || ov.isTrigger) continue;
                        if (ov.GetComponent<BeetleEnemy>() != null) continue;
                        if (ov.GetComponent<HeroController>() != null) continue;
                        // 编辑器里光桥/机关的碰撞体还没被 Awake 关掉，属于"激活后才会实体化"的物件，
                        // 只在真重叠（会挤压甲虫）时报错
                        bad = true;
                        break;
                    }

                    var line = "  甲虫 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " y=" + p.y.ToString("0.00");
                    if (bad) { sb.AppendLine(line + "  !! 出生点嵌在实体里或被机关压住"); errors++; }
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 铁球：生成时不能悬在半空太高
                foreach (var ib in Object.FindObjectsOfType<IronBall>())
                {
                    var p = ib.transform.position;
                    var ground = GroundBelow(p.x, p.y, 12f);
                    var gap = p.y - ground;
                    var line = "  铁球 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " 离地=" + gap.ToString("0.00");
                    if (gap > 0.6f) sb.AppendLine(line + "  （注意：会从高处落下）");
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 压力板：底边贴地
                foreach (var pl in Object.FindObjectsOfType<PressurePlate>())
                {
                    var p = pl.transform.position;
                    var ground = GroundBelow(p.x, p.y + 0.4f, 1.2f);
                    var diff = p.y - ground;
                    var line = "  压力板 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                               " 底边=" + p.y.ToString("0.000") + " 地面=" + ground.ToString("0.000");
                    if (Mathf.Abs(diff) > 0.02f) { sb.AppendLine(line + "  !! 偏差 " + diff.ToString("+0.000;-0.000")); errors++; }
                    else sb.AppendLine(line + "  OK");
                }

                // ---------- 合作机关
                var obj = Object.FindObjectOfType<CoopObjective>();
                if (obj == null) { sb.AppendLine("  !! 没有 CoopObjective"); errors++; }
                else
                {
                    sb.AppendLine("  合作机关 " + obj.kind + "  踏板数=" + obj.switchIds.Length);
                    foreach (var pad in Object.FindObjectsOfType<CoopSwitchPad>())
                    {
                        var p = pad.transform.position;
                        var ground = GroundBelow(p.x, p.y + 0.4f, 1.2f);
                        var diff = p.y - ground;
                        var line = "    踏板" + pad.switchId + " x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                                   " 底边=" + p.y.ToString("0.000") + " 地面=" + ground.ToString("0.000");
                        if (Mathf.Abs(diff) > 0.02f) { sb.AppendLine(line + "  !! 偏差 " + diff.ToString("+0.000;-0.000")); errors++; }
                        else sb.AppendLine(line + "  OK");
                    }
                }

                // ---------- 陷阱检查：任何收集品/道具都不能让玩家「拿了就掉血」
                var spikeList = new List<Vector2>();
                foreach (var sp in Object.FindObjectsOfType<SpikeHazard>())
                    spikeList.Add(new Vector2(sp.transform.position.x, sp.transform.position.y - 0.375f));

                var trapCount = 0;
                foreach (var d in Object.FindObjectsOfType<LumenDust>())
                    if (SpikeTrap(d.transform.position, spikeList))
                    { sb.AppendLine("  !! 光屑 x=" + (d.transform.position.x - LevelCatalog.OriginX).ToString("0.0") + " 就在地刺上方/旁边"); trapCount++; }

                foreach (var w in Object.FindObjectsOfType<Wick>())
                    if (SpikeTrap(w.transform.position, spikeList))
                    { sb.AppendLine("  !! 灯芯 x=" + (w.transform.position.x - LevelCatalog.OriginX).ToString("0.0") + " 就在地刺上方/旁边"); trapCount++; }

                foreach (var pk in Object.FindObjectsOfType<Pickup>())
                    if (SpikeTrap(pk.transform.position, spikeList))
                    { sb.AppendLine("  !! 道具 x=" + (pk.transform.position.x - LevelCatalog.OriginX).ToString("0.0") + " 就在地刺上方/旁边"); trapCount++; }

                if (trapCount > 0) errors += trapCount;
                else sb.AppendLine("  OK   收集品/道具均不在地刺威胁范围内");

                // ---------- 光屑/灯芯：不能嵌在实心里（否则永远吃不到）
                foreach (var d in Object.FindObjectsOfType<LumenDust>())
                {
                    var p = d.transform.position;
                    var ov = Physics2D.OverlapCircle(p, 0.25f);
                    if (ov != null && !ov.isTrigger)
                    {
                        sb.AppendLine("  !! 光屑 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                                      " y=" + p.y.ToString("0.0") + " 嵌在实体里，吃不到");
                        errors++;
                    }
                }
                foreach (var w in Object.FindObjectsOfType<Wick>())
                {
                    var p = w.transform.position;
                    var ov = Physics2D.OverlapCircle(p, 0.3f);
                    if (ov != null && !ov.isTrigger)
                    {
                        sb.AppendLine("  !! 灯芯 x=" + (p.x - LevelCatalog.OriginX).ToString("0.0") +
                                      " y=" + p.y.ToString("0.0") + " 嵌在实体里，吃不到");
                        errors++;
                    }
                }

                // ---------- 收集总数 vs 配置
                var gm = Object.FindObjectOfType<GameManager>();
                if (gm != null)
                {
                    var dustN = Object.FindObjectsOfType<LumenDust>().Length;
                    var wickN = Object.FindObjectsOfType<Wick>().Length;
                    var line = "  收集：光屑 " + dustN + "/" + gm.DustTotal + "  灯芯 " + wickN + "/" + gm.totalWicks;
                    if (dustN != gm.DustTotal || wickN != gm.totalWicks)
                    {
                        sb.AppendLine(line + "  !! 数量不符（会导致无法通关）");
                        errors++;
                    }
                    else sb.AppendLine(line + "  OK");

                    if (gm.unlockCharacter < 0 && i < 3)
                    {
                        sb.AppendLine("  !! unlockCharacter 未赋值");
                        errors++;
                    }
                }
                else { sb.AppendLine("  !! 没有 GameManager"); errors++; }

                sb.AppendLine();
            }

            sb.AppendLine("=== 结论: " + (errors == 0 ? "全部通过" : errors + " 项异常") + " ===");
            File.WriteAllText(Report, sb.ToString(), Encoding.UTF8);
            Debug.Log("[GeoCheck] 异常 " + errors + " 警告 " + warnings);
        }

        /// <summary>与 LevelBuilder.IsSpikeTrap 保持一致的判定（这里是校验端，用实际场景位置）。</summary>
        static bool SpikeTrap(Vector2 pos, List<Vector2> spikes)
        {
            foreach (var sp in spikes)
            {
                if (Mathf.Abs(pos.x - sp.x) > 1.4f) continue;
                var dy = pos.y - sp.y;
                if (dy > -1.0f && dy < 4.2f) return true;
            }
            return false;
        }

        /// <summary>从 (x, fromY) 向下找地形顶面（排除触发器与角色/敌人自身）。</summary>
        static float GroundBelow(float x, float fromY, float maxDist)
        {
            var hits = Physics2D.RaycastAll(new Vector2(x, fromY), Vector2.down, maxDist);
            var best = float.NegativeInfinity;
            foreach (var h in hits)
            {
                if (h.collider == null) continue;
                if (h.collider.isTrigger) continue;
                if (h.collider.GetComponent<HeroController>() != null) continue;
                if (h.collider.GetComponent<BeetleEnemy>() != null) continue;
                if (h.collider.GetComponent<MothEnemy>() != null) continue;
                if (h.collider.GetComponent<Crate>() != null) continue;
                if (h.collider.GetComponent<IronBall>() != null) continue;
                if (h.collider.GetComponent<CarrierPlatform>() != null) continue;
                if (h.collider.GetComponent<MovingPlatform>() != null) continue;
                if (h.collider.GetComponent<CrumblingPlatform>() != null) continue;
                if (h.collider.GetComponent<CoopLift>() != null) continue;
                if (h.collider.GetComponent<LightBridge>() != null) continue;
                if (h.collider.GetComponent<CoopDoor>() != null) continue;
                if (h.collider.GetComponent<KeyDoor>() != null) continue;
                // 被检查物件自身的碰撞体不能当成"地面"（否则弹簧会报 -0.4 的假偏差）
                if (h.collider.GetComponent<SpringPad>() != null) continue;
                if (h.collider.GetComponent<SpikeHazard>() != null) continue;
                if (h.collider.GetComponent<Checkpoint>() != null) continue;
                if (h.collider.GetComponent<Beacon>() != null) continue;
                if (h.collider.GetComponent<PressurePlate>() != null) continue;
                best = Mathf.Max(best, h.point.y);
            }
            return best;
        }
    }
}
