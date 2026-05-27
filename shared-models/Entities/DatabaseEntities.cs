namespace SharedModels.Entities;

/// <summary>
/// Entity cho table idempotency_keys - lưu trữ command đã xử lý
/// </summary>
public class IdempotencyKey
{
    public int Id { get; set; }
    public string CommandId { get; set; } = string.Empty;
    public string EventId { get; set; } = string.Empty;
    public string PageId { get; set; } = string.Empty;

    /// <summary>processing, succeeded, failed</summary>
    public string Status { get; set; } = "processing";

    /// <summary>JSON result từ Facebook API nếu succeed</summary>
    public string? ResultJson { get; set; }

    /// <summary>Error message nếu failed</summary>
    public string? ErrorMessage { get; set; }

    public DateTimeOffset AttemptedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Entity cho table event_records - theo dõi trạng thái xử lý event
/// </summary>
public class EventRecord
{
    public int Id { get; set; }
    public string EventId { get; set; } = string.Empty;

    /// <summary>comment, message</summary>
    public string EventType { get; set; } = string.Empty;

    public string SenderId { get; set; } = string.Empty;
    public string? SenderName { get; set; }
    public string? Content { get; set; }
    public string? PostId { get; set; }
    public string? CommentId { get; set; }
    public string PageId { get; set; } = string.Empty;

    /// <summary>received, processing, completed, failed</summary>
    public string Status { get; set; } = "received";

    public string? Intent { get; set; }
    public string? Sentiment { get; set; }
    public bool IsSpam { get; set; }
    public string? SpamLevel { get; set; }
    public string? ActionTaken { get; set; }
    public string? FailureReason { get; set; }
    public int RetryCount { get; set; }

    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Entity cho table retry_log - lịch sử retry attempts
/// </summary>
public class RetryLog
{
    public int Id { get; set; }
    public string CommandId { get; set; } = string.Empty;
    public string EventId { get; set; } = string.Empty;
    public int RetryCount { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTimeOffset? NextRetryAt { get; set; }
    public DateTimeOffset AttemptedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Entity cho table dead_letter_messages - message thất bại sau retry
/// </summary>
public class DeadLetterMessage
{
    public int Id { get; set; }
    public string CommandId { get; set; } = string.Empty;
    public string EventId { get; set; } = string.Empty;
    public string PageId { get; set; } = string.Empty;
    public int RetryCount { get; set; }
    public string FinalError { get; set; } = string.Empty;
    public string MessagePayload { get; set; } = string.Empty; // JSON
    public bool Acknowledged { get; set; }
    public string? AcknowledgedBy { get; set; }
    public DateTimeOffset? AcknowledgedAt { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset FailedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Entity cho table kafka_offsets (optional)
/// </summary>
public class KafkaOffset
{
    public int Id { get; set; }
    public string Topic { get; set; } = string.Empty;
    public int Partition { get; set; }
    public long CurrentOffset { get; set; }
    public DateTimeOffset LastCommittedAt { get; set; } = DateTimeOffset.UtcNow;
}
