# UE5.6 Pixel Streaming 実機セットアップガイド

## 前提条件

| 項目 | 要件 |
|------|------|
| Unreal Engine | 5.6 以上 |
| OS | Windows Server 2022 / Windows 11 |
| GPU | NVIDIA RTX (ハードウェアエンコード必須) |
| .NET | 8.0 Runtime |
| ネットワーク | UEサーバー ↔ WebサーバーがTCP疎通可能 |

---

## 1. Pixel Streaming プラグインの有効化

UE5.6 プロジェクトエディタで:

```
Edit → Plugins → 検索: "Pixel Streaming"
→ "Pixel Streaming" にチェック → エディタ再起動
```

---

## 2. Signalling Server のセットアップ

UE5.6 では Pixel Streaming Infrastructure v2 が同梱されています。

```
パス: {UE_ENGINE}\Samples\PixelStreaming\WebServers\SignallingWebServer\

起動スクリプト:
  platform_scripts\cmd\Start_SignallingServer.ps1

引数:
  --StreamerPort  8888   # UE5 → Signalling 接続ポート
  --HttpPort      8080   # ブラウザ接続ポート
  --SFUPort       8889   # SFU (未使用の場合は省略可)
```

> **UE5.6 の変更点**: `--SFUPort` が追加。`--HttpPort` は旧来の `--port` から変更。

---

## 3. UE5.6 Pixel Streaming 起動引数一覧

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

### フル起動コマンド例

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
  -PixelStreamingWebRTCFps=60 `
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
    "UE5EnginePath": "C:\\Program Files\\Epic Games\\UE_5.6\\Engine\\Binaries\\Win64\\UnrealEditor.exe",
    "SignallingServerScript": "C:\\Program Files\\Epic Games\\UE_5.6\\Samples\\PixelStreaming\\WebServers\\SignallingWebServer\\platform_scripts\\cmd\\Start_SignallingServer.ps1"
  }
}
```

---

## 5. 起動順序

```
1. PostgreSQL が起動済みであることを確認
2. UEAgent サービス起動 (Windows サービス or dotnet run)
3. Signalling Server 起動 (UEAgent が自動起動)
4. WebOrchestrator 起動 (IIS または dotnet run)
5. ブラウザで https://{WebServer}/admin にアクセスして ONLINE を確認
6. ブラウザで https://{WebServer}/ からコンテンツを選択してストリーミング開始
```

---

## 6. Signalling Server /api/stats の確認

```bash
# Signalling Server が起動しているか確認
curl http://localhost:8080/api/stats
# → {"streamers":1,"players":0}  ← UE5 接続済み
# → {"streamers":1,"players":1}  ← ブラウザ接続済み
```

---

## 7. トラブルシューティング

| 症状 | 原因 | 対処 |
|------|------|------|
| UEAgent が OFFLINE | Heartbeat が 30 秒以上途絶 | UEAgent サービスの再起動 |
| セッション起動後に画面が出ない | UE5 → Signalling 接続失敗 | ポート 8888 の疎通確認 |
| ブラウザに映像が出ない | Signalling → ブラウザ WebSocket 失敗 | ポート 8080 のファイアウォール確認 |
| `activeSessions` が減らない | セッション終了コールバック失敗 | `OrchestratorCallbackUrl` の設定確認 |
| GPU エンコードエラー | NVENC が使えない | NVIDIA ドライバー確認 / GPU が RTX か確認 |
