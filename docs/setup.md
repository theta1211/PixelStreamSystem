# 開発環境構築手順

## 1. 必要なソフトウェア

| ソフトウェア | バージョン | 備考 |
|-------------|-----------|------|
| .NET SDK | 8.0 以上 | https://dotnet.microsoft.com/download |
| PostgreSQL | 13 以上 | https://www.postgresql.org/download/ |
| dotnet-ef | 9.0.x | グローバルツールとしてインストール |
| Visual Studio | 2022 以上 | または VS Code + C# Dev Kit |

---

## 2. リポジトリ取得後の初期セットアップ

### 2-1. dotnet-ef グローバルツールのインストール

```powershell
dotnet tool install --global dotnet-ef --version 9.0.4
```

### 2-2. PostgreSQL データベースの作成

```powershell
# PostgreSQL の psql を使用 (パスは環境に合わせて変更)
$psql = "C:\Program Files\PostgreSQL\13\bin\psql.exe"

# データベースとユーザー作成
& $psql -U postgres -c "CREATE DATABASE pixelstream;"
& $psql -U postgres -c "CREATE ROLE ps_user WITH LOGIN PASSWORD 'your_password';"
& $psql -U postgres -c "GRANT ALL PRIVILEGES ON DATABASE pixelstream TO ps_user;"

# スキーマ適用
& $psql -U postgres -d pixelstream -f "db\init.sql"

# EF マイグレーション履歴の登録 (init.sql で既にスキーマ適用済みのため手動登録)
& $psql -U postgres -d pixelstream -c @"
CREATE TABLE IF NOT EXISTS ""__EFMigrationsHistory"" (
    ""MigrationId""    VARCHAR(150) NOT NULL PRIMARY KEY,
    ""ProductVersion"" VARCHAR(32)  NOT NULL
);
INSERT INTO ""__EFMigrationsHistory"" VALUES ('20260307002055_InitialCreate', '9.0.4')
ON CONFLICT DO NOTHING;
"@
```

### 2-3. 接続文字列の設定

**WebOrchestrator** (`src/WebOrchestrator/appsettings.json`):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=pixelstream;Username=postgres;Password=your_password"
  }
}
```

**UEAgent** (`src/UEAgent/appsettings.json`):

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=pixelstream;Username=postgres;Password=your_password"
  },
  "Agent": {
    "DryRun": true,
    "ListenHost": "localhost"
  }
}
```

> **開発時は必ず `DryRun: true` と `ListenHost: "localhost"` を設定してください。**
> `ListenHost: "+"` は管理者権限と netsh URL ACL 登録が必要です。

---

## 3. ビルド確認

```powershell
cd C:\dev\PixelStreamSystem

# 全プロジェクトのビルド
dotnet build PixelStreamSystem.sln

# 期待される出力:
#   ビルドに成功しました。
#   0 個の警告
#   0 エラー
```

---

## 4. 各プロジェクトの起動

### WebOrchestrator の起動

```powershell
cd src\WebOrchestrator
dotnet run

# http://localhost:5000  → HTTPS にリダイレクト
# https://localhost:7000 → Windows 認証が要求される (ブラウザで開く)
```

### UEAgent の起動

```powershell
cd src\UEAgent
dotnet run

# 起動ログ例:
#   info: HeartbeatWorker 起動 (interval=10s)
#   info: AgentHttpListener 起動: http://localhost:5100/
#   info: SignallingMonitorWorker は DryRun モードでスキップします
```

---

## 5. HTTPS 開発証明書の信頼設定

ブラウザに証明書エラーが出る場合は以下を実行:

```powershell
dotnet dev-certs https --trust
```

---

## 6. よくあるトラブル

### Q: `dotnet build` で「ファイルをコピーできません」エラーが出る

前回の `dotnet run` プロセスが残存しています。

```powershell
# プロセスを停止してから再ビルド
Get-Process | Where-Object { $_.Name -like "*WebOrchestrator*" -or $_.Name -like "*UEAgent*" } | Stop-Process -Force
dotnet build PixelStreamSystem.sln
```

### Q: PostgreSQL に接続できない

```powershell
# PostgreSQL サービスの起動確認
Get-Service -Name postgresql*
Start-Service -Name postgresql-x64-13  # バージョンに合わせて変更
```

### Q: Windows 認証で 401 が返り続ける

- IIS Express 使用時は `launchSettings.json` の `windowsAuthentication: true` を確認
- `dotnet run` (Kestrel) では Windows 認証が使えない場合があります。IIS Express または実際の IIS を使用してください
