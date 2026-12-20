using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 敌人对象池：被击败的苔甲虫 / 灯蛾不销毁，而是 SetActive(false) 后回收到这里；
    /// 玩家受伤、在检查点重生时，EnemyPool.ReviveAll() 把池内敌人重新激活并重置状态（真正的复用，不是只藏起来）。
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

        public static int IdleCount { get { return idle.Count; } }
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
