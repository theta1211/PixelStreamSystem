using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using UEAgent.Services;

namespace UEAgent.Workers;

/// <summary>
/// 各セッションの Signalling Server をポーリングし、
/// プレイヤー接続数が 0 のまま IdleTimeout を超えたらセッションを自動終了する。
///
/// UE5.6 Pixel Streaming Infrastructure v2 の REST API:
///   GET http://{host}:{httpPort}/api/stats
///   → { "streamers": 1, "players": 2 }
///
/// DryRun 時はポーリングを行わず、常に "players=1" と見なして終了しない。
/// </summary>
public class SignallingMonitorWorker(
    IProcessManagerService processManager,
    IHttpClientFactory httpClientFactory,
    IOptions<AgentOptions> options,
    ILogger<SignallingMonitorWorker> logger) : BackgroundService
{
    // セッションごとの「プレイヤー 0 が続いている時間」を記録
    private readonly Dictionary<Guid, DateTimeOffset> _idleSince = [];
    private const int PollIntervalMs = 5_000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.DryRun)
        {
            logger.LogWarning("[DRY RUN] SignallingMonitorWorker は DryRun モードでスキップします。");
            return;
        }

        logger.LogInformation("SignallingMonitorWorker 起動 (poll={Ms}ms, idleTimeout={Sec}s)",
            PollIntervalMs, options.Value.SessionIdleTimeoutSeconds);

        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(PollIntervalMs, stoppingToken);
            await PollAllSessionsAsync(stoppingToken);
        }
    }

    private async Task PollAllSessionsAsync(CancellationToken ct)
    {
        var sessions = processManager.RunningSessions;
        if (sessions.Count == 0) return;

        var http    = httpClientFactory.CreateClient("signalling");
        var timeout = TimeSpan.FromSeconds(options.Value.SessionIdleTimeoutSeconds);

        foreach (var (sessionId, session) in sessions)
        {
            if (session.IsTerminated) continue;

            // ── UE プロセスが既に終了していたら即座に停止 ───────
            if (session.UEProcess is { HasExited: true })
            {
                logger.LogInformation(
                    "UE プロセス終了検知 → セッション {Id} を停止します", sessionId);
                await processManager.StopSessionAsync(sessionId, ct);
                _idleSince.Remove(sessionId);
                continue;
            }

            // ── Signalling Server の /api/stats をポーリング ────
            var statsUrl = $"http://localhost:{session.HttpPort}/api/stats";
            int players  = await FetchPlayerCountAsync(http, statsUrl, ct);

            if (players > 0)
            {
                // プレイヤーがいる → アイドルタイマーをリセット
                _idleSince.Remove(sessionId);
                logger.LogDebug("セッション {Id}: players={Count}", sessionId, players);
            }
            else
            {
                // プレイヤー 0
                if (!_idleSince.TryGetValue(sessionId, out var since))
                {
                    _idleSince[sessionId] = DateTimeOffset.UtcNow;
                    logger.LogInformation("セッション {Id}: players=0 検知 (アイドルタイマー開始)", sessionId);
                }
                else if (DateTimeOffset.UtcNow - since >= timeout)
                {
                    logger.LogInformation(
                        "セッション {Id}: {Sec}s 間プレイヤーなし → 自動終了",
                        sessionId, (int)(DateTimeOffset.UtcNow - since).TotalSeconds);
                    await processManager.StopSessionAsync(sessionId, ct);
                    _idleSince.Remove(sessionId);
                }
            }
        }

        // 終了済みセッションのアイドル記録を掃除
        var terminated = _idleSince.Keys
            .Where(id => !sessions.ContainsKey(id))
            .ToList();
        foreach (var id in terminated) _idleSince.Remove(id);
    }

    /// <summary>
    /// Signalling Server の /api/stats からプレイヤー数を取得する。
    /// 取得失敗時は -1 を返す (= 停止判定から除外)。
    /// </summary>
    private async Task<int> FetchPlayerCountAsync(
        HttpClient http, string url, CancellationToken ct)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(3));

            var stats = await http.GetFromJsonAsync<SignallingStats>(url, cts.Token);
            return stats?.Players ?? 0;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            // Signalling Server 未起動や一時的なエラーは警告のみ (停止判定しない)
            logger.LogWarning("Signalling Stats 取得失敗 ({Url}): {Msg}", url, ex.Message);
            return -1;
        }
    }

    private record SignallingStats(int Streamers, int Players);
}
