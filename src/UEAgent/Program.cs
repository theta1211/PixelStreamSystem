using Microsoft.EntityFrameworkCore;
using SharedModels.Data;
using UEAgent.Services;
using UEAgent.Workers;

var builder = Host.CreateApplicationBuilder(args);

// Windows サービスとして動作させる場合
builder.Services.AddWindowsService(options =>
{
    options.ServiceName = "PixelStream UEAgent";
});

// ── Database ────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")),
    ServiceLifetime.Transient); // Worker から使うので Transient

// ── 設定バインド ─────────────────────────────────────────────
builder.Services.Configure<AgentOptions>(
    builder.Configuration.GetSection(AgentOptions.Section));

// ── HTTP クライアント ────────────────────────────────────────
builder.Services.AddHttpClient("signalling", client =>
    client.Timeout = TimeSpan.FromSeconds(5));

builder.Services.AddHttpClient<IOrchestratorCallbackClient, OrchestratorCallbackClient>(client =>
    client.Timeout = TimeSpan.FromSeconds(10));

// ── アプリケーションサービス ─────────────────────────────────
builder.Services.AddSingleton<IProcessManagerService, ProcessManagerService>();

// BackgroundService が例外を投げてもホストを落とさない
builder.Services.Configure<HostOptions>(o =>
    o.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore);

// ── BackgroundServices ───────────────────────────────────────
builder.Services.AddHostedService<HeartbeatWorker>();        // 10 秒おき DB 更新
builder.Services.AddHostedService<AgentHttpListener>();      // HTTP リスナー
builder.Services.AddHostedService<SignallingMonitorWorker>(); // 接続人数 0 → 自動終了

var host = builder.Build();
host.Run();
