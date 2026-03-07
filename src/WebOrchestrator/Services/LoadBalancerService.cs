using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SharedModels.Data;
using SharedModels.Models;

namespace WebOrchestrator.Services;

public interface ILoadBalancerService
{
    /// <summary>
    /// DB から最も負荷の低い利用可能なサーバーを選択する。
    /// 候補がなければ null を返す。
    /// </summary>
    Task<Server?> SelectLeastLoadedServerAsync(CancellationToken ct = default);
}

public class LoadBalancerService(
    AppDbContext db,
    IOptions<PixelStreamOptions> options,
    ILogger<LoadBalancerService> logger) : ILoadBalancerService
{
    public async Task<Server?> SelectLeastLoadedServerAsync(CancellationToken ct = default)
    {
        var threshold = DateTimeOffset.UtcNow
            .AddSeconds(-options.Value.ServerHeartbeatThresholdSeconds);

        // 条件:
        //   1. is_enabled = true
        //   2. last_heartbeat が閾値以内 (死活監視)
        //   3. active_sessions < max_sessions (空きあり)
        //   4. active_sessions が最小のものを選択
        var server = await db.Servers
            .Where(s => s.IsEnabled
                     && s.LastHeartbeat >= threshold
                     && s.ActiveSessions < s.MaxSessions)
            .OrderBy(s => s.ActiveSessions)          // 最小負荷優先
            .ThenBy(s => s.LastHeartbeat)            // 同負荷なら最近ハートビートのある方
            .FirstOrDefaultAsync(ct);

        if (server is null)
            logger.LogWarning("利用可能なサーバーが見つかりませんでした (heartbeat threshold: {Sec}s)",
                options.Value.ServerHeartbeatThresholdSeconds);
        else
            logger.LogInformation("サーバー選択: {Name} ({Ip}) ActiveSessions={Active}/{Max}",
                server.Name, server.IpAddress, server.ActiveSessions, server.MaxSessions);

        return server;
    }
}

public class PixelStreamOptions
{
    public const string Section = "PixelStream";
    public int ServerHeartbeatThresholdSeconds { get; set; } = 30;
    public int AgentRequestTimeoutSeconds { get; set; } = 30;
}
