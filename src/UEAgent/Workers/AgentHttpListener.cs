using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UEAgent.Services;

namespace UEAgent.Workers;

/// <summary>
/// WebOrchestrator からの HTTP リクエストを受け付ける組み込みリスナー。
/// HttpListener を直接使用することで、IIS 依存なしにポートを開く。
///
/// エンドポイント:
///   POST /api/session/start   → セッション起動
///   POST /api/session/stop    → セッション停止
///   GET  /api/health          → ヘルスチェック
/// </summary>
public class AgentHttpListener(
    IProcessManagerService processManager,
    IOptions<AgentOptions> options,
    ILogger<AgentHttpListener> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy        = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var prefix = $"http://{options.Value.ListenHost}:{options.Value.ListenPort}/";
        using var listener = new HttpListener();
        listener.Prefixes.Add(prefix);
        listener.Start();

        logger.LogInformation("AgentHttpListener 起動: {Prefix}", prefix);

        while (!stoppingToken.IsCancellationRequested)
        {
            HttpListenerContext? context = null;
            try
            {
                // GetContextAsync はキャンセルを直接サポートしないため Task.Run で包む
                var contextTask = Task.Run(() => listener.GetContextAsync(), stoppingToken);
                context = await contextTask.WaitAsync(stoppingToken);

                // 各リクエストは非同期で並行処理
                _ = HandleRequestAsync(context, stoppingToken);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                logger.LogError(ex, "HTTP リクエスト受付中にエラー");
            }
        }

        listener.Stop();
        logger.LogInformation("AgentHttpListener 停止");
    }

    private async Task HandleRequestAsync(
        HttpListenerContext context, CancellationToken ct)
    {
        var req  = context.Request;
        var resp = context.Response;

        logger.LogInformation("{Method} {Url}", req.HttpMethod, req.Url?.AbsolutePath);

        try
        {
            var path   = req.Url?.AbsolutePath?.TrimEnd('/') ?? "";
            var method = req.HttpMethod.ToUpperInvariant();

            if (method == "GET" && path == "/api/health")
            {
                await WriteJsonAsync(resp, new
                {
                    status         = "ok",
                    activeSessions = processManager.ActiveSessionCount,
                    timestamp      = DateTimeOffset.UtcNow
                }, HttpStatusCode.OK);
            }
            else if (method == "POST" && path == "/api/session/start")
            {
                await HandleStartSessionAsync(req, resp, ct);
            }
            else if (method == "POST" && path == "/api/session/stop")
            {
                await HandleStopSessionAsync(req, resp, ct);
            }
            else
            {
                resp.StatusCode = 404;
                await WriteTextAsync(resp, "Not Found");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "リクエスト処理エラー");
            resp.StatusCode = 500;
            await WriteTextAsync(resp, ex.Message);
        }
        finally
        {
            resp.Close();
        }
    }

    private async Task HandleStartSessionAsync(
        HttpListenerRequest req, HttpListenerResponse resp, CancellationToken ct)
    {
        var body = await ReadBodyAsync(req);
        logger.LogDebug("受信ボディ ({Len}文字): {Body}", body.Length, body);

        LaunchRequest? startReq;
        try
        {
            startReq = JsonSerializer.Deserialize<LaunchRequest>(body, JsonOpts);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "リクエストボディのデシリアライズ失敗。ボディ内容: {Body}", body);
            resp.StatusCode = 400;
            await WriteTextAsync(resp, $"JSON parse error: {ex.Message}");
            return;
        }

        if (startReq is null)
        {
            logger.LogError("デシリアライズ結果が null。ボディ内容: {Body}", body);
            resp.StatusCode = 400;
            await WriteTextAsync(resp, "Invalid request body (null)");
            return;
        }

        logger.LogInformation("セッション起動リクエスト受信: ContentId={ContentId}, ProjectPath={Path}",
            startReq.ContentId, startReq.ProjectPath);

        var result = await processManager.LaunchSessionAsync(startReq, ct);

        await WriteJsonAsync(resp,
            new
            {
                sessionId    = result.SessionId,
                streamUrl    = result.StreamUrl,
                success      = result.Success,
                errorMessage = result.ErrorMessage
            },
            result.Success ? HttpStatusCode.OK : HttpStatusCode.InternalServerError);
    }

    private async Task HandleStopSessionAsync(
        HttpListenerRequest req, HttpListenerResponse resp, CancellationToken ct)
    {
        var body    = await ReadBodyAsync(req);
        var payload = JsonSerializer.Deserialize<StopRequest>(body, JsonOpts);

        if (payload is null)
        {
            resp.StatusCode = 400;
            await WriteTextAsync(resp, "Invalid request body");
            return;
        }

        await processManager.StopSessionAsync(payload.SessionId, ct);
        await WriteJsonAsync(resp, new { success = true }, HttpStatusCode.OK);
    }

    // ── Helpers ──────────────────────────────────────────────

    private static async Task<string> ReadBodyAsync(HttpListenerRequest req)
    {
        // req.ContentEncoding は Windows 環境で charset が正しく解析されないケースがあるため
        // JSON 通信は常に UTF-8 で固定して読み取る
        using var reader = new StreamReader(req.InputStream, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    private static async Task WriteJsonAsync(
        HttpListenerResponse resp, object payload, HttpStatusCode status = HttpStatusCode.OK)
    {
        var json  = JsonSerializer.Serialize(payload, JsonOpts);
        var bytes = Encoding.UTF8.GetBytes(json);
        resp.StatusCode                = (int)status;
        resp.ContentType               = "application/json";
        resp.ContentLength64           = bytes.Length;
        await resp.OutputStream.WriteAsync(bytes);
    }

    private static async Task WriteTextAsync(HttpListenerResponse resp, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        resp.ContentType     = "text/plain";
        resp.ContentLength64 = bytes.Length;
        await resp.OutputStream.WriteAsync(bytes);
    }

    private record StopRequest(Guid SessionId);
}
