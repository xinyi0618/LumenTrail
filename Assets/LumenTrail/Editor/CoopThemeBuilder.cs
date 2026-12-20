using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using LumenTrail;

namespace LumenTrail.EditorTools
{
    /// <summary>
    /// 生成每关的「双人合作机关」+ 合作印记。
    /// 5 关各一种机制（见 CoopKind）。
    /// </summary>
    public static class CoopThemeBuilder
    {
        public static void Build(Transform parent, int levelIndex, GameObject existingDoor = null)
        {
            var def = LevelCatalog.CoopFor(levelIndex);
            if (def == null) return;

            var rootName = "CoopElements";
            var root = new GameObject(rootName);
            root.transform.SetParent(parent, false);
            var rootT = root.transform;

            // ---------------------------------------------------------- 合作印记
            var sealGo = new GameObject("CoopSeal");
            sealGo.transform.SetParent(rootT, false);
            sealGo.transform.position = new Vector3(
                LevelCatalog.OriginX + def.switchPos[0].x,
                def.switchPos[0].y + 1.6f, 0f);

            var seal = sealGo.AddComponent<CoopSeal>();
            seal.hint = def.hint;
            seal.unlockedText = "合作印记点亮！可以前往灯塔了";

            // 印记头顶的小光点（可视反馈）
            var sealVis = new GameObject("SealVis");
            sealVis.transform.SetParent(sealGo.transform, false);
            sealVis.transform.localPosition = new Vector3(0f, 1.4f, 0f);
            var ssr = sealVis.AddComponent<SpriteRenderer>();
            ssr.sprite = ArtBaker.Load("sparkle");
            ssr.sortingOrder = 8;
            ssr.color = new Color(1f, 0.95f, 0.6f, 0.9f);

            // ---------------------------------------------------------- 机关本体
            var objGo = new GameObject("CoopObjective_" + def.kind);
            objGo.transform.SetParent(rootT, false);
            objGo.transform.position = new Vector3(
                LevelCatalog.OriginX + def.targetPos.x, def.targetPos.y, 0f);

            var obj = objGo.AddComponent<CoopObjective>();
            obj.kind = def.kind;
            obj.switchIds = (int[])def.switchIds.Clone();
            obj.groupSize = def.groupSize;
            obj.pauseSeconds = def.pauseSeconds;

            // ---------------------------------------------------------- 各类型的目标
            switch (def.kind)
            {
                case CoopKind.Resonance:
                    BuildBridge(obj, objGo.transform, def);
                    break;

                case CoopKind.PlateDoor:
                    BuildDoor(obj, objGo.transform, def, existingDoor);
                    break;

                case CoopKind.Lift:
                    BuildLift(obj, objGo.transform, def);
                    break;

                case CoopKind.SyncPortal:
                    BuildPortalGate(obj, objGo.transform, levelIndex);
                    break;

                case CoopKind.SyncLock:
                    BuildLavaGate(obj, objGo.transform, def);
                    break;
            }

            // ---------------------------------------------------------- 踏板
            BuildSwitches(rootT, def, obj);

            Debug.Log("[Coop] 第 " + (levelIndex + 1) + " 关 " + def.kind + " 生成完成");
        }

        // ============================================================ 各类型

        static void BuildBridge(CoopObjective obj, Transform parent, CoopDef def)
        {
            var go = new GameObject("LightBridge");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = new Vector3(def.targetSize.x, def.targetSize.y, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load("platform_thin_m");
            sr.sortingOrder = 3;
            sr.color = new Color(0.6f, 0.9f, 1f, 0f);

            var col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;

            var bridge = go.AddComponent<LightBridge>();
            obj.bridge = bridge;
        }

        static void BuildDoor(CoopObjective obj, Transform parent, CoopDef def, GameObject existingDoor)
        {
            var go = new GameObject("CoopDoor");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = new Vector3(1f, 1.5f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load("door_closed");
            sr.sortingOrder = 6;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;

            var door = go.AddComponent<CoopDoor>();
            obj.door = door;
            obj.pauseSeconds = 0f;
        }

        static void BuildLift(CoopObjective obj, Transform parent, CoopDef def)
        {
            var go = new GameObject("CoopLift");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(
                LevelCatalog.OriginX + def.targetPos.x, def.targetPos.y, 0f);
            go.transform.localScale = new Vector3(1f, 1f, 1f);

            var vis = new GameObject("Visual");
            vis.transform.SetParent(go.transform, false);
            vis.transform.localScale = new Vector3(def.targetSize.x, 1f, 1f);
            var sr = vis.AddComponent<SpriteRenderer>();
            sr.sprite = ArtBaker.Load("moving_platform_m");
            sr.sortingOrder = 4;
            sr.color = new Color(0.85f, 0.95f, 1f, 1f);

            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(def.targetSize.x, 0.45f);

            var lift = go.AddComponent<CoopLift>();
            lift.upperY = def.liftTopY;
            lift.speed = 2.5f;

            obj.lift = lift;
        }

        static void BuildPortalGate(CoopObjective obj, Transform parent, int levelIndex)
        {
            // 复用该关已经生成的 Portal
            var portals = Object.FindObjectsOfType<Portal>();
            var list = new List<Portal>();
            foreach (var p in portals)
                if (p != null) list.Add(p);

            obj.portals = list.ToArray();
            Debug.Log("[Coop] 第 " + (levelIndex + 1) + " 关传送闸接管 " + list.Count + " 个传送门");

            // 默认关闭
            foreach (var p in list) p.enabled = false;
        }

        static void BuildLavaGate(CoopObjective obj, Transform parent, CoopDef def)
        {
            var go = new GameObject("LavaGate");
            go.transform.SetParent(parent, false);

            var gate = go.AddComponent<LavaGate>();
            gate.pauseTime = def.pauseSeconds;
            gate.lava = Object.FindObjectOfType<RisingLava>();

            obj.lava = gate.lava;
            obj.pauseSeconds = def.pauseSeconds;
        }

        // ============================================================ 踏板

        static void BuildSwitches(Transform parent, CoopDef def, CoopObjective obj)
        {
            var group = new GameObject("CoopSwitches");
            group.transform.SetParent(parent, false);

            for (var i = 0; i < def.switchPos.Length; i++)
            {
                var p = def.switchPos[i];

                var go = new GameObject("CoopSwitch_" + i);
                go.transform.SetParent(group.transform, false);
                go.transform.position = new Vector3(
                    LevelCatalog.OriginX + p.x, p.y, 0f);

                // 视觉：一块发光的小板
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtBaker.Load("platform_thin_m");
                sr.sortingOrder = 5;
                sr.color = new Color(1f, 0.84f, 0.45f, 1f);
                go.transform.localScale = new Vector3(1.5f, 1f, 1f);

                var col = go.AddComponent<BoxCollider2D>();
                col.isTrigger = true;
                col.size = new Vector2(1.5f, 1.0f);
                col.offset = new Vector2(0f, 0.5f);

                var pad = go.AddComponent<CoopSwitchPad>();
                pad.switchId = i < def.switchIds.Length ? def.switchIds[i] : i;
                pad.indicator = sr;
                pad.owner = obj;

                Debug.Log("[Coop]  踏板 " + (i + 1) + " id=" + pad.switchId +
                          " @ " + go.transform.position);
            }
        }
    }
}
