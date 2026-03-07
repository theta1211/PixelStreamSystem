using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SharedModels.Data;
using UEAgent.Services;

namespace UEAgent.Workers;

/// <summary>
/// 10 秒おきに DB の servers テーブルを更新する死活監視 Worker。
/// active_sessions と last_heartbeat を書き込む。
/// </summary>
public class HeartbeatWorker(
    IServiceProvider serviceProvider,
    IProcessManagerService processManager,
    IOptions<AgentOptions> options,
    ILogger<HeartbeatWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("HeartbeatWorker 起動 (interval={Sec}s)",
            options.Value.HeartbeatIntervalSeconds);

        // サーバーレコードが存在しない場合は自動登録 (DB 接続失敗はリトライ)
        await RetryUntilSuccessAsync(EnsureServerRegisteredAsync, stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await UpdateHeartbeatAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Heartbeat 更新中にエラー発生");
            }

            await Task.Delay(
                TimeSpan.FromSeconds(options.Value.HeartbeatIntervalSeconds),
                stoppingToken);
        }
    }

    /// <summary>
    /// DB 接続エラー時に最大 <paramref name="maxRetries"/> 回リトライする。
    /// ホストを停止させないためのガード。
    /// </summary>
    private async Task RetryUntilSuccessAsync(
        Func<CancellationToken, Task> action,
        CancellationToken ct,
        int maxRetries = 10,
        int intervalSec = 5)
    {
        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                await action(ct);
                return;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                logger.LogWarning(ex,
                    "DB 操作失敗 (試行 {Attempt}/{Max})。{Sec}s 後にリトライします。",
                    attempt, maxRetries, intervalSec);

                if (attempt == maxRetries)
                {
                    logger.LogError("最大リトライ回数に達しました。Heartbeat を継続しますが DB 更新はスキップされます。");
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(intervalSec), ct);
            }
        }
    }

    private async Task EnsureServerRegisteredAsync(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var server = await db.Servers
            .FirstOrDefaultAsync(s => s.IpAddress == options.Value.ServerIpAddress, ct);

        if (server is null)
        {
            server = new SharedModels.Models.Server
            {
                Name          = options.Value.ServerName,
                IpAddress     = options.Value.ServerIpAddress,
                AgentPort     = options.Value.ListenPort,
                LastHeartbeat = DateTimeOffset.UtcNow
            };
            db.Servers.Add(server);
            await db.SaveChangesAsync(ct);
            logger.LogInformation("サーバー自動登録: {Name} ({Ip})",
                server.Name, server.IpAddress);
        }
    }

    private async Task UpdateHeartbeatAsync(CancellationToken ct)
    {
        using var scope = serviceProvider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var server = await db.Servers
            .FirstOrDefaultAsync(s => s.IpAddress == options.Value.ServerIpAddress, ct);

        if (server is null)
        {
            logger.LogWarning("Heartbeat 対象サーバーが DB に見つかりません: {Ip}",
                options.Value.ServerIpAddress);
            return;
        }

        var activeSessions = processManager.ActiveSessionCount;
        server.ActiveSessions = activeSessions;
        server.LastHeartbeat  = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);

        logger.LogDebug("Heartbeat 送信完了: ActiveSessions={Count}", activeSessions);
    }
}
