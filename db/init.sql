-- ============================================================
-- PixelStreamSystem - PostgreSQL 初期化スクリプト
-- ============================================================

-- 拡張機能
CREATE EXTENSION IF NOT EXISTS "pgcrypto";

-- ------------------------------------------------------------
-- servers テーブル
--   UEが動作する各マシンの状態管理
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS servers (
    id              UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    name            VARCHAR(100)    NOT NULL,
    ip_address      VARCHAR(45)     NOT NULL,          -- IPv4/IPv6両対応
    agent_port      INTEGER         NOT NULL DEFAULT 5100,  -- UEAgent HTTPリスナーポート
    active_sessions INTEGER         NOT NULL DEFAULT 0,
    max_sessions    INTEGER         NOT NULL DEFAULT 4,
    is_enabled      BOOLEAN         NOT NULL DEFAULT TRUE,
    last_heartbeat  TIMESTAMPTZ     NOT NULL DEFAULT NOW(),
    created_at      TIMESTAMPTZ     NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ     NOT NULL DEFAULT NOW()
);

-- ------------------------------------------------------------
-- contents テーブル
--   配信対象のUE5プロジェクト情報
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS contents (
    id              UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    name            VARCHAR(200)    NOT NULL,
    description     TEXT,
    -- UE5プロジェクト設定
    project_path    VARCHAR(500)    NOT NULL,          -- .uprojectへの絶対パス
    map_name        VARCHAR(200),                      -- 起動マップ (省略時はデフォルト)
    -- Pixel Streaming設定
    ps_port         INTEGER         NOT NULL DEFAULT 8888,  -- PixelStreamingPort
    signalling_port INTEGER         NOT NULL DEFAULT 8080,  -- Signalling Server WebSocket
    http_port       INTEGER         NOT NULL DEFAULT 80,    -- Signalling Server HTTP
    -- 追加起動引数 (例: -RenderOffScreen -ForceRes 1920x1080)
    extra_args      TEXT,
    is_active       BOOLEAN         NOT NULL DEFAULT TRUE,
    thumbnail_url   VARCHAR(500),
    created_at      TIMESTAMPTZ     NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ     NOT NULL DEFAULT NOW()
);

-- ------------------------------------------------------------
-- sessions テーブル
--   現在稼働中のストリーミングセッション
-- ------------------------------------------------------------
CREATE TABLE IF NOT EXISTS sessions (
    id              UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    server_id       UUID            NOT NULL REFERENCES servers(id) ON DELETE CASCADE,
    content_id      UUID            NOT NULL REFERENCES contents(id) ON DELETE CASCADE,
    user_name       VARCHAR(200),                       -- Windows認証ユーザー
    stream_url      VARCHAR(500),                       -- 最終的なPixel Streaming URL
    ps_pid          INTEGER,                            -- UEプロセスPID
    signalling_pid  INTEGER,                            -- Signalling ServerプロセスPID
    status          VARCHAR(20)     NOT NULL DEFAULT 'starting',
        -- starting / running / stopping / stopped
    started_at      TIMESTAMPTZ     NOT NULL DEFAULT NOW(),
    ended_at        TIMESTAMPTZ
);

-- ------------------------------------------------------------
-- インデックス
-- ------------------------------------------------------------
CREATE INDEX IF NOT EXISTS idx_servers_heartbeat   ON servers(last_heartbeat);
CREATE INDEX IF NOT EXISTS idx_servers_enabled     ON servers(is_enabled, active_sessions);
CREATE INDEX IF NOT EXISTS idx_sessions_server     ON sessions(server_id, status);
CREATE INDEX IF NOT EXISTS idx_sessions_content    ON sessions(content_id);

-- ------------------------------------------------------------
-- updated_at 自動更新トリガー
-- ------------------------------------------------------------
CREATE OR REPLACE FUNCTION update_timestamp()
RETURNS TRIGGER AS $$
BEGIN
    NEW.updated_at = NOW();
    RETURN NEW;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_servers_updated
    BEFORE UPDATE ON servers
    FOR EACH ROW EXECUTE FUNCTION update_timestamp();

CREATE TRIGGER trg_contents_updated
    BEFORE UPDATE ON contents
    FOR EACH ROW EXECUTE FUNCTION update_timestamp();

-- ------------------------------------------------------------
-- サンプルデータ (開発用)
-- ------------------------------------------------------------
INSERT INTO servers (name, ip_address, agent_port, max_sessions) VALUES
    ('UE-Server-01', '192.168.1.101', 5100, 4),
    ('UE-Server-02', '192.168.1.102', 5100, 4)
ON CONFLICT DO NOTHING;

INSERT INTO contents (name, description, project_path, map_name, ps_port, signalling_port) VALUES
    (
        'サンプル建築ビジュアライズ',
        '住宅モデルのPixel Streamingデモ',
        'C:\UEProjects\ArchViz\ArchViz.uproject',
        '/Game/Maps/MainLevel',
        8888, 8080
    ),
    (
        '製品コンフィギュレーター',
        '自動車カラーリングデモ',
        'C:\UEProjects\CarConfig\CarConfig.uproject',
        '/Game/Maps/ShowroomLevel',
        8889, 8081
    )
ON CONFLICT DO NOTHING;
