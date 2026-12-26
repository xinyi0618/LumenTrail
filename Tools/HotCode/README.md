# HybridCLR 代码热更试点 · 开发与实测说明

## 这是什么
真实 C# 规则热更：基础 Windows IL2CPP 客户端（HybridCLR 9.2.1）不包含热更程序集；独立 `LumenTrail.HotCode.dll` 可经 HTTP 下载 → SHA-256 校验 → `Assembly.Load(byte[])` 由 HybridCLR 解释执行。规则方法 `LumenTrail.HotCode.HotRules.RequiredDust(int levelIndex, int builtinGoal)` 决定第一关要多少光屑；`GameManager.RequiredDust`、HUD 分母/提示与 `AllCollected` 通关判定统一用它，不是只改文字。

## 版本
| codeVersion | DLL | 效果 | 包 SHA-256 前缀 |
|---|---|---|---|
| 内置 | 无（AOT） | 第一关 12 光屑；其它关卡不变 | — |
| rule-1.0.1 (A) | releases/rule-1.0.1/LumenTrail.HotCode.dll 5120 bytes; sha256 dc241a79da2d… | 第一关需 8 | c01973d27b3e |
| rule-1.0.2 (B，latest) | releases/rule-1.0.2/LumenTrail.HotCode.dll 5120 bytes; sha256 8e0105158c52… | 第一关需 5 | 9ca68144e042 |

`Updates/code/catalog.json`、`Updates/code/rule-*.hotcode.json` 是热更服务实际分发字节；`Updates/code/aot/{mscorlib,System,System.Core}.dll` 是从基础 IL2CPP 构建裁剪的补充元数据（HybridCLR 用）。
两个 DLL 均由 HybridCLR `CompileDllCommand` 从 `Assets/LumenTrail/HotCode/HotRules.cs` 编译（源码快照见 `versions/rule-1.0.1`、`versions/rule-1.0.2`）。基础 exe 的 `LumenTrail_Data` 无 HotCode DLL；`Assembly-CSharp.dll` 不含 `HotRules` 的方法体实现（只有 AOT 桥和调用）。
## 使用
1. 解压最终 Windows 包，启动 `LumenTrail.exe`（自带静态更新服务会自动启动；或手动启动 HotUpdateServer）。
2. 主菜单左上角「热更新」→ 面板右下方 `应用最新代码热更（→5 光屑）`；状态栏会写“已应用代码热更 rule-1.0.2：… 第一关现在只需 5 个光屑（内置 12）”；再进第一关 HUD 显示 `0 / 5`。`恢复内置规则` 后回 `0 / 12`。`恢复内置版本`（左边）只删美术主题层，不动规则代码。
3. 当前 A 可点击「应用最新」一次到 B；若要从内置验证 A 而不经 B，可把 `Updates/code/catalog.json` 的 latest 临时改为 `rule-1.0.1`（本地演示）或直接用我们附的 Player.log 证据。A 是中间版，B 为最终 latest。
## 构建/发布开发者操作
- 环境一次性：有 Unity 2022.3.62f3c1 的 Windows IL2CPP PlaybackEngine（本次装在用户目录副本 `D:\UnityLocalEditor\2022.3.62f3c1`；官方编辑器官网下载）＋ MSVC Build Tools/SDK（`D:\VSBuildTools`）＋包 `com.code-philosophy.hybridclr: 9.2.1`（OpenUPM）。
- `HybridCLRSetup.Install`：安装修改版 libil2cpp 到项目 Library/HybridCLR。
- `HotCodeBuild.CompileRuleAndExport`：编译当前 HotRules.cs 到 `Library/HybridCLR/HotUpdateDlls/StandaloneWindows64/LumenTrail.HotCode.dll`，可设 `LT_HOTCODE_EXPORT` 复制目标；编译 A 后改回 B 或反之得到两个版本。
- `BuildPlayer.Run`：设为 IL2CPP，先 `HotCodeBuild.ConfigureProject` + HybridCLR PrebuildCommand.GenerateAll，再清掉 Strip 步骤遗留的 buildScriptsOnly/createSolution 状态并真正 BuildPlayer；结果应含 `LumenTrail.exe`、`GameAssembly.dll` 且没有 `LumenTrail_Data/Managed/LumenTrail.HotCode.dll`。清理 `LumenTrail_BackUpThisFolder_ButDontShipItWithYourGame`（550MB 调试符号备份）后再发布。
- 只发新代码：改 `HotRules.cs` → CompileRuleAndExport → 新增 releases 版本目录/版本号 → `python Tools/HotCode/publish_hotcode.py` → 把 `Updates/code` 放回服务根；**不要重新 BuildPlayer**，基础 exe 保持原样。
- 下载/安装/回滚代码在 `Assets/LumenTrail/Scripts/HotCodeRuntime.cs`；热更中心 UI 在 `HotUpdateCenter.cs` `RefreshCodeButtons/OnCodeLatestClicked/OnCodeResetClicked`；AOT 规则统一入口 `GameManager.RequiredDust` + `GameHud`。
- 安全：整包与 DLL 双重 SHA-256；只接收约定唯一文件名；绑定入口类型/方法签名；预检返回值合法且非目标关卡保持内置；写缓存/状态失败回退内置；当前服务在回环演示，公网 CDN/发布者数字签名仍是前述后续生产化项。

## 实测摘要
- `Tools/HotCode/hotcode_rule_report.txt`：真实 PlayMode 14/14（内置 / A / B / 恢复，同进程动态换）
- `Tools/HotCode/READ_ME_实测证据.txt` + 111/星轨疾行_HybridCLR代码热更_同一exe实测.txt：最终 IL2CPP exe 同哈希运行 baseline/A/B/reset 原始 Player.log；exe 前后 SHA-256 `5b7d85f7…e0d7a` 未变。A/B metadata=>OK，RequiredDust(0,12)=12→8→5→12，非第一关始终12。
- 截图：`Tools/HotCode/hotcode_*.png` 也在 111：内置 HUD 0/12、A 0/8、B 5/5、恢复8/12、热更中心代码生效按钮。
- 回执：最终包仍含三主题资源热更/主页整套换肤/联机4位房间号；代码热更独立并可与主题叠加。未把所有脚本/场景全量迁移为热更代码，试点范围仅此规则。
