using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedModels.Data;
using SharedModels.Models;
using WebOrchestrator.Services;

namespace WebOrchestrator.Controllers;

/// <summary>
/// UEAgent からのコールバックを受け取る内部 API。
/// ローカルネットワーク内からのみ呼ばれることを想定。
/// </summary>
[ApiController]
[Route("api/session")]
[AllowAnonymous] // UEAgent は Windows 認証を持たないため除外
public class SessionCallbackController(
    AppDbContext db,
    ISseNotificationService sseNotifier,
    ILogger<SessionCallbackController> logger) : ControllerBase
{
    /// <summary>UEAgent からのセッション終了通知</summary>
    [HttpPost("ended")]
    public async Task<IActionResult> SessionEnded(
        [FromBody] SessionEndedRequest req, CancellationToken ct)
    {
        logger.LogInformation("セッション終了通知受信: {SessionId}", req.SessionId);

        var session = await db.Sessions
            .Include(s => s.Server)
            .FirstOrDefaultAsync(s => s.Id == req.SessionId, ct);

        if (session is null)
        {
            logger.LogWarning("対象セッションが DB に見つかりません: {SessionId}", req.SessionId);
            return NotFound();
        }

        session.Status  = SessionStatus.Stopped;
        session.EndedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        // SSE でダッシュボードにリアルタイム通知
        await sseNotifier.BroadcastAsync(new SseEvent
        {
            EventType = "session_ended",
            Data      = new { req.SessionId, session.Server?.Name }
        }, ct);

        logger.LogInformation("セッション {SessionId} を stopped に更新しました", req.SessionId);
        return Ok();
    }
}

public record SessionEndedRequest(Guid SessionId);
