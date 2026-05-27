using Confluent.Kafka;
using System.Text.Json;
using SharedModels.Messages;

namespace webhook_service.src.Services;

/// <summary>
/// Service publish events vào Kafka topic raw_events.
/// </summary>
public interface IKafkaProducerService
{
    Task PublishAsync(RawEvent evt, CancellationToken ct = default);
}

public class KafkaProducerService : IKafkaProducerService, IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly string _topic;
    private readonly ILogger<KafkaProducerService> _logger;

    public KafkaProducerService(IConfiguration config, ILogger<KafkaProducerService> logger)
    {
        _logger = logger;
        _topic = config["Kafka:RawEventsTopic"] ?? "raw_events";

        var producerConfig = new ProducerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            // Đảm bảo không mất message khi có tải cao
            Acks = Acks.All,
            MessageSendMaxRetries = 5,
            RetryBackoffMs = 500,
        };

        _producer = new ProducerBuilder<string, string>(producerConfig).Build();
    }

    public async Task PublishAsync(RawEvent evt, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(evt);
        var message = new Message<string, string>
        {
            Key = evt.UserId,   // partition by sender để ordered processing
            Value = json
        };

        try
        {
            var result = await _producer.ProduceAsync(_topic, message, ct);
            _logger.LogInformation(
                "[Kafka] Published event {EventId} to {Topic}[{Partition}]@{Offset}",
                evt.EventId, result.Topic, result.Partition, result.Offset);
        }
        catch (ProduceException<string, string> ex)
        {
            _logger.LogError(ex, "[Kafka] Failed to publish event {EventId}", evt.EventId);
            throw;
        }
    }

    public void Dispose() => _producer?.Dispose();
}
