using UnityEngine;

namespace LumenTrail
{
    /// <summary>远端玩家镜像：根据网络同步数据进行插值显示。</summary>
    public class RemoteHero : MonoBehaviour
    {
        public int characterIndex;

        SpriteRenderer sr;
        Vector2 targetPos;
        int facing = 1;
        string pose = "idle";
        float animTime;
        float smooth = 12f;

        void Awake()
        {
            sr = GetComponent<SpriteRenderer>();
            if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 10;
        }

        public void SetCharacter(int idx)
        {
            characterIndex = idx;
            var def = CharacterCatalog.All()[Mathf.Clamp(idx, 0, CharacterCatalog.All().Length - 1)];
            var s = Art.Get(def.SpritePrefix + "idle_0");
            if (s != null && sr != null) sr.sprite = s;
        }

        void Update()
        {
            var net = LanNetwork.Instance;
            if (net == null || !net.HasRemote) return;

            targetPos = net.RemotePosition;
            facing = net.RemoteFacing;
            pose = net.RemotePose ?? "idle";

            // 位置插值
            transform.position = Vector2.Lerp(transform.position,
                targetPos, 1f - Mathf.Exp(-smooth * Time.deltaTime));

            // 动画
            animTime += Time.deltaTime;

            var def = CharacterCatalog.All()[Mathf.Clamp(characterIndex, 0, CharacterCatalog.All().Length - 1)];
            string key;

            switch (pose)
            {
                case "run": key = def.SpritePrefix + "run_" + (Mathf.FloorToInt(animTime * 13f) % 6); break;
                case "jump": key = def.SpritePrefix + "jump"; break;
                case "fall": key = def.SpritePrefix + "fall"; break;
                case "wallslide": key = def.SpritePrefix + "wall"; break;
                case "dash": key = def.SpritePrefix + "dash"; break;
                case "hurt": key = def.SpritePrefix + "hurt"; break;
                case "dead": key = def.SpritePrefix + "dead"; break;
                default: key = def.SpritePrefix + "idle_" + (Mathf.FloorToInt(animTime * 2.2f) % 2); break;
            }

            var sprite = Art.Get(key);
            if (sprite != null && sr != null) sr.sprite = sprite;
            if (sr != null) sr.flipX = facing < 0;
        }
    }
}
