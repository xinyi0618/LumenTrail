支付宝沙箱密钥助手（随游戏包内置）
====================================
用途：使用真实支付宝沙箱模式时，把沙箱里复制的 RSA 密钥保存进旁边的 PayServer\pay_keys；游戏默认的 mock 演示模式不需要密钥。

这里应当和 LumenTrail.exe、PayServer 文件夹、LumenTrailPayServer.exe 位于同一层（ZIP/RAR 已内置，解压后不要单独把助手文件夹移走）。

使用步骤：
1. 打开支付宝开放平台沙箱应用的工具页面，复制“应用私钥”，点击「1_先点复制私钥_再双击我保存应用私钥.bat」。脚本会保存为 ..\PayServer\pay_keys\app_private_key.pem（PKCS#8）。
2. 在同一页面复制最下方的“支付宝公钥”（不是应用公钥），点击「2_再点支付宝公钥的复制公钥_双击我保存.pem.bat」。脚本会保存为 ..\PayServer\pay_keys\alipay_public_key.pem。
3. 弹窗显示 SAVED: … 才算保存成功；关闭窗口。不要把私钥发给别人或上传。压缩包本身不包含你的私钥或支付宝公钥。
4. 切换真实沙箱还需按 PayServer\pay_config.json 与《月相商城与支付宝沙箱说明》配置 mode=alipay_sandbox、appId、sellerId 等；默认 mock 只演示本机账本、不会真的扣款。
5. 开启/重启 PayServer 后，游戏打开商城或全服榜即可。若密钥类问题，在游戏目录 PayServer\使用说明.txt 可查更详细配置。
