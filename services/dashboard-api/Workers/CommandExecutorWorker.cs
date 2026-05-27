using Confluent.Kafka;
using System.Text.Json;
using SharedModels.Messages;
using dashboard_api.Services;

namespace dashboard_api.Workers;

/// <summary>
/// Worker consume topic reply_commands và send_retry, sau đó gọi Facebook Graph API.
/// Luồng:
///   reply_commands  ← Core Service publish
///   send_retry      ← Retry Service publish (sau backoff)
///
/// Đối với mỗi command:
///   1. Kiểm tra idempotency_keys → bỏ qua nếu đã xử lý thành công
///   2. Gọi Facebook Graph API (hide_comment / reply)
///   3. Thành công → ghi vào idempotency_keys + cập nhật event_records
///   4. Thất bại   → publish SendFailed vào send_failed topic
/// </summary>
public class CommandExecutorWorker : BackgroundService
{
    private readonly ILogger<CommandExecutorWorker> _logger;
    private readonly IConfiguration _config;
    private readonly IServiceProvider _services;
    private readonly IProducer<string, string> _failureProducer;
    private readonly string _failedTopic;

    public CommandExecutorWorker(
        ILogger<CommandExecutorWorker> logger,
        IConfiguration config,
        IServiceProvider services)
    {
        _logger = logger;
        _config = config;
        _services = services;
        _failedTopic = config["Kafka:FailedTopic"] ?? "send_failed";

        var producerConfig = new ProducerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            Acks = Acks.All,
            MessageSendMaxRetries = 3,
            RetryBackoffMs = 500,
        };
        _failureProducer = new ProducerBuilder<string, string>(producerConfig).Build();
    }

    public override void Dispose()
    {
        _failureProducer.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Ensure DB schema on startup
        using (var scope = _services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IIdempotencyRepository>();
            await repo.EnsureSchemaAsync(stoppingToken);
        }

        // Subscribe tới cả 2 topic: reply_commands và send_retry
        var topics = new[]
        {
            _config["Kafka:ReplyCommandsTopic"] ?? "reply_commands",
            _config["Kafka:SendRetryTopic"] ?? "send_retry",
        };

        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = _config["Kafka:BootstrapServers"] ?? "localhost:9092",
            GroupId = _config["Kafka:ConsumerGroup"] ?? "backend-api-group",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            MaxPollIntervalMs = 120000,
            SessionTimeoutMs = 30000,
        };

        using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
        consumer.Subscribe(topics);
        _logger.LogInformation("[BackendAPI] Subscribed to topics: {Topics}", string.Join(", ", topics));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = consumer.Consume(TimeSpan.FromSeconds(1));
                if (result == null) continue;

                var topic = result.Topic;
                _logger.LogDebug("[BackendAPI] Received message from topic {Topic}", topic);

                // Deserialize command (cả ReplyCommand trực tiếp và SendRetry đều chứa ReplyCommand)
                ReplyCommand? command = null;
                int currentRetryCount = 0;

                if (topic.EndsWith("send_retry", StringComparison.OrdinalIgnoreCase))
                {
                    var sendRetry = JsonSerializer.Deserialize<SendRetry>(result.Message.Value);
                    if (sendRetry?.Payload != null)
                    {
                        command = sendRetry.Payload;
                        currentRetryCount = sendRetry.RetryCount;

                        // Exponential backoff: chờ đến NextRetryAt nếu chưa tới thời gian
                        if (DateTime.TryParse(sendRetry.NextRetryAt, out var nextRetryAt))
                        {
                            var waitMs = (int)(nextRetryAt - DateTime.UtcNow).TotalMilliseconds;
                            if (waitMs > 0)
                            {
                                _logger.LogInformation(
                                    "[BackendAPI] Waiting {Wait}ms before retry #{Count} for command {CommandId}",
                                    waitMs, currentRetryCount, command.CommandId);
                                await Task.Delay(Math.Min(waitMs, 30000), stoppingToken);
                            }
                        }
                    }
                }
                else
                {
                    command = JsonSerializer.Deserialize<ReplyCommand>(result.Message.Value);
                }

                if (command == null)
                {
                    consumer.Commit(result);
                    continue;
                }

                await ExecuteCommandAsync(command, currentRetryCount, stoppingToken);
                consumer.Commit(result);
            }
            catch (ConsumeException ex) when (ex.Error.Code == ErrorCode.UnknownTopicOrPart)
            {
                _logger.LogWarning("[BackendAPI] Topic not ready, waiting 5s...");
                await Task.Delay(5000, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[BackendAPI] Error in consume loop");
                await Task.Delay(1000, stoppingToken);
            }
        }

        consumer.Close();
        _logger.LogInformation("[BackendAPI] Consumer closed");
    }

    private async Task ExecuteCommandAsync(ReplyCommand command, int retryCount, CancellationToken ct)
    {
        using var scope = _services.CreateScope();
        var idempotencyRepo = scope.ServiceProvider.GetRequiredService<IIdempotencyRepository>();
        var fbClient = scope.ServiceProvider.GetRequiredService<IFacebookApiClient>();

        // ─── 1. Idempotency Check ───────────────────────────────────────────
        // Nếu CommandId đã được xử lý thành công trước đó → bỏ qua hoàn toàn
        if (await idempotencyRepo.ExistsAsync(command.CommandId, ct))
        {
            _logger.LogInformation(
                "[BackendAPI] Command {CommandId} already executed (idempotency check), skipping",
                command.CommandId);
            return;
        }

        _logger.LogInformation(
            "[BackendAPI] Executing command {CommandId}: action={Action}, commentId={CommentId}",
            command.CommandId, command.Action, command.Target.CommentId);

        // ─── 2. Gọi Facebook Graph API ──────────────────────────────────────
        Models.CommandExecutionResult execResult;

        switch (command.Action.ToLowerInvariant())
        {
            case "hide_comment" when !string.IsNullOrEmpty(command.Target.CommentId):
                execResult = await fbClient.HideCommentAsync(command.Target.CommentId, ct);
                break;

            case "reply" when !string.IsNullOrEmpty(command.Target.CommentId) && !string.IsNullOrEmpty(command.ReplyText):
                execResult = await fbClient.ReplyCommentAsync(command.Target.CommentId, command.ReplyText, ct);
                break;

            default:
                // Action không cần gọi FB API (none, block_user chưa implement, v.v.)
                _logger.LogInformation("[BackendAPI] No FB API call needed for action '{Action}', marking done", command.Action);
                await idempotencyRepo.MarkSucceededAsync(command.CommandId, "success", ct);
                await idempotencyRepo.UpdateEventStatusAsync(command.EventId, "processed", command.Action, ct);
                return;
        }

        // ─── 3. Xử lý kết quả ──────────────────────────────────────────────
        if (execResult.Success)
        {
            // Thành công: ghi idempotency key và cập nhật event_records
            await idempotencyRepo.MarkSucceededAsync(command.CommandId, "success", ct);
            await idempotencyRepo.UpdateEventStatusAsync(command.EventId, "processed", command.Action, ct);

            _logger.LogInformation(
                "[BackendAPI] Command {CommandId} succeeded. Action={Action}",
                command.CommandId, command.Action);
        }
        else
        {
            // Thất bại: publish SendFailed vào send_failed → Retry Service sẽ handle
            _logger.LogWarning(
                "[BackendAPI] Command {CommandId} failed (retry#{Count}): {Error}. Publishing to send_failed",
                command.CommandId, retryCount, execResult.ErrorMessage);

            await PublishFailureAsync(command, retryCount, execResult.ErrorMessage ?? "Unknown error", ct);
            await idempotencyRepo.UpdateEventStatusAsync(command.EventId, "failed", command.Action, ct);
        }
    }

    private async Task PublishFailureAsync(
        ReplyCommand command,
        int retryCount,
        string errorMessage,
        CancellationToken ct)
    {
        try
        {
            var sendFailed = new SendFailed
            {
                SchemaVersion = 1,
                CommandId = command.CommandId,
                EventId = command.EventId,
                RetryCount = retryCount,
                ErrorMessage = errorMessage,
                NextRetryAt = DateTime.UtcNow.AddSeconds(Math.Pow(2, retryCount)).ToString("yyyy-MM-ddTHH:mm:ssZ"),
                Payload = command,
                FailedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            };

            var message = new Message<string, string>
            {
                Key = command.Target.PageId,
                Value = JsonSerializer.Serialize(sendFailed),
            };

            await _failureProducer.ProduceAsync(_failedTopic, message, ct);
            _logger.LogInformation("[BackendAPI] Published failure for command {CommandId} to {Topic}", command.CommandId, _failedTopic);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[BackendAPI] Failed to publish failure for command {CommandId}", command.CommandId);
        }
    }
}
