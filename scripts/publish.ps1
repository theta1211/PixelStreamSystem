#Requires -RunAsAdministrator
<#
.SYNOPSIS
    WebOrchestrator と UEAgent を発行 (Release ビルド) する。
.PARAMETER OutputRoot
    発行先のルートディレクトリ (デフォルト: C:\PixelStreamDeploy)
#>
param(
    [string] $OutputRoot = "C:\PixelStreamDeploy"
)

$SolutionRoot = Split-Path $PSScriptRoot -Parent
$WebOut       = Join-Path $OutputRoot "WebOrchestrator"
$AgentOut     = Join-Path $OutputRoot "UEAgent"

Write-Host "発行先: $OutputRoot" -ForegroundColor Cyan

# ── WebOrchestrator ─────────────────────────────────────────
Write-Host "`n[1/2] WebOrchestrator を発行中..." -ForegroundColor Yellow
dotnet publish "$SolutionRoot\src\WebOrchestrator\WebOrchestrator.csproj" `
    --configuration Release `
    --runtime win-x64 `
    --self-contained false `
    --output $WebOut
if ($LASTEXITCODE -ne 0) { Write-Error "WebOrchestrator 発行失敗"; exit 1 }
Write-Host "WebOrchestrator 発行完了: $WebOut" -ForegroundColor Green

# ── UEAgent ─────────────────────────────────────────────────
Write-Host "`n[2/2] UEAgent を発行中..." -ForegroundColor Yellow
dotnet publish "$SolutionRoot\src\UEAgent\UEAgent.csproj" `
    --configuration Release `
    --runtime win-x64 `
    --self-contained false `
    --output $AgentOut
if ($LASTEXITCODE -ne 0) { Write-Error "UEAgent 発行失敗"; exit 1 }
Write-Host "UEAgent 発行完了: $AgentOut" -ForegroundColor Green

Write-Host "`n全発行完了。次のステップ:" -ForegroundColor Green
Write-Host "  1. $WebOut\appsettings.json の ConnectionStrings を本番 DB に変更"
Write-Host "  2. $AgentOut\appsettings.json の Agent セクションを各 UE サーバーに合わせて変更"
Write-Host "  3. scripts\install-service.ps1 を管理者として実行"
