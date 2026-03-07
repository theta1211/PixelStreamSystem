using System.Net.Http.Json;
using Microsoft.Extensions.Options;
using UEAgent.Workers;

namespace UEAgent.Services;

/// <summary>
/// セッション終了を WebOrchestrator へ通知するクライアント。
/// UEAgent がプロセス終了を検知した際に呼び出される。
/// </summary>
public interface IOrchestratorCallbackClient
{
    Task NotifySessionEndedAsync(Guid sessionId, CancellationToken ct = default);
}

public class OrchestratorCallbackClient(
    HttpClient http,
    IOptions<AgentOptions> options,
    ILogger<OrchestratorCallbackClient> logger) : IOrchestratorCallbackClient
{
    public async Task NotifySessionEndedAsync(Guid sessionId, CancellationToken ct = default)
    {
        var callbackUrl = options.Value.OrchestratorCallbackUrl;
        if (string.IsNullOrEmpty(callbackUrl))
        {
            logger.LogDebug("OrchestratorCallbackUrl が未設定のため通知をスキップします。");
            return;
        }

        var url = $"{callbackUrl.TrimEnd('/')}/api/session/ended";
        try
        {
            var res = await http.PostAsJsonAsync(url, new { sessionId }, ct);
            if (res.IsSuccessStatusCode)
                logger.LogInformation("セッション終了通知成功: {SessionId}", sessionId);
            else
                logger.LogWarning("セッション終了通知 HTTP {Status}: {SessionId}",
                    (int)res.StatusCode, sessionId);
        }
        catch (Exception ex)
        {
            // 通知失敗はログのみ (プロセス終了処理は継続する)
            logger.LogWarning(ex, "セッション終了通知失敗: {SessionId}", sessionId);
        }
    }
}
