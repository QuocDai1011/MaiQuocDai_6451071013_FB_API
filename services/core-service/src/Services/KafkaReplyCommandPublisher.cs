using Confluent.Kafka;
using System.Text.Json;
using SharedModels.Messages;

namespace core_service.src.Services;

/// <summary>
/// Publish ReplyCommand vào Kafka topic reply_commands
/// </summary>
public interface IKafkaReplyCommandPublisher
{
    Task PublishAsync(ReplyCommand command, CancellationToken ct = default);
}

public class KafkaReplyCommandPublisher : IKafkaReplyCommandPublisher, IDisposable
{
    private readonly IProducer<string, string> _producer;
    private readonly string _topic;
    private readonly ILogger<KafkaReplyCommandPublisher> _logger;

    public KafkaReplyCommandPublisher(IConfiguration config, ILogger<KafkaReplyCommandPublisher> logger)
    {
        _logger = logger;
        _topic = config["Kafka:ReplyCommandsTopic"] ?? "reply_commands";

        var producerConfig = new ProducerConfig
        {
            BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
            Acks = Acks.All,
            MessageSendMaxRetries = 5,
            RetryBackoffMs = 500,
        };

        _producer = new ProducerBuilder<string, string>(producerConfig).Build();
    }

    public async Task PublishAsync(ReplyCommand command, CancellationToken ct = default)
    {
        var json = JsonSerializer.Serialize(command);
        var message = new Message<string, string>
        {
            Key = command.Target.PageId,
            Value = json
        };

        try
        {
            var result = await _producer.ProduceAsync(_topic, message, ct);
            _logger.LogInformation(
                "[Kafka] Published command {CommandId} to {Topic}@{Offset}",
                command.CommandId, result.Topic, result.Offset);
        }
        catch (ProduceException<string, string> ex)
        {
            _logger.LogError(ex, "[Kafka] Failed to publish command {CommandId}", command.CommandId);
            throw;
        }
    }

    public void Dispose() => _producer?.Dispose();
}
