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
                // 远端玩家的蹲/蹲行/滑铲/落地/招牌/空中抱膝/急停：与本地同一套贴图与帧率
                case "crouch": key = def.SpritePrefix + "crouch_" + (Mathf.FloorToInt(animTime * 3.5f) % 2); break;
                case "crouchwalk": key = def.SpritePrefix + "crouchwalk_" + (Mathf.FloorToInt(animTime * 8f) % 4); break;
                case "slide": key = def.SpritePrefix + "slide_" + (Mathf.FloorToInt(animTime * 14f) % 2); break;
                case "landing": key = def.SpritePrefix + "landing_" + (Mathf.FloorToInt(animTime * 12f) % 2); break;
                case "signature": key = def.SpritePrefix + "signature_" + (Mathf.FloorToInt(animTime * 6f) % 4); break;
                case "airtuck": key = def.SpritePrefix + "airtuck_" + (Mathf.FloorToInt(animTime * 8f) % 2); break;
                case "skid": key = def.SpritePrefix + "skid_" + Mathf.Min(2, Mathf.FloorToInt(animTime * 12.5f)); break;
                default: key = def.SpritePrefix + "idle_" + (Mathf.FloorToInt(animTime * 2.2f) % 2); break;
            }

            var sprite = Art.Get(key);
            if (sprite != null && sr != null) sr.sprite = sprite;
            if (sr != null) sr.flipX = facing < 0;
        }
    }
}
