namespace UEAgent.Workers;

public class AgentOptions
{
    public const string Section = "Agent";

    /// <summary>HTTP リスナーポート</summary>
    public int ListenPort { get; set; } = 5100;

    /// <summary>
    /// HttpListener のバインドホスト。DB の servers.ip_address と一致させる必要がある。
    ///   "127.0.0.1" → ローカルループバック (同一マシン構成・開発環境向け)
    ///   "localhost"  → ホスト名 "localhost" のみ受付 (127.0.0.1 とは別扱い)
    ///   "+"          → 全インターフェース (本番・別マシン構成: netsh urlacl 登録が必要)
    /// </summary>
    public string ListenHost { get; set; } = "127.0.0.1";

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

    /// <summary>
    /// パッケージ済みコンテンツ (.exe) の格納ベースディレクトリ。
    /// DB の project_path がファイル名のみの場合、このパスと結合してフルパスを生成する。
    /// 例: C:\dev\UE5.6_packages\Windows
    /// </summary>
    public string PackagesBasePath { get; set; } =
        @"C:\dev\UE5.6_packages\Windows";

    /// <summary>
    /// UnrealEditor.exe の絶対パス。
    /// コンテンツの ProjectPath が .uproject の場合 (エディタモード) のみ使用する。
    /// パッケージ済み exe (.exe) の場合は PackagesBasePath + ProjectPath を直接起動する。
    /// </summary>
    public string UE5EnginePath { get; set; } =
        @"C:\Program Files\Epic Games\UE_5.6\Engine\Binaries\Win64\UnrealEditor.exe";

    /// <summary>
    /// Signalling Server 起動スクリプト (.ps1) の絶対パス。
    /// get_ps_servers.bat /v 5.6 を実行後に生成される。
    /// 例: C:\dev\UE5.6_packages\Windows\StreamingContent_01\Samples\PixelStreaming\WebServers\SignallingWebserver\platform_scripts\cmd\Start_SignallingServer.ps1
    /// </summary>
    public string SignallingServerScript { get; set; } =
        @"C:\dev\UE5.6_packages\Windows\StreamingContent_01\Samples\PixelStreaming\WebServers\SignallingWebserver\platform_scripts\cmd\Start_SignallingServer.ps1";
}
