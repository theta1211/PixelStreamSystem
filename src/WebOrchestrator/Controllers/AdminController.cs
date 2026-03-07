using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SharedModels.Data;
using SharedModels.Models;
using WebOrchestrator.Models;
using WebOrchestrator.Services;

namespace WebOrchestrator.Controllers;

[Authorize]
[Route("admin")]
public class AdminController(
    AppDbContext db,
    ISseNotificationService sseNotifier) : Controller
{
    private static readonly int HeartbeatThresholdSec = 30;

    // GET /admin
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var servers = await db.Servers
            .Include(s => s.Sessions.Where(ses => ses.Status == SessionStatus.Running))
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

        var contents = await db.Contents
            .Where(c => c.IsActive)
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

        var recentSessions = await db.Sessions
            .Include(s => s.Server)
            .Include(s => s.Content)
            .OrderByDescending(s => s.StartedAt)
            .Take(20)
            .ToListAsync(ct);

        var vm = new AdminDashboardViewModel
        {
            Servers               = servers,
            Contents              = contents,
            RecentSessions        = recentSessions,
            HeartbeatThresholdSec = HeartbeatThresholdSec
        };

        return View(vm);
    }

    // POST /admin/server/toggle/{id}
    [HttpPost("server/toggle/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleServer(Guid id, CancellationToken ct)
    {
        var server = await db.Servers.FindAsync([id], ct);
        if (server is null) return NotFound();

        server.IsEnabled = !server.IsEnabled;
        await db.SaveChangesAsync(ct);

        // SSE でダッシュボードに即時反映
        await sseNotifier.BroadcastAsync(new SseEvent
        {
            EventType = "server_toggled",
            Data      = new { server.Id, server.Name, server.IsEnabled }
        }, ct);

        return RedirectToAction(nameof(Index));
    }

    // GET /admin/api/status  (AJAX + SSE 初期データ兼用)
    [HttpGet("api/status")]
    public async Task<IActionResult> ApiStatus(CancellationToken ct)
    {
        var payload = await BuildStatusPayloadAsync(ct);
        return Json(payload);
    }

    // GET /admin/events  ← SSE ストリーム
    [HttpGet("events")]
    public async Task Events(CancellationToken ct)
    {
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("X-Accel-Buffering", "no"); // nginx のバッファリング無効

        var writer = Response.BodyWriter;

        // 接続直後に初期データを送信
        var initPayload = await BuildStatusPayloadAsync(ct);
        await WriteEventAsync(writer, "status_update", initPayload, ct);

        // 5 秒おきにサーバー状態をプッシュ (タイマーループ)
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                var payload = await BuildStatusPayloadAsync(ct);
                await WriteEventAsync(writer, "status_update", payload, ct);
            }
        }
        catch (OperationCanceledException) { /* クライアント切断 */ }
    }

    // ────────────────────────────────────────────────────────
    // Private helpers
    // ────────────────────────────────────────────────────────

    private static readonly System.Text.Json.JsonSerializerOptions _jsonOpts = new()
    {
        PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
    };

    private static async Task WriteEventAsync(
        System.IO.Pipelines.PipeWriter writer,
        string eventType,
        object data,
        CancellationToken ct)
    {
        var json    = System.Text.Json.JsonSerializer.Serialize(data, _jsonOpts);
        var payload = System.Text.Encoding.UTF8.GetBytes(
            $"event: {eventType}\ndata: {json}\n\n");
        await writer.WriteAsync(payload, ct);
        await writer.FlushAsync(ct);
    }

    private async Task<object> BuildStatusPayloadAsync(CancellationToken ct)
    {
        var threshold = DateTimeOffset.UtcNow.AddSeconds(-HeartbeatThresholdSec);

        var servers = await db.Servers
            .Select(s => new
            {
                s.Id,
                s.Name,
                s.IpAddress,
                s.AgentPort,
                s.ActiveSessions,
                s.MaxSessions,
                s.IsEnabled,
                IsAlive         = s.LastHeartbeat >= threshold,
                HeartbeatAgoSec = (int)(DateTimeOffset.UtcNow - s.LastHeartbeat).TotalSeconds,
                LoadPercent     = s.MaxSessions > 0
                    ? (int)((double)s.ActiveSessions / s.MaxSessions * 100) : 0
            })
            .ToListAsync(ct);

        return new
        {
            servers,
            totalSessions = servers.Sum(s => s.ActiveSessions),
            aliveCount    = servers.Count(s => s.IsAlive && s.IsEnabled)
        };
    }
}
