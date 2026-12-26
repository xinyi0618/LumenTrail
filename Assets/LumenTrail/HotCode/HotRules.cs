// 热更程序集（HybridCLR 解释执行，不进入基础 AOT 代码）。
// 版本 B：只改一个真实规则——第一关“必须收集的光屑数”：内置 12 → 5。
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
