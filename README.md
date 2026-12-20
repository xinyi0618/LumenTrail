# 跃光小径 LumenTrail（联机合作版）

Unity 2022.3.62f3c1 ｜ 2D 横版平台跳跃 ｜ Built-in 渲染管线

## 目录

| 路径 | 内容 |
|---|---|
| `Assets/LumenTrail/Scripts` | 运行时脚本：角色、关卡、道具、敌人、联机、UI 等 |
| `Assets/LumenTrail/Editor` | 编辑器工具：场景生成 `LevelBuilder`、几何校验 `GeoCheck`、材质生成 `VisualFxSetup` |
| `Assets/LumenTrail/Shaders` | 自定义着色器：`PulseGlow`、`LavaFlow`、`Backdrop` |
| `Assets/LumenTrail/Resources/Materials` | 运行时加载的材质资源 `Mat_PulseGlow` / `Mat_LavaFlow` / `Mat_Starfield` |
| `Assets/Scenes` | 5 个关卡场景 + 主菜单场景 |

## 操作

`A/D` 移动　`空格` 跳跃（二段跳 / 三段跳随角色）　`Shift` 冲刺　贴墙时跳 = 蹬墙跳　踩敌人头顶 = 击杀

`R` 重开本关　`Esc` 暂停　`Q` 回主菜单　`Tab` 主菜单切换页签

## 主角动画（Animator / Mecanim 状态机）

* `Assets/LumenTrail/Animations/HeroBase.controller`：公共状态机，8 个状态（Idle / Run / Jump / Fall / WallSlide / Dash / Hurt / Dead）
* `Assets/LumenTrail/Animations/Clips/`：4 个角色 × 8 组 = 32 个 `AnimationClip`（对 `SpriteRenderer.m_Sprite` 打关键帧）
* `Assets/LumenTrail/Resources/Animations/Hero_<id>.controller`：4 个 `AnimatorOverrideController`，运行时按所选角色替换片段
* `HeroController` 保留物理与状态逻辑，只把状态翻译成 Animator 参数（`IsGrounded` / `Vy` / `IsRunning` / `IsWallSliding` / `IsDashing` / `IsHurt` / `IsDead` / `Speed`）
* 奔跑 clip 带 Animation Event `OnAnimFootstep()`（第 1、4 帧）→ 播放 `step` 音效
* 动画资产缺失时 `HeroController` 自动回退到旧的代码切帧

编辑器菜单 `Tools/LumenTrail/生成主角 Animator 状态机`（`AnimatorBuilder.Build`）负责重建上述资产。

## 视觉材质

| 着色器 | 材质 | 应用对象 |
|---|---|---|
| `LumenTrail/PulseGlow` | `Mat_PulseGlow` | 光屑、灯芯、道具：呼吸式发光 |
| `LumenTrail/LavaFlow` | `Mat_LavaFlow` | 第五关熔岩：用世界坐标驱动的流动纹理 |
| `LumenTrail/Backdrop` | `Mat_Starfield` | 相机背景：垂直渐变 + 星点闪烁 + 缓慢星云 |

材质缺失时 `LumenFx` 会静默跳过并回退默认 `Sprites/Default`，不影响玩法。

## 编辑器菜单（Tools/LumenTrail）

* 生成全部场景 — `LevelBuilder.BuildAll`
* 几何校验 — `GeoCheck.Run`
* 生成视觉材质 — `VisualFxSetup.Run`

## 版本管理

本仓库为本地 Git 仓库（`main` 分支）。推送远端时可自行 `git remote add origin <url>` 后 `git push -u origin main`。
