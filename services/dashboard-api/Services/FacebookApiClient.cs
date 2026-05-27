using System.Net;
using dashboard_api.Models;

namespace dashboard_api.Services;

/// <summary>
/// Client gọi Facebook Graph API.
/// Đây là dịch vụ DUY NHẤT trong hệ thống được phép gọi Facebook Graph API.
/// </summary>
public interface IFacebookApiClient
{
    Task<CommandExecutionResult> HideCommentAsync(string commentId, CancellationToken ct = default);
    Task<CommandExecutionResult> ReplyCommentAsync(string commentId, string message, CancellationToken ct = default);
    Task<string> GetPostsAsync(string pageId, CancellationToken ct = default);
    Task<string> CreatePostAsync(string pageId, string message, CancellationToken ct = default);
}

public class FacebookApiClient : IFacebookApiClient
{
    private readonly HttpClient _http;
    private readonly ILogger<FacebookApiClient> _logger;
    private readonly string _accessToken;

    public FacebookApiClient(IHttpClientFactory httpFactory, IConfiguration config, ILogger<FacebookApiClient> logger)
    {
        _http = httpFactory.CreateClient("facebook");
        _logger = logger;
        _accessToken = config["Facebook:AccessToken"] ?? string.Empty;
    }

    /// <summary>Ẩn comment vi phạm</summary>
    public async Task<CommandExecutionResult> HideCommentAsync(string commentId, CancellationToken ct = default)
    {
        try
        {
            var url = $"https://graph.facebook.com/v19.0/{commentId}";
            var content = new FormUrlEncodedContent([
                new("is_hidden", "true"),
                new("access_token", _accessToken)
            ]);

            var response = await _http.PostAsync(url, content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("[FB] Comment {CommentId} hidden successfully", commentId);
                return new CommandExecutionResult { Success = true };
            }

            var isPermanent = response.StatusCode is HttpStatusCode.Unauthorized
                or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest;

            _logger.LogWarning("[FB] HideComment failed {Status}: {Body}", response.StatusCode, body);
            return new CommandExecutionResult
            {
                Success = false,
                ErrorMessage = body,
                StatusCode = response.StatusCode,
                IsPermanentError = isPermanent
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[FB] Exception hiding comment {CommentId}", commentId);
            return new CommandExecutionResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    /// <summary>Gửi auto-reply vào comment thread</summary>
    public async Task<CommandExecutionResult> ReplyCommentAsync(string commentId, string message, CancellationToken ct = default)
    {
        try
        {
            var url = $"https://graph.facebook.com/v19.0/{commentId}/comments";
            var content = new FormUrlEncodedContent([
                new("message", message),
                new("access_token", _accessToken)
            ]);

            var response = await _http.PostAsync(url, content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("[FB] Reply sent to comment {CommentId}", commentId);
                return new CommandExecutionResult { Success = true };
            }

            var isPermanent = response.StatusCode is HttpStatusCode.Unauthorized
                or HttpStatusCode.Forbidden or HttpStatusCode.BadRequest;

            _logger.LogWarning("[FB] ReplyComment failed {Status}: {Body}", response.StatusCode, body);
            return new CommandExecutionResult
            {
                Success = false,
                ErrorMessage = body,
                StatusCode = response.StatusCode,
                IsPermanentError = isPermanent
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[FB] Exception replying to comment {CommentId}", commentId);
            return new CommandExecutionResult { Success = false, ErrorMessage = ex.Message };
        }
    }

    /// <summary>Lấy danh sách bài viết của Page</summary>
    public async Task<string> GetPostsAsync(string pageId, CancellationToken ct = default)
    {
        try
        {
            var url = $"https://graph.facebook.com/v19.0/{pageId}/posts?fields=id,message,created_time&access_token={_accessToken}";
            var response = await _http.GetAsync(url, ct);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[FB] Exception getting posts for page {PageId}", pageId);
            throw;
        }
    }

    /// <summary>Đăng bài viết mới lên Page</summary>
    public async Task<string> CreatePostAsync(string pageId, string message, CancellationToken ct = default)
    {
        try
        {
            var url = $"https://graph.facebook.com/v19.0/{pageId}/feed";
            var content = new FormUrlEncodedContent([
                new("message", message),
                new("access_token", _accessToken)
            ]);

            var response = await _http.PostAsync(url, content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);
            response.EnsureSuccessStatusCode();
            return body;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[FB] Exception creating post for page {PageId}", pageId);
            throw;
        }
    }
}
