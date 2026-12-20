using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 2D 光晕：在挂载对象身后生成一块加色径向衰减的 SpriteRenderer（GlowAura 着色器），
    /// 并做轻微的呼吸缩放。用于提灯少年、灯塔、检查点等发光体。
    /// 找不到材质时自动禁用，不影响玩法。
    /// </summary>
    public class GlowAura : MonoBehaviour
    {
        public Color color = new Color(1f, 0.84f, 0.45f, 0.50f);
        public float radius = 3.2f;
        public float pulseSpeed = 2.2f;
        public float pulseAmount = 0.08f;
        public Vector2 offset = new Vector2(0f, 0.15f);
        public int sortingOrder = 9;

        SpriteRenderer sr;
        Transform halo;
        float baseScale;
        Material mat;

        void Start()
        {
            mat = Resources.Load<Material>("Materials/Mat_GlowAura");
            if (mat == null) { enabled = false; return; }

            var go = new GameObject("GlowAura");
            halo = go.transform;
            halo.SetParent(transform, false);
            halo.localPosition = new Vector3(offset.x, offset.y, 0f);

            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Get("particle");
            sr.sharedMaterial = mat;
            sr.color = color;
            sr.sortingOrder = sortingOrder;

            var size = sr.sprite != null ? Mathf.Max(0.001f, sr.sprite.bounds.size.x) : 1f;
            baseScale = radius * 2f / size;   // radius 是光晕半径（世界单位）
            halo.localScale = Vector3.one * baseScale;
        }

        void LateUpdate()
        {
            if (sr == null) return;
            var k = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
            halo.localScale = Vector3.one * (baseScale * k);
            sr.color = color;
        }
    }
}
