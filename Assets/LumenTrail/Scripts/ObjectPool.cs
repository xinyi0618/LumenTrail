using System;
using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 泛型组件对象池（与具体业务解耦，可复用于粒子、光点、敌人等）。
    /// - Get()：没有空闲就调用 factory 新建（可选 maxSize 上限）
    /// - Release()：关掉对象并压回栈，下次直接复用，避免反复 Instantiate / Destroy 造成 GC 与卡顿
    /// 提供 CreatedCount / ActiveCount / IdleCount / ReusedCount 供性能测试与答辩展示。
    /// </summary>
    public class ObjectPool<T> where T : Component
    {
        readonly Func<T> factory;
        readonly Action<T> onGet;
        readonly Action<T> onRelease;
        readonly Stack<T> idle = new Stack<T>();
        readonly int maxSize;
        readonly List<T> all = new List<T>();

        public int CreatedCount { get { return all.Count; } }
        public int IdleCount { get { return idle.Count; } }
        public int ActiveCount { get { return Mathf.Max(0, all.Count - idle.Count); } }
        public int ReusedCount { get; private set; }

        public ObjectPool(Func<T> factory, Action<T> onGet = null, Action<T> onRelease = null, int prewarm = 0, int maxSize = 0)
        {
            this.factory = factory ?? throw new ArgumentNullException("factory");
            this.onGet = onGet;
            this.onRelease = onRelease;
            this.maxSize = maxSize;
            for (var i = 0; i < prewarm; i++)
            {
                var item = Create();
                if (item == null) break;
                onRelease?.Invoke(item);
                idle.Push(item);
            }
        }

        T Create()
        {
            if (maxSize > 0 && all.Count >= maxSize) return null;
            var item = factory();
            if (item != null) all.Add(item);
            return item;
        }

        /// <summary>借出一个对象；达到 maxSize 且无空闲时返回 null。</summary>
        public T Get()
        {
            T item = null;
            while (idle.Count > 0)
            {
                var candidate = idle.Pop();
                if (candidate != null) { item = candidate; break; }
            }
            if (item == null)
            {
                item = Create();
            }
            else
            {
                ReusedCount++;
            }
            if (item == null) return null;
            onGet?.Invoke(item);
            return item;
        }

        /// <summary>归还对象：触发 onRelease（通常关掉/隐藏），下次 Get 直接复用。</summary>
        public void Release(T item)
        {
            if (item == null) return;
            onRelease?.Invoke(item);
            idle.Push(item);
        }

        /// <summary>释放所有引用（场景切换时由持有者调用，避免静态引用残留）。</summary>
        public void Clear()
        {
            foreach (var item in all)
            {
                if (item != null) UnityEngine.Object.Destroy(item.gameObject);
            }
            all.Clear();
            idle.Clear();
            ReusedCount = 0;
        }
    }
}
