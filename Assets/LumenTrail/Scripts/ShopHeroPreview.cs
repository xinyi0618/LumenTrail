using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>商城角色立绘轮播：循环播放对应角色的招牌动作 4 帧（全程序像素绘制，非静态占位图）。</summary>
    public class ShopHeroPreview : MonoBehaviour
    {
        public Image image;
        public string characterId = "";
        float timer;
        int frame;

        void Update()
        {
            if (image == null || string.IsNullOrEmpty(characterId)) return;
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = 0.32f;
            frame = (frame + 1) % 4;
            var sp = Art.Get("hero_" + characterId + "_signature_" + frame);
            if (sp == null) sp = Art.Get("hero_" + characterId + "_idle_0");
            if (sp != null) image.sprite = sp;
        }
    }
}
