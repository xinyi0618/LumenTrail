把支付宝沙箱密钥放在此文件夹（只放在本机，不要提交 Git / 不要发公开群）：

1. 登录支付宝开放平台 → 沙盒 → 沙箱应用，取得：
   · 沙箱 AppID
   · 应用私钥（RSA2 / RSA 公钥模式，生成后自己保存的私钥）
   · 支付宝公钥（沙箱应用页面给出的“支付宝公钥”，不是你自己生成的应用公钥）
2. 分别保存为：
   pay_keys\app_private_key.pem
   pay_keys\alipay_public_key.pem
   保留 -----BEGIN ...----- / -----END ...----- 头和尾。
   PKCS#1（BEGIN RSA PRIVATE KEY）与 PKCS#8（BEGIN PRIVATE KEY）均可。
   Java 风格的单行无头尾私钥可先包成标准 PEM。
3. 复制 ..\pay_config.alipay_sandbox.example.json 为 pay_config.json，
   填 appId；把 mode 保持 alipay_sandbox；gateway 已为：
   https://openapi-sandbox.dl.alipaydev.com/gateway.do
4. 运行 LumenTrailPayServer.exe。它启动时会试签一次并提示 PEM/密钥错误。
5. 买家必须使用同一沙箱应用的沙箱买家账号付款；付款返回后游戏主动 alipay.trade.query 核验。
6. 如要接收异步 notify，服务器必须能从公网被支付宝访问（反向代理/内网穿透 https），
   把 notifyUrl 设置为公网可访问的 https://你的域名/api/alipay/notify；
   publicBaseUrl 最好也改为 https 公网域名；仅本机 localhost 时没有公网 notify，
   以服务端主动查询结果为准（默认实现）。
