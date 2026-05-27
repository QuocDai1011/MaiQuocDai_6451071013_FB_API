using System.Text.RegularExpressions;

namespace core_service.src.Services;

/// <summary>
/// Phát hiện spam theo các quy tắc heuristic
/// </summary>
public interface ISpamDetector
{
    (bool IsSpam, string Level, string? Reason) Detect(string content);
}

public class SpamDetector : ISpamDetector
{
    private static readonly Regex UrlRegex = new(
        @"(https?://|www\.)\S+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex RepeatedWordsRegex = new(
        @"(\b\w+\b)(\s+\1){3,}",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly string[] HarmfulKeywords =
    [
        "scam", "hack", "free money", "click here", "limited offer",
        "casino", "bet", "cá độ", "cờ bạc", "đánh bài", "kiếm tiền nhanh"
    ];

    public (bool IsSpam, string Level, string? Reason) Detect(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return (false, "none", null);

        // Check harmful keywords
        foreach (var kw in HarmfulKeywords)
        {
            if (content.Contains(kw, StringComparison.OrdinalIgnoreCase))
                return (true, "severe", $"Harmful keyword: {kw}");
        }

        // Check URLs
        if (UrlRegex.IsMatch(content))
        {
            var urlCount = UrlRegex.Matches(content).Count;
            var level = urlCount > 2 ? "severe" : "mild";
            return (true, level, $"Contains {urlCount} URL(s)");
        }

        // Check repeated words
        if (RepeatedWordsRegex.IsMatch(content))
            return (true, "mild", "Repeated words detected");

        return (false, "none", null);
    }
}
