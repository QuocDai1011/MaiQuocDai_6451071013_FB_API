using System.Net;
using System.Text.Json.Serialization;

namespace dashboard_api.Models;

/// <summary>
/// Kết quả thực thi một ReplyCommand gọi tới Facebook API
/// </summary>
public class CommandExecutionResult
{
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ErrorCode { get; set; }
    public HttpStatusCode? StatusCode { get; set; }
    /// <summary>Lỗi vĩnh viễn (4xx) - không nên retry</summary>
    public bool IsPermanentError { get; set; }
}

/// <summary>
/// Bài viết trên Facebook Page (dùng cho REST endpoint GET /posts)
/// </summary>
public class FacebookPost
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("created_time")]
    public string? CreatedTime { get; set; }
}

/// <summary>
/// Request body cho POST /post
/// </summary>
public class CreatePostRequest
{
    public string Message { get; set; } = string.Empty;
}
