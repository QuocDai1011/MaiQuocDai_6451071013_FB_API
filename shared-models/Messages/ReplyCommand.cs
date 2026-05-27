namespace SharedModels.Messages;

/// <summary>
/// Quyết định xử lý event từ Core Service, published vào topic reply_commands.
/// Core Service publish → Backend API consume
/// </summary>
public class ReplyCommand
{
    /// <summary>Schema version</summary>
    public int SchemaVersion { get; set; } = 1;

    /// <summary>Định danh command duy nhất (cơ sở cho idempotency)</summary>
    public string CommandId { get; set; } = string.Empty;

    /// <summary>Tham chiếu đến event gốc</summary>
    public string EventId { get; set; } = string.Empty;

    /// <summary>Hành động: reply, hide_comment, block_user, none</summary>
    public string Action { get; set; } = "none";

    /// <summary>Thông tin mục tiêu (page, comment, user...)</summary>
    public CommandTarget Target { get; set; } = new();

    /// <summary>Nội dung reply (nếu action = reply)</summary>
    public string? ReplyText { get; set; }

    /// <summary>Intent phân loại: ask_price, complaint, praise, spam, other</summary>
    public string? Intent { get; set; }

    /// <summary>Sentiment: positive, negative, neutral</summary>
    public string? Sentiment { get; set; }

    /// <summary>Có phải spam</summary>
    public bool IsSpam { get; set; }

    /// <summary>Mức độ spam: none, mild, severe</summary>
    public string SpamLevel { get; set; } = "none";

    /// <summary>Thời gian tạo command (ISO 8601)</summary>
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
}

/// <summary>
/// Mục tiêu hành động (page, comment, message...)
/// </summary>
public class CommandTarget
{
    /// <summary>ID của Facebook Page</summary>
    public string PageId { get; set; } = string.Empty;

    /// <summary>ID của comment (nếu action liên quan comment)</summary>
    public string? CommentId { get; set; }

    /// <summary>ID của người gửi (nếu action = block_user)</summary>
    public string? UserId { get; set; }

    /// <summary>ID của bài viết (nếu cần)</summary>
    public string? PostId { get; set; }
}
