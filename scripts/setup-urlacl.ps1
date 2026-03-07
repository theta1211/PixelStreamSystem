#Requires -RunAsAdministrator
<#
.SYNOPSIS
    UEAgent の HttpListener が使うポートの URL ACL を登録する。
    本番デプロイ時に UE サーバー上で一度だけ管理者として実行する。
.PARAMETER Port
    UEAgent のリスナーポート (デフォルト: 5100)
.PARAMETER User
    ACL を許可するユーザー (デフォルト: NT AUTHORITY\NETWORK SERVICE)
.EXAMPLE
    .\setup-urlacl.ps1
    .\setup-urlacl.ps1 -Port 5100 -User "DOMAIN\ue-agent-user"
#>
param(
    [int]    $Port = 5100,
    [string] $User = "NT AUTHORITY\NETWORK SERVICE"
)

$url = "http://+:$Port/"

Write-Host "URL ACL 設定: $url → $User" -ForegroundColor Cyan

# 既存エントリの削除 (存在する場合)
$existing = netsh http show urlacl url=$url 2>&1
if ($existing -match "予約") {
    Write-Host "既存の ACL を削除中..." -ForegroundColor Yellow
    netsh http delete urlacl url=$url | Out-Null
}

# 新規登録
$result = netsh http add urlacl url=$url user=$User
if ($LASTEXITCODE -eq 0) {
    Write-Host "ACL 登録成功" -ForegroundColor Green
    netsh http show urlacl url=$url
} else {
    Write-Error "ACL 登録失敗: $result"
    exit 1
}

# ファイアウォール規則
$ruleName = "PixelStream-UEAgent-$Port"
$existing = Get-NetFirewallRule -DisplayName $ruleName -ErrorAction SilentlyContinue
if (-not $existing) {
    New-NetFirewallRule `
        -DisplayName $ruleName `
        -Direction   Inbound `
        -Protocol    TCP `
        -LocalPort   $Port `
        -Action      Allow `
        -Profile     Any | Out-Null
    Write-Host "ファイアウォール規則 '$ruleName' を追加しました (TCP $Port)" -ForegroundColor Green
} else {
    Write-Host "ファイアウォール規則は既に存在します" -ForegroundColor Yellow
}

Write-Host "`n完了。UEAgent を再起動してください。" -ForegroundColor Green
