using UnityEngine;

namespace LumenTrail
{
    /// <summary>可选角色定义：配色 + 能力。</summary>
    [System.Serializable]
    public class CharacterDef
    {
        public string id;
        public string displayName;
        public string title;
        public string description;

        // 外观
        public Color32 skin;
        public Color32 skinShade;
        public Color32 hair;
        public Color32 hairLight;
        public Color32 cloak;
        public Color32 cloakShade;
        public Color32 pants;
        public Color32 lampGlow;
        public Color32 accent;

        // ---- 能力（每项都对应一个关卡机制）
        public float speedMultiplier = 1f;
        public float jumpMultiplier = 1f;
        public float dashMultiplier = 1f;
        public int bonusHearts = 0;

        /// <summary>总跳跃次数（2 = 二段跳，3 = 三段跳）</summary>
        public int jumpCount = 2;

        /// <summary>冲刺冷却倍率（越小越快）</summary>
        public float dashCooldownMultiplier = 1f;

        /// <summary>是否可在空中冲刺两次</summary>
        public int airDashCount = 1;

        public string SpritePrefix { get { return "hero_" + id + "_"; } }

        /// <summary>
        /// 角色卡底色与局内提灯光色：阿跃使用蓝色外衣主色，其余角色沿用各自原有灯色（阿萤保持暖黄）。
        /// 只影响光与界面的配色，不改任何能力或手感数值。
        /// </summary>
        public Color32 lampLight { get { return id == "ayue" ? cloak : lampGlow; } }

        public string AbilityText
        {
            get
            {
                var parts = new System.Text.StringBuilder();

                if (jumpCount >= 3) parts.Append("三段跳 ");
                else if (jumpCount <= 1) parts.Append("单跳 ");
                else if (jumpMultiplier > 1.1f) parts.Append("高跳 ");
                else parts.Append("二段跳 ");

                if (speedMultiplier > 1.05f) parts.Append("· 快跑 ");
                else if (speedMultiplier < 0.95f) parts.Append("· 重步 ");

                if (dashCooldownMultiplier < 0.85f) parts.Append("· 冲刺快 ");
                if (airDashCount >= 2) parts.Append("· 空中冲刺x2 ");
                if (bonusHearts > 0) parts.Append("· +" + bonusHearts + " 生命");

                return parts.ToString().Trim();
            }
        }
    }

    /// <summary>角色目录：阿跃 + 三名可解锁伙伴，每人的能力对应不同关卡机制。</summary>
    public static class CharacterCatalog
    {
        public const string PrefKey = "LumenTrail.Character";

        static CharacterDef[] cached;

        public static CharacterDef[] All()
        {
            if (cached != null) return cached;

            // 优先读取 ScriptableObject 数据库（可在 Inspector 里调参）
            var db = Resources.Load<CharacterDatabase>("Config/CharacterDatabase");
            if (db != null && db.characters != null && db.characters.Length > 0)
            {
                cached = db.characters;
                return cached;
            }

            cached = Defaults();
            return cached;
        }

        /// <summary>代码内置的默认角色（ScriptableObject 缺失时的回退，也用于首次生成资产）。</summary>
        public static CharacterDef[] Defaults()
        {
            return new[]
            {
                // 主角：阿跃 —— 均衡，标准二段跳
                new CharacterDef
                {
                    id = "ayue",
                    displayName = "阿跃",
                    title = "提灯少年",
                    description = "均衡的身手，标准的二段跳，适合任何地形。",
                    skin = new Color32(0xF7, 0xD2, 0xA8, 0xFF),
                    skinShade = new Color32(0xD8, 0xAB, 0x7E, 0xFF),
                    hair = new Color32(0x3A, 0x24, 0x18, 0xFF),
                    hairLight = new Color32(0x5E, 0x3E, 0x28, 0xFF),
                    cloak = new Color32(0x3C, 0x7E, 0xD0, 0xFF),
                    cloakShade = new Color32(0x27, 0x58, 0x9A, 0xFF),
                    pants = new Color32(0x33, 0x3A, 0x58, 0xFF),
                    lampGlow = new Color32(0xFF, 0xD8, 0x6A, 0xFF),
                    accent = new Color32(0xFF, 0xF0, 0xC0, 0xFF),
                    jumpCount = 2
                },

                // 第二关解锁：阿闪 —— 疾风斥候，速度 + 空中双冲刺
                new CharacterDef
                {
                    id = "ashan",
                    displayName = "阿闪",
                    title = "疾风斥候",
                    description = "跑得最快，还能在空中连续冲刺两次，擅长度过宽裂缝。",
                    skin = new Color32(0xF2, 0xC8, 0x98, 0xFF),
                    skinShade = new Color32(0xCE, 0x9E, 0x70, 0xFF),
                    hair = new Color32(0x1E, 0x16, 0x20, 0xFF),
                    hairLight = new Color32(0x3A, 0x2E, 0x40, 0xFF),
                    cloak = new Color32(0xE0, 0x46, 0x46, 0xFF),
                    cloakShade = new Color32(0xA6, 0x26, 0x26, 0xFF),
                    pants = new Color32(0x2A, 0x22, 0x30, 0xFF),
                    lampGlow = new Color32(0xFF, 0x7A, 0x4A, 0xFF),
                    accent = new Color32(0xFF, 0xE0, 0x8A, 0xFF),
                    speedMultiplier = 1.18f,
                    jumpMultiplier = 0.98f,
                    jumpCount = 2,
                    dashMultiplier = 1.30f,
                    dashCooldownMultiplier = 0.6f,
                    airDashCount = 2,
                    bonusHearts = -1
                },

                // 第三关解锁：阿翔 —— 云端舞者，三段跳
                new CharacterDef
                {
                    id = "axiang",
                    displayName = "阿翔",
                    title = "云端舞者",
                    description = "能连跳三次，跳跃高度也更高，擅长度过垂直高墙。",
                    skin = new Color32(0xF5, 0xD4, 0xB2, 0xFF),
                    skinShade = new Color32(0xD2, 0xAA, 0x84, 0xFF),
                    hair = new Color32(0xC8, 0xD2, 0xE0, 0xFF),
                    hairLight = new Color32(0xE8, 0xF0, 0xFA, 0xFF),
                    cloak = new Color32(0x46, 0xB0, 0x7A, 0xFF),
                    cloakShade = new Color32(0x2A, 0x7C, 0x50, 0xFF),
                    pants = new Color32(0x2C, 0x3A, 0x34, 0xFF),
                    lampGlow = new Color32(0x9A, 0xF0, 0xC0, 0xFF),
                    accent = new Color32(0xC0, 0xFF, 0xE0, 0xFF),
                    speedMultiplier = 0.96f,
                    jumpMultiplier = 1.14f,
                    jumpCount = 3,
                    dashMultiplier = 0.96f
                },

                // 第四关解锁：阿萤 —— 守灯人，厚血
                new CharacterDef
                {
                    id = "aying",
                    displayName = "阿萤",
                    title = "守灯人",
                    description = "生命最厚，能硬扛多次伤害穿越熔岩区。",
                    skin = new Color32(0xF2, 0xC8, 0xA0, 0xFF),
                    skinShade = new Color32(0xD0, 0xA2, 0x78, 0xFF),
                    hair = new Color32(0x8A, 0x6A, 0x2A, 0xFF),
                    hairLight = new Color32(0xC8, 0xA0, 0x48, 0xFF),
                    cloak = new Color32(0xE0, 0xB4, 0x3A, 0xFF),
                    cloakShade = new Color32(0xA8, 0x82, 0x1E, 0xFF),
                    pants = new Color32(0x4A, 0x42, 0x30, 0xFF),
                    lampGlow = new Color32(0xFF, 0xF8, 0xC0, 0xFF),
                    accent = new Color32(0xFF, 0xFF, 0xE8, 0xFF),
                    speedMultiplier = 0.94f,
                    jumpMultiplier = 0.98f,
                    jumpCount = 2,
                    dashMultiplier = 0.94f,
                    bonusHearts = 3
                }
            };
        }

        public static int CurrentIndex
        {
            get { return Mathf.Clamp(Account.GetInt("Char", 0), 0, All().Length - 1); }
            set { Account.SetInt("Char", Mathf.Clamp(value, 0, All().Length - 1)); }
        }

        public static CharacterDef Current { get { return All()[CurrentIndex]; } }

        /// <summary>玩家 2 的选择（双人模式）。</summary>
        public static int Player2Index
        {
            get { return Mathf.Clamp(Account.GetInt("CharP2", 1), 0, All().Length - 1); }
            set { Account.SetInt("CharP2", Mathf.Clamp(value, 0, All().Length - 1)); }
        }

        public static CharacterDef Player2 { get { return All()[Player2Index]; } }

        /// <summary>
        /// 某角色是否解锁。规则：通关第 N 关解锁第 N+1 个角色。
        /// 阿跃(0) 永远可用；阿闪(1) 需通关第一关；阿翔(2) 需通关第二关；阿萤(3) 需通关第三关。
        /// </summary>
        public static bool IsUnlocked(int index)
        {
            if (index <= 0) return true;
            // index 1 需要 Grade(0) > 0（通关第一关）
            return LevelCatalog.Grade(index - 1) > 0;
        }

        /// <summary>某角色在第几关解锁（用于 UI 提示）。</summary>
        public static string UnlockHint(int index)
        {
            if (index <= 0) return "初始可用";
            return "通关第 " + index + " 关解锁";
        }

        /// <summary>当前选中的角色如果未解锁，自动回退到阿跃。</summary>
        public static CharacterDef SafeCurrent
        {
            get
            {
                var idx = CurrentIndex;
                if (!IsUnlocked(idx))
                {
                    CurrentIndex = 0;
                    idx = 0;
                }
                return All()[idx];
            }
        }

        public static CharacterDef Get(string id)
        {
            foreach (var c in All())
            {
                if (c.id == id) return c;
            }
            return All()[0];
        }
    }
}
