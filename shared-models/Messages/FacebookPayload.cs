namespace SharedModels.Messages;

/// <summary>
/// Payload nhận từ Facebook Webhook (để shared giữa webhook-service và các service khác nếu cần)
/// </summary>
public class FacebookPayload
{
    public string Object { get; set; } = string.Empty;
    public List<FacebookEntry> Entry { get; set; } = new();
}

public class FacebookEntry
{
    public string Id { get; set; } = string.Empty;
    public long Time { get; set; }
    public List<FacebookChange>? Changes { get; set; }
    public List<FacebookMessaging>? Messaging { get; set; }
}

public class FacebookChange
{
    public string Field { get; set; } = string.Empty;
    public FacebookChangeValue? Value { get; set; }
}

public class FacebookChangeValue
{
    /// <summary>feed, status, picture, etc</summary>
    public string? Field { get; set; }

    /// <summary>add, edited, remove</summary>
    public string Verb { get; set; } = string.Empty;

    /// <summary>comment, post, photo</summary>
    public string Item { get; set; } = string.Empty;

    public string? PostId { get; set; }
    public string? CommentId { get; set; }
    public string? Message { get; set; }
    
    public FacebookUser? From { get; set; }
    
    /// <summary>Unix timestamp</summary>
    public long? CreatedTime { get; set; }
}

public class FacebookMessaging
{
    public FacebookUser? Sender { get; set; }
    public FacebookUser? Recipient { get; set; }
    public long Timestamp { get; set; }
    public FacebookMessage? Message { get; set; }
}

public class FacebookMessage
{
    public string Mid { get; set; } = string.Empty;
    public string? Text { get; set; }
    public List<FacebookAttachment>? Attachments { get; set; }
}

public class FacebookAttachment
{
    public string Type { get; set; } = string.Empty;
    public FacebookPayloadData? Payload { get; set; }
}

public class FacebookPayloadData
{
    public string? Url { get; set; }
}

public class FacebookUser
{
    public string Id { get; set; } = string.Empty;
    public string? Name { get; set; }
    public string? Email { get; set; }
}
