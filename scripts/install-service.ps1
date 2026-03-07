#Requires -RunAsAdministrator
<#
.SYNOPSIS
    UEAgent を Windows サービスとしてインストール・起動する。
    UE サーバー上でこのスクリプトを管理者として実行する。
.PARAMETER AgentPath
    UEAgent.exe の発行パス (デフォルト: C:\PixelStreamDeploy\UEAgent)
.PARAMETER ServiceName
    Windows サービス名 (デフォルト: PixelStream-UEAgent)
.PARAMETER AgentPort
    HttpListener のリスニングポート (デフォルト: 5100)
#>
param(
    [string] $AgentPath   = "C:\PixelStreamDeploy\UEAgent",
    [string] $ServiceName = "PixelStream-UEAgent",
    [int]    $AgentPort   = 5100
)

$ExePath = Join-Path $AgentPath "UEAgent.exe"

if (-not (Test-Path $ExePath)) {
    Write-Error "UEAgent.exe が見つかりません: $ExePath"
    Write-Host "先に publish.ps1 を実行してください。" -ForegroundColor Yellow
    exit 1
}

# ────────────────────────────────────────────────────────────
# 1. URL ACL 登録
# ────────────────────────────────────────────────────────────
Write-Host "[1/4] URL ACL を登録中 (http://+:$AgentPort/)..." -ForegroundColor Cyan
$aclUrl = "http://+:$AgentPort/"
netsh http show urlacl url=$aclUrl | Out-Null
if ($LASTEXITCODE -ne 0) {
    netsh http add urlacl url=$aclUrl user="NT AUTHORITY\NETWORK SERVICE" | Out-Null
}
Write-Host "URL ACL 登録済み" -ForegroundColor Green

# ────────────────────────────────────────────────────────────
# 2. ファイアウォール規則
# ────────────────────────────────────────────────────────────
Write-Host "[2/4] ファイアウォール規則を追加中..." -ForegroundColor Cyan
$ruleName = "PixelStream-UEAgent-TCP-$AgentPort"
$rule = Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue
if (-not $rule) {
    New-NetFirewallRule `
        -DisplayName $ruleName `
        -Direction   Inbound `
        -Protocol    TCP `
        -LocalPort   $AgentPort `
        -Action      Allow `
        -Profile     Any | Out-Null
    Write-Host "ファイアウォール規則追加済み (TCP $AgentPort)" -ForegroundColor Green
} else {
    Write-Host "ファイアウォール規則は既に存在します" -ForegroundColor Yellow
}

# ────────────────────────────────────────────────────────────
# 3. 既存サービスの削除 (再インストール対応)
# ────────────────────────────────────────────────────────────
Write-Host "[3/4] サービスをインストール中..." -ForegroundColor Cyan
$existing = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($existing) {
    Write-Host "既存サービスを停止・削除中..."
    Stop-Service -Name $ServiceName -Force -ErrorAction SilentlyContinue
    sc.exe delete $ServiceName | Out-Null
    Start-Sleep -Seconds 2
}

# ────────────────────────────────────────────────────────────
# 4. サービス登録・起動
# ────────────────────────────────────────────────────────────
New-Service `
    -Name        $ServiceName `
    -BinaryPathName $ExePath `
    -DisplayName "PixelStream UE Agent" `
    -Description "Pixel Streaming セッション管理エージェント (UE5.6)" `
    -StartupType Automatic | Out-Null

# 遅延自動起動を有効化 (OS 起動直後の負荷軽減)
sc.exe config $ServiceName start= delayed-auto | Out-Null

# 障害時の自動再起動設定 (1回目: 即時, 2回目: 1分後, 3回目以降: 5分後)
sc.exe failure $ServiceName reset= 86400 actions= restart/0/restart/60000/restart/300000 | Out-Null

Start-Service -Name $ServiceName
$svc = Get-Service -Name $ServiceName
Write-Host "[4/4] サービス状態: $($svc.Status)" -ForegroundColor $(if ($svc.Status -eq 'Running') {'Green'} else {'Red'})

Write-Host "`nインストール完了: $ServiceName" -ForegroundColor Green
Write-Host "ログ確認: Get-EventLog -LogName Application -Source $ServiceName -Newest 20"
