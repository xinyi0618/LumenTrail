param(
    [string]$SourceDir = "D:\UnityProjects\PayServer_SandboxLive"
)
$ErrorActionPreference = "Stop"
try {
    $root = $PSScriptRoot
    $payDir = Join-Path $root "PayServer"
    $gameExe = Join-Path $root "LumenTrail.exe"
    if (-not (Test-Path -LiteralPath $gameExe)) { throw "请把本脚本放在 LumenTrail.exe 同一目录。" }
    if (-not (Test-Path -LiteralPath (Join-Path $payDir "LumenTrailPayServer.exe"))) { throw "找不到随包 PayServer 文件夹。" }

    # 不杀游戏进程、不修改正在使用的账本。必须先正常退出；旧后台服务随游戏退出。
    $running = @(Get-Process -Name LumenTrailPayServer -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $payDir "LumenTrailPayServer.exe") })
    $game = @(Get-Process -Name LumenTrail -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $gameExe })
    if ($running.Count -gt 0 -or $game.Count -gt 0) {
        Write-Host "[等待] 请先完全退出当前游戏（不要只关闭商城），再运行本脚本。" -ForegroundColor Yellow
        Read-Host "按 Enter 关闭"
        exit 2
    }

    $srcCfg = Join-Path $SourceDir "pay_config.json"
    $srcKeys = Join-Path $SourceDir "pay_keys"
    $srcPrivate = Join-Path $srcKeys "app_private_key.pem"
    $srcPublic = Join-Path $srcKeys "alipay_public_key.pem"
    if (-not (Test-Path -LiteralPath $srcCfg) -or -not (Test-Path -LiteralPath $srcPrivate) -or -not (Test-Path -LiteralPath $srcPublic)) {
        throw "未找到已有的本机支付宝沙箱配置/密钥。请保留含真实沙箱密钥的 PayServer_SandboxLive，或用随包密钥助手重新保存两把密钥；本脚本不会伪造或打印密钥。"
    }
    $cfg = Get-Content -LiteralPath $srcCfg -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($cfg.mode -ne "alipay_sandbox") { throw "来源 profile 不是 alipay_sandbox 模式，已放弃切换。" }
    if ([string]::IsNullOrWhiteSpace([string]$cfg.appId)) { throw "来源 profile 缺少 appId。" }
    if ([string]::IsNullOrWhiteSpace([string]$cfg.dataFile)) { throw "来源 profile 缺少 dataFile。" }
    $ledgerName = [IO.Path]::GetFileName([string]$cfg.dataFile)
    if ($ledgerName -ne [string]$cfg.dataFile) { throw "为安全起见，来源 profile dataFile 必须是同目录文件名。" }
    $srcLedger = Join-Path $SourceDir $ledgerName
    if (-not (Test-Path -LiteralPath $srcLedger)) { throw "来源 profile 对应的历史支付宝账本不存在。" }

    $dstConfig = Join-Path $payDir "pay_config.json"
    $mockBackup = Join-Path $payDir "pay_config.mock.backup.json"
    if (-not (Test-Path -LiteralPath $mockBackup)) { Copy-Item -LiteralPath $dstConfig -Destination $mockBackup -Force }
    $dstKeys = Join-Path $payDir "pay_keys"
    [void][IO.Directory]::CreateDirectory($dstKeys)
    Copy-Item -LiteralPath $srcPrivate -Destination (Join-Path $dstKeys "app_private_key.pem") -Force
    Copy-Item -LiteralPath $srcPublic -Destination (Join-Path $dstKeys "alipay_public_key.pem") -Force
    $dstLedger = Join-Path $payDir $ledgerName
    # 已有沙箱进度账本时绝不覆盖（之后玩游戏产生的真实新记录必须保留）；首次只迁移旧live账本。
    if (-not (Test-Path -LiteralPath $dstLedger)) { Copy-Item -LiteralPath $srcLedger -Destination $dstLedger -Force }
    Copy-Item -LiteralPath $srcCfg -Destination $dstConfig -Force
    Write-Host ""
    Write-Host "[已切换] 随包 PayServer 下次启动使用真实支付宝沙箱。" -ForegroundColor Green
    Write-Host "模式: alipay_sandbox ; 端口: $($cfg.port) ; 历史沙箱账本: $ledgerName"
    Write-Host "旧 mock 配置已备份为 pay_config.mock.backup.json；当前 mock 账本 pay_data.json 未删除。"
    Write-Host "支付宝 keys 只写在本机游戏文件夹，未写入源码仓库/发布压缩包；密钥内容未显示。"
    Write-Host "现在启动同目录 LumenTrail.exe；主菜单右上→月相商城→月相充值→立即充值，应由独立 Edge 窗口打开支付宝沙箱。"
} catch {
    Write-Host ""
    Write-Host "[未切换] $($_.Exception.Message)" -ForegroundColor Yellow
}
Write-Host ""
Read-Host "按 Enter 关闭"
