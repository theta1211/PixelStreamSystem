using Microsoft.AspNetCore.Authentication.Negotiate;
using Microsoft.EntityFrameworkCore;
using SharedModels.Data;
using WebOrchestrator.Services;

var builder = WebApplication.CreateBuilder(args);

// ── Database ────────────────────────────────────────────────
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

// ── Windows 認証 (Negotiate = Kerberos / NTLM) ─────────────
builder.Services.AddAuthentication(NegotiateDefaults.AuthenticationScheme)
    .AddNegotiate();

builder.Services.AddAuthorization(options =>
{
    // 全エンドポイントにデフォルトポリシー適用
    options.FallbackPolicy = options.DefaultPolicy;
});

// ── MVC ─────────────────────────────────────────────────────
builder.Services.AddControllersWithViews();

// ── アプリケーションサービス ─────────────────────────────────
builder.Services.Configure<PixelStreamOptions>(
    builder.Configuration.GetSection(PixelStreamOptions.Section));
builder.Services.AddScoped<ILoadBalancerService, LoadBalancerService>();
builder.Services.AddSingleton<ISseNotificationService, SseNotificationService>();
builder.Services.AddHttpClient<IAgentClient, AgentClient>(client =>
{
    var timeout = builder.Configuration
        .GetValue<int>($"{PixelStreamOptions.Section}:AgentRequestTimeoutSeconds", 30);
    client.Timeout = TimeSpan.FromSeconds(timeout);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
