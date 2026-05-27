using Microsoft.AspNetCore.Mvc;
using dashboard_api.Services;

namespace dashboard_api.Controllers;

/// <summary>
/// REST API để xem và đăng bài lên Facebook Page.
/// Đây là nơi duy nhất expose các endpoint HTTP cho hệ thống.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class PagesController : ControllerBase
{
    private readonly IFacebookApiClient _fbClient;
    private readonly IConfiguration _config;
    private readonly ILogger<PagesController> _logger;

    public PagesController(
        IFacebookApiClient fbClient,
        IConfiguration config,
        ILogger<PagesController> logger)
    {
        _fbClient = fbClient;
        _config = config;
        _logger = logger;
    }

    /// <summary>
    /// GET /api/pages/posts - Lấy danh sách bài viết của Page
    /// </summary>
    [HttpGet("posts")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> GetPosts(CancellationToken ct)
    {
        var pageId = _config["Facebook:PageId"] ?? string.Empty;
        _logger.LogInformation("[API] GET /posts for page {PageId}", pageId);

        try
        {
            var result = await _fbClient.GetPostsAsync(pageId, ct);
            // Trả về raw JSON từ Facebook Graph API
            return Content(result, "application/json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[API] Failed to get posts");
            return StatusCode(500, new { error = "Failed to retrieve posts from Facebook" });
        }
    }

    /// <summary>
    /// POST /api/pages/post - Đăng bài viết mới lên Page
    /// </summary>
    [HttpPost("post")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CreatePost([FromBody] Models.CreatePostRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
            return BadRequest(new { error = "Message is required" });

        var pageId = _config["Facebook:PageId"] ?? string.Empty;
        _logger.LogInformation("[API] POST /post for page {PageId}: {Message}", pageId, request.Message);

        try
        {
            var result = await _fbClient.CreatePostAsync(pageId, request.Message, ct);
            return StatusCode(201, new { status = "created", result });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[API] Failed to create post");
            return StatusCode(500, new { error = "Failed to create post on Facebook" });
        }
    }
}
