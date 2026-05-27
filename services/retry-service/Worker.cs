using Confluent.Kafka;
using Dapper;
using Npgsql;
using System.Text.Json;
using SharedModels.Messages;

namespace retry_service;

/// <summary>
/// Worker consume topic send_failed và lên lịch retry.
/// Thực hiện exponential backoff rồi publish SendRetry vào topic send_retry.
/// Sau MaxRetries lần thất bại → publish vào dead_letter.
/// Chỉ Backend API mới được phép gọi Facebook Graph API.
/// </summary>
public class Worker : BackgroundService
{
    private const int MaxRetries = 3;

    private readonly ILogger<Worker> _logger;
    private readonly IConfiguration _config;
    private readonly IProducer<string, string> _producer;
    private readonly string _sendRetryTopic;
    private readonly string _deadLetterTopic;

    public Worker(ILogger<Worker> logger, IConfiguration config)
    {
        _logger = logger;
        _config = config;

        var producerConfig = new ProducerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            Acks = Acks.All,
            MessageSendMaxRetries = 3,
            RetryBackoffMs = 500,
        };

        _producer = new ProducerBuilder<string, string>(producerConfig).Build();
        _sendRetryTopic = config["Kafka:SendRetryTopic"] ?? "send_retry";
        _deadLetterTopic = config["Kafka:DeadLetterTopic"] ?? "dead_letter";
    }

    public override void Dispose()
    {
        _producer.Dispose();
        base.Dispose();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = _config["Kafka:BootstrapServers"] ?? "localhost:9092",
            GroupId = _config["Kafka:ConsumerGroup"] ?? "retry-service-group",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
        };

        var topic = _config["Kafka:FailedTopic"] ?? "send_failed";
        using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
        consumer.Subscribe(topic);
        _logger.LogInformation("[RetryWorker] Subscribed to {Topic}", topic);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = consumer.Consume(TimeSpan.FromSeconds(1));
                if (result == null) continue;

                var sendFailed = JsonSerializer.Deserialize<SendFailed>(result.Message.Value);
                if (sendFailed?.Payload == null)
                {
                    consumer.Commit(result);
                    continue;
                }

                _logger.LogInformation(
                    "[RetryWorker] Received failure for command {CommandId}, retryCount={Count}, reason={Reason}",
                    sendFailed.CommandId, sendFailed.RetryCount, sendFailed.ErrorMessage);

                await HandleFailedCommandAsync(sendFailed, stoppingToken);
                consumer.Commit(result);
            }
            catch (ConsumeException ex) when (ex.Error.Code == ErrorCode.UnknownTopicOrPart)
            {
                _logger.LogWarning("[RetryWorker] Topic not ready, waiting 5s...");
                await Task.Delay(5000, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[RetryWorker] Unexpected error in consume loop");
                await Task.Delay(1000, stoppingToken);
            }
        }

        consumer.Close();
        _logger.LogInformation("[RetryWorker] Consumer closed");
    }

    private async Task HandleFailedCommandAsync(SendFailed sendFailed, CancellationToken ct)
    {
        var nextRetryCount = sendFailed.RetryCount + 1;

        // Đã vượt quá số lần retry → publish vào dead_letter
        if (nextRetryCount > MaxRetries)
        {
            _logger.LogWarning(
                "[RetryWorker] Command {CommandId} exhausted {Max} retries → dead_letter",
                sendFailed.CommandId, MaxRetries);

            await UpdateDbStatusAsync(sendFailed.EventId, "failed", "dead_lettered", ct);
            await PublishDeadLetterAsync(sendFailed, ct);
            return;
        }

        // Tính exponential backoff: 2^(retryCount) giây (1s, 2s, 4s)
        var backoffSeconds = Math.Pow(2, sendFailed.RetryCount);
        var nextRetryAt = DateTime.UtcNow.AddSeconds(backoffSeconds);

        _logger.LogInformation(
            "[RetryWorker] Scheduling retry #{Count} for command {CommandId} at {NextRetryAt} (backoff={Backoff}s)",
            nextRetryCount, sendFailed.CommandId, nextRetryAt, backoffSeconds);

        // Publish SendRetry → Backend API sẽ consume và gọi lại Facebook API
        var sendRetry = new SendRetry
        {
            SchemaVersion = 1,
            CommandId = sendFailed.CommandId,
            EventId = sendFailed.EventId,
            RetryCount = nextRetryCount,
            LastError = sendFailed.ErrorMessage,
            NextRetryAt = nextRetryAt.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            Payload = sendFailed.Payload,
            CreatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
        };

        var message = new Message<string, string>
        {
            Key = sendFailed.Payload.Target.PageId,
            Value = JsonSerializer.Serialize(sendRetry),
        };

        await _producer.ProduceAsync(_sendRetryTopic, message, ct);

        _logger.LogInformation(
            "[RetryWorker] Published SendRetry for command {CommandId} to {Topic}",
            sendFailed.CommandId, _sendRetryTopic);

        // Cập nhật retry_count trong DB
        await UpdateDbRetryCountAsync(sendFailed.EventId, nextRetryCount, sendFailed.ErrorMessage, ct);
    }

    private async Task UpdateDbStatusAsync(string eventId, string status, string actionTaken, CancellationToken ct)
    {
        try
        {
            var connectionString = _config.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connectionString)) return;

            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(ct);
            await conn.ExecuteAsync(
                "UPDATE event_records SET status=@Status, action_taken=@ActionTaken, processed_at=NOW() WHERE event_id=@EventId",
                new { Status = status, ActionTaken = actionTaken, EventId = eventId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[RetryWorker] Failed to update DB status for event {EventId}", eventId);
        }
    }

    private async Task UpdateDbRetryCountAsync(string eventId, int retryCount, string reason, CancellationToken ct)
    {
        try
        {
            var connectionString = _config.GetConnectionString("DefaultConnection");
            if (string.IsNullOrEmpty(connectionString)) return;

            await using var conn = new NpgsqlConnection(connectionString);
            await conn.OpenAsync(ct);
            await conn.ExecuteAsync(
                "UPDATE event_records SET retry_count=@RetryCount, failure_reason=@Reason WHERE event_id=@EventId",
                new { RetryCount = retryCount, Reason = reason, EventId = eventId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[RetryWorker] Failed to update retry_count for event {EventId}", eventId);
        }
    }

    private async Task PublishDeadLetterAsync(SendFailed sendFailed, CancellationToken ct)
    {
        try
        {
            var deadLetter = new DeadLetter
            {
                SchemaVersion = 1,
                CommandId = sendFailed.CommandId,
                EventId = sendFailed.EventId,
                RetryCount = sendFailed.RetryCount,
                FinalError = $"Exhausted {MaxRetries} retries. Last error: {sendFailed.ErrorMessage}",
                OriginalTopic = "send_failed",
                Payload = sendFailed.Payload,
                FailedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            };

            var message = new Message<string, string>
            {
                Key = sendFailed.Payload.Target.PageId,
                Value = JsonSerializer.Serialize(deadLetter),
            };

            await _producer.ProduceAsync(_deadLetterTopic, message, ct);
            _logger.LogWarning(
                "[RetryWorker] Published command {CommandId} to dead_letter topic",
                sendFailed.CommandId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[RetryWorker] Failed to publish dead letter for command {CommandId}", sendFailed.CommandId);
        }
    }
}
