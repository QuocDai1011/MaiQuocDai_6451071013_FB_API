using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using webhook_service.src.Services;

namespace webhook_service.src.Controllers;

[ApiController]
[Route("webhook")]
[Produces("application/json")]
public class WebhookController : ControllerBase
{
    private readonly IConfiguration _config;
    private readonly ISignatureVerifier _signatureVerifier;
    private readonly IEventNormalizer _normalizer;
    private readonly IKafkaProducerService _kafkaProducer;
    private readonly ILogger<WebhookController> _logger;

    public WebhookController(
        IConfiguration config,
        ISignatureVerifier signatureVerifier,
        IEventNormalizer normalizer,
        IKafkaProducerService kafkaProducer,
        ILogger<WebhookController> logger)
    {
        _config = config;
        _signatureVerifier = signatureVerifier;
        _normalizer = normalizer;
        _kafkaProducer = kafkaProducer;
        _logger = logger;
    }

    /// <summary>
    /// Facebook Webhook Verification - xác thực endpoint khi đăng ký subscription.
    /// Facebook gửi GET với hub.mode=subscribe, hub.challenge, hub.verify_token.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult VerifyWebhook(
        [FromQuery(Name = "hub.mode")] string mode,
        [FromQuery(Name = "hub.challenge")] string challenge,
        [FromQuery(Name = "hub.verify_token")] string verifyToken)
    {
        var expectedToken = _config["Facebook:VerifyToken"] ?? "my_verify_token";

        _logger.LogInformation("[Webhook] Verification request: mode={Mode}", mode);

        if (mode == "subscribe" && verifyToken == expectedToken)
        {
            _logger.LogInformation("[Webhook] Verification successful");
            return Content(challenge, "text/plain");
        }

        _logger.LogWarning("[Webhook] Verification failed: invalid token");
        return Unauthorized(new { error = "Invalid verify_token" });
    }

    /// <summary>
    /// Nhận Facebook Webhook event (comment, message, ...).
    /// Xác thực chữ ký → Normalize → Publish to Kafka.
    /// </summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ReceiveWebhook(CancellationToken ct)
    {
        // Đọc raw body để verify signature
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body, leaveOpen: true);
        var rawBody = await reader.ReadToEndAsync(ct);
        Request.Body.Position = 0;

        // Log raw body ra terminal để debug
        _logger.LogInformation("[Webhook] Raw body received:\n{RawBody}", rawBody);

        // Xác thực chữ ký HMAC-SHA256 từ Facebook
        var signature = Request.Headers["X-Hub-Signature-256"].FirstOrDefault() ?? string.Empty;
        if (!_signatureVerifier.Verify(rawBody, signature))
        {
            _logger.LogWarning("[Webhook] Invalid signature from {IP}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { error = "Invalid signature" });
        }

        SharedModels.Messages.FacebookPayload? payload;
        try
        {
            var options = new JsonSerializerOptions 
            { 
                PropertyNameCaseInsensitive = true,
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
            };
            payload = JsonSerializer.Deserialize<SharedModels.Messages.FacebookPayload>(rawBody, options);
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "[Webhook] Failed to parse payload");
            return BadRequest(new { error = "Invalid JSON payload" });
        }

        if (payload == null)
            return BadRequest(new { error = "Empty payload" });

        // Chỉ xử lý page events
        if (payload.Object != "page")
        {
            _logger.LogInformation("[Webhook] Non-page event received: {Object}, skipping", payload.Object);
            return Ok(new { status = "ignored" });
        }

        // Normalize và publish từng event lên Kafka
        var events = _normalizer.Normalize(payload, rawBody).ToList();
        _logger.LogInformation("[Webhook] Received {Count} events from Facebook", events.Count);

        var publishTasks = events.Select(evt => _kafkaProducer.PublishAsync(evt, ct));
        await Task.WhenAll(publishTasks);

        return Ok(new { status = "received", count = events.Count });
    }
}
