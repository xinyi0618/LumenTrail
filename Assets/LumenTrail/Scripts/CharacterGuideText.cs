using System.Text;

namespace LumenTrail
{
    /// <summary>局内角色能力提示的纯文本数据：所有数值直接取 CharacterDef / HeroController 的现有真值，不硬改角色。</summary>
    public static class CharacterGuideText
    {
        public static string SignatureAction(string id)
        {
            switch (id)
            {
                case "ashan": return "追风旋身";
                case "axiang": return "云端礼步";
                case "aying": return "萤火守夜";
                case "xingrong": return "折光溢彩";
                case "luxi": return "万相照心";
                case "feiye": return "天地弦心剑";
                case "shuangfei": return "霜华祓舞";
                default: return "提灯问好";
            }
        }

        public static string SignatureBuffName(string id)
        {
            switch (id)
            {
                case "ashan": return "追风残像";
                case "axiang": return "云端栈道";
                case "aying": return "灯灵代偿";
                case "xingrong": return "本色协奏";
                case "luxi": return "照心";
                case "feiye": return "心剑归宗";
                case "shuangfei": return "霜华蝶引";
                default: return "灯灵引路";
            }
        }

        public static int SignatureBuffSeconds(string id)
        {
            switch (id) { case "axiang": return 12; case "shuangfei": return 10; case "ashan": case "aying": case "xingrong": case "luxi": case "feiye": return 10; default: return 12; }
        }

        public static string SignatureBuffDesc(string id)
        {
            switch (id)
            {
                case "ashan": return "10秒 每次冲刺在起点留下残像，0.25秒后爆风伤害附近敌人（不伤首领）。";
                case "axiang": return "12秒 每次空中二段/三段跳，在起跳点留下一块可站立3秒的云台。";
                case "aying": return "10秒 灯灵替你挡下一次致命伤：保留1心并释放净焰，击败附近普通敌人。";
                case "xingrong": return "10秒 立刻集齐黄/青/粉三色；期间每次集齐三色，折光弹同时命中最近至多3名普通敌人各1点并附加【折光】8秒（后续每次受伤+2）。";
                case "luxi": return "10秒 由「归心」转入「照心」：冲刺狐影不再归位减冷却，而是0.40秒化分形金雷，命中5.2格内普通敌人各2点，0.7秒后再追击同一批目标各2点（共2道）；入照心立即重置冲刺冷却。";
                case "feiye": return "10秒 立即凝3道护体剑光，上限升5层；期间每次踩中敌人添2层；护体剑光挡伤破碎时飞剑反击7格内最近普通敌人2点。";
                case "shuangfei": return "10秒 落地唤3只霜蝶寻宝（12格）；蝶群每1.4秒自行再寻1件光屑/灯芯。";
                default: return "12秒 提灯光灵环绕：每1.1秒自动灼击附近一只普通敌人（不攻击首领）。";
            }
        }

        public static string SignatureActionDesc(string id)
        {
            switch (id)
            {
                case "ashan": return "原地旋身，吹起追风刃击退近身敌人并获得速度感。";
                case "axiang": return "踏云起舞，借风跃过更高的地形与台阶。";
                case "aying": return "巡夜灯灵环身，守护灯火与同行者。";
                case "xingrong": return "滑铲取粉、冲刺取青、腾空取黄，最后三色平射穿过棱镜（全是直线与喷漆）。";
                case "luxi": return "自己几乎不动：身后狐尾扇开，狐影跃出，分形金雷自天而降，最后满月照心。";
                case "feiye": return "站姿不动：横向琴弦起，三层护体剑光竖起，心剑一线飞出，最后归鞘弦断。";
                case "shuangfei": return "凌空、踏雪落地绽开地霜，三只霜蝶呈V字飞出寻珍，最后收刃栖蝶。";
                default: return "举起提灯向同伴问好，灯火会回应你的招呼。";
            }
        }

        public static string TraitOnly(CharacterDef d)
        {
            if (d == null) return "";
            var s = d.traitDesc ?? "";
            var i = s.IndexOf("首次招牌");
            if (i > 0) s = s.Substring(0, i).TrimEnd('；', ';', ' ', '　') + "。";
            return s;
        }

        public static string BaseStats(CharacterDef d)
        {
            if (d == null) return "";
            int hearts = System.Math.Max(1, 3 + d.bonusHearts);
            string jumps = d.jumpCount >= 3 ? "三段跳" : d.jumpCount <= 1 ? "单跳" : "二段跳";
            var sb = new StringBuilder();
            sb.Append("生命上限 ").Append(hearts).Append(" 心　·　").Append(jumps).Append("（跳跃高度 ×").Append(d.jumpMultiplier.ToString("0.00")).Append("）");
            sb.Append("\n跑速 ×").Append(d.speedMultiplier.ToString("0.00")).Append("　·　冲刺速度 ×").Append(d.dashMultiplier.ToString("0.00")).Append("　·　冲刺冷却 ×").Append(d.dashCooldownMultiplier.ToString("0.00")).Append("　·　空中冲刺 ").Append(d.airDashCount).Append(" 次");
            if (!string.IsNullOrEmpty(d.heldPropName)) sb.Append("　·　手持「").Append(d.heldPropName).Append("」");
            return sb.ToString();
        }

        public static string CardSummary(CharacterDef d)
        {
            if (d == null) return "";
            string s = d.AbilityText;
            if (!string.IsNullOrEmpty(d.traitName)) s = (3 + d.bonusHearts) + "心 · " + d.traitName;
            return "能力：" + s + " · 悬停看详情";
        }

        public static string LiveBuffStatus(HeroController hero)
        {
            if (hero == null) return "";
            if (!hero.SignatureBuffUsed) return "本局状态：招牌 Buff 尚未使用（按 E 做招牌动作，每局首次发动即生效）";
            if (hero.HasSignatureBuff) return "本局状态：招牌 Buff 生效中 · 剩余 " + hero.SignatureBuffRemaining.ToString("0.0") + " 秒";
            return "本局状态：本局首次招牌 Buff 已结束（每局只触发一次，回检查点不重置）";
        }
    }
}
