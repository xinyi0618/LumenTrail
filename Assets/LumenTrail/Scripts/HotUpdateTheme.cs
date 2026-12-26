using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LumenTrail
{
    /// <summary>
    /// 热更版本的主界面整体换肤：调色板先于 BuildAll 应用，构建后替换全屏主题背景并重着色顶栏入口/副标题。
    /// 不改任何页面结构、按钮事件或玩法；没有热更时恢复原版并完全跳过。
    /// </summary>
    public static class HotUpdateTheme
    {
        public static void ApplyMenuPalette()
        {
            UiKit.ApplyHotPalette();
        }

        public static void ApplyMenuVisuals(RectTransform root)
        {
            if (root == null || !HotUpdateRuntime.HasOverrides) return;
            var backdropSprite = Art.Get("hot_menu_backdrop");
            if (backdropSprite != null)
            {
                // 原版背景/星月/云/光柱收进主题背景之下；保留所有控件与交互原样。
                string[] hide = { "Background", "BgGradient", "BgGlow", "DecoLayer", "TitleGlow" };
                for (int i = 0; i < hide.Length; i++) { var t = root.Find(hide[i]); if (t != null) t.gameObject.SetActive(false); }
                for (int i = 0; i < 6; i++) { var t = root.Find("Cloud" + i); if (t != null) t.gameObject.SetActive(false); }
                var bg = root.Find("HotThemeBackdrop");
                if (bg == null)
                {
                    var rt = UiKit.Rect(root, "HotThemeBackdrop");
                    UiKit.Stretch(rt);
                    var im = rt.gameObject.AddComponent<Image>();
                    im.sprite = backdropSprite;
                    im.color = Color.white;
                    im.raycastTarget = false;
                    im.preserveAspect = false;
                    rt.SetAsFirstSibling();
                }
                else bg.GetComponent<Image>().sprite = backdropSprite;
            }
            var tabBgRt = root.Find("TabBarBg");
            if (tabBgRt != null) { var im = tabBgRt.GetComponent<Image>(); if (im != null) { var c = UiKit.Panel; c.a = 0.82f; im.color = c; } }
            var shopRt = root.Find("ShopEntry");
            if (shopRt != null)
            {
                var im = shopRt.GetComponent<Image>(); if (im != null) { var c = UiKit.PanelHi; c.a = 0.97f; im.color = c; }
                var edge = shopRt.Find("Edge"); if (edge != null) { var ei = edge.GetComponent<Image>(); if (ei != null) { var c = UiKit.Gold; c.a = 0.76f; ei.color = c; } }
                var label = shopRt.Find("ShopLabel"); if (label != null) { var tx = label.GetComponent<Text>(); if (tx != null) tx.color = UiKit.GoldSoft; }
            }
            var hotRt = root.Find("HotUpdateEntry");
            if (hotRt != null)
            {
                var im = hotRt.GetComponent<Image>(); if (im != null) { var c = UiKit.PanelHi; c.a = 0.97f; im.color = c; }
                var label = hotRt.Find("Label"); if (label != null) { var tx = label.GetComponent<Text>(); if (tx != null) tx.color = UiKit.GoldSoft; }
            }
            var subRt = root.Find("Subtitle");
            if (subRt != null)
            {
                var st = subRt.GetComponentInChildren<Text>();
                if (st != null)
                {
                    string sub = HotUpdateRuntime.GetString("menu_subtitle");
                    if (!string.IsNullOrEmpty(sub)) st.text = sub;
                    st.color = UiKit.GoldSoft;
                }
            }
        }
    }

    /// <summary>
    /// 局内主题氛围装饰：雪花 / 跨年彩色纸屑萤带 / 新春梅花瓣，跟随镜头铺在场景天空层（sortingOrder -8），
    /// 仅是纯视觉 Spawn，不碰撞、不抢占操作、不写存档。仅当当前热更层提供 hot_ambient_0..2 才启用。
    /// 双人联机双方装同一版本时各自本地同时显示；无网络同步成本。
    /// </summary>
    public class HotUpdateAmbientFx : MonoBehaviour
    {
        struct Piece { public Transform t; public SpriteRenderer sr; public float x, y, vx, vy, phase, sway, amp, rot, spin, scale; }
        Camera cam; Piece[] pieces; float halfW, halfH, margin = 0.5f; string mode;

        IEnumerator Start()
        {
            mode = HotUpdateRuntime.GetString("ambient_mode") ?? "petals";
            Sprite[] sp = new Sprite[3];
            for (int i = 0; i < 3; i++) sp[i] = Art.Get("hot_ambient_" + i);
            if (sp[0] == null) { Destroy(gameObject); yield break; }
            while (cam == null) { cam = Camera.main; if (cam == null) yield return null; }
            halfH = cam.orthographicSize; halfW = halfH * cam.aspect;
            int count = mode == "confetti" ? 22 : 18;
            pieces = new Piece[count];
            var rnd = new System.Random(mode == "snow" ? 1205 : (mode == "confetti" ? 1631 : 1707));
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Ambient_" + i);
                go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp[i % 3]; sr.sortingOrder = -8; sr.color = new Color(1f, 1f, 1f, 0.88f);
                var p = new Piece(); p.t = go.transform; p.sr = sr;
                p.x = Rnd(rnd, -halfW - margin, halfW + margin); p.y = Rnd(rnd, -halfH - margin, halfH + margin); p.scale = Rnd(rnd, .62f, 1.38f);
                if (mode == "confetti") { p.vy = -Rnd(rnd, .38f, .92f); p.vx = Rnd(rnd, -.30f, .30f); p.amp = Rnd(rnd, .10f, .32f); p.spin = Rnd(rnd, -170f, 170f); p.scale *= .8f; }
                else if (mode == "snow") { p.vy = -Rnd(rnd, .26f, .62f); p.vx = Rnd(rnd, -.08f, .08f); p.amp = Rnd(rnd, .26f, .58f); p.spin = Rnd(rnd, -22f, 22f); }
                else { p.vy = -Rnd(rnd, .20f, .52f); p.vx = Rnd(rnd, .08f, .28f); p.amp = Rnd(rnd, .32f, .72f); p.spin = Rnd(rnd, -40f, 40f); p.scale *= 1.08f; }
                p.phase = Rnd(rnd, 0f, Mathf.PI * 2f); p.sway = Rnd(rnd, 1.1f, 2.3f); p.rot = Rnd(rnd, 0f, 360f);
                go.transform.localScale = Vector3.one * p.scale; pieces[i] = p;
            }
        }

        static float Rnd(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }

        void LateUpdate()
        {
            if (cam == null || pieces == null) return;
            // 每帧跟随镜头中心；保持世界坐标 z=0，位于背景与角色之间。
            transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);
            float dt = Mathf.Min(Time.deltaTime, 0.05f); float t = Time.time;
            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                p.y += p.vy * dt; p.x += (p.vx + Mathf.Sin(t * p.sway + p.phase) * p.amp) * dt; p.rot += p.spin * dt;
                float minX = -halfW - margin, maxX = halfW + margin, minY = -halfH - margin, maxY = halfH + margin;
                if (mode == "confetti") { if (p.y < minY) { p.y = maxY; p.x = UnityEngine.Random.Range(minX, maxX); } }
                else if (p.y < minY) p.y = maxY;
                if (p.x > maxX) p.x = minX; else if (p.x < minX) p.x = maxX;
                p.t.localPosition = new Vector3(p.x, p.y, 0f);
                p.t.localRotation = Quaternion.Euler(0f, 0f, p.rot);
                // 上下边缘软淡出，避免硬切突兀
                float edge = Mathf.Clamp01((maxY - Mathf.Abs(p.y) + 0.4f) / 0.9f);
                p.sr.color = new Color(1f, 1f, 1f, 0.88f * edge);
                pieces[i] = p;
            }
        }
    }

    public static class HotUpdateAmbientBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= OnScene;
            SceneManager.sceneLoaded += OnScene;
            TryAttach(SceneManager.GetActiveScene());
        }
        static void OnScene(Scene s, LoadSceneMode m) { TryAttach(s); }
        static void TryAttach(Scene s)
        {
            string n = s.name ?? "";
            if (n.IndexOf("Level", System.StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Endless", System.StringComparison.OrdinalIgnoreCase) < 0) return;
            if (!HotUpdateRuntime.IsLoaded) HotUpdateRuntime.Initialize();
            if (!HotUpdateRuntime.HasOverrides || HotUpdateRuntime.GetSprite("hot_ambient_0") == null) return;
            if (Object.FindObjectOfType<HotUpdateAmbientFx>() != null) return;
            var go = new GameObject("HotThemeAmbient");
            go.AddComponent<HotUpdateAmbientFx>();
            Debug.Log("[HotUpdate] 局内主题氛围装饰 " + HotUpdateRuntime.ActiveVersion + " mode=" + HotUpdateRuntime.GetString("ambient_mode"));
        }
    }
}
