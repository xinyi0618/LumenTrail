using System.Collections.Generic;
using Coffee.UIEffects;
using Coffee.UIExtensions;
using PrimeTween;
using UnityEngine;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 四个第三方插件在本项目中的克制接入层：只负责菜单/商城的展示反馈，不读写账本、联网、存档或关卡状态。
    /// 1) PrimeTween：轻量淡入/弹性脉冲；2) UIEffect：未解锁图鉴灰度 + 首充按钮一次柔光；
    /// 3) UIParticle：月相到账时在钱包旁喷出少量金色星屑；4) Ingame Debug Console 见 DiagnosticConsole.cs（F9，默认隐藏）。
    /// 所有效果都只影响视觉层；可单独停用对应方法而不改变原业务。
    /// </summary>
    public static class UiPolish
    {
        static Texture2D sparkTexture;
        static Material sparkMaterial;

        /// <summary>页面根节点快速淡入（0.16s），只动 CanvasGroup.alpha。</summary>
        public static Tween RevealPage(CanvasGroup group, float duration = 0.16f, float startAlpha = 0f)
        {
            if (group == null) return default(Tween);
            group.alpha = startAlpha;
            return Tween.Alpha(group, startAlpha, 1f, duration, Ease.OutCubic, useUnscaledTime: true);
        }

        /// <summary>卡片依次上浮 + 轻微缩放，幅度很小（alpha 0→1、scale .975→1）。</summary>
        public static void RevealCards(List<RectTransform> items, float baseDelay = 0.045f, float stagger = 0.035f)
        {
            if (items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                var rt = items[i];
                if (rt == null) continue;
                var group = rt.GetComponent<CanvasGroup>();
                if (group == null) group = rt.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.interactable = true;
                group.blocksRaycasts = true;
                rt.localScale = new Vector3(0.975f, 0.975f, 1f);
                float delay = baseDelay + i * stagger;
                Tween.Alpha(group, 1f, 0.18f, Ease.OutQuad, startDelay: delay, useUnscaledTime: true);
                Tween.Scale(rt, Vector3.one, 0.24f, Ease.OutCubic, startDelay: delay, useUnscaledTime: true);
            }
        }

        /// <summary>月相到账后钱包胶囊轻微呼吸一次（最大 +4.5%，约0.32秒回到原尺寸）。</summary>
        public static Tween PulseWallet(RectTransform pill)
        {
            if (pill == null) return default(Tween);
            pill.localScale = Vector3.one;
            return Tween.Scale(pill, 1.045f, 0.13f, Ease.OutQuad, cycles: 2, cycleMode: CycleMode.Yoyo, useUnscaledTime: true);
        }

        /// <summary>UIEffect：仅把未解锁图鉴的底色做去饱和处理，使其与已解锁条目有层次但保持低对比。</summary>
        public static void MuteLocked(Graphic graphic, float intensity = 1f)
        {
            if (graphic == null) return;
            var fx = graphic.gameObject.AddComponent<UIEffect>();
            fx.toneFilter = ToneFilter.Grayscale;
            fx.toneIntensity = Mathf.Clamp01(intensity);
            fx.colorFilter = ColorFilter.None;
            fx.transitionFilter = TransitionFilter.None;
            fx.samplingFilter = SamplingFilter.None;
        }

        /// <summary>
        /// UIEffect：首充主按钮一次柔光沿圆角边缘绕行（约0.72秒），只点亮一小段暖白描边，不循环常亮。
        /// 说明：Transition.Shiny 会按 alpha 扫过，对整块纯色按钮几乎只在边缘显现；Edge.Shiny 的可控性更好、也更克制。
        /// </summary>
        public static void AddGentleShineOnce(Graphic graphic, float delay = 0.42f, float duration = 0.62f)
        {
            if (graphic == null) return;
            var fx = graphic.gameObject.AddComponent<UIEffect>();
            // 先配好全部参数，最后才开启；不用自带 Tweener，避免它在 AddComponent 的 OnEnable 用默认参数先运行一帧。
            fx.edgeWidth = 0.045f;
            fx.edgeShinyWidth = 1f;
            fx.edgeColorFilter = ColorFilter.Additive;
            fx.edgeColor = new Color(1f, 0.86f, 0.58f, 0.55f);
            fx.edgeColorGlow = false;
            fx.edgeShinyAutoPlaySpeed = 0f;
            fx.edgeShinyRate = 0f;
            fx.edgeMode = EdgeMode.Shiny;
            // 不做转圈/跑马灯：整圈描边保持连续，只用一次很轻的“呼吸”把边缘柔光由细变稍亮再收回，约0.72秒后关闭恢复原材质。
            // 实测小角度 Shiny 会在圆角矩形上只剩上下两段白块，看起来像故障；width=1 的整圈边界更干净、更克制。
            Tween.Custom(fx, 0f, 1f, Mathf.Max(duration, 0.1f), (target, v) =>
                {
                    if (target != null) target.edgeWidth = Mathf.Lerp(0.03f, 0.095f, Mathf.Sin(v * Mathf.PI));
                }, Ease.Linear, startDelay: delay, useUnscaledTime: true)
                .OnComplete(fx, target => { if (target != null) target.edgeMode = EdgeMode.None; });
        }

        /// <summary>
        /// UIParticle：钱宝到账时，在钱宝胶囊中心喷出12颗很小的暖金星屑，0.55秒内淡出；不常驻、不拦截点击。
        /// 只在真实 wallet.points 增加时从 ShopPanel.RefreshHeader 调用。
        /// </summary>
        public static void RewardSparkle(RectTransform anchor, Color? tint = null)
        {
            if (anchor == null) return;
            foreach (Transform old in anchor) if (old.name == "UiRewardSparkle") Object.Destroy(old.gameObject);
            var go = new GameObject("UiRewardSparkle", typeof(RectTransform));
            go.transform.SetParent(anchor, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(4f, 4f);

            var ui = go.AddComponent<UIParticle>();
            ui.raycastTarget = false;
            ui.scale = 36f;

            var pg = new GameObject("SparkParticles");
            pg.transform.SetParent(go.transform, false);
            var ps = pg.AddComponent<ParticleSystem>();
            // AddComponent 时粒子系统会以默认 duration=5 自动播放；先停稳再改 duration，避免 Unity 报
            // “Setting the duration while system is still playing is not supported” 警告污染 F9 日志。
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.12f;
            main.startDelay = 0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.05f, 2.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.36f, 0.62f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.18f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 16;
            Color c = tint ?? new Color(1f, 0.82f, 0.42f, 0.95f);
            Color warm = new Color(1f, 0.94f, 0.76f, 0.95f);
            main.startColor = new ParticleSystem.MinMaxGradient(c, warm);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.025f;
            shape.radiusThickness = 0.4f;
            shape.arc = 360f;
            shape.rotation = Vector3.zero;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            var curve = new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.22f, 1f), new Keyframe(1f, 0.08f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.035f), new GradientAlphaKey(0.88f, 0.55f), new GradientAlphaKey(0f, 1f) });
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(fade);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.7f, 0.7f);

            var renderer = pg.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sharedMaterial = GetSparkMaterial();

            ui.particles.Add(ps);
            // 关键：本效果是纯代码运行时创建的子 ParticleSystem，UIParticle 需收集子级并生成其 UI 渲染网格，
            // 只加入列表/发射粒子会显示“alive=12”但屏幕上看不见。
            ui.RefreshParticles();
            ps.Play(false);
            ps.Emit(14);
            Object.Destroy(go, 1.1f);
        }

        static Material GetSparkMaterial()
        {
            if (sparkMaterial != null) return sparkMaterial;
            var baseMat = Resources.Load<Material>("UiSparkAdditive");
            if (baseMat != null)
            {
                sparkMaterial = new Material(baseMat);
                sparkMaterial.SetTexture("_MainTex", GetSparkTexture());
                sparkMaterial.SetColor("_Color", Color.white);
            }
            return sparkMaterial;
        }

        static Texture2D GetSparkTexture()
        {
            if (sparkTexture != null) return sparkTexture;
            const int n = 16;
            sparkTexture = new Texture2D(n, n, TextureFormat.RGBA32, false);
            sparkTexture.name = "UiSpark4Point";
            sparkTexture.wrapMode = TextureWrapMode.Clamp;
            sparkTexture.filterMode = FilterMode.Bilinear;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f;
                float v = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float core = Mathf.Clamp01(1f - r * 1.9f);
                float horiz = Mathf.Clamp01(1f - Mathf.Abs(v) * 10f - Mathf.Abs(u) * 1.05f);
                float vert = Mathf.Clamp01(1f - Mathf.Abs(u) * 10f - Mathf.Abs(v) * 1.05f);
                float a = Mathf.Clamp01(core * core * 1.15f + horiz * horiz * 0.85f + vert * vert * 0.85f);
                byte b = (byte)(Mathf.Clamp01(a) * 255f);
                px[y * n + x] = new Color32(b, b, b, b);
            }
            sparkTexture.SetPixels32(px);
            sparkTexture.Apply(false, false);
            return sparkTexture;
        }
    }
}
