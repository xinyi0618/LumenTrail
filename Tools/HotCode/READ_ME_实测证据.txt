《跃光小径》HybridCLR 代码热更 · 同一个 IL2CPP exe 实测证据
============================================================

一、同一可执行文件从未重新编译/重装
最终基础客户端：Windows 64-bit IL2CPP（GameAssembly.dll + LumenTrail.exe），HybridCLR 9.2.1；构建含 AOT 桥与 HybridCLR Runtime，不包含 LumenTrail.HotCode.dll。
LumenTrail.exe SHA-256: 5b7d85f7d69a1be92841e7a6b630827c079f3bf6c3cfd06e75149cb09e043d7a
GameAssembly.dll SHA-256: b6893bda5d066d54944e23c7e99909488884840fac1685e7a1a393a0c62faa39
测试前后 exe SHA-256 完全一致：5b7d85f7d69a1be92841e7a6b630827c079f3bf6c3cfd06e75149cb09e043d7a。
构建的 LumenTrail_Data 下没有 LumenTrail.HotCode.dll/热更 DLL 文件；热更 DLL 仅存在于更新服务的独立代码包中。

二、证明的是真实代码热更，不是只改文本
规则代码：LumenTrail.HotCode.HotRules.RequiredDust(int levelIndex, int builtinGoal)（独立热更程序集，由 HybridCLR 解释执行）。
AOT 侧 GameManager.RequiredDust 调用桥 HotCodeRuntime.RequiredDust(levelIndex, DustTotal)，HUD 分子/分母、MissingHint 与 AllCollected 通关判定都用同一个 RequiredDust；不是只改 HUD 文字。
无代码包：AOT 内置直接返回 builtinGoal，第一关 12。
A 热更包 rule-1.0.1：热更 DLL 返回第一关 8（其它关卡保持不变）。
B 热更包 rule-1.0.2：热更 DLL 返回第一关 5（其它关卡保持不变），DLL 与 A 字节不同。

三、最终 IL2CPP 成品实测（相同 exe 用不同 inbox 代码包启动；Player.log 原文摘录）
测试命令环境：LT_HOT_CACHE_DIR 指向隔离缓存；代码包由更新服务 HTTP /code/catalog.json + /code/rule-*.hotcode.json 下载、整包 SHA-256/内层 DLL SHA-256/规则预检后落地。

A. 无代码包 · 内置 AOT 12
[HotCode] AOT 内置规则：RequiredDust(0,12)=12（无热更代码包）

B. 代码热更 A · rule-1.0.1 · 8
[HotCode] AOT metadata mscorlib.dll => OK
[HotCode] AOT metadata System.dll => OK
[HotCode] AOT metadata System.Core.dll => OK
[HotCode] 已加载 rule-1.0.1 · 规则 1.0.1 · 第一关光屑 12→8 · dllSha=dc241a79da2d · 代码热更 rule-1.0.1 已加载（HybridCLR）
[HotCode] 经 HybridCLR 解释执行真实规则：RequiredDust(0,12)=8，RequiredDust(3,12)=12

C. 代码热更 B · rule-1.0.2 · 5
[HotCode] AOT metadata mscorlib.dll => OK
[HotCode] AOT metadata System.dll => OK
[HotCode] AOT metadata System.Core.dll => OK
[HotCode] 已加载 rule-1.0.2 · 规则 1.0.2 · 第一关光屑 12→5 · dllSha=8e0105158c52 · 代码热更 rule-1.0.2 已加载（HybridCLR）
[HotCode] 经 HybridCLR 解释执行真实规则：RequiredDust(0,12)=5，RequiredDust(3,12)=12

D. 恢复内置 · 12
[HotCode] AOT 内置规则：RequiredDust(0,12)=12（无热更代码包）

四、关键结论（由上面输出直接可见）
1. 最终构建无代码包时 RequiredDust(0,12)=12；非编辑器 Player.log 显示 [HotCode] AOT 内置规则。
2. 改成 A 的 5,120 字节 DLL 后，同一个 exe 的 HybridCLR 原生运行时成功加载补充元数据 mscorlib/System/System.Core => OK，并实际解释执行 RequiredDust 返回 8；exe 二进制未变。
3. 再换 B 的 5,120 字节 DLL（sha 8e010515…）返回 5；A/B DLL 的 sha 分别是 dc241a79… 与 8e010515…；exe 仍不变。
4. 删除代码缓存重启同一个 exe 回到 12；证明非内置硬编码结果。
5. 回退删除 installed.json/DLL 后不调用残留旧汇编，桥强制回 AOT 内置。

五、真实 PlayMode 功能级回归（Unity Editor，14/14，报告 Tools/HotCode/hotcode_rule_report.txt）
· 基础第一关 DustTotal=12，HUD 0/12；应用 A 后同一 GameManager 的 RequiredDust 即时=8、HUD 0/8；AddDust(5)+集齐灯芯时 AllCollected=false、MissingHint=还差3个光屑。
· 应用 B 后 HUD 5/5，Dust=5 虽小于原12但 AllCollected=true；再 AddDust(3) 到8仍 true。
· 恢复内置后 HUD 8/12，AllCollected=false；篡改A包任意一字节 ApplyPack 拒绝且仍保留原规则；
· 热更中心底部真实按钮路径 OnCodeLatestClicked 下载/B校验/装入后 Active=rule-1.0.2、RequiredDust(0,12)=5；冷重载本地缓存仍为5。
· 截图（Tools/HotCode 与 111）：hotcode_builtin_12.png（内置 HUD 0/12）、hotcode_A_8.png（A HUD 0/8）、hotcode_B_5.png（B HUD 5/5）、hotcode_restored_12.png（恢复 8/12）、hotcode_ui_applied.png（热更中心代码热更按钮/状态）。

六、安全/边界
· 代码包只允许约定唯一文件 LumenTrail.HotCode.dll 与入口 LumenTrail.HotCode.HotRules；整包 SHA-256、DLL SHA-256、MZ 头、版本自报、方法签名与规则返回值预检全部通过才落盘/加载；失败保持原规则。
· 仅是单条真实规则的全链路试点，未将全部游戏脚本/场景/预制体迁移为热更；不加载任意未约定入口，不改美术主题/联机/账号/数值表。