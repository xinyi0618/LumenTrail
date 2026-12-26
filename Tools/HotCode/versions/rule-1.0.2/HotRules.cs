// 规则代码热更 1.0.2 的源代码快照（编译为 5,120字节 DLL；sha256 dc241a79…）。
namespace LumenTrail.HotCode
{
    public static class HotRules
    {
        public static string GetCodeVersion() { return "rule-1.0.2"; }
        public static string GetRuleTitle() { return "光屑目标 12 → 5"; }
        public static string GetRuleSummary() { return "第一关通关所需光屑从 12 降为 5；HUD 分母、提示与通关判定一起变化，其余关卡沿用原规则。"; }
        public static int RequiredDust(int levelIndex, int builtinGoal)
        {
            if (levelIndex == 0 && builtinGoal > 5) return 5;
            return builtinGoal;
        }
    }
}
