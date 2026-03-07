using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedModels.Data;
using SharedModels.Models;
using WebOrchestrator.Services;

namespace WebOrchestrator.Controllers;

[Authorize]
[Route("stream")]
public class StreamController(
    AppDbContext db,
    ILoadBalancerService loadBalancer,
    IAgentClient agentClient,
    ILogger<StreamController> logger) : Controller
{
    /// <summary>
    /// コンテンツ選択 → 最小負荷サーバー選択 → UEAgent 起動リクエスト → PS URL へリダイレクト
    /// </summary>
    [HttpGet("launch/{contentId:guid}")]
    public async Task<IActionResult> Launch(Guid contentId, CancellationToken ct)
    {
        // 1. コンテンツ取得
        var content = await db.Contents
            .FirstOrDefaultAsync(c => c.Id == contentId && c.IsActive, ct);

        if (content is null)
            return NotFound("指定されたコンテンツが見つかりません。");

        // 2. 最小負荷サーバー選択
        var server = await loadBalancer.SelectLeastLoadedServerAsync(ct);
        if (server is null)
            return StatusCode(503, "現在利用可能なサーバーがありません。しばらくお待ちください。");

        var userName = User.Identity?.Name ?? "anonymous";

        // 3. UEAgent へ起動リクエスト
        var result = await agentClient.StartSessionAsync(server, content, userName, ct);

        if (result is null || !result.Success)
        {
            logger.LogError("セッション起動失敗: Server={Server}, Content={Content}, Error={Err}",
                server.Name, content.Name, result?.ErrorMessage);
            return StatusCode(503, $"セッション起動に失敗しました: {result?.ErrorMessage}");
        }

        // 4. セッションを DB に記録
        var session = new Session
        {
            Id        = result.SessionId,
            ServerId  = server.Id,
            ContentId = content.Id,
            UserName  = userName,
            StreamUrl = result.StreamUrl,
            Status    = SessionStatus.Running
        };
        db.Sessions.Add(session);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("セッション起動成功: {SessionId} → {Url}",
            session.Id, result.StreamUrl);

        // 5. Pixel Streaming URL へリダイレクト
        return Redirect(result.StreamUrl);
    }

    /// <summary>サーバー稼働状況 API (管理者向け)</summary>
    [HttpGet("status")]
    public async Task<IActionResult> Status(CancellationToken ct)
    {
        var threshold = DateTimeOffset.UtcNow.AddSeconds(-30);
        var servers = await db.Servers
            .Where(s => s.IsEnabled)
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.IpAddress,
                s.AgentPort,
                s.ActiveSessions,
                s.MaxSessions,
                IsAlive = s.LastHeartbeat >= threshold,
                LastHeartbeatAgo = (int)(DateTimeOffset.UtcNow - s.LastHeartbeat).TotalSeconds
            })
            .ToListAsync(ct);

        return Json(servers);
    }
}
