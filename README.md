# 跃光小径 LumenTrail（联机合作版）

Unity 2022.3.62f3c1 ｜ 2D 横版平台跳跃 ｜ Built-in 渲染管线

仓库：https://github.com/xinyi0618/LumenTrail

## 目录

| 路径 | 内容 |
|---|---|
| `Assets/LumenTrail/Scripts` | 运行时脚本：角色、关卡、道具、敌人、音频、联机、UI 等 |
| `Assets/LumenTrail/Editor` | 编辑器工具：场景生成、几何校验、材质生成、Animator 生成、AudioMixer 生成、配置生成 |
| `Assets/LumenTrail/Shaders` | 自定义着色器：`PulseGlow`、`LavaFlow`、`Backdrop`、`GlowAura` |
| `Assets/LumenTrail/Resources/Materials` | 运行时加载的材质资源 `Mat_PulseGlow` / `Mat_LavaFlow` / `Mat_Starfield` / `Mat_GlowAura` |
| `Assets/LumenTrail/Animations` | 主角 `HeroBase.controller` + 32 clips；`Enemies/` 下苔甲虫/灯蛾动画 |
| `Assets/LumenTrail/Resources/Animations` | 4 个角色的 `AnimatorOverrideController` |
| `Assets/LumenTrail/Resources/Config` | `CharacterDatabase.asset` / `LevelDatabase.asset` / `GameTuning.asset` |
| `Assets/LumenTrail/Resources/Audio` | `LumenTrailMixer.mixer`（Master → BGM / SFX） |
| `Assets/Scenes` | 5 个关卡场景 + 主菜单场景 |

## 操作

`A/D` 移动　`空格` 跳跃（二段跳 / 三段跳随角色）　`Shift` 冲刺　贴墙时跳 = 蹬墙跳　踩敌人头顶 = 击杀

`R` 重开本关　`Esc` 暂停　`Q` 回主菜单　`Tab` 主菜单切换页签

## 主角动画（Animator / Mecanim 状态机）

* `Animations/HeroBase.controller`：公共状态机，8 个状态（Idle / Run / Jump / Fall / WallSlide / Dash / Hurt / Dead）
* `Animations/Clips/`：4 个角色 × 8 组 = 32 个 `AnimationClip`（对 `SpriteRenderer.m_Sprite` 打关键帧）
* `Resources/Animations/Hero_<id>.controller`：4 个 `AnimatorOverrideController`，运行时按所选角色替换片段
* `HeroController` 保留物理与状态逻辑，只把状态翻译成 Animator 参数（`IsGrounded` / `Vy` / `IsRunning` / `IsWallSliding` / `IsDashing` / `IsHurt` / `IsDead` / `Speed`）
* 奔跑 clip 带 Animation Event `OnAnimFootstep()`（第 1、4 帧）→ 播放 `step` 音效
* 动画资产缺失时 `HeroController` 自动回退到旧的代码切帧

## 敌人动画（Animator）

* `Animations/Enemies/Beetle.controller`：`Crawl`（4 帧循环）↔ `Stunned`（受击 0.22s 定格），参数 `IsStunned`
* `Animations/Enemies/Moth.controller`：`Drift` / `Swoop` / `Rest` 三态，同一组 4 帧按 9 / 16 / 4 fps 播放，参数 `Mode`（0/1/2）
* `BeetleEnemy` / `MothEnemy` 只设置 Animator 参数，找不到 animator 时回退旧切帧

## AudioMixer（Master / BGM / SFX）

* `Resources/Audio/LumenTrailMixer.mixer`：Master 为根，下挂 `BGM`、`SFX` 两个子组
* 暴露参数：`MasterVolume`、`BgmVolume`、`SfxVolume`（dB，`LumenAudio` 把 0~1 线性值转 `20*log10`）
* `GameManager` 的 `bgmSource` 路由到 BGM；`Sound.Init` 的 SFX 源路由到 SFX；主菜单也有自己的菜单 BGM + UI 音效源
* 设置页 3 条滑条：主音量 / 背景音乐音量 / 音效音量，实时生效；「保存设置」写 `PlayerPrefs`（`LumenTrail.Volume` / `BgmVolume` / `SfxVolume`）
* Mixer 缺失时回退 `AudioListener.volume`

## ScriptableObject 参数

* `Resources/Config/CharacterDatabase.asset` → `CharacterCatalog.All()`：4 个角色的配色与能力参数
* `Resources/Config/LevelDatabase.asset` → `LevelCatalog.All()`：5 关的地形、平台、敌人、机关数据
* `Resources/Config/GameTuning.asset` → `GameTuning.Current`：`HeroController` 的移速、跳跃、冲刺、蹬墙、重力等手感参数
* 资产缺失时回退代码内置默认值（`CharacterCatalog.Defaults()` / `LevelCatalog.Defaults()`）
* 在 Inspector 里改完即生效（下次进入关卡或重建场景）；`Tools/LumenTrail/生成 ScriptableObject 配置`（`ConfigBuilder.Ensure`）只在资产缺失时生成

## 异步加载

* `SceneFlow.Load(sceneName)`：`SceneManager.LoadSceneAsync` + `allowSceneActivation=false` 等待进度条走满再激活
* 全屏 loading 遮罩（DontDestroyOnLoad）：标题 + 进度条 + 百分比，加载过程中拦截点击
* 所有 UI / 重开 / 回主菜单的 `LoadScene` 调用已统一改为 `SceneFlow.Load`
* `SceneFlow.IsLoading` 期间重复调用会被忽略

## 相机（Cinemachine 2.10.7）

* 主相机 `Main Camera`：`CinemachineBrain`（LateUpdate）+ `StarfieldBackdrop` + `ParallaxBackground` + `CameraShake`
* `CM Virtual Camera`（每个关卡场景一个）：`Follow = Hero`，Lens 正交 7.5；Body = `CinemachineFramingTransposer`
  * 追踪偏移 `(2, 2.4)`、前瞻 `0.25s`（原 lookAhead 2.2 ≈ 速度 9 × 0.25）
  * 水平阻尼 0.16 / 垂直阻尼 0.24、垂直死区 1.6、Camera Distance 10（相机 z=-10）
* `CinemachineCameraBounds : CinemachineExtension`：Body 阶段后把相机中心夹在关卡 `camMinX/camMaxX/camMinY/camMaxY` 内
* 震屏：`CameraShake` 不再改相机 transform，而是驱动 `CinemachineBasicMultiChannelPerlin.m_AmplitudeGain`
  （Noise 配置 `Resources/Camera/ShakeNoise.asset`，`CinematicSetup.EnsureShakeNoise()` 生成）
* 旧的自写 `CameraRig.cs` 已删除

## 视觉：光晕 + 视差背景

| 着色器 | 材质 | 应用对象 |
|---|---|---|
| `LumenTrail/PulseGlow` | `Mat_PulseGlow` | 光屑、灯芯、道具：呼吸式发光 |
| `LumenTrail/LavaFlow` | `Mat_LavaFlow` | 第五关熔岩：用世界坐标驱动的流动纹理 |
| `LumenTrail/Backdrop` | `Mat_Starfield` | 相机背景：垂直渐变 + 星点闪烁 + 缓慢星云 |
| `LumenTrail/GlowAura` | `Mat_GlowAura` | 提灯少年 / 灯屋检查点 / 灯塔：加色径向光晕，呼吸脉冲 |

* `ParallaxBackground`（挂相机）：两层循环重复的云（远层 5 朵 factor 0.035，近层 4 朵 factor 0.085），随相机移动产生视差
* `GlowAura`：运行时在宿主身后生成一块 `Mat_GlowAura` SpriteRenderer，半径/颜色可调

材质缺失时 `LumenFx` / `GlowAura` 会静默跳过并回退默认，不影响玩法。

## 编辑器菜单（Tools/LumenTrail）

* 生成全部场景 — `LevelBuilder.BuildAll`（依次调用 ConfigBuilder、AudioMixerSetup、VisualFxSetup、AnimatorBuilder）
* 几何校验 — `GeoCheck.Run`
* 生成视觉材质 — `VisualFxSetup.Run`
* 生成主角 Animator 状态机 — `AnimatorBuilder.Run`
* 生成 AudioMixer — `AudioMixerSetup.Run`
* 生成 ScriptableObject 配置 — `ConfigBuilder.Ensure`

## 版本管理

GitHub：https://github.com/xinyi0618/LumenTrail （`main` 分支，远程 `origin` 已配置）。

标签 `snapshot-before-animator` 保存了改 Animator 之前的稳定版本。
