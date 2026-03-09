using Microsoft.Extensions.Options;
using UEAgent.Services;

namespace UEAgent.Workers;

/// <summary>
/// 各セッションのライフサイクルを監視し、以下の条件でセッションを自動終了する。
///
///   1. UE5 プロセスが終了した場合 → 即座に停止
///   2. セッション継続時間が MaxSessionDurationSeconds を超えた場合 → 強制終了
///
/// ※ Signalling Server の REST API (/api/status) は Windows ジャンクション経由の
///    Node.js 環境で UNKNOWN エラーが発生するため使用しない。
/// </summary>
public class SignallingMonitorWorker(
    IProcessManagerService processManager,
    IOptions<AgentOptions> options,
    ILogger<SignallingMonitorWorker> logger) : BackgroundService
{
    private const int PollIntervalMs = 5_000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.DryRun)
        {
            logger.LogWarning("[DRY RUN] SignallingMonitorWorker は DryRun モードでスキップします。");
            return;
        }

        var maxDuration = options.Value.MaxSessionDurationSeconds;
        logger.LogInformation(
            "SignallingMonitorWorker 起動 (poll={Ms}ms, maxDuration={Sec}s)",
            PollIntervalMs, maxDuration <= 0 ? "無制限" : maxDuration.ToString());

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(PollIntervalMs, stoppingToken);
            await CheckAllSessionsAsync(stoppingToken);
        }
    }

    private async Task CheckAllSessionsAsync(CancellationToken ct)
    {
        var sessions = processManager.RunningSessions;
        if (sessions.Count == 0) return;

        var maxDuration = options.Value.MaxSessionDurationSeconds;

        foreach (var (sessionId, session) in sessions)
        {
            if (session.IsTerminated) continue;

            // ── 1. UE プロセス終了検知 ────────────────────────────
            if (session.UEProcess is { HasExited: true })
            {
                logger.LogInformation(
                    "UE プロセス終了検知 → セッション {Id} を停止します", sessionId);
                await processManager.StopSessionAsync(sessionId, ct);
                continue;
            }

            // ── 2. 最大セッション継続時間チェック ─────────────────
            if (maxDuration > 0)
            {
                var elapsed = DateTimeOffset.UtcNow - session.StartedAt;
                if (elapsed.TotalSeconds >= maxDuration)
                {
                    logger.LogInformation(
                        "セッション {Id}: 最大継続時間 {Sec}s 超過 ({Elapsed:F0}s) → 強制終了",
                        sessionId, maxDuration, elapsed.TotalSeconds);
                    await processManager.StopSessionAsync(sessionId, ct);
                }
            }
        }
    }
}
