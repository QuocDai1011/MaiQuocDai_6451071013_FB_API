using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using core_service.src.Models;

namespace core_service.src.Services;

/// <summary>
/// Phân tích intent và sentiment bằng Groq API
/// </summary>
public interface IAiAnalyzer
{
    Task<AiAnalysisResult> AnalyzeAsync(string content, CancellationToken ct = default);
}

public class GroqAnalyzer : IAiAnalyzer
{
    private readonly HttpClient _http;
    private readonly ILogger<GroqAnalyzer> _logger;
    private readonly string _apiKey;
    private readonly string _model;

    public GroqAnalyzer(IHttpClientFactory httpFactory, IConfiguration config, ILogger<GroqAnalyzer> logger)
    {
        _http = httpFactory.CreateClient("groq");
        _logger = logger;
        _apiKey = config["Groq:ApiKey"] ?? string.Empty;
        _model = config["Groq:Model"] ?? "mixtral-8x7b-32768";
    }

    public async Task<AiAnalysisResult> AnalyzeAsync(string content, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(_apiKey))
        {
            _logger.LogWarning("[AI] Groq API key not configured, returning default result");
            return DefaultResult();
        }

        var prompt = $$"""
            Analyze Facebook comment and return JSON only:
            Comment: "{{content}}"
            
            Return JSON with fields:
            {
              "intent": "<ask_price|complaint|praise|spam|other>",
              "sentiment": "<positive|negative|neutral>",
              "confidence": <0.0-1.0>
            }
            """;

        var requestBody = new
        {
            model = _model,
            messages = new[] { new { role = "user", content = prompt } },
            max_tokens = 150,
            temperature = 0.1
        };

        try
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "https://api.groq.com/openai/v1/chat/completions")
            {
                Content = JsonContent.Create(requestBody)
            };
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);

            var response = await _http.SendAsync(request, ct);
            
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("[AI] Groq API error: {Status}", response.StatusCode);
                return DefaultResult();
            }

            var raw = await response.Content.ReadAsStringAsync(ct);
            var groqResponse = JsonSerializer.Deserialize<GroqResponse>(raw);
            var jsonText = groqResponse?.Choices?.FirstOrDefault()?.Message?.Content ?? "{}";
            jsonText = jsonText.Replace("```json", "").Replace("```", "").Trim();

            var parsed = JsonSerializer.Deserialize<GroqAnalysisDto>(jsonText);
            if (parsed == null) return DefaultResult();

            return new AiAnalysisResult
            {
                Intent = parsed.Intent ?? "other",
                Sentiment = parsed.Sentiment ?? "neutral",
                IsSpam = parsed.Intent == "spam",
                SpamLevel = parsed.Intent == "spam" ? "mild" : "none"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[AI] Failed to analyze with Groq");
            return DefaultResult();
        }
    }

    private static AiAnalysisResult DefaultResult() =>
        new() { Intent = "other", Sentiment = "neutral" };
}

file class GroqResponse
{
    [JsonPropertyName("choices")] public List<GroqChoice>? Choices { get; set; }
}

file class GroqChoice
{
    [JsonPropertyName("message")] public GroqMessage? Message { get; set; }
}

file class GroqMessage
{
    [JsonPropertyName("content")] public string? Content { get; set; }
}

file class GroqAnalysisDto
{
    [JsonPropertyName("intent")] public string? Intent { get; set; }
    [JsonPropertyName("sentiment")] public string? Sentiment { get; set; }
    [JsonPropertyName("confidence")] public double Confidence { get; set; }
}
