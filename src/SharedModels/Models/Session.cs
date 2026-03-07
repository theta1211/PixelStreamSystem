using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SharedModels.Models;

[Table("sessions")]
public class Session
{
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("server_id")]
    public Guid ServerId { get; set; }

    [Column("content_id")]
    public Guid ContentId { get; set; }

    /// <summary>Windows 認証ユーザー名 (DOMAIN\user 形式)</summary>
    [Column("user_name")]
    [MaxLength(200)]
    public string? UserName { get; set; }

    /// <summary>フロントに返す Pixel Streaming の最終 URL</summary>
    [Column("stream_url")]
    [MaxLength(500)]
    public string? StreamUrl { get; set; }

    /// <summary>UE5 プロセスの PID (UEAgent が記録)</summary>
    [Column("ps_pid")]
    public int? UeProcessPid { get; set; }

    /// <summary>Signalling Server プロセスの PID</summary>
    [Column("signalling_pid")]
    public int? SignallingProcessPid { get; set; }

    [Column("status")]
    [MaxLength(20)]
    public string Status { get; set; } = SessionStatus.Starting;

    [Column("started_at")]
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("ended_at")]
    public DateTimeOffset? EndedAt { get; set; }

    // ナビゲーションプロパティ
    public Server Server { get; set; } = null!;
    public Content Content { get; set; } = null!;
}

public static class SessionStatus
{
    public const string Starting  = "starting";
    public const string Running   = "running";
    public const string Stopping  = "stopping";
    public const string Stopped   = "stopped";
}
