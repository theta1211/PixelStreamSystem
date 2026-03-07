using System.Net.Http.Json;
using SharedModels.Models;

namespace WebOrchestrator.Services;

/// <summary>UEAgent の HTTP API を呼び出すクライアント</summary>
public interface IAgentClient
{
    Task<StartSessionResponse?> StartSessionAsync(
        Server server, Content content, string userName, CancellationToken ct = default);
}

public class AgentClient(HttpClient http, ILogger<AgentClient> logger) : IAgentClient
{
    public async Task<StartSessionResponse?> StartSessionAsync(
        Server server, Content content, string userName, CancellationToken ct = default)
    {
        var request = new StartSessionRequest
        {
            ContentId    = content.Id,
            ProjectPath  = content.ProjectPath,
            MapName      = content.MapName,
            PSPort       = content.PixelStreamingPort,
            SignallingPort = content.SignallingPort,
            HttpPort     = content.HttpPort,
            ExtraArgs    = content.ExtraArgs ?? string.Empty,
            UserName     = userName
        };

        var url = $"{server.AgentBaseUrl}/api/session/start";
        logger.LogInformation("UEAgent へ起動リクエスト送信: {Url}", url);

        try
        {
            var response = await http.PostAsJsonAsync(url, request, ct);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<StartSessionResponse>(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "UEAgent リクエスト失敗: {Url}", url);
            return null;
        }
    }
}

// ── DTOs ────────────────────────────────────────────────────

public record StartSessionRequest
{
    public Guid   ContentId      { get; init; }
    public string ProjectPath    { get; init; } = string.Empty;
    public string? MapName       { get; init; }
    public int    PSPort         { get; init; }
    public int    SignallingPort { get; init; }
    public int    HttpPort       { get; init; }
    public string ExtraArgs      { get; init; } = string.Empty;
    public string UserName       { get; init; } = string.Empty;
}

public record StartSessionResponse
{
    public Guid   SessionId  { get; init; }
    public string StreamUrl  { get; init; } = string.Empty;
    public bool   Success    { get; init; }
    public string? ErrorMessage { get; init; }
}
