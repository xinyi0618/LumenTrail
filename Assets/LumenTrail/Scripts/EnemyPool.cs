using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 敌人对象池：被击败的苔甲虫 / 灯蛾不销毁，而是 SetActive(false) 后回收到这里。
    /// 正常玩法中：玩家受伤回检查点只移动玩家，不会调用 ReviveAll；被击败的敌人保持死亡，直到整关重开刷新场景。
    /// ReviveAll() 仅保留为显式的“重置战斗”工具，不在 Respawn 路径自动调用。
    /// 池根节点属于当前场景，切关/回菜单时随场景销毁并自动清空引用。
    /// </summary>
    public static class EnemyPool
    {
        class Entry
        {
            public GameObject go;
            public Transform originalParent;
        }

        static Transform root;
        static readonly List<Entry> idle = new List<Entry>();

        // 场景切换后旧 root 已销毁、idle 中的引用要等下一次 Release 才清理，这里先按 0 报告避免统计串关
        public static int IdleCount { get { return root != null ? idle.Count : 0; } }
        public static int ReusedCount { get; private set; }

        static void EnsureRoot()
        {
            if (root != null) return;
            idle.Clear();   // 旧场景的引用已随卸载失效
            var go = new GameObject("EnemyPool");
            root = go.transform;
        }

        public static void Release(string kind, GameObject enemy)
        {
            if (enemy == null) return;
            EnsureRoot();
            var parent = enemy.transform.parent;
            enemy.SetActive(false);
            enemy.transform.SetParent(root, false);
            idle.Add(new Entry { go = enemy, originalParent = parent });
        }

        /// <summary>把所有回收的敌人重新激活并复原。返回复活数量。</summary>
        public static int ReviveAll()
        {
            if (root == null)
            {
                idle.Clear();
                return 0;
            }

            var n = 0;
            var list = idle.ToArray();
            idle.Clear();
            foreach (var e in list)
            {
                if (e.go == null) continue;
                if (e.originalParent != null) e.go.transform.SetParent(e.originalParent, false);
                e.go.SetActive(true);

                var beetle = e.go.GetComponent<BeetleEnemy>();
                if (beetle != null) beetle.ReviveFromPool();
                var moth = e.go.GetComponent<MothEnemy>();
                if (moth != null) moth.ReviveFromPool();

                n++;
                ReusedCount++;
            }
            return n;
        }
    }
}
