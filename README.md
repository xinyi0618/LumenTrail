# 跃光小径 LumenTrail（联机合作版）

Unity 2022.3.62f3c1 ｜ 2D 横版平台跳跃 ｜ Built-in 渲染管线

仓库：https://github.com/xinyi0618/LumenTrail

> **2026-12-25 月相商城扩展（最新）**
> * 游戏内货币统一为「月相 ☾」；`ShopAccount.cs` / `ShopApi.cs` / `ShopPanel.cs` / `ShopPerks.cs`。
> * 主菜单右上新增「☾ 月相 N · 商城」入口 → 全屏「星灯小铺」：月相充值 / 角色橱窗 / 小物杂货。
> * 角色数据库现为 **8 位**：4 位常驻 + 4 位月相女性付费角色（星绒＝首充6元赠；露汐/夜祈/霜绯＝☾188 或 ¥18.8）。
>   四人使用完全不同的风格化像素造型、专属手持物与 4 帧招牌动作，独立 AnimatorOverrideController；
>   前三位为 48×60，霜绯于授权参照重绘后升级为 **96×120 / PPU96（4倍像素量，物理大小不变）**。
> * 独立支付教学后端 `Tools/PayServer/`（`LumenTrailPayServer.exe`，默认本机 47810 mock 模拟沙箱；
>   可切 `alipay_sandbox` 真实沙箱 RSA2 签名/查询/验签，需自备沙箱 AppID + 应用私钥 + 支付宝公钥）。
> * 完整玩法/价格/风格/真实沙箱配置与实测边界见 `Tools/月相商城与支付宝沙箱说明.txt`、
>   `Tools/月相商品与角色数值说明.txt`。**2026-12-25 深夜已用用户本机沙箱凭据完成真实支付宝沙箱付款**：
>   ¥6→60月相+星绒、¥68→760月相两笔均由网关收银台付款并由主动查单RSA2验签入账；私钥/真实配置只在本机
>   `D:\UnityProjects\PayServer_SandboxLive`，没有进入仓库或交付包；默认交付仍为 mock 模拟模式。
> * 二次修订（用户反馈）：月相余额/价格旁显示真正的彩色弯月金币图 `ui_moon_coin`（非纯汉字或☾符号）；
>   三位角色脸部/眼睛按人类五官重画（眼白/虹膜/瞳孔/高光/睫毛/眉形/鼻梁/唇形），实际进关贴图已同步更新。
> * 新角色「霜绯·雪巫剑姬」（☾188月相）：用户声明拥有库洛正版授权并要求“最像绯雪/必须高精度”后，
>   依公开官方立绘/实机预览授权参照重绘：银白高马尾、红瞳泪痣、白色露肩大振袖(绯红内衬)、
>   黑色金饰束腰、绯红高开衩长裙、白花刺绣；右手「霜月太刀」刀身明确为**深绯→玫粉→纯白渐变（非蓝色）**。
>   新招牌「霜华祓舞」四帧与实机Buff（原「霜华剑域」，2026-12-26按新特性更名「霜华蝶引」）同步红白花雪；商城角色页4卡、主菜单8卡、X/8。
>   授权声明由用户负责，项目不认证授权文件；具体参照/边界见两份月相说明。
> * 截图所示的原第七位「星愿偶师」按用户要求“不要也有绯字”更名 **「夜祈·星愿偶师」**；
>   角色页/商城/提示/文档已更新，内部稳定 id `feiye`、`char_feiye` SKU、`Shop.Own.feiye` 存档兼容保留。
> * 最终玩法修订（2026-12-26 二次修订）：四位充值角色全部 **4 心**，且四类机制互不相同、后三位不再造成范围伤害：
>   星绒「绒兔护心」周期挡伤+首次「绒月暖绒」回血；露汐「潮音回响」冲刺留潮音泡，回身拾取刷新冲刺并补回空中跳/空冲
>   （首次「潮音共鸣」双生泡）；夜祈「夜星入梦」空中跳召眠星让普通敌人入眠、不扣血（首次「星愿夜想」同时眠2人）；
>   霜绯「踏雪寻珍」落地唤霜蝶自动拾取附近光屑/灯芯（首次「霜华蝶引」一次3只+蝶群自动巡拾）。
>   旧版露汐音浪/夜祈流星/霜绯踏雪斩均已删除；188三角色移速/跳/冲/冷却仍全部高于6元星绒。
> * 四套付费招牌四帧改为大幅旋转/俯仰/弹跳/镜像回旋并配更大的心、音浪、星月、花雪特效；
>   复活卡致命伤不再自动消耗：暂停弹框，由玩家点「使用复活卡」或「不用，接受本局结束」。
> * 修复真实沙箱充值后点188角色购买无反应的 `ShopPanel.BuildCharactersTab` 闭包捕获循环变量越界异常；
>   用户在 LumenAdmin 的 paid 订单与余额646月相均正确，更新客户端后可正常逐卡购买。
> * 最终修订二（2026-12-25 深夜）：五关全部 10 个蹲/滑机关改为 **贴地低姿带**——脚底高于所在
>   地面 0.18 格以上即视为从上方跳越，不再被蹲机关/滑机关的高空判定伤、吹回、锁动作或追焰；
>   离开风声范围立即清掉残留风力；贴地时原有必蹲/必滑规则与失败伤害全部保留。
> * 地图固定的生命灯、冲刺水晶各 1 个（旧每关共 2 个额外拾取物）已从场景移除；每关恰好只有
>   **3 个幸运方块**，生命上限成长只来自这三块随机开出的红心，不能再与地图生命灯叠加。
>   详见 `Tools/五关贴地判定与幸运方块调整说明.txt` 及新实测报告。
> * 复活卡使用后回涨修复（2026-12-26 凌晨）：旧版本只扣客户端本地 `Shop.ReviveCards`，没有扣
>   PayServer 账本，刷新钱包就被服务端20张覆盖。现已新增服务端原子扣卡接口
>   `POST /api/revive/consume`（requestId 幂等、写盘持久化），客户端使用后立即预扣并同步；
>   断线时保留 `Shop.PendingReviveConsumes` 队列，恢复后自动补记，重开/读钱包不再回涨。
>   详见 `Tools/复活卡扣减同步说明.txt` 与 `复活卡扣减同步_用过不回涨_最终实测报告.txt`。
> * 下文部分早期段落仍写 4 角色/32 clips，属于历史说明；以本节与上述两份月相文档为准。

> **2026-12-26 凌晨 · 2D 像素重绘终版（最高优先级，覆盖此前全部付费角色版本）**
> * 最终反馈与修订：手绘新三角色精度不足；随后直接把官方透明256高清图放进游戏又被指出像“截图”、不是游戏2D画风。最终遵守三条：**可用官方正脸/全身图等公开资料作参考，不能直接截图或嵌入原图；必须是与游戏相称的二维像素画风；招牌动作与Buff须对应《鸣潮》原版角色特性**。因此运行时/构建中**已移除全部官方高清原图**，只保留重绘的限色像素画。
> * 最终角色与槽位：**琳奈（Lynae，衍射佩枪，6元首充赠礼）**、**心月狐（Hsin，导电音感仪，188月相）**、**清宵（Qingxiao，气动迅刀，188月相）**；**霜绯（雪巫剑姬/霜月太刀/霜华祓舞/踏雪寻珍）不变**。内部兼容 id 仍 `xingrong/luxi/feiye/shuangfei`，旧购买/SKU/存档不失效，原星绒/露汐/夜祈运行时角色已下架。
> * 美术终稿：三位都按游戏既有2D像素风格**重绘为 192×240 / PPU192 / Point**，**每角色一套64色共享限色调色板**、硬边透明、1px深墨外轮廓，无平滑抗锯齿渐变；覆盖待机/跑/跳/落/蹬墙/冲刺/受伤/死亡/蹲/蹲行/滑铲/落地与招牌四帧共 **28姿态×3=84张**。精度是霜绯96×120的2倍像素量，物理大小仍 **1.0×1.25格**，碰撞/镜头/动作状态不变。生成管线 `Tools/wuwa_pixelart_pipeline.py`（先按正脸官方档案校正五官/发饰，按全身服装/武器参考手制二维造型，再统一限色和硬边像素化）；最终像素预览在 `Tools/WuwaPixelArtPreview/`。`ArtBaker.BakeAll` 明示保留这84张终稿，绝不再用旧手绘粗稿覆盖。
> * **武器**：琳奈「溢彩荧辉」(Spectrum Blaster，白/青绿科技佩枪+光翼)、心月狐「玉阙玄华」(Blooming Jadehaven，红金莲焰玉阙)、清宵「云琅」(Glint of Clouds，青白剑/云纹)。武器参照官方图后重绘为同调色板像素版；琳奈/心月狐行走待机也随身显示，清宵持剑。**四帧招牌**用像素角色大幅举手/转体/倾身、分形残影/虹彩光弧/九尾狐火/飞剑剑印等逐帧重绘；与官方招式意象相关，但**不是**逐帧提取的原游戏战斗动画。
> * **原版对应的实战Buff**：
>   - 琳奈 `xingrong`（6元首充）：**本色取样** 二/三段跳每次+1层【本色】，满3层给6格内最近普通敌人挂【折光】6秒（其每次受伤+1，不直接扣血）；首次E **本色协奏** 10秒：每次空中跳都挂折光（受伤+2），每满3层刷新冲刺冷却。
>   - 心月狐 `luxi`（188）：**万相分形** 每次冲刺起点留狐影，0.55秒后分形雷击4.5格内普通敌人各1点；首次E **照心** 10秒：0.40秒即动，范围5.2格/每次2点，并在0.7秒后再分形补一道（每道共2雷）。
>   - 清宵 `feiye`（188）：**护体剑光** 二/三段跳每次凝1道（最多3），每层完全挡下一次伤害且不扣心；首次E **心剑归宗** 10秒：立刻凝3层、上限升5，每次空中跳另添2层；剑光破时飞剑反击7格内最近普通敌人1点。不会跳过错蹲/必滑/坠落等强制规则。
> * 三新角色仍4心，188三人移速/跳/冲/冷却均高于6元琳奈；付费购买、首充、复活卡账本/同步、五关贴地判定、三幸运方块与前轮修复全部保留。下文及旧文档中的星绒/露汐/夜祈、旧特性、256直出描述均为历史版本。
> * 验收：真实第三关 PlayMode机制 **33/33**；最终像素资源导入为192×240/PPU192/Point，商城四卡真实PlayMode截图 `新特性_商城四角色_2D像素重绘.png`。详见 `Tools/鸣潮三角色_2D像素重绘_验收与实测报告.txt` 与111同名报告。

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
| `Assets/LumenTrail/Resources/Camera` | `ShakeNoise.asset`（Cinemachine 震屏 NoiseSettings） |
| `Assets/LumenTrail/Resources/PostFX` | `LumenLevelPostFX.asset`（Bloom + Vignette + ColorGrading） |
| `Assets/Scenes` | 5 个关卡场景 + 主菜单场景 |

## 操作

`A/D` 移动　`空格` 跳跃（二段跳 / 三段跳随角色）　`Shift` 冲刺　贴墙时跳 = 蹬墙跳　踩敌人头顶 = 击杀

`R` 重开本关　`Esc` 暂停　`Q` 回主菜单　`Tab` 主菜单切换页签

调试：`F1` 开发者模式（含性能面板）　`F12` 独立性能 HUD（FPS / 帧时间 / 内存 / GC / 对象数）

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
* 设置页 3 条滑条：主音量 / 背景音乐音量 / 音效音量，实时生效；「保存设置」写 JSON 存档的全局设置（`LumenTrail.Volume` / `BgmVolume` / `SfxVolume`）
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
| `LumenTrail/GlowAura` | `Mat_GlowAura` | 提灯少年 / 灯屋检查点 / 灯塔 / 灯芯：加色径向光晕，呼吸脉冲 |

* `ParallaxBackground`（挂相机）：两层循环重复的云（远层 5 朵 factor 0.035，近层 4 朵 factor 0.085），随相机移动产生视差
* `GlowAura`：运行时在宿主身后生成一块 `Mat_GlowAura` SpriteRenderer，半径/颜色可调

材质缺失时 `LumenFx` / `GlowAura` 会静默跳过并回退默认，不影响玩法。

## 后处理（Built-in + Post Processing Stack v2 3.5.4）

* 主相机 `PostProcessLayer`（`m_Resources = PostProcessResources`）+ 全局 `PostProcessVolume`（`PostFX Volume`，weight=1）
* `Resources/PostFX/LumenLevelPostFX.asset` 一个共享 Profile，三个效果：
  * **Bloom**：intensity 4.2、threshold 0.68、softKnee 0.6、diffusion 6.8，暖白泛光让灯/光屑/光晕更亮
  * **Vignette**：Classic、intensity 0.30、smoothness 0.42，四周轻微暗角聚焦中心
  * **ColorGrading**：HDR 模式 + Neutral 色调映射 + postExposure 0.10 / contrast 5 / saturation 6
* 生成：`Editor/PostFxSetup.cs`（`RebuildProfile` / `AttachToCamera`）。注意程序化创建参数后要 `SetAllOverridesTo(true)`，
  否则 `overrideState=false` 的数值会被 Volume 混合忽略（Bloom 会退回 0）。
* 像素画不启用后处理抗锯齿；HUD 是 ScreenSpaceOverlay，不受后处理影响。

## JSON 存档（SaveStore）

* 文件：`Application.persistentDataPath/LumenTrail/save.json`（Windows 为 `AppData/LocalLow/<Company>/<Product>/LumenTrail/save.json`）
* `SaveData`：`version`、`currentUser`、`accounts[]`（`user/passHash/created/data[]`）、`globals[]`
* 所有账号、通关记录、最佳时间、角色/关卡选择、图鉴/成就统计、音量/全屏/分辨率/上次主机都写入同一份 JSON；
  运行时代码不再直接读写 PlayerPrefs（只剩 `SaveStore` 的旧数据迁移读取）
* 写入：临时文件 + `File.Replace` 原子替换，旧文件自动成为 `save.json.bak`；每次 `Account.Set...` / `SaveStore.Set...` 即写盘
* 容错：主文件损坏 → 自动用 `.bak` 恢复并重写主文件；主文件丢失 → `.bak` 恢复；都没有 → 检查旧版 `PlayerPrefs` 并一次性迁移（旧数据不删）
* 测试用 `SaveStore.UsePathForTests(path)` 可隔离真实存档

## 对象池完善

* `ObjectPool<T>`（`ObjectPool.cs`）：泛型组件池，支持预热、上限、Get/Release、Created/Active/Idle/Reused 统计
* `DustSparkPool`（`DustSparkPool.cs`）：光屑拾取时的飞散小光点，预热 24 个、跨场景复用，飞完自动归还；`LumenDust` 收集时触发
* `EnemyPool`（`EnemyPool.cs`）：被击败的苔甲虫/灯蛾不销毁，`SetActive(false)` 回收到当前场景的池；
  **玩家受伤回检查点时不会复活已击败的敌人**（`GameManager.Respawn` 不调用 `ReviveAll`），敌人保持死亡直到整关重开刷新场景
  （`ReviveAll()` / `ReviveFromPool()` 仅作为显式重置工具保留）
* 原 `ParticleFx` 的自有粒子池继续使用（命中、尘土、光束、拖尾等）
* 本游戏没有子弹/投射物系统，因此没有另造子弹；池化落地在光点、敌人与原有粒子

## 第一关新手教学（TutorialGuide）

* 仅 `levelIndex == 0` 时由 `GameManager.Start` 创建（第二关起没有）
* 独立 Canvas（sortingOrder 90，在 HUD 100 之下、场景之上），`CanvasGroup.blocksRaycasts=false` 不挡任何操作
* 跟随英雄的按键气泡（金色键帽 + 说明）+ 方向箭头：`A / D` 左右移动 → 空格跳过尖刺 → 按住空格高跳 → `Shift` 冲刺 → 踩头击退 → 集齐光屑与灯芯点亮灯塔
* 按英雄走过距离（相对关卡原点）推进，每步至少展示 1.1 秒；暂停/结算/死亡时自动隐藏，恢复后重新显示
* 无宇宙/布局依赖：用 `RectTransformUtility.ScreenPointToLocalPointInRectangle` 把英雄世界坐标投影到 Canvas，并夹在屏幕内

## 图鉴与成就（主菜单第 4 个页签）

* 导航栏 6 个页签：关卡选择 / 角色选择 / 局域网联机 / **图鉴成就** / 设置 / 制作人员（按钮宽 150、间距 10，兼容 1020 的 TabBar；`Tab` 键循环顺序与标签一致，图鉴成就是第 4 个、设置是第 5 个）
* `CodexCatalog`：
  * 图鉴 15 条：光屑、灯芯、7 种道具（回血红心/跳跃鞋/护盾/光之磁铁/缓冲护符/时光沙漏/幸运方块）、2 种敌人（苔甲虫/灯蛾）、4 个角色（阿跃/阿闪/阿翔/阿萤）
  * 未发现显示 `？？？` 与灰蓝图标，已发现显示名称/描述/原色图标
  * 成就 7 项：初燃灯火（通 1 关）、五境巡行（通 5 关）、拾光成河（累计 100 光屑）、灯芯守望（累计 10 灯芯）、虫蛾克星（累计 15 敌人）、幸运常客（累计 5 幸运方块）、无瑕引路（任意 S 评级）
  * 解锁记录随账号写入 JSON：`Codex.Pickup.<枚举>`、`Codex.Enemy.beetle/moth`；累计统计：`Stat.Dust/Stat.Wicks/Stat.Enemies/Stat.Lucky`
  * 拾取道具时 `Pickup.ApplyEffect` 记录（幸运方块开出的奖励道具也算解锁），敌人 `Die()` 记录敌人图鉴，`GameManager` 的 AddDust/AddWick/OnEnemyDefeated 累加统计
* 图鉴页：左列 7 条成就（☆/★ + 进度 text），右列 3×5 卡片网格（图标、名称、描述），顶部汇总「图鉴 15/15 · 成就 7/7 · 账号进度自动保存」

## 性能 HUD（DevMode）

* `F1` 开发者面板新增：平均帧时间、最慢帧、内存已分配/保留、托管堆、GC 次数、对象数、FPS
* `F12` 独立紧凑性能 HUD（放在右下角、底部操作栏右侧的空白区，不挡右上角关卡信息）：
  `FPS / 帧时间 / 最慢帧 / 内存已分配 / 保留 / 托管堆 / GC / 对象数 / 分辨率 / 是否开发版`
* 每 0.5 秒（unscaled time）采样一次：`Profiler.GetTotalAllocatedMemoryLong()`、`GetTotalReservedMemoryLong()`、`GetMonoUsedSizeLong()`、`GC.CollectionCount(0)`、`FindObjectsOfType<GameObject>().Length`

## 单人 / 双人模式区分与机关（2026-12-21 最终修复）

* **模式入口严格区分**：`MainMenu.Launch(idx)`（关卡选择页“开始游戏”）固定进入单人；`MainMenu.LaunchLan(idx)`（联机页房主开始 / 客人收到开局）固定进入双人；回主菜单时也把遗留的 `TwoPlayerMode` 复位。单人入口会关闭残留联机房间，避免“玩过联机后点单人，却仍按双人条件判定”。
* **单人机关（`CoopObjective` 的 `!TwoPlayerMode` 分支）**：任意一块踏板即可触发。第 1 关光桥、第 2 关踏板门、第 3 关升降台、第 4 关传送门踩过一次后 `soloLatched=true`，整关持续生效（不再受 5 秒宽限限制）；第 5 关同步锁保持限时：单人踩任意锁暂停熔岩 8 秒，不永久冻结。
* **双人机关**：`CheckGroup()` 不变；第 2 关需两人同时踩踏板、第 3 关需一人踩住踏板供电、第 4 关需一人踩住开关另一人才能传、第 5 关需两人同时踩锁。`LaunchLan` 后提示恢复双人文字。
* **提示随模式变化**：`CoopDef.soloHint` + `CoopSeal.CurrentHint`，单人 HUD 显示单人操作说明，不再显示“两人各踩一块”的要求。
* **第四关传送门**：新增到达忽略 `arrivalIgnore`（真正离开落点门才清除，30 秒只作退出事件丢失保险）；冷却 0.45 秒；三对门都可反复、双向传送。
* **第五关熔岩锁**：修复 `CoopObjective` 在 `RisingLava` 上找 `LavaGate` 永远为 null 的问题，改为查找实际的 `LavaGate` 组件，同步锁现在真的会暂停熔岩。
* **掉命不复活敌人**：`GameManager.Respawn()` 不调用 `EnemyPool.ReviveAll()`，已击败的苔甲虫/灯蛾保持死亡；只有整关重开才刷新敌人（详见 `111/修复说明-传送门与敌人不复活.md`）。

## 按键设置（2026-12-21 新增，任务书要求）

* `KeyBindings.cs`：7 个动作（向左 / 向右移动、跳跃、冲刺、暂停、重开本局、返回主菜单），每个动作 3 个键位（主 / 副 / 备用），写入 JSON 存档的全局键 `Key.<动作>.<槽位>`。
* 默认键位与原先硬编码完全一致：A / ←、D / →、空格 / W / ↑、左Shift / L、ESC、R、Q / Home。
* 主菜单「设置 → 按键设置」：21 个键位按钮，点击后进入捕获（按钮显示「按下按键…」），按新键即生效；**Backspace 取消、Delete 清除该键位**；「恢复默认」一键还原。
* 校验规则：已被其它动作占用的按键拒绝并提示；同一动作内重复拒绝；F1~F12 / Tab / 回车 / 退格 / Delete 为系统保留键；鼠标与手柄按键不接受；ESC 只能绑定给「暂停」（主菜单里 ESC 固定为退出）；每个动作至少保留一个按键。
* 运行时所有玩法按键都走 `KeyBindings.Pressed/Down`，`HeroController` / `GameManager` 里不再有硬编码 `Input.GetKey`（自动化测试会检查源码）。
* 教学气泡键帽、HUD 底部操作提示、暂停面板快捷键、结算面板提示、主菜单页脚提示全部跟随当前键位。

## 音频资源（2026-12-21 新增，任务书要求）

* `Assets/LumenTrail/Resources/Audio/` 现在有 **24 个真实音频文件**：3 首 BGM（`bgm_menu` / `bgm_level` / `bgm_chase`，各 12 秒无缝循环）与 21 个音效（`sfx_*.wav`，与 `Sound.Play(id)` 的 id 一一对应）。
* 由 `Tools/gen_audio.py` 原创合成（16-bit PCM / 单声道 / 44100 Hz），不依赖任何外部素材；可用 `python Tools/gen_audio.py <输出目录>` 重新生成。
* `Sound.cs` 优先 `Resources.Load` 这些文件，**文件缺失时仍回退到代码合成**，因此任何情况下都有声音；`Sound.LoadedFromFiles / LoadedFromCode` 可统计来源。
* BGM 映射：主菜单 → `bgm_menu`；第 1~4 关 → `bgm_level`；第 5 关（熔岩）→ `bgm_chase`。

## 道具补充（2026-12-21 新增，任务书要求）

* 历史阶段曾新增 **生命灯**（`PickupKind.LifeLamp`：回满生命并+1上限）与 **冲刺水晶**（`PickupKind.DashCrystal`：本关空冲+1）。
* **最终修订二已按用户要求移除地图上的这两个固定道具**：每关不再生成生命灯或冲刺水晶（枚举/效果/贴图仅兼容保留，不进幸运方块奖池）。
* 每关只放 **3 个幸运方块**；所有临时道具与红心都由幸运方块随机开出，不再与额外生命灯叠加。
* 图鉴相应从 15 条扩充到 **17 条**（9 种道具），图鉴页卡片改为 3 列 6 行；成就仍为 7 项。
* 枚举值追加在末尾（7 / 8），旧存档里的 `Codex.Pickup.0~6` 不受影响。

## 编辑器菜单（Tools/LumenTrail）

* 生成全部场景 — `LevelBuilder.BuildAll`（依次调用 ConfigBuilder、AudioMixerSetup、VisualFxSetup、AnimatorBuilder）
* 几何校验 — `GeoCheck.Run`
* 生成视觉材质 — `VisualFxSetup.Run`
* 生成主角 Animator 状态机 — `AnimatorBuilder.Run`
* 生成 AudioMixer — `AudioMixerSetup.Run`
* 生成 ScriptableObject 配置 — `ConfigBuilder.Ensure`
* 重建后处理 Profile — `PostFxSetup.RebuildProfile`（`BuildAll` 会自动调用）
* 生成 Cinemachine 震屏 Noise — `CinematicSetup.Run`（`BuildAll` 会自动调用）

## 版本管理

GitHub：https://github.com/xinyi0618/LumenTrail （`main` 分支，远程 `origin` 已配置）。

标签 `snapshot-before-animator` 保存了改 Animator 之前的稳定版本。

## 第五关熔岩调整（2026-12-21）

* 上升速度 **0.05 单位/秒**（用户指定）；起始 y=-6、上限 y=3 不变；升到顶 180 秒。
  约 42 秒时顶面升到 y≈-3.9（镜头下沿）；约 80 秒升到 y≈-2；约 130 秒淹到普通地面 y=0.5；约 180 秒升到上限。
* 新增 **HUD 熔岩位置提示**（右上角关卡面板下方，仅第五关显示）：`熔岩距你 X.X 格` + 水位进度条；
  距离 ≤2 格变红闪烁；熔岩到顶后显示「（已到顶）」；到脚下显示「熔岩已到脚下！」。
  这样镜头跟随玩家向上、熔岩在画面下方之外时，也能随时知道熔岩到哪里。
* 受伤判定改为 **脚底碰到熔岩面即掉血**：`RisingLava.OnTriggerStay2D` 用角色碰撞体的 `bounds.min.y`
  与熔岩顶面比较（原先用角色中心点，要没入身体约 1/3 才受伤）。
* **渲染层级改为覆盖土地**：`ThemeBuilder.BuildLava` 里熔岩 `sortingOrder` 从 -2 提到 **3**。
  地形/平台瓦片是 2，因此熔岩涨上来会盖住地面（之前被地形挡住，只能从空隙看到）；
  尖刺 4、敌人 5、主角 6、道具 7 仍画在熔岩之上，被淹时角色与危险物仍看得清。
* **单人同步锁可反复暂停熔岩（2026-12-21 修复）**：第五关单人同步锁改为独立按「重新踩下」的上升沿触发
  （`CoopObjective.UpdateSoloSyncLock`）：踩上任意一把同步锁 → 熔岩立即暂停 8 秒后恢复 0.05/秒；
  暂停中再踩不叠加；暂停结束后离开再重新踩下可立即再次暂停 8 秒（`LavaGate.SetPaused(..., ignoreCooldown:)` 对单人忽略双人冷却）。
    修复前单人的 5 秒宽限与 6 秒冷却会把再次踩下吞掉，导致快速重踩不生效。

## 局域网联机稳定性（2026-12-23 实测）

* 当前实际网络：`LanNetwork` 局域网 TCP 直连（默认端口 `47777`，一房主 + 一客人，20Hz 状态 + 2s 心跳 + 8s 超时）。不是公网 Photon。
* 新增 `Tools/LAN/启用局域网联机防火墙.bat`：在房主电脑右键“以管理员身份运行”，为同目录 `LumenTrail.exe` 添加 TCP 47777 入站规则（专用/公用均生效）。跨电脑连不上时先运行它。
* 修复联机共享生命：新增 `hurt:<hp>:<max>` / `heal:<hp>:<max>` 事件（受伤只降血、迟到包不会把房主刚受的伤刷回满血；回血/生命上限变化走 heal 确认），`S` 状态同步带 `MaxHearts`；客人受伤/回血/吃心现在与房主一致。
* 房间满员时拒绝第三个 TCP 连接并返回 `REJECT|房间已满`，不再覆盖正在玩的客人；新客人握手前重置旧 handshake 状态。
* 实测：两个独立 exe 经本机以太网 IP `10.100.89.139` 完成握手 → 房主 start 事件 → 第一关双人 → 双向移动/事件/光屑/灯芯/合作机关/房主与客人受伤与回血/生命上限 → 30 秒持续连接（0 掉线，ping 6~20ms）→ 强杀客人 1.1 秒内检测断线；第三人收 REJECT。详见 `111/局域网联机使用与稳定测试说明.txt` 与 `111/局域网联机实测-*.txt`。
