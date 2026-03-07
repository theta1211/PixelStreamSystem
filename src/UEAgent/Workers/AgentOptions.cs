namespace UEAgent.Workers;

public class AgentOptions
{
    public const string Section = "Agent";

    /// <summary>HTTP リスナーポート</summary>
    public int ListenPort { get; set; } = 5100;

    /// <summary>
    /// HttpListener のバインドホスト。
    ///   "localhost" → 管理者権限不要 (開発環境向け)
    ///   "+"         → 全インターフェース (本番: netsh urlacl 登録が必要)
    /// </summary>
    public string ListenHost { get; set; } = "localhost";

    /// <summary>
    /// true にすると UE5/Signalling プロセスを実際には起動しない。
    /// UE5 未インストール環境でのフロー確認用。
    /// </summary>
    public bool DryRun { get; set; } = false;

    /// <summary>
    /// セッション終了を通知する WebOrchestrator のベース URL。
    /// 例: "http://192.168.1.10:5000"  (空文字の場合は通知しない)
    /// </summary>
    public string OrchestratorCallbackUrl { get; set; } = string.Empty;

    /// <summary>DB に登録するサーバー名</summary>
    public string ServerName { get; set; } = "UE-Server";

    /// <summary>DB に登録するサーバー IP (WebOrchestrator からアクセスできる IP)</summary>
    public string ServerIpAddress { get; set; } = "127.0.0.1";

    /// <summary>Heartbeat 更新間隔 (秒)</summary>
    public int HeartbeatIntervalSeconds { get; set; } = 10;

    /// <summary>接続ゼロ検知後、プロセスを終了するまでの待機秒数</summary>
    public int SessionIdleTimeoutSeconds { get; set; } = 60;

    /// <summary>UnrealEditor.exe の絶対パス</summary>
    public string UE5EnginePath { get; set; } =
        @"C:\Program Files\Epic Games\UE_5.6\Engine\Binaries\Win64\UnrealEditor.exe";

    /// <summary>Signalling Server 起動スクリプトの絶対パス</summary>
    public string SignallingServerScript { get; set; } =
        @"C:\Program Files\Epic Games\UE_5.6\Samples\PixelStreaming\WebServers\SignallingWebServer\platform_scripts\cmd\Start_SignallingServer.ps1";
}
