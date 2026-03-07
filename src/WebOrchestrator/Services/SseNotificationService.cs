using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;

namespace WebOrchestrator.Services;

/// <summary>
/// Server-Sent Events (SSE) を複数クライアントへブロードキャストするサービス。
/// 管理ダッシュボードがリアルタイムでサーバー/セッション状態を受信する。
/// </summary>
public interface ISseNotificationService
{
    IAsyncEnumerable<string> SubscribeAsync(CancellationToken ct);
    Task BroadcastAsync(SseEvent evt, CancellationToken ct = default);
}

public record SseEvent
{
    public string EventType { get; init; } = "message";
    public object? Data     { get; init; }
}

public class SseNotificationService(ILogger<SseNotificationService> logger)
    : ISseNotificationService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    // 接続中のクライアント: ClientId → Channel
    private readonly ConcurrentDictionary<Guid, System.Threading.Channels.Channel<string>>
        _clients = new();

    public async IAsyncEnumerable<string> SubscribeAsync(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var clientId = Guid.NewGuid();
        var channel  = System.Threading.Channels.Channel.CreateUnbounded<string>(
            new System.Threading.Channels.UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

        _clients[clientId] = channel;
        logger.LogInformation("SSE クライアント接続: {Id} (計{Count}件)",
            clientId, _clients.Count);

        try
        {
            // 接続直後に初期 ping を送信
            yield return "event: connected\ndata: {}\n\n";

            await foreach (var msg in channel.Reader.ReadAllAsync(ct))
                yield return msg;
        }
        finally
        {
            _clients.TryRemove(clientId, out _);
            logger.LogInformation("SSE クライアント切断: {Id} (残{Count}件)",
                clientId, _clients.Count);
        }
    }

    public async Task BroadcastAsync(SseEvent evt, CancellationToken ct = default)
    {
        var json    = JsonSerializer.Serialize(evt.Data, JsonOpts);
        var payload = $"event: {evt.EventType}\ndata: {json}\n\n";

        foreach (var (id, channel) in _clients)
        {
            try { await channel.Writer.WriteAsync(payload, ct); }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "SSE ブロードキャスト失敗: クライアント {Id}", id);
            }
        }
    }
}
