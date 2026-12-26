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

        // ---- 月相商城角色标记
        public bool premium = false;
        public bool firstRechargeGift = false;
        public int pricePoints = 0;
        public string heldPropName = "";
        public string signatureName = "";
        /// <summary>付费角色的常驻专属特性（不是速度/跳高数值加点，而是独立触发规则）。</summary>
        public string traitName = "";
        public string traitDesc = "";
        public string shopBlurb = "";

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
                if (jumpCount >= 3 && jumpMultiplier > 1.1f) parts.Append("· 高跳 ");

                if (speedMultiplier > 1.05f) parts.Append("· 快跑 ");
                else if (speedMultiplier < 0.95f) parts.Append("· 重步 ");

                if (dashCooldownMultiplier < 0.85f) parts.Append("· 冲刺快 ");
                if (airDashCount >= 2) parts.Append("· 空中冲刺x2 ");
                if (bonusHearts > 0) parts.Append("· +" + bonusHearts + " 生命");
                if (!string.IsNullOrEmpty(traitName))
                {
                    parts.Clear();
                    parts.Append("4心 · ").Append(traitName);
                }

                return parts.ToString().Trim();
            }
        }
    }

    /// <summary>角色目录：阿跃 + 三名可解锁伙伴，每人的能力对应不同关卡机制。</summary>
    public static class CharacterCatalog
    {
        public const string PrefKey = "LumenTrail.Character";

        static CharacterDef[] cached;

        public static void RefreshCache() { cached = null; }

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
                },

                // ======================= 月相商城角色（四位原创风格女性，独立非提灯道具） =======================
                // 6元首充赠礼：琳奈（内部 id xingrong 兼容旧购买/首充标记）。四心；衍射佩枪「溢彩荧辉」，
                // 专属「本色取样」：空中多段跳取黄、冲刺取青、滑铲取粉；三色齐发折光弹。首次招牌「本色协奏」一次齐三色并强化折光弹。
                new CharacterDef
                {
                    id = "xingrong",
                    displayName = "琳奈",
                    title = "折光溢彩",
                    description = "星炬学院预科生，驰骋街头的衍射佩枪少女。4心；空中多段跳取黄、冲刺取青、滑铲取粉，三色齐备射出折光弹并标记【折光】。三段跳、空中双冲刺。",
                    skin = new Color32(0xF9, 0xDF, 0xD3, 0xFF),
                    skinShade = new Color32(0xDD, 0xB2, 0xA8, 0xFF),
                    hair = new Color32(0xE5, 0xCA, 0xBB, 0xFF),
                    hairLight = new Color32(0xFF, 0xF3, 0xE8, 0xFF),
                    cloak = new Color32(0x57, 0xDC, 0xD7, 0xFF),
                    cloakShade = new Color32(0x24, 0x8E, 0x9F, 0xFF),
                    pants = new Color32(0x2B, 0x24, 0x33, 0xFF),
                    lampGlow = new Color32(0xB8, 0xFF, 0xF7, 0xFF),
                    accent = new Color32(0xFF, 0x8A, 0xC8, 0xFF),
                    speedMultiplier = 1.20f,
                    jumpMultiplier = 1.16f,
                    jumpCount = 3,
                    dashMultiplier = 1.32f,
                    dashCooldownMultiplier = 0.56f,
                    airDashCount = 2,
                    bonusHearts = 1,
                    premium = true, firstRechargeGift = true, pricePoints = 0,
                    heldPropName = "溢彩荧辉", signatureName = "折光溢彩",
                    traitName = "本色取样", traitDesc = "本色取样：三种动作各取一色——空中二/三段跳取「黄」、冲刺取「青」、滑铲取「粉」。三色齐备立刻向8格内最近普通敌人射出折光弹：造成1点并附加【折光】6秒（其后续每次受伤+1）。首次招牌「本色协奏」10秒：立刻集齐三色；期间每次集齐三色，折光弹同时命中最近至多3名普通敌人各1点并附加【折光】8秒（后续每次受伤+2）。",
                    shopBlurb = "4心 · 本色取样 · 首充 6 元档即送"
                },

                // 18.8元 / 188月相：心月狐（内部 id luxi 保持旧角色/SKU 兼容）。导电音感仪「玉阙玄华」。
                // 专属「万相分形」：常态归心狐影回身减冲刺冷却并追雷；首次招牌「照心」转为金雷双爆。
                new CharacterDef
                {
                    id = "luxi",
                    displayName = "心月狐",
                    title = "万相岁主",
                    description = "梦州文明的引导者、岁主心月狐。4心；冲刺原地留狐影：常态「归心」回身减冲刺冷却并追雷；「照心」转为金雷双爆。极速三段跳、极速冲刺、双空冲。",
                    skin = new Color32(0xFB, 0xEA, 0xE1, 0xFF),
                    skinShade = new Color32(0xE6, 0xC2, 0xAE, 0xFF),
                    hair = new Color32(0xF5, 0xDC, 0xA0, 0xFF),
                    hairLight = new Color32(0xFF, 0xF8, 0xD7, 0xFF),
                    cloak = new Color32(0xF7, 0xEF, 0xE3, 0xFF),
                    cloakShade = new Color32(0xB5, 0x3A, 0x4E, 0xFF),
                    pants = new Color32(0x2A, 0x1B, 0x25, 0xFF),
                    lampGlow = new Color32(0xFF, 0xE9, 0xA8, 0xFF),
                    accent = new Color32(0xE8, 0xBD, 0x68, 0xFF),
                    speedMultiplier = 1.32f,
                    jumpMultiplier = 1.18f,
                    jumpCount = 3,
                    dashMultiplier = 1.36f,
                    dashCooldownMultiplier = 0.46f,
                    airDashCount = 2,
                    bonusHearts = 1,
                    premium = true, pricePoints = 188,
                    heldPropName = "玉阙玄华", signatureName = "万相照心",
                    traitName = "万相分形", traitDesc = "万相分形·归心：冲刺起点留狐影；0.30秒后归位，追击5.5格内最近普通敌人1点，并让冲刺冷却缩短0.28秒（只减冷却，不加空中冲刺次数）。首次招牌「照心」10秒：立即重置冲刺冷却；期间狐影不再归位，而是0.40秒化分形金雷，命中5.2格内普通敌人各2点，0.7秒后对同一批仍存活目标各再追补2点（共2道）。",
                    shopBlurb = "4心 · 万相分形 · 188 月相"
                },

                // 18.8元 / 188月相：清宵（内部 id feiye 保持旧角色/SKU 兼容）。气动迅刀「云琅」。
                // 专属「护体剑光」：踩中敌人凝剑光挡伤；首次招牌「心剑归宗」加层、破光反击心剑。
                new CharacterDef
                {
                    id = "feiye",
                    displayName = "清宵",
                    title = "云隐剑仙",
                    description = "清冷疏离的玄方剑仙，琴剑双绝，执迅刀「云琅」护佑山河。4心；踩中敌人凝护体剑光，每层完全挡下一次伤害且不扣心。高跳三段跳、双空冲。",
                    skin = new Color32(0xFA, 0xED, 0xE7, 0xFF),
                    skinShade = new Color32(0xD9, 0xBD, 0xBE, 0xFF),
                    hair = new Color32(0x86, 0xAD, 0xE8, 0xFF),
                    hairLight = new Color32(0xCD, 0xEB, 0xFF, 0xFF),
                    cloak = new Color32(0xF3, 0xF9, 0xFF, 0xFF),
                    cloakShade = new Color32(0x4D, 0x70, 0xBA, 0xFF),
                    pants = new Color32(0x2B, 0x3F, 0x5C, 0xFF),
                    lampGlow = new Color32(0xB8, 0xFF, 0xF3, 0xFF),
                    accent = new Color32(0xC9, 0xEF, 0xFF, 0xFF),
                    speedMultiplier = 1.26f,
                    jumpMultiplier = 1.24f,
                    jumpCount = 3,
                    dashMultiplier = 1.34f,
                    dashCooldownMultiplier = 0.52f,
                    airDashCount = 2,
                    bonusHearts = 1,
                    premium = true, pricePoints = 188,
                    heldPropName = "云琅", signatureName = "天地弦心剑",
                    traitName = "护体剑光", traitDesc = "护体剑光：每次踩中敌人（含守塔首领）凝1道护体剑光，最多3层；每层完全挡下一次伤害且不扣心，不绕过必蹲/必滑/坠落等强制判定。首次招牌「心剑归宗」10秒：立即凝3层、上限升5层；期间每次踩中敌人添2层；剑光挡伤破碎时飞出心剑反击7格内最近普通敌人2点。",
                    shopBlurb = "4心 · 护体剑光 · 188 月相"
                },

                // 18.8元 / 188月相：霜绯。按用户声明已获授权及公开立绘参考重绘：银白高马尾、红白渐变大刀、绯色长裙。
                new CharacterDef
                {
                    id = "shuangfei",
                    displayName = "霜绯",
                    title = "雪巫剑姬",
                    description = "银白高马尾、眼角泪痣的绯裙雪巫剑姬。4心；空中落地唤霜蝶，自动拾取附近光屑/灯芯。三跳高跳、双空冲，手持绯白渐变霜月太刀。",
                    skin = new Color32(0xFA, 0xE3, 0xDC, 0xFF),
                    skinShade = new Color32(0xDD, 0xB8, 0xB4, 0xFF),
                    hair = new Color32(0xDD, 0xE9, 0xF7, 0xFF),
                    hairLight = new Color32(0xFF, 0xFF, 0xFF, 0xFF),
                    cloak = new Color32(0xFA, 0xF8, 0xF2, 0xFF),
                    cloakShade = new Color32(0xB4, 0xC7, 0xDD, 0xFF),
                    pants = new Color32(0xA8, 0x24, 0x47, 0xFF),
                    lampGlow = new Color32(0xBE, 0xE9, 0xFF, 0xFF),
                    accent = new Color32(0xFF, 0xD2, 0x72, 0xFF),
                    speedMultiplier = 1.28f,
                    jumpMultiplier = 1.22f,
                    jumpCount = 3,
                    dashMultiplier = 1.35f,
                    dashCooldownMultiplier = 0.50f,
                    airDashCount = 2,
                    bonusHearts = 1,
                    premium = true, pricePoints = 188,
                    heldPropName = "霜月太刀", signatureName = "霜华祓舞",
                    traitName = "踏雪寻珍", traitDesc = "踏雪寻珍：从空中落地唤霜蝶，自动拾取6.5格内最近一枚光屑或灯芯（2.4秒间隔，不伤害敌人）；首次招牌「霜华蝶引」10秒内落地一次唤3只霜蝶（12格），另有蝶群每1.4秒自行寻1件。",
                    shopBlurb = "4心 · 踏雪寻珍 · 188 月相"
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
            var all = All();
            if (index < 0 || index >= all.Length) return false;
            var c = all[index];
            if (c.premium) return ShopAccount.OwnsCharacter(c.id);
            // index 1 需要 Grade(0) > 0（通关第一关）
            if (index > 3) return false;
            return LevelCatalog.Grade(index - 1) > 0;
        }

        /// <summary>某角色在第几关解锁（用于 UI 提示）。</summary>
        public static string UnlockHint(int index)
        {
            if (index <= 0) return "初始可用";
            var all = All();
            if (index >= 0 && index < all.Length && all[index].premium)
            {
                var c = all[index];
                if (c.firstRechargeGift) return "首次充值 6 元档赠送";
            return "月相商城 · " + c.pricePoints + " 月相";
            }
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
