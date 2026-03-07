using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SharedModels.Models;

[Table("servers")]
public class Server
{
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("name")]
    [MaxLength(100)]
    public required string Name { get; set; }

    [Column("ip_address")]
    [MaxLength(45)]
    public required string IpAddress { get; set; }

    /// <summary>UEAgent の HTTP リスナーポート</summary>
    [Column("agent_port")]
    public int AgentPort { get; set; } = 5100;

    /// <summary>現在の稼働セッション数</summary>
    [Column("active_sessions")]
    public int ActiveSessions { get; set; } = 0;

    [Column("max_sessions")]
    public int MaxSessions { get; set; } = 4;

    [Column("is_enabled")]
    public bool IsEnabled { get; set; } = true;

    /// <summary>UEAgent から 10 秒おきに更新されるタイムスタンプ</summary>
    [Column("last_heartbeat")]
    public DateTimeOffset LastHeartbeat { get; set; } = DateTimeOffset.UtcNow;

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    // ナビゲーションプロパティ
    public ICollection<Session> Sessions { get; set; } = [];

    // ────────────────────────────────────────────────
    // ヘルパー
    // ────────────────────────────────────────────────

    /// <summary>死活監視: 指定秒数以内に Heartbeat があるか</summary>
    public bool IsAlive(int thresholdSeconds = 30) =>
        (DateTimeOffset.UtcNow - LastHeartbeat).TotalSeconds <= thresholdSeconds;

    /// <summary>UEAgent のエンドポイントベース URL</summary>
    public string AgentBaseUrl => $"http://{IpAddress}:{AgentPort}";

    /// <summary>空きスロットがあるか</summary>
    public bool HasCapacity => ActiveSessions < MaxSessions;
}
