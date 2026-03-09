using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Options;
using UEAgent.Workers;

namespace UEAgent.Services;

/// <summary>
/// UE5 プロセスと Signalling Server プロセスのライフサイクルを管理する。
/// </summary>
public interface IProcessManagerService
{
    Task<LaunchResult> LaunchSessionAsync(LaunchRequest request, CancellationToken ct = default);
    Task StopSessionAsync(Guid sessionId, CancellationToken ct = default);
    int ActiveSessionCount { get; }
    IReadOnlyDictionary<Guid, RunningSession> RunningSessions { get; }
}

public class ProcessManagerService(
    IOptions<AgentOptions> options,
    IOrchestratorCallbackClient callbackClient,
    ILogger<ProcessManagerService> logger) : IProcessManagerService
{
    private readonly ConcurrentDictionary<Guid, RunningSession> _sessions = new();

    public int ActiveSessionCount => _sessions.Count(kvp => !kvp.Value.IsTerminated);

    public IReadOnlyDictionary<Guid, RunningSession> RunningSessions => _sessions;

    public async Task<LaunchResult> LaunchSessionAsync(
        LaunchRequest request, CancellationToken ct = default)
    {
        var sessionId = request.SessionId == Guid.Empty ? Guid.NewGuid() : request.SessionId;
        logger.LogInformation("セッション起動開始: {SessionId} Content={ContentId}",
            sessionId, request.ContentId);

        try
        {
            Process? signallingProcess;
            Process? ueProcess;

            if (options.Value.DryRun)
            {
                // ── ドライランモード ──────────────────────────────────
                // UE5 / Signalling を実際には起動せずフローのみ検証する
                logger.LogWarning("[DRY RUN] プロセスは起動しません。フローのみ確認します。");
                signallingProcess = null;
                ueProcess         = null;
                await Task.Delay(500, ct); // 起動待機を模擬
            }
            else
            {
                // 1. Signalling Server を先に起動
                signallingProcess = StartSignallingServer(
                    request.SignallingPort, request.HttpPort, request.PSPort);

                // Signalling Server の起動を少し待機
                await Task.Delay(2000, ct);

                // 2. UE5 プロセスを起動
                ueProcess = StartUEProcess(request);
            }

            var session = new RunningSession
            {
                SessionId         = sessionId,
                ContentId         = request.ContentId,
                UEProcess         = ueProcess,
                SignallingProcess  = signallingProcess,
                ServerIpAddress   = options.Value.ServerIpAddress,
                HttpPort          = request.HttpPort,
                StartedAt         = DateTimeOffset.UtcNow
            };

            _sessions[sessionId] = session;

            // 3. プロセス終了時の監視タスクを起動 (接続人数 0 検知)
            _ = MonitorSessionAsync(session, ct);

            var streamUrl = $"http://{options.Value.ServerIpAddress}:{request.HttpPort}";
            logger.LogInformation("セッション起動成功: {SessionId} StreamUrl={Url}",
                sessionId, streamUrl);

            return new LaunchResult
            {
                Success           = true,
                SessionId         = sessionId,
                StreamUrl         = streamUrl,
                UEProcessPid      = ueProcess?.Id,
                SignallingProcessPid = signallingProcess?.Id
            };
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "セッション起動失敗: {SessionId}", sessionId);
            return new LaunchResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task StopSessionAsync(Guid sessionId, CancellationToken ct = default)
    {
        if (!_sessions.TryGetValue(sessionId, out var session))
        {
            logger.LogWarning("停止対象セッションが見つかりません: {SessionId}", sessionId);
            return;
        }

        logger.LogInformation("セッション停止: {SessionId}", sessionId);
        await TerminateSessionAsync(session);
        _sessions.TryRemove(sessionId, out _);

        // WebOrchestrator にセッション終了を通知
        _ = callbackClient.NotifySessionEndedAsync(sessionId);
    }

    // ────────────────────────────────────────────────────────
    // Private helpers
    // ────────────────────────────────────────────────────────

    private Process? StartUEProcess(LaunchRequest request)
    {
        // ProjectPath が .exe ならパッケージ済みアプリとして直接起動。
        // .uproject ならエディタ経由で起動。
        bool isPackagedExe = request.ProjectPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);

        string exePath;
        string args;

        if (isPackagedExe)
        {
            // ファイル名のみ (例: StreamingContent_01.exe) の場合は PackagesBasePath と結合
            exePath = Path.IsPathRooted(request.ProjectPath)
                ? request.ProjectPath
                : Path.Combine(options.Value.PackagesBasePath, request.ProjectPath);
            args    = BuildPackagedAppArguments(request);
        }
        else
        {
            exePath = options.Value.UE5EnginePath;
            args    = BuildEditorArguments(request);
        }

        if (!File.Exists(exePath))
        {
            logger.LogWarning("UE5 実行ファイルが見つかりません: {Path}", exePath);
            return null;
        }

        logger.LogInformation("UE5 起動: {Exe} {Args}", exePath, args);

        var psi = new ProcessStartInfo(exePath, args)
        {
            UseShellExecute        = false,
            RedirectStandardOutput = false,
            RedirectStandardError  = false,
            CreateNoWindow         = true
        };

        return Process.Start(psi);
    }

    /// <summary>
    /// パッケージ済み exe 用の起動引数を生成する。
    /// プロジェクトパスは不要 (exe 自体がゲーム)。
    /// </summary>
    private static string BuildPackagedAppArguments(LaunchRequest request)
    {
        var args = new List<string>
        {
            "-ForceRes",
            "-ResX=1920",
            "-ResY=1080",
            "-RenderOffScreen",
            "-PixelStreamingIP=127.0.0.1",
            $"-PixelStreamingPort={request.PSPort}",
            "-PixelStreamingEncoderRateControl=VBR",
            "-AllowPixelStreamingCommands"
        };

        if (!string.IsNullOrEmpty(request.ExtraArgs))
            args.Add(request.ExtraArgs);

        return string.Join(" ", args);
    }

    /// <summary>
    /// エディタ (UnrealEditor.exe) 経由の起動引数を生成する。
    /// .uproject ファイルを指定してゲームモードで起動する。
    /// </summary>
    private static string BuildEditorArguments(LaunchRequest request)
    {
        // UE5.6 の Pixel Streaming 起動引数リファレンス:
        //   https://dev.epicgames.com/documentation/en-us/unreal-engine/pixel-streaming-reference
        var args = new List<string>
        {
            $"\"{request.ProjectPath}\"",
            "-game",
            "-windowed",
            "-ForceRes",
            "-ResX=1920",
            "-ResY=1080",
            "-RenderOffScreen",
            "-PixelStreamingIP=127.0.0.1",
            $"-PixelStreamingPort={request.PSPort}",
            "-PixelStreamingEncoderRateControl=VBR",
            "-AllowPixelStreamingCommands"
        };

        if (!string.IsNullOrEmpty(request.MapName))
            args.Add(request.MapName);

        if (!string.IsNullOrEmpty(request.ExtraArgs))
            args.Add(request.ExtraArgs);

        return string.Join(" ", args);
    }

    private Process? StartSignallingServer(int signallingPort, int httpPort, int psPort)
    {
        var scriptPath = options.Value.SignallingServerScript;
        if (!File.Exists(scriptPath))
        {
            logger.LogWarning("Signalling Server スクリプトが見つかりません: {Path}", scriptPath);
            return null;
        }

        // PowerShell で Signalling Server を起動
        var args = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\" " +
                   $"--StreamerPort {psPort} " +
                   $"--HttpPort {httpPort} " +
                   $"--SFUPort {signallingPort}";

        logger.LogInformation("Signalling Server 起動: powershell {Args}", args);

        var psi = new ProcessStartInfo("powershell.exe", args)
        {
            UseShellExecute        = false,
            RedirectStandardOutput = false,
            CreateNoWindow         = true,
            WorkingDirectory       = Path.GetDirectoryName(scriptPath)
        };

        return Process.Start(psi);
    }

    private async Task MonitorSessionAsync(RunningSession session, CancellationToken ct)
    {
        var idleTimeout = TimeSpan.FromSeconds(options.Value.SessionIdleTimeoutSeconds);
        logger.LogInformation("セッション監視開始: {SessionId}", session.SessionId);

        while (!ct.IsCancellationRequested && !session.IsTerminated)
        {
            await Task.Delay(5000, ct); // 5 秒おきにチェック

            var ueProcess = session.UEProcess;

            // DryRun 時は null プロセスを「生きている」とみなす (手動停止まで維持)
            if (ueProcess is null && options.Value.DryRun)
                continue;

            if (ueProcess is null || ueProcess.HasExited)
            {
                logger.LogInformation(
                    "UE プロセス終了検知 → セッション {SessionId} を停止します", session.SessionId);
                await TerminateSessionAsync(session);
                _sessions.TryRemove(session.SessionId, out _);
                return;
            }
        }
    }

    private async Task TerminateSessionAsync(RunningSession session)
    {
        session.IsTerminated = true;

        await KillProcessSafeAsync(session.UEProcess, "UE5");
        await KillProcessSafeAsync(session.SignallingProcess, "Signalling");
    }

    private async Task KillProcessSafeAsync(Process? process, string name)
    {
        if (process is null) return;
        try
        {
            if (!process.HasExited)
            {
                logger.LogInformation("{Name} プロセス (PID={Pid}) を終了します", name, process.Id);
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync();
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "{Name} プロセス終了中にエラー", name);
        }
    }
}

// ── DTOs / Models ────────────────────────────────────────────

public record LaunchRequest
{
    public Guid   SessionId     { get; init; }
    public Guid   ContentId     { get; init; }
    public string ProjectPath   { get; init; } = string.Empty;
    public string? MapName      { get; init; }
    public int    PSPort        { get; init; } = 8888;
    public int    SignallingPort { get; init; } = 8080;
    public int    HttpPort      { get; init; } = 80;
    public string ExtraArgs     { get; init; } = string.Empty;
    public string UserName      { get; init; } = string.Empty;
}

public record LaunchResult
{
    public bool   Success             { get; init; }
    public Guid   SessionId           { get; init; }
    public string StreamUrl           { get; init; } = string.Empty;
    public int?   UEProcessPid        { get; init; }
    public int?   SignallingProcessPid { get; init; }
    public string? ErrorMessage       { get; init; }
}

public class RunningSession
{
    public Guid     SessionId         { get; init; }
    public Guid     ContentId         { get; init; }
    public Process? UEProcess         { get; set; }
    public Process? SignallingProcess  { get; set; }
    public string   ServerIpAddress   { get; init; } = string.Empty;
    public int      HttpPort          { get; init; }
    public DateTimeOffset StartedAt   { get; init; }
    public bool     IsTerminated      { get; set; }
}
