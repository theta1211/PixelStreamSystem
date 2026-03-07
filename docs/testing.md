# テスト手順書

## テスト環境の前提

- PostgreSQL が起動済みであること
- `src/UEAgent/appsettings.json` の `Agent.DryRun` が `true` であること
- `src/UEAgent/appsettings.json` の `Agent.ListenHost` が `"localhost"` であること

---

## テスト 1: データベース接続確認

### 手順

```powershell
$psql = "C:\Program Files\PostgreSQL\13\bin\psql.exe"

# テーブル一覧の確認
& $psql -U postgres -d pixelstream -c "\dt"

# サンプルデータの確認
& $psql -U postgres -d pixelstream -c "SELECT name, ip_address, is_enabled FROM servers;"
& $psql -U postgres -d pixelstream -c "SELECT name, ps_port, is_active FROM contents;"
```

### 期待される結果

```
 servers   | テーブル
 contents  | テーブル
 sessions  | テーブル
 __EFMigrationsHistory | テーブル

     name        | ip_address  | is_enabled
-----------------+-------------+------------
 UE-Server-Local | 127.0.0.1   | t
```

---

## テスト 2: UEAgent 単体テスト

### 2-1. UEAgent の起動

```powershell
cd src\UEAgent
dotnet run
```

起動ログに以下が出ることを確認:

```
info: HeartbeatWorker 起動 (interval=10s)
info: AgentHttpListener 起動: http://localhost:5100/
warn: [DRY RUN] SignallingMonitorWorker は DryRun モードでスキップします。
info: Application started.
```

### 2-2. ヘルスチェック

```powershell
# 別のターミナルで実行
Invoke-RestMethod -Uri "http://localhost:5100/api/health"
```

**期待される結果:**

```json
{
  "status": "ok",
  "activeSessions": 0,
  "timestamp": "2026-03-07T00:00:00Z"
}
```

### 2-3. セッション起動テスト (DryRun)

```powershell
$body = @{
    sessionId     = "00000000-0000-0000-0000-000000000000"
    contentId     = "<contents テーブルの id>"
    projectPath   = "C:\UEProjects\Test\Test.uproject"
    mapName       = "/Game/Maps/TestLevel"
    psPort        = 8888
    signallingPort = 8080
    httpPort      = 8090
    extraArgs     = ""
    userName      = "TEST\testuser"
} | ConvertTo-Json

Invoke-RestMethod -Method Post -Uri "http://localhost:5100/api/session/start" `
    -ContentType "application/json" -Body $body
```

**期待される結果:**

```json
{
  "sessionId": "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx",
  "streamUrl": "http://127.0.0.1:8090",
  "success": true,
  "errorMessage": null
}
```

### 2-4. アクティブセッション数の確認

```powershell
Invoke-RestMethod -Uri "http://localhost:5100/api/health"
# activeSessions が 1 になっていること
```

### 2-5. Heartbeat の DB 反映確認 (10 秒待機)

```powershell
Start-Sleep -Seconds 12

$psql = "C:\Program Files\PostgreSQL\13\bin\psql.exe"
& $psql -U postgres -d pixelstream -c `
    "SELECT name, active_sessions, EXTRACT(EPOCH FROM (NOW()-last_heartbeat))::int AS hb_sec FROM servers WHERE ip_address='127.0.0.1';"
```

**期待される結果:**

```
      name       | active_sessions | hb_sec
-----------------+-----------------+--------
 UE-Server-Local |               1 |      5  ← 5秒以内であること
```

### 2-6. セッション停止テスト

```powershell
# 前のステップで取得した sessionId を使用
$sessionId = "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx"

Invoke-RestMethod -Method Post -Uri "http://localhost:5100/api/session/stop" `
    -ContentType "application/json" `
    -Body (@{ sessionId = $sessionId } | ConvertTo-Json)

# activeSessions が 0 に戻ることを確認
Start-Sleep -Seconds 12
& $psql -U postgres -d pixelstream -c `
    "SELECT name, active_sessions FROM servers WHERE ip_address='127.0.0.1';"
```

**期待される結果:** `active_sessions = 0`

---

## テスト 3: 負荷分散ロジックの確認

```sql
-- PostgreSQL で実行
-- LoadBalancerService が使用するクエリを直接テスト
SELECT id, name, ip_address, active_sessions, max_sessions,
       EXTRACT(EPOCH FROM (NOW() - last_heartbeat))::int AS hb_sec
FROM   servers
WHERE  is_enabled = true
  AND  last_heartbeat >= NOW() - INTERVAL '30 seconds'
  AND  active_sessions < max_sessions
ORDER  BY active_sessions ASC
LIMIT  1;
```

**確認ポイント:**
- `hb_sec` が 30 以内のサーバーのみ返ること
- `active_sessions` が最小のサーバーが選ばれること
- UEAgent 停止後 30 秒経過すると結果が 0 件になること

---

## テスト 4: WebOrchestrator 単体テスト

### 4-1. 起動確認

```powershell
cd src\WebOrchestrator
dotnet run
```

### 4-2. エンドポイント確認

| URL | 期待される結果 |
|-----|--------------|
| `http://localhost:5000/` | 307 (HTTPS にリダイレクト) |
| `https://localhost:7000/` | Windows 認証プロンプト or コンテンツ一覧 |
| `https://localhost:7000/admin` | 管理ダッシュボード |
| `https://localhost:7000/admin/api/status` | JSON でサーバー一覧 |
| `https://localhost:7000/admin/events` | `text/event-stream` ヘッダーで SSE ストリーム |

### 4-3. SSE の確認

ブラウザの開発者ツール (F12) → Network タブ:

1. `https://localhost:7000/admin` を開く
2. Network に `events` というリクエストが `text/event-stream` で表示される
3. EventStream タブで `status_update` イベントが 5 秒ごとに届くことを確認

---

## テスト 5: E2E フロー確認

### 手順

1. **UEAgent を起動** (`dotnet run` in `src/UEAgent`)
2. **WebOrchestrator を起動** (`dotnet run` in `src/WebOrchestrator`)
3. ブラウザで `https://localhost:7000/admin` を開く
4. `UE-Server-Local` が **ONLINE** と表示されることを確認
5. ブラウザで `https://localhost:7000/` を開く
6. コンテンツ一覧が表示されることを確認
7. コンテンツの「ストリーミング開始」をクリック
8. `http://127.0.0.1:8090` にリダイレクトされることを確認 (DryRun 時は空ページ)
9. 管理画面で `activeSessions` が 1 に増えることを確認 (SSE でリアルタイム更新)

### 確認チェックリスト

```
[ ] UEAgent 起動 → /api/health が 200 を返す
[ ] Heartbeat → DB の last_heartbeat が 10 秒以内に更新される
[ ] 管理画面 → UE-Server-Local が ONLINE と表示される
[ ] コンテンツ一覧 → 2件のコンテンツが表示される
[ ] ストリーミング開始 → セッション起動レスポンスが success: true
[ ] 管理画面 SSE → activeSessions が 1 にリアルタイム更新される
[ ] セッション停止 → activeSessions が 0 に戻る
[ ] UEAgent 停止後 30 秒 → 管理画面で OFFLINE と表示される
```

---

## テスト 6: 異常系テスト

### 6-1. UEAgent オフライン時の負荷分散

```powershell
# UEAgent を停止してから 30 秒待つ
Start-Sleep -Seconds 35

# WebOrchestrator 側でサーバー選択クエリが 0 件になることを確認
Invoke-RestMethod -Uri "https://localhost:7000/admin/api/status" -SkipCertificateCheck |
    ConvertTo-Json -Depth 3
# 全サーバーの IsAlive が false になること
```

### 6-2. 満員サーバーの除外

```sql
-- PostgreSQL で active_sessions を max_sessions と同値に設定
UPDATE servers SET active_sessions = max_sessions WHERE name = 'UE-Server-Local';

-- LB クエリを実行 → 0 件になることを確認
SELECT * FROM servers
WHERE is_enabled = true
  AND last_heartbeat >= NOW() - INTERVAL '30 seconds'
  AND active_sessions < max_sessions;

-- テスト後にリセット
UPDATE servers SET active_sessions = 0 WHERE name = 'UE-Server-Local';
```

### 6-3. コールバック通知の確認

DryRun モードでは Signalling Monitor が動作しないため、手動で stop を呼んで確認:

```powershell
# セッション起動
$startResp = Invoke-RestMethod -Method Post -Uri "http://localhost:5100/api/session/start" `
    -ContentType "application/json" -Body $body

# セッション停止 (UEAgent の内部から stop をトリガー)
Invoke-RestMethod -Method Post -Uri "http://localhost:5100/api/session/stop" `
    -ContentType "application/json" `
    -Body (@{ sessionId = $startResp.sessionId } | ConvertTo-Json)

# WebOrchestrator の DB で sessions.status = 'stopped' になっていること
& $psql -U postgres -d pixelstream -c "SELECT status, ended_at FROM sessions ORDER BY started_at DESC LIMIT 1;"
```
