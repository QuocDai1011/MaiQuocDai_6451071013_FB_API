using SharedModels.Messages;
using System.Text.Json;

namespace webhook_service.src.Services;

/// <summary>
/// Chuẩn hóa Facebook payload thành RawEvent schema (shared-models).
/// Comment và Message đều ra cùng một format để Core Service xử lý thống nhất.
/// </summary>
public interface IEventNormalizer
{
    IEnumerable<RawEvent> Normalize(FacebookPayload payload, string rawJson);
}

public class EventNormalizer : IEventNormalizer
{
    private readonly IConfiguration _config;
    private readonly ILogger<EventNormalizer> _logger;

    public EventNormalizer(IConfiguration config, ILogger<EventNormalizer> logger)
    {
        _config = config;
        _logger = logger;
    }

    public IEnumerable<RawEvent> Normalize(FacebookPayload payload, string rawJson)
    {
        foreach (var entry in payload.Entry)
        {
            var pageId = entry.Id; // Lấy PageId trực tiếp từ entry của Facebook gửi về
            
            // === Xử lý comment (Changes) ===
            if (entry.Changes != null)
            {
                foreach (var change in entry.Changes)
                {
                    if (change.Field != "feed") continue;
                    var val = change.Value;
                    if (val == null) continue;

                    // Chỉ xử lý event "add" hoặc "edited" để tránh duplicate các event xóa/ẩn
                    if (val.Verb != "add" && val.Verb != "edited") continue;
                    
                    // Chỉ xử lý event "comment"
                    if (val.Item != "comment") continue;

                    // TRIỆT ĐỂ: Bỏ qua comment nếu người gửi là chính Page này
                    if (val.From?.Id == pageId)
                    {
                        _logger.LogDebug("[EventNormalizer] Skipping comment from page itself: {CommentId}", val.CommentId);
                        continue;
                    }

                    var createdAtUnix = val.CreatedTime ?? DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    var createdAtISO = UnixTimeStampToISO8601(createdAtUnix);

                    yield return new RawEvent
                    {
                        SchemaVersion = 1,
                        EventId = val.CommentId ?? Guid.NewGuid().ToString(),
                        EventType = "comment_created",
                        Source = "facebook",
                        PageId = pageId,
                        PostId = val.PostId,
                        CommentId = val.CommentId,
                        UserId = val.From?.Id ?? string.Empty,
                        UserName = val.From?.Name,
                        Message = val.Message ?? string.Empty,
                        CreatedAt = createdAtISO,
                        RawPayload = rawJson
                    };

                    _logger.LogInformation(
                        "[EventNormalizer] Normalized comment event: EventId={EventId}, PageId={PageId}, UserId={UserId}",
                        val.CommentId, pageId, val.From?.Id);
                }
            }

            // === Xử lý tin nhắn (Messaging) ===
            if (entry.Messaging != null)
            {
                foreach (var msg in entry.Messaging)
                {
                    if (msg.Message == null) continue;

                    // KHÔNG xử lý tin nhắn do chính Page gửi đi
                    if (!string.IsNullOrEmpty(pageId) && msg.Sender?.Id == pageId)
                    {
                        _logger.LogDebug("[EventNormalizer] Skipping message from page itself: {MessageId}", msg.Message.Mid);
                        continue;
                    }

                    var createdAtISO = UnixTimeStampToISO8601(msg.Timestamp);

                    yield return new RawEvent
                    {
                        SchemaVersion = 1,
                        EventId = msg.Message.Mid ?? Guid.NewGuid().ToString(),
                        EventType = "message_created",
                        Source = "facebook",
                        PageId = pageId,
                        PostId = null,
                        CommentId = null,
                        UserId = msg.Sender?.Id ?? string.Empty,
                        UserName = msg.Sender?.Name,
                        Message = msg.Message.Text ?? string.Empty,
                        CreatedAt = createdAtISO,
                        RawPayload = rawJson
                    };

                    _logger.LogInformation(
                        "[EventNormalizer] Normalized message event: EventId={EventId}, PageId={PageId}, UserId={UserId}",
                        msg.Message.Mid, pageId, msg.Sender?.Id);
                }
            }
        }
    }

    private static string UnixTimeStampToISO8601(long unixTimestamp)
    {
        var dateTime = DateTimeOffset.FromUnixTimeSeconds(unixTimestamp);
        return dateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");
    }
}
