# PixelStreamSystem

Unreal Engine 5.6 の Pixel Streaming を複数サーバーで管理・配信するシステムです。
Windows 認証による社内向け配信ポータルと、各 UE サーバー上で動作するエージェントで構成されています。

---

## システム概要

```
[ ブラウザ (社内ユーザー) ]
        │  Windows 認証
        ▼
[ WebOrchestrator (IIS / ASP.NET Core MVC) ]
        │  最小負荷サーバーを選択
        │  HTTP リクエスト
        ▼
[ UEAgent (.NET Worker Service) ]  ×N台
        │  プロセス起動
        ├──▶ UE 5.6 (UnrealEditor.exe)
        └──▶ Signalling Server (Cirrus)
                        │
                        ▼
              [ ブラウザ ← WebRTC → UE5 映像 ]

[ PostgreSQL 16 ]
  ├── servers    : 各UEサーバーの稼働状況・Heartbeat
  ├── contents   : 配信コンテンツ一覧
  └── sessions   : セッション履歴
```

### 主要機能

| 機能 | 説明 |
|------|------|
| Windows 認証 | Active Directory / ローカルアカウントによるログイン管理 |
| 負荷分散 | 稼働セッション数が最小のサーバーへ自動振り分け |
| 死活監視 | UEAgent が 10 秒ごとに Heartbeat を DB へ送信。30 秒途絶でオフライン判定 |
| 自動終了 | Signalling Server のプレイヤー数を監視し、0 が続いたら UE5 プロセスを自動終了 |
| リアルタイム管理画面 | SSE (Server-Sent Events) でサーバー状態をリアルタイム表示 |

---

## ディレクトリ構成

```
PixelStreamSystem/
├── PixelStreamSystem.sln
├── README.md
├── db/
│   └── init.sql                  # PostgreSQL スキーマ定義
├── docs/
│   ├── setup.md                  # 開発環境構築手順
│   ├── testing.md                # テスト手順書
│   └── deployment.md             # 本番デプロイ手順
├── scripts/
│   ├── publish.ps1               # Release ビルド発行スクリプト
│   ├── install-service.ps1       # UEAgent Windows サービス登録
│   ├── uninstall-service.ps1     # サービス削除
│   ├── setup-urlacl.ps1          # 本番用 HTTP URL ACL 設定
│   ├── test-session-start.json   # セッション起動テスト用 JSON
│   └── ue56-setup-guide.md       # UE5.6 Pixel Streaming 設定ガイド
└── src/
    ├── SharedModels/             # エンティティ定義・EF Core DbContext
    ├── WebOrchestrator/          # ASP.NET Core MVC (配信ポータル)
    └── UEAgent/                  # .NET Worker Service (UEサーバー常駐)
```

---

## 技術スタック

| 項目 | 採用技術 |
|------|---------|
| フレームワーク | .NET 8 (C#) |
| Web | ASP.NET Core MVC 8 |
| ORM | Entity Framework Core 9 (Npgsql) |
| DB | PostgreSQL 13+ |
| 認証 | Windows 認証 (Negotiate / Kerberos / NTLM) |
| リアルタイム通信 | Server-Sent Events (SSE) |
| プロセス管理 | System.Diagnostics.Process |
| UE バージョン | Unreal Engine 5.6 |

---

## ドキュメント

| ドキュメント | 内容 |
|-------------|------|
| [開発環境構築](docs/setup.md) | .NET / PostgreSQL セットアップ、初回ビルド手順 |
| [テスト手順書](docs/testing.md) | DryRun テスト・E2E テスト・確認項目一覧 |
| [本番デプロイ手順](docs/deployment.md) | IIS・Windows サービス・ファイアウォール設定 |
| [UE5.6 設定ガイド](scripts/ue56-setup-guide.md) | Pixel Streaming 起動引数・Signalling Server 設定 |
