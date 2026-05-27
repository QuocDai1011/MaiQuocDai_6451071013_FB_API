using Dapper;
using Npgsql;

namespace dashboard_api.Services;

/// <summary>
/// Quản lý bảng idempotency_keys và event_records trong PostgreSQL.
/// Đảm bảo mỗi CommandId chỉ được thực thi đúng một lần.
/// </summary>
public interface IIdempotencyRepository
{
    /// <summary>Kiểm tra CommandId đã được thực thi thành công chưa</summary>
    Task<bool> ExistsAsync(string commandId, CancellationToken ct = default);
    /// <summary>Đánh dấu CommandId đã thực thi thành công</summary>
    Task MarkSucceededAsync(string commandId, string status, CancellationToken ct = default);
    /// <summary>Khởi tạo schema nếu chưa có</summary>
    Task EnsureSchemaAsync(CancellationToken ct = default);
    /// <summary>Cập nhật trạng thái event trong event_records</summary>
    Task UpdateEventStatusAsync(string eventId, string status, string? actionTaken, CancellationToken ct = default);
}

public class PostgresIdempotencyRepository : IIdempotencyRepository
{
    private readonly string _connectionString;
    private readonly ILogger<PostgresIdempotencyRepository> _logger;

    public PostgresIdempotencyRepository(IConfiguration config, ILogger<PostgresIdempotencyRepository> logger)
    {
        _connectionString = config.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Missing DefaultConnection string");
        _logger = logger;
    }

    private NpgsqlConnection CreateConnection() => new(_connectionString);

    public async Task EnsureSchemaAsync(CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);

        // Tách từng câu SQL riêng biệt để tránh lỗi PostgreSQL khi parse batch
        // CREATE INDEX không thể cùng batch với CREATE TABLE trên cùng bảng

        // 1. Bảng idempotency_keys (Đúng với yêu cầu PDF Phụ lục A.10)
        await conn.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS idempotency_keys (
                command_id   VARCHAR(100) PRIMARY KEY,
                processed_at TIMESTAMP DEFAULT CURRENT_TIMESTAMP,
                status       VARCHAR(20) NOT NULL
            );
            """);

        // 3. Bảng event_records (dùng chung, core-service cũng tạo với IF NOT EXISTS)
        await conn.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS event_records (
                event_id       TEXT PRIMARY KEY,
                event_type     TEXT NOT NULL,
                sender_id      TEXT NOT NULL,
                sender_name    TEXT,
                content        TEXT,
                post_id        TEXT,
                page_id        TEXT,
                status         TEXT NOT NULL DEFAULT 'received',
                intent         TEXT,
                sentiment      TEXT,
                is_spam        BOOLEAN DEFAULT FALSE,
                spam_level     TEXT,
                action_taken   TEXT,
                failure_reason TEXT,
                retry_count    INT DEFAULT 0,
                received_at    TIMESTAMPTZ,
                processed_at   TIMESTAMPTZ,
                created_at     TIMESTAMPTZ DEFAULT NOW()
            );
            """);

        // 4. Bảng blacklist
        await conn.ExecuteAsync("""
            CREATE TABLE IF NOT EXISTS blacklist (
                sender_id  TEXT PRIMARY KEY,
                reason     TEXT,
                created_at TIMESTAMPTZ DEFAULT NOW()
            );
            """);

        // 5. Indexes cho event_records (tách riêng từng câu)
        await conn.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS idx_event_sender ON event_records(sender_id);");
        await conn.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS idx_event_status ON event_records(status);");
        await conn.ExecuteAsync(
            "CREATE INDEX IF NOT EXISTS idx_event_created ON event_records(created_at);");

        _logger.LogInformation("[DB] Schema ensured by BackendAPI");
    }

    public async Task<bool> ExistsAsync(string commandId, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        return await conn.ExecuteScalarAsync<bool>(
            "SELECT EXISTS(SELECT 1 FROM idempotency_keys WHERE command_id=@CommandId)",
            new { CommandId = commandId });
    }

    public async Task MarkSucceededAsync(string commandId, string status, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync("""
            INSERT INTO idempotency_keys (command_id, status)
            VALUES (@CommandId, @Status)
            ON CONFLICT (command_id) DO NOTHING;
            """, new { CommandId = commandId, Status = status });
    }

    public async Task UpdateEventStatusAsync(string eventId, string status, string? actionTaken, CancellationToken ct = default)
    {
        await using var conn = CreateConnection();
        await conn.OpenAsync(ct);
        await conn.ExecuteAsync("""
            UPDATE event_records
            SET status = @Status,
                action_taken = COALESCE(@ActionTaken, action_taken),
                processed_at = NOW()
            WHERE event_id = @EventId;
            """, new { Status = status, ActionTaken = actionTaken, EventId = eventId });
    }
}
