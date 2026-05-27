namespace SharedModels.Messages;

/// <summary>
/// Báo cáo lỗi gửi command, published vào topic send_failed.
/// Backend API publish → Retry Service consume
/// </summary>
public class SendFailed
{
    /// <summary>Schema version</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Định danh command thất bại</summary>
    public string CommandId { get; set; } = string.Empty;

    /// <summary>Tham chiếu đến event gốc</summary>
    public string EventId { get; set; } = string.Empty;

    /// <summary>Số lần đã thử</summary>
    public int RetryCount { get; set; }

    /// <summary>Lỗi chi tiết</summary>
    public string ErrorMessage { get; set; } = string.Empty;

    /// <summary>Error code từ Facebook API (nếu có)</summary>
    public string? ErrorCode { get; set; }

    /// <summary>Thời gian nên retry tiếp theo (exponential backoff)</summary>
    public string? NextRetryAt { get; set; }

    /// <summary>Payload cần retry</summary>
    public ReplyCommand Payload { get; set; } = new();

    /// <summary>Thời gian báo cáo lỗi (ISO 8601)</summary>
    public string FailedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
}
