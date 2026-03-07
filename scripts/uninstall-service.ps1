#Requires -RunAsAdministrator
param([string] $ServiceName = "PixelStream-UEAgent")

$svc = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if (-not $svc) { Write-Warning "サービスが見つかりません: $ServiceName"; exit 0 }

Stop-Service  -Name $ServiceName -Force -ErrorAction SilentlyContinue
sc.exe delete $ServiceName | Out-Null
Write-Host "サービス '$ServiceName' を削除しました。" -ForegroundColor Green
