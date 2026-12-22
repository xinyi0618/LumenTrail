using System.Collections.Generic;
using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 程序化的两层视差云：挂在主相机上和相机一起移动，云层用 world 位置错位 + 循环重复的方式
    /// 实现「近层快、远层慢」的视差感。纯视觉，不影响玩法。
    /// </summary>
    [DefaultExecutionOrder(1000)]   // 晚于 CinemachineBrain 的 LateUpdate，用当帧的新相机位置算视差
    public class ParallaxBackground : MonoBehaviour
    {
        [Tooltip("关卡下标（0..4）：决定远近两层云的染色")]
        public int levelIndex;

        class Layer
        {
            public Transform[] items;
            public float spacing;
            public float factor;      // 屏幕位移系数：越大越"远"（随相机移动越小）
            public float yBase;
        }

        Camera cam;
        readonly List<Layer> layers = new List<Layer>();
        float span = 40f;

        void Start()
        {
            cam = GetComponent<Camera>();
            if (cam == null || !cam.orthographic) { enabled = false; return; }

            // 远层：大而淡的云，几乎不动
            layers.Add(MakeLayer("ParallaxFar", new[] { "cloud_0", "cloud_1" }, 5, 10.5f, 0.035f, LevelVisuals.CloudFar(levelIndex), 3.1f, -30, 5.2f));
            // 近层：小而亮一点，移动稍快
            layers.Add(MakeLayer("ParallaxNear", new[] { "cloud_1", "cloud_0" }, 4, 12.5f, 0.085f, LevelVisuals.CloudNear(levelIndex), 1.9f, -26, 2.6f));
        }

        Layer MakeLayer(string name, string[] sprites, int count, float spacing, float factor, Color color, float scale, int order, float yBase)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            var arr = new Transform[count];
            for (var i = 0; i < count; i++)
            {
                var go = new GameObject(name + "_" + i);
                go.transform.SetParent(root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Art.Get(sprites[i % sprites.Length]);
                sr.color = color;
                sr.sortingOrder = order;
                go.transform.localScale = Vector3.one * (scale + (i % 2) * 0.35f);
                arr[i] = go.transform;
            }
            return new Layer { items = arr, spacing = spacing, factor = factor, yBase = yBase };
        }

        void LateUpdate()
        {
            if (cam == null) return;
            var halfW = cam.orthographicSize * cam.aspect;
            span = halfW * 2f + 14f;
            var cx = transform.position.x;
            var cy = transform.position.y;

            foreach (var l in layers)
            {
                for (var i = 0; i < l.items.Length; i++)
                {
                    // 减去 camX*factor 后取模：相机右移时云在屏幕上缓慢左移（视差）
                    var raw = i * l.spacing - cx * l.factor;
                    var x = cx - span * 0.5f + Mathf.Repeat(raw, span);
                    var y = cy + l.yBase + ((i % 2 == 0) ? 0.9f : -0.4f);
                    l.items[i].position = new Vector3(x, y, 0f);
                }
            }
        }
    }
}
