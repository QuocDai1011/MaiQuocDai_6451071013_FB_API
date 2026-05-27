namespace SharedModels.Messages;

/// <summary>
/// Sự kiện chuẩn hóa từ Webhook, published vào topic raw_events.
/// Webhook + Processing publish → Core Service consume
/// </summary>
public class RawEvent
{
    /// <summary>Schema version để phục vụ việc mở rộng sau này</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Định danh event duy nhất</summary>
    public string EventId { get; set; } = string.Empty;

    /// <summary>Loại event: comment_created, message_created</summary>
    public string EventType { get; set; } = string.Empty;

    /// <summary>Nguồn event: facebook</summary>
    public string Source { get; set; } = "facebook";

    /// <summary>ID của Facebook Page</summary>
    public string PageId { get; set; } = string.Empty;

    /// <summary>ID của bài viết (chỉ có với comment)</summary>
    public string? PostId { get; set; }

    /// <summary>ID của comment (chỉ có với comment)</summary>
    public string? CommentId { get; set; }

    /// <summary>ID của người gửi</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>Tên người gửi</summary>
    public string? UserName { get; set; }

    /// <summary>Nội dung message/comment</summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>Thời gian tạo (ISO 8601): 2026-04-26T09:30:00Z</summary>
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

    /// <summary>Raw JSON từ Facebook webhook để phục vụ debug</summary>
    public string? RawPayload { get; set; }
}
