using UnityEngine;

namespace LumenTrail
{
    /// <summary>月相小物的纯表现挂件：星屑旅伴·绒月兔。只画 SpriteRenderer，不参与任何物理/伤害/机关。</summary>
    public class ShopCompanion : MonoBehaviour
    {
        Transform follow;
        SpriteRenderer sr;
        float seed;

        public void Bind(Transform target)
        {
            follow = target;
            seed = 1.3f;
            var go = new GameObject("ShopCompanionBunny");
            go.transform.SetParent(transform, false);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = Art.Get("companion_bunny");
            sr.sortingOrder = 8;
            sr.color = new Color(1f, 0.95f, 1f, 0.98f);
        }

        void LateUpdate()
        {
            if (follow == null) return;
            if (sr == null) return;
            if (!ShopAccount.OwnsCompanionBunny) { sr.enabled = false; return; }
            sr.enabled = true;
            var t = Time.time * 1.25f + seed;
            var lookLeft = follow.GetComponentInChildren<SpriteRenderer>() != null && follow.GetComponentInChildren<SpriteRenderer>().flipX;
            var side = lookLeft ? -1f : 1f;
            var x = follow.position.x + side * 0.72f + Mathf.Sin(t) * 0.16f;
            var y = follow.position.y + 0.34f + Mathf.Sin(t * 1.6f) * 0.12f;
            sr.transform.position = new Vector3(x, y, 0f);
            sr.flipX = side < 0f;
        }
    }

    public static class ShopPerks
    {
        public static void OnLevelStart(HeroController hero)
        {
            if (hero == null || !ShopAccount.OwnsCompanionBunny) return;
            if (hero.GetComponent<ShopCompanion>() != null) return;
            var c = hero.gameObject.AddComponent<ShopCompanion>();
            c.Bind(hero.transform);
        }
    }
}
