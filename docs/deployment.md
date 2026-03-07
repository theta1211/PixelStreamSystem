# 本番デプロイ手順

## デプロイ構成

```
[ Webサーバー (Windows Server) ]
  ├── IIS + ASP.NET Core モジュール (WebOrchestrator)
  └── PostgreSQL 13+

[ UEサーバー ×N台 (Windows Server / Windows 11) ]
  ├── Windows サービス (UEAgent)
  ├── Unreal Engine 5.6
  └── NVIDIA GPU (RTX 推奨)
```

---

## フェーズ 1: Webサーバーのセットアップ

### 1-1. IIS と ASP.NET Core モジュールのインストール

```powershell
# IIS のインストール
Enable-WindowsOptionalFeature -Online -FeatureName IIS-WebServerRole, IIS-WebServer, IIS-WindowsAuthentication -All

# ASP.NET Core Hosting Bundle のインストール
# https://dotnet.microsoft.com/download/dotnet/8.0 から "Hosting Bundle" をダウンロードして実行
```

### 1-2. PostgreSQL のセットアップ

```powershell
# PostgreSQL インストール後
$psql = "C:\Program Files\PostgreSQL\13\bin\psql.exe"

& $psql -U postgres -c "CREATE DATABASE pixelstream;"
& $psql -U postgres -c "CREATE ROLE ps_user WITH LOGIN PASSWORD 'StrongPassword123!';"
& $psql -U postgres -c "GRANT ALL PRIVILEGES ON DATABASE pixelstream TO ps_user;"
& $psql -U postgres -d pixelstream -c "GRANT ALL ON SCHEMA public TO ps_user;"
& $psql -U postgres -d pixelstream -f "C:\PixelStreamDeploy\db\init.sql"
```

### 1-3. アプリケーションの発行

開発機で実行:

```powershell
cd C:\dev\PixelStreamSystem
.\scripts\publish.ps1 -OutputRoot "C:\PixelStreamDeploy"
```

発行物を Web サーバーへコピー:

```powershell
# Webサーバーの共有フォルダへコピー (例)
Copy-Item -Recurse "C:\PixelStreamDeploy\WebOrchestrator" "\\WebServer\Deploy\WebOrchestrator"
```

### 1-4. appsettings.json の本番設定

`C:\PixelStreamDeploy\WebOrchestrator\appsettings.json` を編集:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=pixelstream;Username=ps_user;Password=StrongPassword123!"
  },
  "PixelStream": {
    "ServerHeartbeatThresholdSeconds": 30,
    "AgentRequestTimeoutSeconds": 30
  }
}
```

### 1-5. IIS サイトの作成

```powershell
# 管理者 PowerShell で実行
Import-Module WebAdministration

# アプリケーションプールの作成 (No Managed Code)
New-WebAppPool -Name "PixelStreamPool"
Set-ItemProperty "IIS:\AppPools\PixelStreamPool" -Name "managedRuntimeVersion" -Value ""
Set-ItemProperty "IIS:\AppPools\PixelStreamPool" -Name "processModel.userName" -Value "ApplicationPoolIdentity"

# IIS サイトの作成
New-Website -Name "PixelStreamPortal" `
    -PhysicalPath "C:\inetpub\PixelStream\WebOrchestrator" `
    -ApplicationPool "PixelStreamPool" `
    -Port 443 `
    -Ssl

# 発行物のコピー
Copy-Item -Recurse "C:\PixelStreamDeploy\WebOrchestrator\*" "C:\inetpub\PixelStream\WebOrchestrator\"
```

### 1-6. IIS の Windows 認証設定

IIS マネージャーまたは以下のコマンド:

```powershell
# Windows 認証を有効化
Set-WebConfigurationProperty -Filter "system.webServer/security/authentication/windowsAuthentication" `
    -Name "enabled" -Value $true -PSPath "IIS:\" -Location "PixelStreamPortal"

# 匿名認証を無効化
Set-WebConfigurationProperty -Filter "system.webServer/security/authentication/anonymousAuthentication" `
    -Name "enabled" -Value $false -PSPath "IIS:\" -Location "PixelStreamPortal"
```

---

## フェーズ 2: UEサーバーのセットアップ (各台)

### 2-1. .NET 8 Runtime のインストール

```powershell
# https://dotnet.microsoft.com/download/dotnet/8.0 から
# "ASP.NET Core Runtime 8.x.x" をダウンロードして実行
```

### 2-2. UEAgent の配置

```powershell
# 発行物を UEサーバーへコピー
Copy-Item -Recurse "C:\PixelStreamDeploy\UEAgent" "C:\PixelStreamAgent\"
```

### 2-3. appsettings.json の設定

`C:\PixelStreamAgent\appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=192.168.1.10;Port=5432;Database=pixelstream;Username=ps_user;Password=StrongPassword123!"
  },
  "Agent": {
    "ListenPort": 5100,
    "ListenHost": "+",
    "ServerName": "UE-Server-01",
    "ServerIpAddress": "192.168.1.101",
    "HeartbeatIntervalSeconds": 10,
    "SessionIdleTimeoutSeconds": 60,
    "DryRun": false,
    "OrchestratorCallbackUrl": "http://192.168.1.10:80",
    "UE5EnginePath": "C:\\Program Files\\Epic Games\\UE_5.6\\Engine\\Binaries\\Win64\\UnrealEditor.exe",
    "SignallingServerScript": "C:\\Program Files\\Epic Games\\UE_5.6\\Samples\\PixelStreaming\\WebServers\\SignallingWebServer\\platform_scripts\\cmd\\Start_SignallingServer.ps1"
  }
}
```

> **各 UEサーバーで `ServerName` と `ServerIpAddress` を個別に設定してください。**

### 2-4. Windows サービスとして登録

```powershell
# 管理者 PowerShell で実行
.\scripts\install-service.ps1 -AgentPath "C:\PixelStreamAgent" -AgentPort 5100

# 起動確認
Get-Service -Name "PixelStream-UEAgent"
# Status: Running であること
```

### 2-5. ファイアウォール設定

`scripts\setup-urlacl.ps1` で自動設定されますが、手動で確認する場合:

```powershell
# URL ACL 確認
netsh http show urlacl url=http://+:5100/

# ファイアウォール規則確認
Get-NetFirewallRule -DisplayName "PixelStream-UEAgent-TCP-5100"
```

---

## フェーズ 3: 動作確認

### 3-1. DB へのサーバー登録確認

UEAgent 起動後 10 秒以内に以下で確認:

```sql
SELECT name, ip_address, active_sessions,
       EXTRACT(EPOCH FROM (NOW() - last_heartbeat))::int AS hb_sec
FROM servers
ORDER BY name;
```

`hb_sec` が 10 以内のレコードが存在すること。

### 3-2. WebOrchestrator からの疎通確認

ブラウザで Web サーバーの URL を開き:

1. Windows 認証が求められること
2. コンテンツ一覧が表示されること
3. `/admin` で UEサーバーが **ONLINE** と表示されること

### 3-3. ストリーミング開始テスト

1. コンテンツ一覧から任意のコンテンツを選択
2. 「ストリーミング開始」をクリック
3. Pixel Streaming の映像が表示されること
4. 管理画面で `activeSessions` が増加すること
5. ブラウザを閉じてから `SessionIdleTimeoutSeconds` 秒後に `activeSessions` が減少すること

---

## ロールバック手順

### WebOrchestrator のロールバック

```powershell
# 旧バージョンを再配置
Copy-Item -Recurse "C:\PixelStreamBackup\WebOrchestrator\*" "C:\inetpub\PixelStream\WebOrchestrator\" -Force
iisreset /restart
```

### UEAgent のロールバック

```powershell
Stop-Service -Name "PixelStream-UEAgent"
Copy-Item -Recurse "C:\PixelStreamBackup\UEAgent\*" "C:\PixelStreamAgent\" -Force
Start-Service -Name "PixelStream-UEAgent"
```

---

## 監視・運用

### ログの確認

```powershell
# UEAgent のイベントログ (Windows サービス時)
Get-EventLog -LogName Application -Source "PixelStream UEAgent" -Newest 50

# WebOrchestrator のログ (IIS ログ)
Get-Content "C:\inetpub\logs\LogFiles\W3SVC1\*.log" -Tail 100
```

### DB のメンテナンス

```sql
-- 古いセッション履歴の削除 (30日以上前)
DELETE FROM sessions
WHERE status = 'stopped'
  AND ended_at < NOW() - INTERVAL '30 days';

-- サーバーのオフライン確認
SELECT name, ip_address,
       EXTRACT(EPOCH FROM (NOW() - last_heartbeat))::int AS offline_sec
FROM servers
WHERE last_heartbeat < NOW() - INTERVAL '30 seconds'
  AND is_enabled = true;
```

### スケールアウト (UEサーバー追加)

1. 新しい UEサーバーに UEAgent をデプロイ (フェーズ 2 の手順を繰り返す)
2. `appsettings.json` の `ServerName` と `ServerIpAddress` を新しい値に設定
3. UEAgent を起動すると自動的に `servers` テーブルに登録される
4. Web サーバー側の設定変更は不要

---

## ポート一覧

| ポート | プロセス | 用途 |
|--------|---------|------|
| 80 / 443 | IIS | WebOrchestrator (HTTP/HTTPS) |
| 5432 | PostgreSQL | DB 接続 |
| 5100 | UEAgent | Orchestrator → Agent HTTP API |
| 8080 | Signalling Server | ブラウザ → WebRTC シグナリング |
| 8888 | Signalling Server | UE5 → Signalling WebSocket |
