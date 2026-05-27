namespace SharedModels.Messages;

/// <summary>
/// Yêu cầu retry gửi command, published vào topic send_retry.
/// Retry Service publish → Backend API consume
/// </summary>
public class SendRetry
{
    /// <summary>Schema version</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Định danh command cần retry</summary>
    public string CommandId { get; set; } = string.Empty;

    /// <summary>Tham chiếu đến event gốc</summary>
    public string EventId { get; set; } = string.Empty;

    /// <summary>Số lần đã retry (bắt đầu từ 0)</summary>
    public int RetryCount { get; set; }

    /// <summary>Lỗi lần trước</summary>
    public string? LastError { get; set; }

    /// <summary>Thời gian nên retry tiếp theo (ISO 8601)</summary>
    public string? NextRetryAt { get; set; }

    /// <summary>Payload cần gửi lại</summary>
    public ReplyCommand Payload { get; set; } = new();

    /// <summary>Thời gian tạo message (ISO 8601)</summary>
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
}
