namespace core_service.src.Models;

/// <summary>
/// Kết quả phân tích AI
/// </summary>
public class AiAnalysisResult
{
    public string Intent { get; set; } = "other";
    public string Sentiment { get; set; } = "neutral";
    public bool IsSpam { get; set; }
    public string SpamLevel { get; set; } = "none";
}
