# 跃光小径 LumenTrail（联机合作版）

Unity 2022.3.62f3c1 ｜ 2D 横版平台跳跃 ｜ Built-in 渲染管线

仓库：https://github.com/xinyi0618/LumenTrail

> **2026-12-28 回合277·四个充值角色蹲/滑铲重做（真屈膝、真伸腿）+ 八角色蹲/滑铲连贯性 + 两个全员通用动作（真正最新，最终构建）**
> * **为什么之前像压扁**：四个充值角色的蹲/蹲行/滑铲/落地全是 `SWSquash(整图, 0.78/0.62/0.88)`，把整张立绘按高度压缩，腿和脸一起扁；烘焙贴图实测高度就是站立图的 0.78/0.62 倍。免费角色的蹲也只是两块短矩形腿。
> * **重做方式**（新增 `PixelArtPremiumPoses.cs`）：立绘拆成“腿后层/腿前层”取两次，腰线以上整体下移、裙摆段按比例压缩、滑铲/急停整层后仰切变；腿用“髋→膝→踝→脚尖”折线单独重画并按各角色配色分大腿/袜/靴。琳奈短裙→腿在裙下且蹲下时裙子压缩、膝盖露在裙摆下；心月狐/清宵→腿在裙外；霜绯→腿画在高开衩外裙之上。免费角色改用同样的折线腿（膝盖朝面向）。
> * **连贯性**：新增 crouchin / slidein / standup 过渡帧（0.06~0.07 秒），进入蹲/滑铲、离开蹲/滑铲/抱膝时先播中间姿势；蹲行 4 帧双脚交替。
> * **两个通用动作（8 个角色都有）**：①**空中抱膝**——空中按住蹲键（S/↓）全身抱膝收腿，松开恢复下落，落地直接接蹲伏；②**急停转身**——地面高速（>0.55×maxSpeed）反向输入时身体后仰、前脚撑地扬尘 0.24 秒。两者纯表现层，不改物理/碰撞/数值；联机同步这两种姿势，过渡帧不同步。
> * **最终构建**：IL2CPP Succeeded 错误 0，`GameAssembly.dll=49fbd9f1937e9a3aaff078a166240bba28d9397a92807ca90ad86dd57a45ac09`；重烘焙 380 张贴图（同名覆盖，动画片段引用不变）。最终 exe `LT_HERO_POSE_TEST=1` 真实进关逐角色驱动：exit0 RESULT PASS **72/72 CHECK_OK**、异常 0、41 张局内裁图、无服务残留；每个角色 9 项（待机/蹲入过渡/蹲/蹲行/起身过渡/滑入过渡/滑铲/抱膝/急停）全部按预期贴图名通过。
> * 证据：`星轨疾行_回合277_局内八角色五姿态实测裁图.jpg`、`星轨疾行_回合277_姿态总览_<角色>.png`×8、`Tools/HeroPose_result.txt`、`Tools/HeroPose_Player.log`、`Tools/回合277_局内姿态裁图/`；报告 `星轨疾行_回合277_八角色蹲滑铲重做与通用动作报告.txt`。
> * 边界：急停判定在测试关出生点用“注入速度+临时关闭自身碰撞体”触发（该处没有助跑空间，触发条件与实机相同）；本轮最终构建里真实助跑反向未形成有效判定（找到的平地助跑后 vx 仍为 0，仅作 INFO）。更早一轮同一套急停代码在另一块平地实测到自然触发（阿跃 vx=-5.0 → skid_0）。站立/奔跑/跳跃/招牌帧像素未改。

> **2026-12-28 回合276·恢复真实支付宝沙箱充值 + 修复小铺返回按钮/右侧栏在16:10被裁切（历史；沙箱恢复与小铺裁切修复保留）**
> * **充值只有模拟支付**：实查随包新v1.2.0默认`pay_config.json`为mode=mock且不含真实密钥；它自动占用127.0.0.1:47810，旧`D:\UnityProjects\PayServer_SandboxLive\LumenTrailPayServer.exe`（旧版46080字节）再双击无法抢回端口/不满足api3，故无反应。密钥和支付宝沙箱本身没坏；旧live账本xinyi月相1392仍在。新版v1.2.0隔离实测健康mode=alipay_sandbox、钱包1392、创建recharge_6返回真实支付宝沙箱`alipay.trade.page.pay`签名URL（954字符，RSA2 sign344；pending未误加款）。未执行真实付款、未伪称到账。
> * **沙箱恢复**：新增随包根目录`启用支付宝沙箱支付.bat`＋同名ps1。完全退出游戏后双击，把本机已有的原沙箱配置/两把密钥/旧live账本接到随包v1.2.0；旧mock配置备份为pay_config.mock.backup.json、mock账本不删；已有沙箱账本不覆盖。脚本只在本机写，密钥不打印、不进源码/发布ZIP/RAR（包内仅mock+脚本+密钥保存助手）。111下已解压的本机目录已配置好真实沙箱；重解压后需再双击一次。不要单独运行旧的SandboxLive exe。旧live1392与mock202是两本账，不悄悄混账/相加。
> * **小铺返回按钮显示**：旧ShopCanvas用match=0.5折中缩放，16:10逻辑宽仅~1822，但CloseShop固定x1640..1890及右栏内容到1892被裁出院；实查1600×1000第4档充值卡与右下版本文字也会裁。修复为小铺独立Canvas按宽度适配(matchWidthOrHeight=0，完整1920逻辑宽整体等比缩小)，CloseShop改同心右上锚定(-28,-96)，保持250×48原样式/右留白。其余页面不改缩放。
> * **最终构建**：IL2CPP Succeeded错误0，GameAssembly.dll=`42c8ade82d0ce8e7f0cfb3861ad558143b48e0a83271bbb2f8cc2b518df49a7e`；PayServer仍v1.2.0/api3未改。成品exe在1600×1000真实16:10 + 真实沙箱配置/旧live账本副本隔离测试：exit0 RESULT PASS 9/9 CHECK_OK异常0；CloseShop屏幕四角x1368.3..1576.7/y880..920全在屏内，文字pref121.2×20.4<226可用宽，按钮可接收射线，真onClick后店铺关闭回主菜单；全部active按钮7/7完整（含最右第4档），版本文字右边界1550<1600；界面实际显示“模式：支付宝沙箱”并同步钱包1392。原mock配置1920×1080回归也PASS9/9、异常0。证据`星轨疾行_回合276_1600x1000真实沙箱全栏与返回按钮完整.png`、Tools/ShopLayout_Sandbox_result.txt/Player.log与Mock_*、回合276报告。最终包224文件/261,297,632 bytes；精确新哈希见111/最终包哈希.txt。

> **2026-12-28 回合275·修掉每次退出关卡回主菜单都弹出的无字空圆角辉光框（历史；退关空提示修复保留）**
> * 用户截图确认：导航栏下方宽约1050的深色圆角空底板+金色辉光，无文字、影响观看、每次退关复现。根因是`MainMenu.BuildUiManager`初始化`ToastPanel`时调用`ShowMessage("")`；该方法把空串也当消息，SetActive(true)并把CanvasGroup.alpha从0设1、计时1.8s+淡出≈2.1s。每次退关重新加载MainMenu→Start→BuildAll→BuildUiManager，便再次点亮；不是视频/广告/称号/联机或用户操作。
> * 修复：`MainMenu.BuildUiManager`只AddComponent/OnBuild后调用`toastPanel.Hide()`，不再用空消息预热；`ToastPanel.ShowMessage`入口若null/空串/纯空白则清空并Hide，绝不够亮底板/启动计时。真实非空提示仍正常显示与自动淡出；普通MainMenu.ShowToast及GameHud有字提示未改。
> * 最终IL2CPP构建Succeeded错误0，GameAssembly.dll=`9a948c1abbc3e3e0c47493761b1f6898127d2ec64940a77944761402f89ef29f`。最终exe LT_TOAST_SELFTEST=1 exit0 RESULT PASS 15/15 CHECK_OK 实异常0。实际流程：主菜单初始ToastPanel隐藏/alpha0；调用非空文字正常显示且2.8s后已淡出隐藏；空串与纯空白请求都被忽略；真点StartBtn进关→实际gm.TogglePause→找到并点击真实“返回主菜单”按钮→SceneFlow回新MainMenu：仅1个ToastPanel且active=false alpha0、时标1，旧bug应持续约2.1秒，返回后0.5s及约1.25s仍隐藏，整屏截图干净。最终构建旧UI/四插件回归exit0异常0。
> * 证据：111/Tools“星轨疾行_退关空提示修复_01…04”（01初始干净、02非空提示有字正常、03真实暂停退关后无框、04等待1.25s仍无框）；Tools/ToastReturn_result.txt、ToastReturn_Player.log；报告`星轨疾行_回合275_退关空提示框修复报告.txt`。本包包含回合274称号金徽章与小物切换，最终登录/广告/商店测试均沿用之前证据；正常启动不创建环境门控自检。

> **2026-12-25 月相商城扩展（历史）**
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

> **2026-12-28 回合274·修复商店三件永久装饰没地方切换：绒月兔可携带/收起，两个称号可互切/取下并即时生效（历史；称号徽章和装饰切换保留）**
> * 实查目录：唯一进关跟随挂件是「星屑旅伴·绒月兔」；另两件是称号「绒月旅人」「星灯收藏家」。旧版三件已拥有后全是无回调灰按钮“已收入小铺衣柜”，兔只要拥有就强制显示，称号按固定月优先，没有任何穿戴/切换入口。
> * 新增`ShopWardrobe`账号级外观偏好（`Shop.Equipped.Companion=bunny|none`、`Shop.Equipped.Title=moon|star|none`），读取时核验所有权；旧档保留原默认：拥有兔默认携带、同时拥有两称号月优先。未购不可用，不扣月相/不丢所有权、不改PayServer账本和数值。
> * 小物杂货卡片：绒月兔已拥有显示绿色“✓ 伴游中·点此收起”或紫色“携带绒月兔伴游”；称号显示“✓ 佩戴中·点此取下”或“切换佩戴此称号”。实际点击可月→星→取下→星/月来回切；购买成功自动佩戴；`ShopAccount.EquippedTitle`/角色页立即读当前称号。`ShopCompanion`在关卡内按携带偏好显示或隐藏SpriteRenderer；收起仅隐藏，不拆角色物理、无自身碰撞/刚体/伤害。
> * 最终IL2CPP构建成功0错，GameAssembly=`b19f284aca935f48a95a72482b06f5c0a772ebd553d14783ff0f914faaa803fc`（回合274首版hash a820…为历史）。最终exe隔离临时存档/临时钱包三件全拥有：首进程21/21 CHECK_OK PASS exit0，实际点按钮切称号/取下/恢复、收起兔；关角色页新增醒目金色独立徽章“我的称号 / TITLE ✦星灯收藏家✦”并注明小物杂货可切换，无旧绒月旅人；真实进关渲染器enabled=false。第二全新进程同存档恢复preferences并读到兔收起+星称号；重启角色页徽章仍显示星灯收藏家；实点重新携带后真实关卡渲染器enabled=true，画面可见角色右侧兔挂件，11/11 CHECK_OK PASS exit0。全程月相170、复活血1、所有权均未变，异常头0；旧UI/四插件回归exit0异常0。
> * 证据9截图：`星轨疾行_小物切换_01…09`（04为角色页右下醒目金色称号徽章，09为重启后持久显示）；原始结果`Tools/ShopWardrobe_first_result.txt`、`ShopWardrobe_verify_result.txt`、日志；报告`星轨疾行_回合274_小物切换修复与实测.txt`。游戏实际旧账本只有绒月兔与星称号；测试用临时钱包让三件全拥有以验证全部切换，未改真实用户存档/云。
> * 边界：这是三件在售永久装饰（1跟随挂件+2称号）的切换修复，没有虚构另外两个跟随宠物；如“三个道具”指三种跟随造型需另定义三件商品及资产。

> **2026-12-28 回合273·修掉“玩完返回主菜单掉登录 / 已同步却进不去账号”＋领满3张后仍可看广告、只是不发奖（历史；登录/广告修复保留）**
> * 真实日志定位：你机器上的`Player-prev.log`记录云存档`conflict`（本机rev733、云端已到740）→SceneFlow回主菜单后`ShowLogin`；随后两次`共享账号已连接xinyi rev740`仍停在登录面板（用户截图），`Player.log`另一会话同步741→745证明账号/云端本身可用。两处是独立根因。
> * 修复1（CloudAccount/MainMenu）：上传冲突或令牌失效只暂停云同步，不再注销本机登录；`RestoreSessionOnStartup`不再把`SaveStore.CurrentUser`清空。MainMenu.Start归一`timeScale=1`，设置页明确显示“云同步待重验（本机进度保留）”，可在设置→退出登录→重登恢复同步。冲突时本地未同步进度保留；重登按云端权威覆盖本机缓存，未声称字段级自动合并。
> * 修复2（LoginPanel）：成功提示关闭由缩放`Invoke`改为`Time.unscaledTime`真实时间；timeScale=0时仍0.5真实秒关闭，关闭前禁止重复提交。另补登录/重登/退出后立即刷新星轨补给站、商城入口文案（旧截图中“请先登录”会残留）。
> * 修复3（RewardAdModels/RewardAdStation）：新增`rewardEligible`、`WatchedNoReward`。今日3/3领满或未登录仍可点“观看广告·今日仍可看”，确认页/播放底栏/退出确认/结果页都明确本次无奖励；满额第4条及以后真实VideoPlayer可播放完整15秒并照常轮播，但不创建pending、不调用领奖接口、不发卡、不增加次数。正常三条奖励与每日上限/幂等完全不变。
> * 最终构建IL2CPP成功0错，GameAssembly=`19064c10d7cc20bc867d7e4e6215c96fc7c85bb2e3549fc0ceecd33c23369ffd`，PayServer仍v1.2.0/api3不再改。最终exe登录回归20/20 CHECK_OK PASS exit0：冻结时标下真实登录0.5秒关页进入；触发conflict后本地仍xinyi且可读本机进度；真实SceneFlow返回主菜单未弹登录、时标恢复1、设置显示待重验；重登后存档上传成功rev52/conflicts1。广告回归35/35 PASS exit0：三条奖励后卡仍5→6→7→8、claimed3；第4次仍真实播放15.000s→WatchedNoReward、完成3→4、发奖保持3、next0→1、卡8、claimed3、pendingfalse、LastReplynull，临时服务端仍只3回执。第2独立进程新缓存重登领满仍真实无奖播完，completed1/granted0/cards8，PASS。旧UI/四插件回归exit0异常0。
> * 详细根因、真实日志证据、修复、复现建议与边界：`星轨疾行_回合273_登录掉线与无奖观看修复报告.txt`；架构状态机文档已更新；截图新命名：登录修复01–05、广告实证01–19（旧的限满阻断截图已移除）。成品/总包哈希以更新后的111/最终包哈希.txt为准。

> **2026-12-27 回合272·星轨补给站：三条原创15秒广告轮播 + 看完赠1张复活卡 + 每日上限3 + 中途退出警示/不发奖 ＋ 框架模块落地（历史；广告限满后的观看规则已被回合273修订）**
> * 新增 `RewardAdStation`+`RewardAdFlow`+`RewardAdModels`+`RewardAdAccount`：主菜单左上“▶ 星轨补给站 0/3”入口；补给站三张缩略卡、当前下一条金框；观看前确认页/播放底栏/退出确认/取消结果/到账结果/超限提示全链路。真实VideoPlayer原生播本地H.264+AAC，15.000s、450帧；只有真实到末帧才调用领奖，显示倒计时/进度条和剩余秒数。
> * 三条原创影片在 `Assets/StreamingAssets/Ads`：①《霜境来信》冰青国风像素霜绯·雪巫剑姬，idle→招牌四帧连动+霜枝/雪/风声/钟琴合成配乐；②《破晓星轨》复古未来霓虹网格落日+实机无尽截图屏幕+三项玩法信息+合成synthwave鼓/低音/琶音；③《三幕灯火》漆红金线三折屏风，三套真实主题主菜单做柔焦底，圣诞雪光/跨年烟花/新春梅瓣三幕，配钟琴/烟花/五声拨弦。全部自产素材/字体成片/合成音乐，无外部广告片或品牌。
> * 奖励闭环：PayServer升v1.2.0/api3，新增回执账本`adRewards`与 `/api/ads/status`、`/api/ads/revive-reward`；完成视频→每账号每天最多3次各原子+1复活卡；同requestId幂等不双加；不同账号冲突409；第4次daily_limit不发卡；跨登录/本地缓存清零仍受服务器3张上限。最终server SHA-256=`7391a5f2…541a866`。
> * 真实最终exe测试：初始卡5/claimed0；中途看3.13s→退出确认暂停→继续恢复→确认退出仍5/0/0且无pending，并弹无奖励说明；三条依次真实播到15.00s后卡5→6→7→8、claimed0→1→2→3、next0→1→2→0，每条reply rewarded=true/repeated=false；第4次只弹上限、不开视频、不加卡。第二次独立进程换新本地存档：服务器status把0缓存刷新为3/3、卡8，点观看即上限拦截无播放，RESULT PASS。UI/四插件综合回归exit0、实际异常头0。
> * 框架模块：真实接口策略 `IRewardAdProvider`→`BundledRewardAdProvider`，纯状态机RewardAdFlow，适配网关RewardAdAccount/ShopApi，事务仓库PayServer，UI RewardAdStation；文档《星轨疾行_框架模块_架构设计与验收.md》列分层图、类职责、状态图、模式对应与扩展指南。详细验收《星轨疾行_广告与框架模块验收报告.txt》。
> * 最终GameAssembly.dll=`1c40c6da16c3404b103a661f43125949cc507c49bea5c606e520292ffe0dd013`。生成器 `Tools/AdVideoGenerator/generate_ads.py`+原始素材可复现；成品MP4在数据目录与外置证据，Hash见111/最终包哈希.txt。边界：本地演示广告不是真实外部广告平台投放/无广告收入；合成配乐经波形/编码/时长检验，自动测试不代替人耳听感评审。
> **2026-12-27 回合271·全服排行榜 HTTP 404：旧版 PayServer 占端口导致误判已就绪 → 协议级兼容检测 + 自动启用相邻端口新版（历史；修复与测试仍保留）**
> * 截图根因不是榜空/没提交/服务器路由没实现：本机有旧版 `D:\UnityProjects\PayServer_SandboxLive\LumenTrailPayServer.exe` 占着47810；它的 /health 返回200 version1.0.0无api，但没有 /api/endless/*，实际POST /api/endless/top=404。旧客户端仅凭health 200以为已就绪，跳过随包新版。单独运行随包新版在同一数据上返回top 200/total2，故是陈旧进程版本错配。
> * 修复：PayServer升v1.1.0 /health api=2 + capabilities leaderboard_v1（现有账本/商城/订单/全服榜路由兼容不变），重编译随包服务hash `2fcb52bf…a8a442`。LocalPayServerHost只把service正确且api>=2当就绪；默认47810被不兼容旧版占时不杀用户进程，自动探测/拉起47811..47829的随包新版，ShopApi.RuntimeEndpoint仅本进程临时切换，不写存档不劫持远端；干净环境仍默认47810；404错误回退也有明确中文诊断；并发预热有保护。
> * 最终exe实测：旧版占47810时自动选 `http://127.0.0.1:47811`，api2 ready，真实调用EndlessLeaderboard.FetchTop返回ok=True,total=2,entries=2；旧进程保持原PID/原端口未被误杀，新服务随游戏退出不残留。关闭旧进程后干净启动回到47810、fetch同样ok、自动退出。该机器已停止确认的旧测试服务；最终GameAssembly=`4eaa636d71673f75685986d3438464a14ecccbad33c9b67b1807fef4474a523d`，工具/UI回归pass、异常头0。
> * 证据：111/Tools《星轨疾行_排行榜HTTP404根因与兼容修复实测.txt》＋星轨疾行_排行榜修复_*实测.txt/玩家日志；Tools/LeaderboardCompat_*。详细交付哈希见111/最终包哈希.txt。
> **2026-12-27 回合270·联机角色/光点/敌人/Boss状态统一 + 共享血量取高 + 光点可见性提升 + 单人/联机最近光点指引（历史：角色/光点/Boss/血量修复仍保留；最新版已含回合271排行榜兼容修复）**
> * 角色：房主CurrentIndex+联机页Player2Index为唯一固定名单，WELCOME下发；客人本地英雄用分配角色（HeroController.Awake），房主/客人的RemoteHero各显示对方正确角色；联机中玩家2选择双向cr/crq同步。实测房主Current=0阿跃3心、分配Guest=4琳奈(xingrong)4心、客人本机选2但实际localHero/Sprite=hero_xingrong_idle；房主remoteIdx4/Sprite hero_xingrong，客人remoteIdx0/Sprite hero_ayue。两端maxHearts=4,hearts=4。
> * 光点/灯芯：旧本地各自加分再无ID广播导致重复。现LanWorldSync按稳定初始位置ID映射；房主批准逐件各记一次，客人先请求w:dr→宿主确认w:da；重复请求/并发不重计。实测12枚全部拿完：两端Dust=12、dustAlive=0、collectedDust=12（非20+）；中途重复已确认d0仍2/2；灯芯1/1也同步。单人无WorldSync走原本地收集。
> * 普通怪： beetles/moths稳定ID；本地Die发w:k:id，对端仍活着则真实执行一次击败并无回声；两端同时命中也幂等。实测房主杀beetle0→客人kills1/beetles3且IsDefeated；客人杀moth0→两端kills2/beetles3/moths0。
> * Boss：客人Boss为房主镜像（Kinematic不AI不本地扣血），房主20Hz快照剩余踩踏/护体/出招/击败/位置。客人踩→w:bh请求→房主权威扣；拒绝回快照。实测客人先踩后两端rem5→4，房主再4踩rem3→2→1→0，两端最终defeatedTrue,bossRem0,enemiesKilled3,可见击败提示。
> * 光点可见性仅改LumenDust运行期：亮核心约1.38倍、原halo放大增亮、新64px暖金外晕、轻量点光；数量/碰撞/收集逻辑不变。Pickup.cs与LuckyReveal.cs完全零改动：任何版本幸运方块的贴图/颜色/45°旋转/浮动/开箱样式原样未动。
> * NearestDustGuide：GameManager所有闯关（单人与双人）添加，右下角金边徽章箭头实时向最近未收集LumenDust并显示距离；收掉自动换目标，全收完隐藏。实测单人初距5.01→拾取后Dust0→1/alive12→11/目标切换距离11.09，SOLO PASS；联机房主/客人初均显示目标alpha1.0，12枚收完两端alpha0。无尽模式无需改动。
> * 最终IL2CPP构建成功；最终GameAssembly=6cd046020948f1f34b4af2918ca2e5b31a47c35316914dc1fd8fbd282002a7ae。真实双进程关卡实测host/client均PASS、0异常；UI综合回归通过。非两台实体PC，自然普通怪AI仍各端模拟后事件收敛，通用Pickup道具同步不在本轮范围；幸运方块样式未动。证据与详报111/Tools《星轨疾行_联机世界一致性与光点指引实测.txt》。
> **2026-12-27 回合269·局域网两机连不上排查与修复 / 双开联机测试bat / 关卡页解锁提示重叠修复（历史：联机发现与关卡提示修复仍有效；已被回合270世界一致性扩展）**
> * 客户端截图“未找到房间”是UDP发现层未收到应答，并非已拿到IP；房主显示已建房只证明本机监听。旧设计只靠单向广播、被动接收且可能优先选虚拟网卡源；旧防火墙脚本绑定具体exe路径，换解压文件夹即失效。无法远程替你判断第二台PC具体是防火墙还是AP隔离，已同时改软件与脚本。
> * LanNetwork：新增房主UDP47778主动查询应答；客户端每个本机地址独立绑定临时端口向对应子网广播，回复为已发UDP的回包更易通过客户端防火墙；保留350ms旧广播兜底。回复源优先→包内实体网卡优先候选→虚拟备选，逐地址TCP尝试每地址2秒。碰到UDP无应答、已发现但TCP不通分别给准确提示，不再一律“检查IP”。退出时关线程避免日志空引用。原TCP/握手/热更校验/20Hz/血量/最多2人协议未改。
> * 防火墙脚本改按端口放行（入站TCP47777/UDP47778，remoteip=localsubnet，不绑exe路径）。两台电脑都必须右键管理员运行新版「启用局域网联机防火墙.bat」一次；若已放行仍失败，重点查Wi-Fi AP/客户端隔离，可先换手机热点。
> * 新增「双开联机测试.bat」：同目录双击开两个成品窗口；第一房主普通启动，第二仅自身设LT_TEST_CLIENT=1测试客人。第一窗口创建记4位号，第二输入同号加入，再到第一点开始。中文步骤正常，实测启动2进程且stderr0行。普通单开不启用回环测试。
> * 最终exe真实验证：关闭回环并过滤虚拟网卡，同机两个独立进程只走实体地址10.100.89.139，UDP主动查询/应答发现成功、两候选顺序正确、TCP连接、ping与双向事件均通，两进程connected=True,playerCount=2,remoteHot=1.0.7,bad=0；截图双方连通状态。无房主输入9876按预算约3秒失败并明确UDP/防火墙/AP提示；状态框加高到50容纳两行44高文本，距输入与按钮各6px不重叠。边界：不是第二台实体PC跨机验证；用户需在两台各运行一次管理员脚本。
> * 关卡页同类Toast：旧y818..862盖开始按钮830..892。仅Levels页移到无尽按钮底970与页脚线1010之间的y973..1007，1100×34字体24；最终exe自检真实点锁定关：start830..892、toast973..1007、prefH26，无交。所有四插件/商城/图鉴/旧LAN修复保留，最终exe综合自检badCount0。
> * 最终GameAssembly hash033653c0…256a0f；exe仍5b7d85…0d7a。工具与报告：111根目录双开bat、防火墙bat、说明；报告《星轨疾行_局域网联机修复与双开实测.txt》；成品证据星轨疾行_局域网修复_成品exe_*、星轨疾行_关卡页_*。
> **2026-12-27 回合268·局域网联机页 Toast/玩家2面板重叠修复 + 间距和P2能力提示（历史：联机页安全落位仍有效；已被回合269主动发现与候选连接增强扩展）**
> * 截图中盖住底部角色面板的大黄字是无效房号Toast。原Toast逻辑x580..1340,y(top)818..862，与P2Panel x530..1390,y820..924相交760×42，盖住标题/切换按钮/角色名。现在仅LAN页移至面板下、页脚线上方的留白带：anchored(0,-438)、1160×60、字号24；实测x380..1540,y948..1008。P2底924→Toast顶948留24；LanBox底942→Toast顶948留6；Toast底1008→FooterLine顶1010留2，文字实际高26不贴线。其它页面Toast原落点不动。
> * 同时修：RoomCode底462与IpHint原顶458重叠4→IpHint下移到470..494，留出上行8/下行12净空；P2标题右边732与原左按钮730相交→按钮右移8至738..790/800..852，按钮间距10、距标题6、距名字18；P2Hint原来Find("Hint/P2Hint")永远为空导致能力提示从未显示，改持有真正Text引用，现在名下方显示「二段跳」等，名字底870→提示顶876留6。
> * 真实PlayMode与最终IL2CPP exe自检均确认：最终exe尾部LAN p2=x530..1390 y820..924 toast=x380..1540 y948..1008 fontSize24 prefW576 prefH26 p2Hint='二段跳'；badCount0。输入四位数字房间号/创建加入/TCP-UDP/热更版本核验逻辑零改动。
> * 最终GameAssembly新哈希b6893bda…2faa39，exe仍5b7d85…0d7a。证据：111/星轨疾行_联机页_修复前_错误提示压住玩家2面板.png、…_修复后_正常.png、…_修复后_错误提示安全落位.png、…_成品exe_错误提示安全落位.png，报告《星轨疾行_联机页UI重叠修复与实测.txt》。
> **2026-12-26 · 星轨疾行 · 无尽跑酷 + 全服排行榜（最新，新增独立场景）**
> * 主菜单底部新入口「∞ 星轨疾行 · 无尽跑酷」→ `Assets/Scenes/LumenTrail_Endless.unity`。自动向右奔跑、程序化无限连续轨道、最高约2.18倍距离提速；自动跑酷不依赖方向键。
> * **直到生命归零才结束**：付费角色4心/其余3心；撞到未躲开的星障只扣1心+1.35秒短暂无敌，余心继续；连续轨道无掉坑即死。荆棘低障跳跃躲；紫粉悬闸滑铲/下蹲过；橙色碎障用冲刺（Shift/L）直接撞碎不扣心；不冲刺硬撞才扣心。
> * **光屑 +10分 / 光点 +50分**；积分 = 距离(m) + 光屑×10 + 光点×50；HUD显示生命图标、积分、距离、数量、速度、历史最佳。个人最高分/距离存当前账号。
> * **全服排行榜（真实服务端）**：扩展现有 `LumenTrailPayServer`（`/api/endless/submit`、`/api/endless/top`），数据写 `pay_data.json` 的 `leaderboard`；服务端重算积分、每人只留最高分、全量排序 Top N。游戏中右上「全服排行榜」随时可看，结算自动提交并显示「第 N / 总人数 名」；面板显示前10名、明细、本人名次并高亮本人。不是本地假榜。
> * “全服”范围：同一个 PayServer 实例的所有客户端共享榜单；出厂配置只绑本机127.0.0.1，跨电脑/公网需把 PayServer 部署到共享地址并让客户端用 `LUMEN_PAY_URL`/全局键 `LumenTrail.ShopEndpoint` 指向它（不携带任何真实生产密钥）。当前按用户名记榜，信任客户端上传的距离/收集数量，非电竞反作弊。
> * 新代码：`EndlessRunner.cs`、`EndlessLeaderboard.cs`、PayServer 两接口、MainMenu 入口、EndlessSceneBuilder（场景）；HeroController仅加无尽速度缩放/IsDashing，既有玩法不变。真实 Endless PlayMode 23/23、独立 PayServer 三用户实测与最终构建/包校验见 `Tools/星轨疾行_无尽跑酷与全服榜_验收报告.txt`、`Tools/星轨疾行_无尽跑酷_真实PlayMode实测.txt` 与111截图/哈希。

> **2026-12-27 回合267·四个开源插件按克制幅度实装：PrimeTween动效 / UIEffect微质感 / UIParticle到账星屑 / F9 Ingame Debug Console（历史：四插件仍有效；已被回合268联机页修复扩展）**
> * 固定依赖写入manifest/lock：PrimeTween1.3.3、UIEffect5.15.2、UIParticle4.15.1（稳定版非preview）、IngameDebugConsole1.9.1，全部OpenUPM；Unity解析与IL2CPP构建成功0错。仅UiPolish.cs/DiagnosticConsole.cs新增视觉旁路，MainMenu/ShopPanel少量调用，未改支付/账本/联机/关卡/存档规则。
> * PrimeTween：切页内容0.16s淡入；进商城整体0.72→1仅0.16s+卡片≤2.5%微缩放交错；到账钱包胶囊一次+4.5%短呼吸；图鉴28项淡入后alpha全1/scale误差0。
> * UIEffect：所有未解锁图鉴底图灰度（当次锁定4张，数量随进度变化）；仅首充按钮边缘一次约0.72s浅金暖白呼吸（edgeWidth.03→.095→.03，到点None，不循环）。试过Transition.Shiny和窄角Edge但会不可见/两段白块，均已否决。
> * UIParticle：仅钱包points真实增加时14颗暖金星屑0.42–0.72s，1.1s自动销毁；实测2帧后14存活注册、截图可见、1.6s后burst不存在。不常驻、不拦截点击。
> * IngameDebugConsole：默认隐藏、无悬浮球、无弹窗，仅F9手动开关；实测activeEventSystems=1、popupEnabled=False。为中文日志随包Noto Sans SC子集594KB（OFL）供TMP fallback，编辑器和最终IL2CPP成品均cjkFallback=True、缺字警告0；不改变原UGUI字体。
> * 最终GameAssembly新哈希b6893bda…2faa39；打包后的最终IL2CPP exe内部自检（仅环境变量LT_POLISH_SELFTEST=1启用）实测 theme1.0.7、Diagnostics ready cjkTrue popup off activeES1、PrimeTween到账scale1.008→1、28组淡入完成alpha1/scaleErr0、灰度覆盖全部未锁定条目（当次自检8张）、UIParticle14颗注册并在1.65s销毁、F9显隐正常、Player.log无异常/缺字/粒子警告；全部证据图/报告在111与包内，三个插件视觉作用点见《星轨疾行_四插件克制增强_实测与幅度清单.txt》。
> **2026-12-27 回合266·图鉴成就页加纵向滑轨/滚轮并遮罩溢出，不再压住底部键位提示（历史：图鉴滑轨仍有效；已被回合267四插件克制增强扩展）**
> * 根因：CodexBox固定650高却直挂全部条目；图鉴共21条→3列×7行，最后行底724溢出74px，绘到下面压住全局Hint/Keys。成就7条本身可容纳，两栏现放同一个滚动区。
> * MainMenu.BuildCodexPage新增ScrollViewport(逻辑1392×500，RectMask2D+可射线Graphic+ScrollRect vertical/Clamped/sensitivity36)与ScrollContent(高642，Ach7+Codex21=28子项)，成就/图鉴两栏一起上下滚；标题/列头/存档提示固定。右侧常显10×500轨道+金色可拖Handle，BottomToTop，Scrollbar绑定ScrollRect并支持滚轮/按住拖动。视口底在设计坐标161，高于底部Hint/Keys，Mask确保溢出不再与键位重叠。
> * 真实PlayMode+1.0.7主题实测：Scrollbar.size=.7788、Handle顶部271.6..661/中部216.3..605.7/底部161..550.4；底端最后一行卡片y179..263完整在视口内且底留18px；顶部时外出内容被裁切。三张截图111/星轨疾行_图鉴成就_滚动修复_1.0.7_顶部/中部/底部.png; 报告Tools与111《星轨疾行_图鉴成就滚动修复与PlayMode实测.txt》。临时探针已删除。最终GameAssembly新哈希b6893bda…2faa39，exe5b7d85…0d7a。最新ZIP/RAR含112文件。
> **2026-12-27 回合265·月相商城「返回主菜单」与下方横幅重叠修复（历史：商城间距仍有效；已被回合266图鉴滚动修复扩展）**
> * 实测坐标：CloseShop y96..144 与 Content/Banner y140..252 垂直重叠4px。ShopPanel.cs 仅将 Content 顶140→154、高度790→782，ClearPage pageRoot高度同步782；顶部钱包/返回按钮位置和所有功能不动。现在上方按钮底144与内容顶154留10px，内容底936在Notice y938前；三页最高底边772/704/776<782无裁切。
> * 用真实MainMenu→ShopPanel.Open在PlayMode安装热更1.0.7（overrides24）分别截图月相充值/角色橱窗/小物杂货，三页均无重叠或裁切。证据111/星轨疾行_月相商城_修复后_1.0.7_月相充值.png、…_角色橱窗.png、…_小物杂货.png及报告《星轨疾行_月相商城UI重叠修复与三页实测.txt》（Tools与111与包内）。最终GameAssembly新哈希b6893bda…2faa39，exe5b7d85…0d7a。请使用最新ZIP/RAR解压，旧包仍旧坐标。
> **2026-12-26 回合264·支付宝沙箱自动用正常默认浏览器打开（ShellExecuteW），不再白屏（历史：浏览器正常Edge打开仍有效；已被回合265商城布局修复扩展）**
> * 用户实测反馈：上版虽能弹出 Edge，却是 Low 权限独立 PayBrowserProfile 配置，一直白屏；手动粘贴到正常 Edge 可用。根因是独立 Low 配置渲染路线，不是订单/链接。此路线废弃。
> * 最终 ExternalBrowser 首选 shell32!ShellExecuteW("open", payUrl)，由 Windows 交给正常默认浏览器（正常 Edge 新标签）；失败再 explorer.exe URL→正常配置 msedge→Application.OpenURL，剪贴板仅最后兜底。
> * 最终 IL2CPP 新包实测：Player.log method=native-shell-open-url:ret=42；用户正常 Edge PID716 从「支付宝沙箱·支付返回 和另外2个页面」→「支付宝 - 网上支付 安全快速！和另外3个页面」，正常配置新标签加载真实沙箱收银台成功。真沙箱页面截图 111/星轨疾行_支付宝沙箱收银台_真实内容.png；报告第二十四节。GameAssembly 新哈希 b6893bda…2faa39，exe仍5b7d85…0d7a。请用最新 ZIP/RAR，旧白屏窗口可关闭；先运行原 PayServer_SandboxLive 服务再启动新游戏充值。
> **2026-12-26 回合262·修复 IL2CPP 下支付宝沙箱收银台不能自动开浏览器（历史：已由回合264更换为正常默认浏览器 ShellExecuteW；旧独立配置版会白屏）**
> * 漏迁根因：ExternalBrowser 仍用 System.Diagnostics.Process.Start，在 IL2CPP 下报 Native error=Success，造成下午 Mono 可用、最终 IL2CPP 包又退回剪贴板。已改 kernel32!CreateProcessW 直接启动 msedge 独立 profile；MainMenu 增仅诊断用 LT_EXTERNAL_BROWSER_SELFTEST_URL 入口。
> * 最终 IL2CPP exe 实测：真 SandboxLive 隔离副本生成真实 pending 沙箱订单（openapi-sandbox.dl.alipaydev.com HTTPS+签名 URL）；Player.log selftest ok=True method=native-edge…pid=97136；真实 Edge 独立 profile 主窗口标题「支付宝 - 网上支付 安全快速！」自动出现，无需粘贴。测试未付款、未改原始账本/目录。GameAssembly 新哈希 b6893bda…2faa39，exe 5b7d85…0d7a。请用最新 ZIP/RAR；真正沙箱请先启动原 D:\UnityProjects\PayServer_SandboxLive 的服务（包内 PayServer=供演示的 mock）。证据：111/星轨疾行_支付宝沙箱_自动打开浏览器_实测.txt 与 Player.log；报告第二十三节。
> **2026-12-26 回合259·HybridCLR 真 C# 代码热更落地：同一 IL2CPP exe 不重发，规则 0/12→0/8→5/5（历史：回合259仍有效；已被回合262浏览器修复扩展）**
> * 接入 com.code-philosophy.hybridclr 9.2.1；最终 Windows 客户端改为 IL2CPP（GameAssembly.dll + LumenTrail.exe）；热更程序集 LumenTrail.HotCode.dll 独立编译、不烘焙进 AOT/Data。
> * 真实规则：第一关集齐通关所需光屑数，由 LumenTrail.HotCode.HotRules.RequiredDust(levelIndex,builtinGoal) 决定；AOT 桥 HotCodeRuntime 下载/校验/Assembly.Load 后由 HybridCLR 解释执行；GameManager.RequiredDust 同时驱动 HUD 与 AllCollected 通关判定（不是只改文字）。
> * A/B 两个 DLL 不同：rule-1.0.1 → 8；rule-1.0.2 latest → 5；无代码→内置12；恢复→12。热更中心底部新增「应用最新代码热更（→5 光屑）」「恢复内置规则」，无需重装/重发 exe。
> * 实测：Unity 真实 PlayMode 14/14（HUD 0/12→0/8→5/5→8/12、AllCollected 真实翻转、篡改拒绝、UI 点击路径、冷重载）；最终同一 IL2CPP exe SHA-256 前后不变 5b7d85f7…e0d7a，Player.log 记录 HybridCLR AOT metadata OK 并 RequiredDust 12→8→5→12。证据：111/星轨疾行_HybridCLR代码热更_同一exe实测.txt、星轨疾行_代码热更_*_Player.log、星轨疾行_代码热更_B_HUD_5-5.png；开发说明 Tools/HotCode/README.md；报告第二十二节。
> * 最终真 IL2CPP 冒烟：GameAssembly.dll 8b1605fc…f7f8；默认无代码包启动后，.NET Process.Start 在 IL2CPP 不可用，已加 kernel32!CreateProcessW 兜底，实测自动拉起随包更新服务→发现1.0.7→关游戏服务退出。
> * 排行榜 PayServer 启动误报修复：IL2CPP 下 .NET Process.Start 失败，已改 kernel32!CreateProcessW 并主菜单预热；最终实测自动启动 PayServer、/health=200，退出时与 HotUpdateServer 一并退出。
> **2026-12-26 回合258·三主题主页整套 UI 换肤 + 局内主题氛围装饰（历史：三主题仍有效；已被回合259加入 HybridCLR 代码热更扩展）**
> * 按用户要求：不是只换少量图标。每版 1.0.5 圣诞星愿 / 1.0.6 跨年夜（2026→2027）/ 1.0.7 新春预告各有 1280×720 全屏主题主页背景、全局 UiKit 调色板（标题/导航/页签选中光效/面板/按钮/商城与热更入口/热更中心）、主题副标题；实际截图：111/星轨疾行_主菜单_1.0.5圣诞星愿.png、星轨疾行_主菜单_1.0.6跨年夜.png、星轨疾行_主菜单_1.0.7新春预告.png。
> * 局内自动加纯视觉氛围（sortingOrder -8，无碰撞）：圣诞雪花松星/暖金伯利恒星/冬青红果；跨年星焰/彩纸彩带/小时钟 22片；新春梅瓣/金梅星/桃花 18片；配合原有灯笼/幸运方块/光屑/光晕全部同主题。证据：星轨疾行_局内_1.0.7梅瓣氛围装饰.png。
> * 新增 HotUpdateTheme.cs、HotUpdateAmbientFx/Bootstrap；UiKit.ApplyHotPalette；每版美术键 20→24（+hot_menu_backdrop、hot_ambient_0..2），HotUpdateCenter.cs 也同调色。三主题与联机 4 位房间号规则保持，回合258 ThemeVisualProbe 真实 PlayMode 19/19；回合257 FinalHotLanProbe 20/20；详见报告第二十一节。
> **2026-12-26 回合257·热更新最终三主题（圣诞 / 2026→2027跨年 / 过新年预告）+ 联机4位房间号（历史：已被回合258主页整套换肤扩展，三主题仍有效）**
> * 用户修订：旧草案霜灯节/花朝巡行/星夜巡礼全部作废；最终只发 1.0.5 圣诞星愿、1.0.6 跨年夜、1.0.7 新春预告（各20美术键）。圣诞=松绿红金礼物/圣诞树/雪晶；跨年=午夜紫蓝霓虹、钟楼00:00、焰火彩纸、2027（无福/红灯笼/梅花/剪纸）；春节预告=朱红剪纸福字/福字宫灯/梅花/年礼盒/压岁币（无钟楼/倒计时/香槟彩纸）。
> * 联机改 4 位房间号：房主创建生成1000~9999码，UDP 47778 局域网广播发现→原 TCP 47777 连接；不再要求填 IP/域名。防火墙脚本放行 TCP47777+UDP47778。
> * 联机热更一致：HELLO/WELCOME 携带 HOT 版本；不一致（含旧队友）红字提示并禁用开始；关卡幸运方块/光屑/光晕/灯笼进场景就按当前热更层重新取图（已实机验证 1.0.7 在真实关卡生效）。FinalHotLanProbe 真实 PlayMode 20/20。证据：111/星轨疾行_热更新中心_最终三版截图.png、星轨疾行_联机页_四位房间号.png、星轨疾行_三版热更主题横幅_最终.png；详见验收报告第二十节。
> **2026-12-26 回合256·资源热更新底座（历史草案：三主题已由回合257最终三主题替换作废）**
> * 不改原大框架：新增 HotUpdateRuntime/HotUpdateCenter 独立模块；只热更 PNG 美术与活动文案（同 key 覆盖或新增 hot_event_banner），不加载远程代码/场景、不改数值/存档/账本/联机。基础内置仍 1.0.1，主菜单左上新增「热更新」胶囊入口。
> * 新版内容：1.0.2 霜灯节（冰蓝月币/霜灯/霜晶/雪灯芯/雪晶微粒+横幅）；1.0.3 花朝巡行（桃粉花灯/花瓣/花灯芯/花翎/桃粉幸运方块/花朝月币+横幅）；1.0.4 星夜巡礼（星屑/星辉/星夜提灯/星愿月币/星羽/星愿幸运方块+靛紫星图横幅，最新）。
> * 安全与交互：清单/整包大小+SHA-256/逐文件SHA-256/PNG解码预检，原子落盘；逐层叠加、可切换低版本（无高版本残留）、一键恢复内置、离线启动不阻塞；主菜单异步静默检查、热更中心显示三版更新事项与当前横幅。
> * 演示：ZIP 根带 HotUpdateServer（默认自动拉起本地 47899，也可双击启用热更新服务.bat）；探针真实 PlayMode 24/24；详见验收报告第十九节、111/星轨疾行_热更新中心_已应用1.0.4.png、星轨疾行_主菜单_热更1.0.4外观.png。
> **2026-12-26 回合253·支付宝沙箱打开浏览器修复（真正最新）**
> * 根因：沙箱服务/订单/支付链接都正常；Unity `Application.OpenURL` 经系统 Edge 转发时，日常 Edge 处于提升权限实例导致“是否重启”提示且无窗口，接口本身不报错。
> * 修复：新增 `ExternalBrowser`，直接用独立配置目录 `Application.persistentDataPath\PayBrowserProfile（LocalLow，带 Low 完整性标签）` 启动普通 Edge `--new-window <payUrl>`，绕过跨权限单实例转发；同时复制支付链接到剪贴板，游戏内提示可粘贴兜底。mock 模式不受影响。详见验收报告第十八节。
> **2026-12-26 回合247·星印缩小与无尽紧凑难度（真正最新）**
> * 协作星印视觉缩到约六成：crest .88→.57、pad 1.17→.82×.72、halo1.65→1.01、光柱高度2.6→1.72；同时降光晕/光柱亮度，保留高不透明星徽与触发碰撞；实机见111/星轨疾行_协作星印_缩小版实机.png。PlayMode实测尺寸通过。
> * 无尽段落更紧凑：len 27~22→25~20，主机关从段首+14~16提前到+7；第5段起每个机关段追加1~2个攻击点（间隔8.5）：地刺/木箱/甲虫后追加地刺，棘苔/低拱/雾蛾后追加雾灯蛾（滑铲/蹲行可安全过）；追加点无积分，每段仍1枚光点。六种段实测各3个攻击点、最大间距9.0，25/25。详见验收报告第十七节。
> **2026-12-26 回合246·解压时 PayServer 文件夹被占用（真正最新）**
> * 原因：自动拉起的 LumenTrailPayServer.exe 旧版不会随游戏退出，后台孤儿进程锁住 PayServer 目录，解压覆盖时 Windows 报“文件夹正在使用”。不是压缩包损坏。
> * 修复：PayServer 新增 `--exit-with-pid <游戏PID>`，LocalPayServerHost 自动拉起时传入；游戏关闭/崩溃后服务自动退出。手动 bat 启动仍常驻不变。已结束本机残留 PID 173900，弹窗可直接点“重试”。若仍占用：`taskkill /F /IM LumenTrailPayServer.exe` 后重试。详见验收报告第十六节。
> **2026-12-26 回合245·四充值角色招牌动作按人设彻底拆开（真正最新）**
> * 根因：上一版四人第2/3帧仍各画一条大斜刃、身体都是站姿；实测同帧跨角色整帧剪影 IoU 0.632、线条走向余弦 0.972。
> * 本轮（PaidActionArt.cs 重写）：琳奈=滑铲取粉→冲刺取青→腾空取黄→三色平射+棱镜（直线与喷漆）；心月狐=自己不动，开尾→狐影出→分形金雷→照心满月；清宵=站定，横弦→三层竖剑→心剑一线→归鞘；霜绯=凌空→踏雪地霜→V字霜蝶寻珍→收刃栖蝶。不再使用斜向弧形刀光。
> * 相似度：整帧 IoU 0.632→0.514；特效层跨角色 IoU 本版平均 0.028（几乎不重叠），走向余弦 0.972→0.783。
> * 局内特效同步拆开：新增 sigfx_beam/paint、sigfx_fox/bolt/moon、sigfx_sword/string/heart、sigfx_butterfly/frost/snow，四人不再套公共光环；真实 PlayMode 20/20。Buff/数值/帧数/资源名不变。图：111/四充值角色_新招牌动作_四帧设计.png、111/四充值角色_招牌特效层对照.png。
> **2026-12-26 回合244·无尽攻击与四角色动作重做（真正最新）**
> * S/C根因已改：旧版把 Crouch 也塞进 slidePressed，按S当然和C一样滑铲。现在只C触发slidePressed；S/↓按住=持续蹲行（48%速度，稳定钻低拱/蛾翼下，不能过棘苔），C=1.75倍短促滑铲（过棘苔/低拱，有收势与冷却）。PlayMode实测S→IsCrouching=True/IsSliding=False，C相反。
> * 无尽新增两种动态攻击敌怪（复用五关苔甲虫/雾灯蛾4帧美术）：第7/8段固定先教学后随权重出现；苔甲虫地面巡逻±0.42格，Shift冲刺可撞碎/跳踩弹起、侧碰扣心，击破计slainCount并星火toast；雾灯蛾低空波浪巡飞，S蹲/C滑从翼下过或Shift冲刺击落；攻击段占比旧71%→84%，两新敌合计32%；积分公式不变，仍每段1光点且只在对应解法路线。结算增“击破敌怪”。PlayMode 9/9（生成/移动/rect跟随/击破回调/资源）。
> * 四名月相充值角色招牌动作重做：旧WWSignature/PSwordSignature共用同一组全身绕轴旋转模板是根因；新增PaidActionArt.cs四套独立四拍——琳奈压枪蓄色→侧滑连射→腾空三棱镜→落地溅彩；心月狐聚狐火→踏月跃→分形双狐影→落月金弧；清宵按剑听弦→拔剑升龙→一线横断→归鞘；霜绯踏雪点刃→迎风上挑→垂霜下劈→收刃蝶起。16张96×120 PNG重烘焙，资源名/动画/Buff不变。图：111/四充值角色_新招牌动作_四帧设计.png。
> **2026-12-26 局内体验修订（真正最新）**
> * 全服榜报 Cannot connect 的原因：默认端点本机127.0.0.1:47810的随包LumenTrailPayServer没被旧版游戏启动。新增 LocalPayServerHost：回环端点先GET /health，未起就自动启动同目录 PayServer\LumenTrailPayServer.exe 等健康后照常走真实/api/endless/top|submit；非回环不碰、不伪造榜。中文失败指引提供手动bat后备。隔离副本+测试端口实测自动拉起→提交243分→回读成功。
> * 合作印记不再是普通木板 platform_thin_m：五关全部8处 CoopSwitchPad 运行时换成大型发光「协作星印」——脚下金青星盘coop_sigil_pad+悬浮双环星徽/双翼coop_sigil_crest+柔光柱，待踩暖金、踩亮/印记点亮青绿，浮动呼吸旋转；原Trigger/switchId/联动不动。提示文字统一为协作星印。真实PlayMode 41/41。
> * 局内左下新增角色详情小卡（五关+无尽）：显示角色名/称号/能力摘要；鼠标悬停展开完整详情（生命/跳/跑速/冲刺倍率、常驻专属特性、按E招牌动作、招牌Buff名称秒数完整效果、当前尚未使用/剩余秒/已结束的实时状态）。覆盖8位角色真值，不改变任何角色数值。
> * 无尽不再堆无法全拿的光点：每段恰好1枚光点且积分只放在该段必做动作/平台上（平台低台4或5光屑+1光点、地刺弧线5+1、滑铲/蹲行低位5+1、木箱冲刺线7+1）；额外木板改柔化無碰撞无积分的远景栈道。最高提速由2.18倍降到1.42倍（1800m满速），拾取半径放宽到1.05/1.50。HUD改「光屑 已收/已遇到」「光点 已收/已遇到」；整段全收立即“完美段落”轻提示并累计 perfectChunks，结算显示完美段落与漏接枚数；漏了照实进分母、少分。真实PlayMode 10/10。详见报告第十三节。
> * 五关专属天空/远景重做（同日，真正最新）：删除五关共用 cloud_0/1 换色方案，ParallaxBackground 改为五套独立主题舞台，新增 StorySkyArt.cs 30种素材。L1苔径=巨树剪影+树冠垂藤+雾带+萤火；L2风廊=落日+风切云/风痕+风车+纸鸢+归鸟；L3高塔=月牙+星座+钟楼群+流星；L4裂缝=三层极光帘+冰峰+裂隙+冰晶+落雪；L5熔心=火山+熔岩+火山灰云+余烬。五关主题根实例34/31/26/43/50个，旧cloud_0/1出现0，素材签名互不重复，真实PlayMode 25/25。五关实拍已替换为五关主题_L1..L5.png；详见验收报告第十二节与 Tools/星轨疾行_五关专属天空与视差_真实PlayMode实测.txt。
> * 新拾取物美术同步五关（同日，真正最新）：全五关 `LumenDust` 全部改用三帧24×24星晶 `endless_dust_0/1/2`＋径向柔光；全五关 `Wick`（灯芯，每关3枚的高阶光点）全部改用三帧40×40曜光星核 `endless_light_0/1/2`＋柔光；GameHud的光屑/灯芯图标与Codex图鉴也换新。保留原碰撞/收集/计数/磁铁/S评级与关卡布局。真实PlayMode依次跑五关25/25：光屑12/11/15/10/13、灯芯各3全部新帧三帧轮换、100%带柔光，HUD图标正确；111新增五关拾取物_L1..L5.png实拍。详见验收报告第十一节与 Tools/星轨疾行_五关拾取物同源美术_真实PlayMode实测.txt。
> * 拾取物像素美术重绘（同日，最新）：回应“旧光点/光屑贴图太丑”。光屑改为三帧24×24棱面星晶 `endless_dust_0/1/2`（深梅描边、四象限琥珀切面、白热高光、青蓝折射、小星点）；光点改三帧40×40曜光星核 `endless_light_0/1/2`（层叠柔金大光晕、四向柔芒、橙金到白热切面、青蓝折射、8颗旋转星子）；新增径向柔光 `endless_halo_32/64` 呼吸层；真实运行动画呼吸/微旋，全场景旧圆点0个。真实PlayMode拾取美术探针9/9：新三帧齐全/Point、424尘+64点帧实例、实际拾取+2尘+1点=+70分、木台落脚通过。旧丑图已移除，新实机图已重拍。详见验收报告第十节与 Tools/星轨疾行_精致拾取物像素美术_真实PlayMode实测.txt。
> * 场景增密修订（同日，最新）：回应“每张图只有一个木板太空”。无尽生成器每段现在多层木台（收集段低+高双台，平台段5格低台+4格高台，机关段起手高空台+出口低台）；夜空15朵像素云+13棵远景雾林剪影；每段蓝灰石遗迹(残拱/断塔/断柱)、3层树、12件花草菇/路标、2盏石灯、12只浮动萤火；平台均配灯/光屑线/光点。真实PlayMode 12/12：开场视野2木板/15收集物/12树/12遗迹石块等，典型机关段2木板/21收集物；木台落脚、光点拾取与跳/滑/蹲/冲四类机关回归通过。旧三张稀疏版机关图已移除。详见验收报告第九节与 Tools/星轨疾行_高密度场景与回归_真实PlayMode实测.txt。
> * 世界与玩法机关回归五关（同日，取代前一条仅 HUD/背景修订的范围）：无尽地面改为 `ground_top/ground_fill` 32×32草皮泥土块；夜空改回像素云/星星；新增可真实落脚、上有光屑+光点的 `platform_l/m/r` 木块平台；障碍改为地刺(跳)、棘苔丛(C滑铲)、低拱土崖(S/↓蹲或C滑)、叠木箱(Shift冲碎)。真实 PlayMode 新机制探针 13/13（平台落脚/上板拾取/四类障碍/受伤扣心）。详见验收报告第八节与 Tools/星轨疾行_五关同风世界与平台机制_真实PlayMode实测.txt。
> * UI 一致性修订（同日）：无尽模式 HUD 全面改用五关 `GameHud` 的同一设计语言（深蓝圆角面板/蓝或金描边/GoldSoft 数值/心形行/目标胶囊/底部键位条/同套暂停与结算按钮皮肤）；三态截图已重截覆盖，详见验收报告第七节。
> **2026-12-26 · 三位付费角色技能与专属Buff重做（最新，覆盖此前技能/数值描述）**
> * 用户反馈旧版三人的技能适配度不高、千篇一律后，本轮只改技能：保留4心、价格（琳奈6元首充 / 心月狐·清宵188月相）、既有移速/跳高/冲刺与霜绯原机制；其余角色不改。
> * **琳奈「本色取样」→ E「本色协奏」**：空中二/三段跳取黄、冲刺取青、滑铲取粉（地面首跳不算，同色重复不叠层）；三色齐备自动向8格内最近普通敌人射折光弹——先1点伤害，再挂【折光】6秒（其后续每次受伤+1）。首次E 10秒：立刻三色齐射；期间每集齐三色，折光弹同时打最近至多3名普通敌人各1点并挂【折光】8秒（后续每次受伤+2）；先命中后标记，同一发不吃自己的易伤。
> * **心月狐「万相分形」双形态 → E「照心」**：常态「归心」——冲刺起点留狐影，0.30秒后归位追5.5格内最近普通敌人1点并剪冲刺冷却0.28秒（只减当前冷却，不加空冲次数；无常驻AOE）。首次E 10秒：立即清零冲刺冷却；期间狐影转「照心」不归位——0.40秒对5.2格内普通敌人各2点并锁名单，0.70秒后再追同一批仍存活目标各2点（即使被击退仍命中；共4点/目标、范围外不伤、第二道不换新目标）；Buff后新冲刺回到归心。
> * **清宵「护体剑光」→ E「心剑归宗」**：踩中敌人（含首领）才凝剑光，常态1层/次、最多3，空中跳不再白给；每层完全挡下一次实际伤害不扣心、不绕必蹲/必滑/坠落，常态不反击。首次E 10秒：立即3层、上限5；期间每次踩敌+2层；破光时飞剑反击7格内最近普通敌人2点（可连续挡伤/连续反击）。
> * 真实 Level03 PlayMode 新技能探针 **55/55通过**（隔离存档；真实输入动作/伤害管道，高空临时平台保证可重复）；E光效与招牌名已按三人各自修正。最终构建/冒烟/包哈希见 `Tools/鸣潮三角色_技能与专属Buff重做_实测报告.txt`、`Tools/鸣潮三角色_技能重做_真实PlayMode实测.txt`、111/最终包哈希.txt；下文2026-12-26美术状态为历史美术验收，技能以本块与本报告为准。

> **2026-12-26 · 三位付费角色 2D 像素形象终版（与霜绯同一画法，覆盖全部历史版本）**
> * 结论：琳奈 / 心月狐 / 清宵 已按**与霜绯完全相同的手绘像素体系**重画——同一张 96×120 画布、同一套脸型（WWFace）、同一套眼睛结构（WWEyes：11×7 眼白+渐变虹膜+瞳+双高光+上挑眼线+下睫毛）、同样的逐像素三段明暗与墨线描边（SOutline）、同样的四帧招牌变换。运行时与构建只含这套代码绘制的像素图，**不含任何官方位图、截图、贴图化或网络生成图**。实现文件：`Assets/LumenTrail/Scripts/PixelArtPremiumWuwa2D.cs`（纯代码绘制，不读取任何图片文件）。
> * 槽位与价格：**琳奈**（兼容 id `xingrong`，衍射佩枪，6元首充赠礼，专武**溢彩荧辉**）＝灰金高侧马尾、粉色泡泡糖、紫蓝异色瞳、白短夹克+虹彩针织+黑百褶裙+黑过膝袜厚底靴、手绘白青科技手枪与光翼；**心月狐**（`luxi`，188月相，音感仪**玉阙玄华**）＝银白大狐耳（黑尖红内）、红金竖瞳与额印、红白金黑露肩仙衣、腰侧四条金根雪白绯尖狐尾、手绘红金莲焰玉阙环；**清宵**（`feiye`，188月相，迅刀**云琅**）＝蓝发冰蓝眼、粗白卷云龙角、白蓝高领袍裙与水袖、白长袜蓝金履、手绘云纹护手青白长剑。**霜绯** 188 月相原样保留。
> * 规格：96×120 RGBA / PPU96 / Point（与霜绯一致，物理 1.0×1.25 格，碰撞/数值/状态机不变）；每角色 28 帧（待机2/跑6/跳/落/蹬墙/冲刺/伤/亡/蹲2/蹲行4/滑2/落地2/招牌4），共 84 张，由 `ArtBaker` 从上述代码烘焙。
> * 四帧招牌：琳奈「折光溢彩」举枪倾身＋虹彩弧/四色光带/色环/枪口星爆；心月狐「万相照心」倾身＋金红弧/狐火流光/双金环/分形雷柱；清宵「天地弦心剑」抬剑旋身＋冰蓝弧/剑光带/环阵小飞剑/弦心剑柱。均为原版武器与分形/剑印意象的像素演绎，**不是**逐帧提取的原游戏战斗动画。
> * 原版向实战特性（未改动）：琳奈**本色取样**（空中跳积本色→满3层给最近普通敌人挂【折光】易伤，不直接扣血）＋首次E**本色协奏**（折光+2、满层刷新冲刺）；心月狐**万相分形**（冲刺起点延迟狐影分形雷）＋首次E**照心**（提前发动、范围伤害提升、0.7秒后追补第二道）；清宵**护体剑光**（空中跳凝层，每层完全挡一次伤害且不扣心）＋首次E**心剑归宗**（立即3层/上限5、破光心剑反击）。4心与188>6元既有数值保留。
> * 保留：付费/SKU/旧购买兼容、复活卡服务端扣减同步、真实沙箱边界、五关机关/三幸运方块/购买修复；旧星绒/露汐/夜祈及此前所有“自制粗稿 / 官方图直入 / 限色贴图化 / 192×240 脚本原画”版本均为历史，已从运行时与仓库移除。验收：机制真实第三关 PlayMode 33/33（战斗代码本轮未改）；终版构建 Succeeded/0 错误/冒烟存活；商城实机截图 `新特性_商城四角色_2D像素形象.png`；详见 `Tools/鸣潮三角色_2D像素形象_验收报告.txt` 与111同名报告。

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
