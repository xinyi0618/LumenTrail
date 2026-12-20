using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 视觉材质绑定：把 Resources/Materials 下的自定义着色器材质挂到对应渲染器上。
    /// 找不到材质时静默跳过（回退到默认 Sprites/Default，不影响游戏逻辑）。
    /// </summary>
    public static class LumenFx
    {
        static Material pulse;
        static Material lava;
        static Material backdrop;
        static bool pulseTried, lavaTried, backdropTried;

        /// <summary>拾取物 / 光屑 / 灯芯：呼吸发光。</summary>
        public static void ApplyPulse(SpriteRenderer sr)
        {
            if (sr == null) return;
            if (!pulseTried) { pulseTried = true; pulse = Resources.Load<Material>("Materials/Mat_PulseGlow"); }
            if (pulse != null) sr.sharedMaterial = pulse;
        }

        /// <summary>熔岩：流动纹理。</summary>
        public static void ApplyLava(SpriteRenderer sr)
        {
            if (sr == null) return;
            if (!lavaTried) { lavaTried = true; lava = Resources.Load<Material>("Materials/Mat_LavaFlow"); }
            if (lava != null) sr.sharedMaterial = lava;
        }

        /// <summary>背景：星空渐变。返回 null 表示材质不存在。</summary>
        public static Material Backdrop
        {
            get
            {
                if (!backdropTried) { backdropTried = true; backdrop = Resources.Load<Material>("Materials/Mat_Starfield"); }
                return backdrop;
            }
        }

        /// <summary>重新进入关卡时清掉缓存引用（Unity 对象可能已被销毁）。</summary>
        public static void ResetCache()
        {
            pulseTried = lavaTried = backdropTried = false;
            pulse = lava = backdrop = null;
        }
    }
}
