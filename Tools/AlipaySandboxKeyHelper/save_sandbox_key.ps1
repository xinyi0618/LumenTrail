param([Parameter(Mandatory=$true)][ValidateSet("private","public")][string]$Kind)
$ErrorActionPreference = "Stop"
try {
  $raw = Get-Clipboard -Raw
  if ([string]::IsNullOrWhiteSpace($raw)) { throw "Clipboard is empty. Click the blue Copy button in the Alipay popup first, then re-run." }
  $b = (($raw.Trim()) -replace "\s", "").Trim('"').Trim("'")
  try { [void][Convert]::FromBase64String($b) } catch { throw "Clipboard is not Base64 key text." }
  # 随游戏包分发：本助手与 PayServer 同在游戏根目录，密钥直接保存到 PayServer\pay_keys。
  $dir = Join-Path (Split-Path -Parent $PSScriptRoot) "PayServer\pay_keys"
  [void][IO.Directory]::CreateDirectory($dir)
  if ($Kind -eq "private") {
    if (-not $b.StartsWith("MIIEv")) { throw "This is not the sandbox application private key. Click Copy next to the application private key." }
    $path = Join-Path $dir "app_private_key.pem"; $head = "-----BEGIN PRIVATE KEY-----"; $foot = "-----END PRIVATE KEY-----"
    Write-Host "[private] PKCS#8 RSA application private key"
  } else {
    if (-not $b.StartsWith("MIIBIj")) { throw "This is not an RSA public key." }
    $path = Join-Path $dir "alipay_public_key.pem"; $head = "-----BEGIN PUBLIC KEY-----"; $foot = "-----END PUBLIC KEY-----"
    Write-Host "[public] Make sure you clicked Copy next to ALIPAY PUBLIC KEY at the bottom, not the application public key at the top."
  }
  $lines = for ($i = 0; $i -lt $b.Length; $i += 64) { $b.Substring($i, [Math]::Min(64, $b.Length - $i)) }
  Set-Content -LiteralPath $path -Value (@($head) + @($lines) + @($foot)) -Encoding ascii
  Write-Host ""
  Write-Host "SAVED: $path"
  Write-Host "Base64 characters: $($b.Length)"
  Write-Host "Key content was not printed. Close this window."
} catch {
  Write-Host ""
  Write-Host "[NOT SAVED] $($_.Exception.Message)" -ForegroundColor Yellow
}
Write-Host ""
Read-Host "Press Enter to close"