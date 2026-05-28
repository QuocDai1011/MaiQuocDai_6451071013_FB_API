using Confluent.Kafka;
using System.Text.Json;
using SharedModels.Messages;
using core_service.src.Services;
using core_service.src.Models;

namespace core_service.src.Workers;

/// <summary>
/// Worker consume Kafka topic raw_events và xử lý theo pipeline:
/// 1. Phát hiện spam (heuristic)
/// 2. Phân tích AI (intent + sentiment)
/// 3. Ra quyết định tự động
/// 4. Publish ReplyCommand vào reply_commands topic
/// </summary>
public class EventProcessorWorker : BackgroundService
{
    private readonly ILogger<EventProcessorWorker> _logger;
    private readonly IConfiguration _config;
    private readonly IServiceProvider _services;

    public EventProcessorWorker(ILogger<EventProcessorWorker> logger, IConfiguration config, IServiceProvider services)
    {
        _logger = logger;
        _config = config;
        _services = services;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var consumerConfig = new ConsumerConfig
        {
            BootstrapServers = _config["Kafka:BootstrapServers"] ?? "localhost:9092",
            GroupId = _config["Kafka:ConsumerConfig:GroupId"] ?? "core-service-group",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false,
            MaxPollIntervalMs = 300000,
            SessionTimeoutMs = 30000,
        };

        var topic = _config["Kafka:RawEventsTopic"] ?? "raw_events";

        using var consumer = new ConsumerBuilder<string, string>(consumerConfig).Build();
        consumer.Subscribe(topic);
        _logger.LogInformation("[CoreWorker] Subscribed to topic: {Topic}", topic);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var result = consumer.Consume(TimeSpan.FromSeconds(1));
                if (result == null) continue;

                var rawEvent = JsonSerializer.Deserialize<RawEvent>(result.Message.Value);
                if (rawEvent == null)
                {
                    consumer.Commit(result);
                    continue;
                }

                _logger.LogInformation(
                    "[CoreWorker] Processing event {EventId} from user {UserId}",
                    rawEvent.EventId, rawEvent.UserId);

                try
                {
                    await ProcessEventAsync(rawEvent, stoppingToken);
                    consumer.Commit(result);
                    _logger.LogInformation("[CoreWorker] Event {EventId} processed and offset committed", rawEvent.EventId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "[CoreWorker] Failed to process event {EventId}, offset NOT committed for retry", rawEvent.EventId);
                    // Không throw để consumer tiếp tục, nhưng offset không được commit → auto retry
                }
            }
            catch (ConsumeException ex) when (ex.Error.Code == ErrorCode.UnknownTopicOrPart)
            {
                _logger.LogWarning("[CoreWorker] Topic not ready, waiting 5s...");
                await Task.Delay(5000, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[CoreWorker] Error in consume loop");
                await Task.Delay(1000, stoppingToken);
            }
        }

        consumer.Close();
        _logger.LogInformation("[CoreWorker] Consumer closed");
    }

    private async Task ProcessEventAsync(RawEvent rawEvent, CancellationToken ct)
    {
        using var scope = _services.CreateScope();
        var spamDetector = scope.ServiceProvider.GetRequiredService<ISpamDetector>();
        var aiAnalyzer = scope.ServiceProvider.GetRequiredService<IAiAnalyzer>();
        var replyPublisher = scope.ServiceProvider.GetRequiredService<IKafkaReplyCommandPublisher>();

        // 1. Phát hiện spam
        var (isSpam, spamLevel, spamReason) = spamDetector.Detect(rawEvent.Message);
        
        // 2. Phân tích AI (skip nếu spam severe để tiết kiệm quota)
        AiAnalysisResult aiResult;
        if (isSpam && spamLevel == "severe")
        {
            aiResult = new AiAnalysisResult 
            { 
                Intent = "spam", 
                Sentiment = "neutral", 
                IsSpam = true, 
                SpamLevel = "severe" 
            };
        }
        else
        {
            aiResult = await aiAnalyzer.AnalyzeAsync(rawEvent.Message, ct);
            if (isSpam)
            {
                aiResult.IsSpam = true;
                aiResult.SpamLevel = spamLevel;
            }
        }

        _logger.LogInformation(
            "[Pipeline] Event {EventId}: intent={Intent}, sentiment={Sentiment}, spam={Spam}",
            rawEvent.EventId, aiResult.Intent, aiResult.Sentiment, aiResult.IsSpam);

        // 3. Ra quyết định tự động
        var action = DecideAction(rawEvent, aiResult, spamReason);

        // 4. Publish ReplyCommand vào Kafka
        var command = new ReplyCommand
        {
            SchemaVersion = 1,
            CommandId = Guid.NewGuid().ToString(),
            EventId = rawEvent.EventId,
            Action = action,
            Target = new CommandTarget
            {
                PageId = rawEvent.PageId,
                CommentId = rawEvent.CommentId,
                UserId = rawEvent.UserId,
                PostId = rawEvent.PostId
            },
            ReplyText = GetReplyText(aiResult),
            Intent = aiResult.Intent,
            Sentiment = aiResult.Sentiment,
            IsSpam = aiResult.IsSpam,
            SpamLevel = aiResult.SpamLevel,
            CreatedAt = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
        };

        await replyPublisher.PublishAsync(command, ct);
    }

    private string DecideAction(RawEvent evt, AiAnalysisResult analysis, string? spamReason)
    {
        if (analysis.IsSpam)
        {
            if (spamReason != null && spamReason.Contains("URL"))
                return "hide_comment";
            
            return "block_user";
        }
        
        if (analysis.Intent == "ask_price" || analysis.Intent == "complaint" || analysis.Intent == "praise")
            return "reply";
        
        return "none";
    }

    private string? GetReplyText(AiAnalysisResult analysis)
    {
        return analysis.Intent switch
        {
            "ask_price" => "Cảm ơn câu hỏi của bạn! Hãy inbox cho shop để shop tư vấn và chốt đơn cho bạn nhé.",
            "complaint" => "Chúng tôi rất xin lỗi vì trải nghiệm không tốt này. Hãy nhắn tin cho shop để được hỗ trợ ngay.",
            "praise" => "Cảm ơn bạn rất nhiều! Shop sẽ cố gắng tiếp tục phục vụ tốt hơn.",
            _ => null
        };
    }
}
