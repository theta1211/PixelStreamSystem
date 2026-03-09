# UE5.6 Pixel Streaming 実機セットアップガイド

## 前提条件

| 項目 | 要件 |
|------|------|
| Unreal Engine | 5.6 以上 (エディタモードの場合のみ必要) |
| OS | Windows Server 2022 / Windows 11 |
| GPU | NVIDIA RTX (ハードウェアエンコード必須) |
| .NET | 8.0 Runtime |
| Node.js | 18 LTS 以上 (Signalling Server の実行に必要) |
| ネットワーク | UEサーバー ↔ WebサーバーがTCP疎通可能 |

---

## 0. 本システムにおけるコンテンツ管理

本システムでは **パッケージ済みアプリ (Shipping Build)** を使用します。

```
コンテンツ配置場所 (PackagesBasePath):
  C:\dev\UE5.6_packages\Windows\

構成例:
  StreamingContent_01.exe          ← 起動用ランチャー exe  ※ここを DB に登録
  StreamingContent_01\             ← ゲームリソース
    Binaries\Win64\StreamingContent_01-Win64-Shipping.exe
    Content\Paks\...
    Samples\PixelStreaming\WebServers\   ← Signalling Server はここにダウンロード
  StreamingContent_02.exe          ← 追加コンテンツも同じ場所に配置
  StreamingContent_02\
    ...
```

DB の `contents` テーブルには **ファイル名のみ** を登録します:

| カラム | 値の例 | 説明 |
|--------|--------|------|
| `name` | `StreamingContent_01.exe` | コンテンツ表示名 |
| `project_path` | `StreamingContent_01.exe` | **ファイル名のみ** (フルパス不要) |
| `ps_port` | `8888` | UE5 → Signalling 接続ポート |
| `http_port` | `8080` | ブラウザ接続ポート |

UEAgent は `PackagesBasePath` (appsettings.json で設定) と `project_path` を結合して
フルパスを解決します:

```
実際に起動するパス = PackagesBasePath + "\" + project_path
例: C:\dev\UE5.6_packages\Windows\StreamingContent_01.exe
```

> **注意**: `project_path` の拡張子が `.exe` の場合、UEAgent はパッケージ済みアプリとして
> 直接起動します (UnrealEditor.exe 不要)。`.uproject` の場合はエディタモードで起動します。
> 新しいコンテンツを追加するには `C:\dev\UE5.6_packages\Windows\` に配置し、DB に登録するだけです。

---

## 1. Pixel Streaming プラグインの有効化 (エディタモードのみ)

パッケージ済みアプリを使用する場合はこの手順は不要です。

UE5.6 プロジェクトエディタで:

```
Edit → Plugins → 検索: "Pixel Streaming"
→ "Pixel Streaming" にチェック → エディタ再起動
```

---

## 2. Signalling Server のセットアップ

### 2-1. 背景

UE5.6 のパッケージ済みアプリには Signalling Server のスクリプトは含まれて**いません**。
コンテンツフォルダ内の `get_ps_servers.bat` を使用して GitHub からダウンロードする必要があります。

### 2-2. Node.js のインストール

Signalling Server は Node.js で動作します。事前にインストールしてください。

```powershell
# winget でインストール (管理者権限で実行)
winget install OpenJS.NodeJS.LTS

# バージョン確認
node --version   # v18 以上であること
npm --version
```

### 2-3. Signalling Server のダウンロード

コマンドプロンプト (管理者) で以下を実行します:

```cmd
cd C:\dev\UE5.6_packages\Windows\StreamingContent_01\Samples\PixelStreaming\WebServers

rem UE5.6 対応版をダウンロード (インターネット接続が必要)
get_ps_servers.bat /v 5.6
```

ダウンロード後のフォルダ構成:

```
WebServers\
  SignallingWebserver\              ← ダウンロードされたフォルダ
    platform_scripts\
      cmd\
        Start_SignallingServer.ps1  ← UEAgent が起動するスクリプト
    node_modules\                   ← npm install で生成される
    ...
  get_ps_servers.bat
  DOWNLOAD_VERSION
```

### 2-4. npm パッケージのインストール

```powershell
cd C:\dev\UE5.6_packages\Windows\StreamingContent_01\Samples\PixelStreaming\WebServers\SignallingWebserver

npm install
```

### 2-5. 起動テスト

```powershell
# 手動起動テスト (PowerShell を管理者で実行)
$script = "C:\dev\UE5.6_packages\Windows\StreamingContent_01\Samples\PixelStreaming\WebServers\SignallingWebserver\platform_scripts\cmd\Start_SignallingServer.ps1"

& powershell -NoProfile -ExecutionPolicy Bypass -File $script `
    --StreamerPort 8888 `
    --HttpPort 8080

# 別ターミナルで疎通確認
curl http://localhost:8080/api/stats
# → {"streamers":0,"players":0}  ← 正常起動
```

### 2-6. 起動引数

```
引数:
  --StreamerPort  8888   # UE5 → Signalling 接続ポート
  --HttpPort      8080   # ブラウザ接続ポート
  --SFUPort       8889   # SFU (未使用の場合は省略可)
```

> **UE5.6 の変更点**: `--SFUPort` が追加。`--HttpPort` は旧来の `--port` から変更。

---

## 3. UE5.6 パッケージ済みアプリ起動引数一覧

| 引数 | 説明 | デフォルト |
|------|------|-----------|
| `-PixelStreamingIP` | Signalling Server の IP | `127.0.0.1` |
| `-PixelStreamingPort` | Signalling Server のストリーマーポート | `8888` |
| `-PixelStreamingWebRTCFps` | ストリーミング FPS 上限 | `60` |
| `-PixelStreamingEncoderRateControl` | エンコードレート制御 | `VBR` |
| `-PixelStreamingEncoderTargetBitrate` | ターゲットビットレート (bps) | `-1` (自動) |
| `-PixelStreamingEncoderMaxBitrate` | 最大ビットレート (bps) | `-1` |
| `-PixelStreamingEncoderMinQP` | 最小 QP 値 | `-1` |
| `-PixelStreamingEncoderMaxQP` | 最大 QP 値 | `-1` |
| `-PixelStreamingKeyframeInterval` | キーフレーム間隔 (フレーム数) | `300` |
| `-RenderOffScreen` | ウィンドウ非表示でレンダリング | - |
| `-ForceRes` | 解像度強制指定を有効化 | - |
| `-ResX=1920 -ResY=1080` | 解像度指定 | - |
| `-AllowPixelStreamingCommands` | ブラウザからのコマンド受信を許可 | - |

### パッケージ済みアプリの起動コマンド例

```powershell
# UEAgent が内部的に実行するコマンドと同等
& "C:\dev\UE5.6_packages\Windows\StreamingContent_01.exe" `
  -ForceRes -ResX=1920 -ResY=1080 `
  -RenderOffScreen `
  -PixelStreamingIP=127.0.0.1 `
  -PixelStreamingPort=8888 `
  -PixelStreamingEncoderRateControl=VBR `
  -AllowPixelStreamingCommands
```

### エディタモードの起動コマンド例 (参考)

```powershell
& "C:\Program Files\Epic Games\UE_5.6\Engine\Binaries\Win64\UnrealEditor.exe" `
  "C:\UEProjects\MyProject\MyProject.uproject" `
  "/Game/Maps/MainLevel" `
  -game `
  -windowed `
  -ForceRes -ResX=1920 -ResY=1080 `
  -RenderOffScreen `
  -PixelStreamingIP=127.0.0.1 `
  -PixelStreamingPort=8888 `
  -PixelStreamingEncoderRateControl=VBR `
  -AllowPixelStreamingCommands `
  -AudioMixer `
  -unattended
```

---

## 4. UEAgent の本番設定 (appsettings.json)

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=192.168.1.10;Port=5432;Database=pixelstream;Username=ps_user;Password=YOUR_PASSWORD"
  },
  "Agent": {
    "ListenPort": 5100,
    "ListenHost": "+",
    "ServerName": "UE-Server-01",
    "ServerIpAddress": "192.168.1.101",
    "HeartbeatIntervalSeconds": 10,
    "SessionIdleTimeoutSeconds": 60,
    "DryRun": false,
    "OrchestratorCallbackUrl": "http://192.168.1.10:5000",
    "PackagesBasePath": "C:\\dev\\UE5.6_packages\\Windows",
    "UE5EnginePath": "C:\\Program Files\\Epic Games\\UE_5.6\\Engine\\Binaries\\Win64\\UnrealEditor.exe",
    "SignallingServerScript": "C:\\dev\\UE5.6_packages\\Windows\\StreamingContent_01\\Samples\\PixelStreaming\\WebServers\\SignallingWebserver\\platform_scripts\\cmd\\Start_SignallingServer.ps1"
  }
}
```

> **ポイント**:
> - `DryRun: false` に変更して実プロセスを起動する
> - `PackagesBasePath` に コンテンツ exe を配置するフォルダを指定する
> - `SignallingServerScript` は手順 2-3 でダウンロードした後のパスを指定
> - `UE5EnginePath` はパッケージ済みアプリ使用時は不要だが設定は残しておく

---

## 5. DB へのコンテンツ登録

psql または pgAdmin で以下を実行します。`project_path` には **ファイル名のみ** を指定します。

```sql
-- コンテンツ 01
INSERT INTO contents (id, name, description, project_path, ps_port, signalling_port, http_port, is_active, created_at, updated_at)
VALUES (
  gen_random_uuid(),
  'StreamingContent_01.exe',
  'PixelStreaming デモコンテンツ 01',
  'StreamingContent_01.exe',   -- ファイル名のみ (フルパス不要)
  8888,
  8080,
  8080,
  true,
  now(),
  now()
);

-- コンテンツ 02 を追加する場合
-- C:\dev\UE5.6_packages\Windows\StreamingContent_02.exe を配置してから:
INSERT INTO contents (id, name, description, project_path, ps_port, signalling_port, http_port, is_active, created_at, updated_at)
VALUES (
  gen_random_uuid(),
  'StreamingContent_02.exe',
  'PixelStreaming デモコンテンツ 02',
  'StreamingContent_02.exe',
  8898,   -- ポートは重複しないよう別番号を使用
  8090,
  8090,
  true,
  now(),
  now()
);
```

---

## 6. 起動順序

```
1. PostgreSQL が起動済みであることを確認
2. Node.js がインストール済みであることを確認 (Signalling Server に必要)
3. UEAgent サービス起動 (Windows サービス or dotnet run)
   → Signalling Server は UEAgent がセッション開始時に自動起動する
4. WebOrchestrator 起動 (IIS または dotnet run)
5. ブラウザで https://{WebServer}/admin にアクセスして ONLINE を確認
6. ブラウザで https://{WebServer}/ からコンテンツを選択してストリーミング開始
```

---

## 7. Signalling Server /api/stats の確認

```bash
# Signalling Server が起動しているか確認
curl http://localhost:8080/api/stats
# → {"streamers":0,"players":0}  ← Signalling 起動済み、UE5 未接続
# → {"streamers":1,"players":0}  ← UE5 接続済み
# → {"streamers":1,"players":1}  ← ブラウザ接続済み
```

---

## 8. トラブルシューティング

| 症状 | 原因 | 対処 |
|------|------|------|
| UEAgent が OFFLINE | Heartbeat が 30 秒以上途絶 | UEAgent サービスの再起動 |
| セッション起動後に画面が出ない | UE5 → Signalling 接続失敗 | ポート 8888 の疎通確認 |
| ブラウザに映像が出ない | Signalling → ブラウザ WebSocket 失敗 | ポート 8080 のファイアウォール確認 |
| `activeSessions` が減らない | セッション終了コールバック失敗 | `OrchestratorCallbackUrl` の設定確認 |
| GPU エンコードエラー | NVENC が使えない | NVIDIA ドライバー確認 / GPU が RTX か確認 |
| Signalling Server が起動しない | Node.js 未インストール | `node --version` で確認、18 LTS 以上をインストール |
| `Start_SignallingServer.ps1` が見つからない | `get_ps_servers.bat /v 5.6` 未実行 | 手順 2-3 を実施してダウンロードする |
| exe が見つからないログが出る | `project_path` のパス誤り | DB の `contents.project_path` を確認 |
