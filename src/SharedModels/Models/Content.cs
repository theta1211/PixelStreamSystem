using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SharedModels.Models;

[Table("contents")]
public class Content
{
    [Column("id")]
    public Guid Id { get; set; } = Guid.NewGuid();

    [Column("name")]
    [MaxLength(200)]
    public required string Name { get; set; }

    [Column("description")]
    public string? Description { get; set; }

    // ── UE5 プロジェクト設定 ──────────────────────────

    /// <summary>
    /// UE コンテンツの実行ファイル名またはプロジェクトファイルのパス。
    /// ・パッケージ済みアプリの場合: ファイル名のみを指定する (UEAgent の PackagesBasePath と結合)
    ///   例: StreamingContent_01.exe
    /// ・エディタモードの場合: .uproject ファイルの絶対パスを指定する
    ///   例: C:\UEProjects\MyProject\MyProject.uproject
    /// </summary>
    [Column("project_path")]
    [MaxLength(500)]
    public required string ProjectPath { get; set; }

    /// <summary>起動マップ。省略時は UE のデフォルトマップ</summary>
    [Column("map_name")]
    [MaxLength(200)]
    public string? MapName { get; set; }

    // ── Pixel Streaming ポート設定 ────────────────────

    /// <summary>-PixelStreamingPort に渡すポート番号</summary>
    [Column("ps_port")]
    public int PixelStreamingPort { get; set; } = 8888;

    /// <summary>Cirrus (Signalling Server) の WebSocket ポート</summary>
    [Column("signalling_port")]
    public int SignallingPort { get; set; } = 8080;

    /// <summary>Signalling Server の HTTP ポート (フロントエンド用)</summary>
    [Column("http_port")]
    public int HttpPort { get; set; } = 80;

    /// <summary>追加の UE5 起動引数 (例: -RenderOffScreen -ForceRes 1920x1080)</summary>
    [Column("extra_args")]
    public string? ExtraArgs { get; set; }

    [Column("is_active")]
    public bool IsActive { get; set; } = true;

    [Column("thumbnail_url")]
    [MaxLength(500)]
    public string? ThumbnailUrl { get; set; }

    [Column("created_at")]
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    [Column("updated_at")]
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    // ナビゲーションプロパティ
    public ICollection<Session> Sessions { get; set; } = [];
}
