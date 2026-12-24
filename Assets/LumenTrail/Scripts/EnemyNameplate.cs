using UnityEngine;

namespace LumenTrail
{
    /// <summary>
    /// 普通敌人（苔甲虫/灯蛾）的靠近显名牌：显示名字、当前/最大血量和血条。
    /// 平时隐藏，玩家进入 showRadius 才淡入；离开 hideRadius 淡出，避免全屏都是标签。
    /// 血量直接读取敌人的 public CurrentHealth/MaxHealth，受击/回池复活都会实时反映。
    /// </summary>
    public class EnemyNameplate : MonoBehaviour
    {
        public float showRadius = 4.4f;
        public float hideRadius = 5.0f;

        static Sprite whiteSprite;
        static Font meshFont;
        static readonly Color PanelColor = new Color(0.025f, 0.04f, 0.07f, 0.78f);
        static readonly Color BarBackColor = new Color(0.06f, 0.08f, 0.12f, 0.96f);

        BeetleEnemy beetle;
        MothEnemy moth;
        GameObject visualRoot;
        SpriteRenderer panel;
        SpriteRenderer barBack;
        SpriteRenderer barFill;
        TextMesh nameText;
        TextMesh nameShadow;
        float top;
        float alpha;
        bool near;
        int lastHp = -1;
        int lastMax = -1;
        string enemyName = "怪物";

        public bool IsShown { get { return alpha > 0.01f; } }
        public string EnemyName { get { return enemyName; } }
        public int ShownHealth { get { return lastHp; } }
        public int ShownMaxHealth { get { return lastMax; } }

        static Sprite White
        {
            get
            {
                if (whiteSprite != null) return whiteSprite;
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.name = "EnemyNameplate_Pixel";
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Point;
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
                whiteSprite.name = "EnemyNameplate_PixelSprite";
                whiteSprite.hideFlags = HideFlags.HideAndDontSave;
                return whiteSprite;
            }
        }

        static Font MeshFont
        {
            get
            {
                if (meshFont != null) return meshFont;
                try { meshFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
                if (meshFont == null) { try { meshFont = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
                if (meshFont == null) meshFont = UiKit.Font;
                return meshFont;
            }
        }

        void Awake()
        {
            beetle = GetComponent<BeetleEnemy>();
            moth = GetComponent<MothEnemy>();
            if (beetle != null) enemyName = "苔甲虫";
            else if (moth != null) enemyName = "灯蛾";

            var hostRenderer = GetComponent<SpriteRenderer>();
            top = hostRenderer != null && hostRenderer.sprite != null ? hostRenderer.sprite.bounds.max.y : 0.45f;
            Build();
            ApplyAlpha(0f);
        }

        void Build()
        {
            visualRoot = new GameObject("WorldNameplate");
            visualRoot.transform.SetParent(transform, false);

            panel = MakeQuad("Backplate", new Vector3(0f, top + 0.37f, 0f), new Vector2(1.68f, 0.54f), PanelColor, 26);
            barBack = MakeQuad("HpBarBack", new Vector3(0f, top + 0.235f, 0f), new Vector2(1.46f, 0.105f), BarBackColor, 27);
            barFill = MakeQuad("HpBarFill", new Vector3(0f, top + 0.235f, 0f), new Vector2(1.42f, 0.065f), new Color(0.42f, 0.95f, 0.56f, 1f), 28);

            nameShadow = MakeText("NameShadow", new Vector3(0.012f, top + 0.475f, 0f), Color.black, 30);
            nameText = MakeText("NameText", new Vector3(0f, top + 0.49f, 0f), Color.white, 31);
        }

        SpriteRenderer MakeQuad(string name, Vector3 localPos, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(visualRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = White;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        TextMesh MakeText(string name, Vector3 localPos, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(visualRoot.transform, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = MeshFont;
            tm.fontSize = 44;
            tm.characterSize = 0.038f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.fontStyle = FontStyle.Bold;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (tm.font != null) mr.sharedMaterial = tm.font.material;
                mr.sortingOrder = order;
            }
            return tm;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.hero == null || gm.IsGameOver || gm.IsLevelComplete)
            {
                near = false;
            }
            else
            {
                var d = Vector2.Distance((Vector2)gm.hero.transform.position, (Vector2)transform.position);
                if (near) { if (d > hideRadius) near = false; }
                else if (d <= showRadius) near = true;
            }

            var target = near ? 1f : 0f;
            if (!Mathf.Approximately(alpha, target))
                alpha = Mathf.MoveTowards(alpha, target, Time.unscaledDeltaTime * 10f);
            if (alpha <= 0.001f)
            {
                if (visualRoot != null && visualRoot.activeSelf) visualRoot.SetActive(false);
                return;
            }
            if (visualRoot != null && !visualRoot.activeSelf) visualRoot.SetActive(true);

            var hp = 0; var max = 1;
            if (beetle != null) { hp = beetle.CurrentHealth; max = beetle.MaxHealth; }
            else if (moth != null) { hp = moth.CurrentHealth; max = moth.MaxHealth; }
            max = Mathf.Max(1, max);
            hp = Mathf.Clamp(hp, 0, max);
            if (hp != lastHp || max != lastMax)
            {
                lastHp = hp; lastMax = max;
                var text = enemyName + "  " + hp + "/" + max;
                if (nameText != null) nameText.text = text;
                if (nameShadow != null) nameShadow.text = text;
                var ratio = (float)hp / max;
                var w = Mathf.Max(0.001f, 1.42f * ratio);
                barFill.transform.localScale = new Vector3(w, 0.065f, 1f);
                // 血条从左端往右缩，不从中心两边缩。
                barFill.transform.localPosition = new Vector3(-0.71f + w * 0.5f, top + 0.235f, 0f);
                var c = ratio >= 0.99f ? new Color(0.42f, 0.95f, 0.56f, 1f)
                    : ratio >= 0.5f ? new Color(1f, 0.78f, 0.3f, 1f)
                    : new Color(1f, 0.4f, 0.34f, 1f);
                barFill.color = new Color(c.r, c.g, c.b, 1f);
            }
            ApplyAlpha(alpha);
        }

        void ApplyAlpha(float a)
        {
            if (visualRoot == null) return;
            if (panel != null) panel.color = WithAlpha(PanelColor, a);
            if (barBack != null) barBack.color = WithAlpha(BarBackColor, a);
            if (barFill != null)
            {
                var c = barFill.color;
                barFill.color = new Color(c.r, c.g, c.b, a);
            }
            if (nameText != null) nameText.color = new Color(0.98f, 0.99f, 1f, a);
            if (nameShadow != null) nameShadow.color = new Color(0f, 0f, 0f, a * 0.9f);
        }

        static Color WithAlpha(Color c, float a) { return new Color(c.r, c.g, c.b, c.a * a); }
    }
}
