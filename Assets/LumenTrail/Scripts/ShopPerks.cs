using UnityEngine;

namespace LumenTrail
{
    /// <summary>月相小物的纯表现挂件：星屑旅伴·绒月兔。只画 SpriteRenderer，不参与任何物理/伤害/机关。
    /// 是否显示由商店“携带/收起”偏好决定；偏好可在局外切换，进入关卡后自动应用。</summary>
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
            if (!ShopAccount.OwnsCompanionBunny || !ShopWardrobe.IsCompanionEquipped(ShopWardrobe.Bunny)) { sr.enabled = false; return; }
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
            // 已拥有即挂载，实际每个LateUpdate按携带偏好决定是否绘制；收起时完全隐藏，无碰撞/无逻辑。
            var c = hero.gameObject.AddComponent<ShopCompanion>();
            c.Bind(hero.transform);
        }
    }
}
