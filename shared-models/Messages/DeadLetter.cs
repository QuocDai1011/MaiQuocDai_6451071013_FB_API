namespace SharedModels.Messages;

/// <summary>
/// Message thất bại sau khi hết số lần retry, published vào topic dead_letter.
/// Không có consumer - chỉ để monitoring, alerting, và manual handling.
/// </summary>
public class DeadLetter
{
    /// <summary>Schema version</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Định danh command thất bại cuối cùng</summary>
    public string CommandId { get; set; } = string.Empty;

    /// <summary>Tham chiếu đến event gốc</summary>
    public string EventId { get; set; } = string.Empty;

    /// <summary>Số lần đã retry (đạt ngưỡng tối đa)</summary>
    public int RetryCount { get; set; }

    /// <summary>Thời gian báo cáo vào dead letter (ISO 8601)</summary>
    public string FailedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

    /// <summary>Lỗi cuối cùng</summary>
    public string FinalError { get; set; } = string.Empty;

    /// <summary>Topic gốc nơi message phát sinh lỗi</summary>
    public string OriginalTopic { get; set; } = "send_failed";

    /// <summary>Payload gốc để phục vụ debug/manual recovery</summary>
    public ReplyCommand Payload { get; set; } = new();

    /// <summary>Lịch sử retry (JSON string hoặc object)</summary>
    public string? RetryHistory { get; set; }
}
