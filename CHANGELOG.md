# CHANGELOG

## v0.4.0 (2026-03-07) — Phase 4: Signalling 監視・リアルタイム管理画面

### 追加
- **SignallingMonitorWorker**: Signalling Server の `/api/stats` を 5 秒ごとにポーリング。プレイヤー接続数 0 が `SessionIdleTimeoutSeconds` 続いた場合にセッションを自動終了
- **OrchestratorCallbackClient**: UEAgent がセッション終了を検知した際に WebOrchestrator の `/api/session/ended` へ HTTP POST 通知
- **SessionCallbackController**: UEAgent からの終了通知を受信し DB の `sessions.status` を `stopped` に更新
- **SseNotificationService**: Server-Sent Events によるサーバー状態のリアルタイムブロードキャスト
- **GET /admin/events**: SSE エンドポイント。5 秒ごとに `status_update` をプッシュ。セッション終了・サーバートグル時も即座に通知
- **管理ダッシュボード**: Ajax ポーリングを廃止し `EventSource` で SSE 購読。自動再接続付き
- `Agent.OrchestratorCallbackUrl` 設定項目を追加

### ドキュメント
- `scripts/ue56-setup-guide.md`: UE5.6 Pixel Streaming 実機セットアップガイド
- `README.md`, `docs/setup.md`, `docs/testing.md`, `docs/deployment.md` を新規作成

---

## v0.3.0 (2026-03-07) — Phase 3: UEAgent デプロイ・疎通確認

### 追加
- `Agent.DryRun` フラグ: UE5 未インストール環境でもセッション起動フローをテスト可能
- `Agent.ListenHost` 設定: `localhost`（開発用・権限不要）と `+`（本番用）を切り替え可能
- `BackgroundServiceExceptionBehavior.Ignore` 設定: DB 接続エラーでホストが停止しないよう設定
- `HeartbeatWorker` にリトライロジックを追加（DB 接続失敗時に最大 10 回リトライ）
- `scripts/publish.ps1`: Release ビルド発行スクリプト
- `scripts/install-service.ps1`: UEAgent を Windows サービスとして登録するスクリプト
- `scripts/uninstall-service.ps1`: サービス削除スクリプト
- `scripts/setup-urlacl.ps1`: 本番用 netsh URL ACL 設定スクリプト

### 修正
- UEAgent の DB 接続文字列が `192.168.1.10` を向いていたのを `localhost` に修正
- `SignallingMonitorWorker` のDryRun時のnullプロセス処理

### 動作確認済み
- UEAgent `/api/health` → `200 OK`
- セッション起動 → `activeSessions: 1`
- セッション停止 → `activeSessions: 0`
- Heartbeat → DB の `last_heartbeat` が 10 秒以内に更新される
- LoadBalancer クエリ → Heartbeat 30 秒以内のサーバーのみ選択

---

## v0.2.0 (2026-03-07) — Phase 2: ビルド確認・EF マイグレーション・管理画面

### 追加
- `_ViewImports.cshtml`, `_ViewStart.cshtml` を追加
- EF Core マイグレーション (`20260307002055_InitialCreate`) を生成
- `__EFMigrationsHistory` テーブルを作成し初回マイグレーションを登録
- **管理ダッシュボード** (`GET /admin`): サーバー死活・負荷・セッション履歴を表示
- **サーバー有効/無効トグル** (`POST /admin/server/toggle/{id}`)
- **サーバー状態 API** (`GET /admin/api/status`): JSON でサーバー一覧を返す

### 修正
- 全プロジェクトのターゲットフレームワークを `net9.0` → `net8.0` に変更（.NET 9 ランタイム未インストール対応）
- `Microsoft.AspNetCore.Authentication.Negotiate` を `9.0.0` → `8.0.0` に変更
- dotnet-ef を `10.0.3` → `9.0.4` に変更（EF Core 9.0.0 パッケージと一致させる）
- `HomeController` の未使用 `logger` パラメーターを削除

---

## v0.1.0 (2026-03-07) — Phase 1: 基盤構築

### 追加
- ソリューション構成 (`PixelStreamSystem.sln`)
- **SharedModels**: `Server`, `Content`, `Session` エンティティ、`AppDbContext`
- **PostgreSQL スキーマ** (`db/init.sql`): servers / contents / sessions テーブル、インデックス、updated_at トリガー、サンプルデータ
- **WebOrchestrator**: Windows 認証設定、コンテンツ一覧画面、負荷分散ロジック (`LoadBalancerService`)、UEAgent 呼び出しクライアント (`AgentClient`)、Pixel Streaming へのリダイレクト
- **UEAgent**: HTTP リスナー (`AgentHttpListener`)、UE5.6 プロセス起動スケルトン (`ProcessManagerService`)、Heartbeat BackgroundService (`HeartbeatWorker`)
