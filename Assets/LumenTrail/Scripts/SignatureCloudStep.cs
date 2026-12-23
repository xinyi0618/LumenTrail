using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 阿翔「云端栈道」：空中起跳点生成的临时单向云台，可站立 3 秒；
    /// 顶面正好在起跳脚底，落上去会正常刷新跳跃/冲刺次数。
    /// </summary>
    public class SignatureCloudStep : MonoBehaviour
    {
        float life;
        SpriteRenderer sr;
        Color baseColor;

        public static SignatureCloudStep Create(Vector2 center, float lifetime)
        {
            var go = new GameObject("SignatureCloudStep");
            go.transform.position = new Vector3(center.x, center.y, 0f);

            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(1.7f, 0.24f);
            var eff = go.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 170f;
            col.usedByEffector = true;

            var spriteGo = new GameObject("Visual");
            spriteGo.transform.SetParent(go.transform, false);
            var s = spriteGo.AddComponent<SpriteRenderer>();
            s.sprite = Art.Get("cloud_0");
            s.color = new Color(0.72f, 1f, 0.91f, 0.92f);
            s.sortingOrder = 3;
            spriteGo.transform.localScale = new Vector3(1.8f, 0.62f, 1f);

            var step = go.AddComponent<SignatureCloudStep>();
            step.life = lifetime;
            step.sr = s;
            step.baseColor = s.color;
            return step;
        }

        void Update()
        {
            life -= Time.deltaTime;
            if (sr != null)
            {
                var c = baseColor;
                c.a = Mathf.Clamp01(life / 0.5f) * baseColor.a;
                sr.color = c;
            }
            if (life <= 0f) Destroy(gameObject);
        }
    }
}
