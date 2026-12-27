using System.Globalization;
using AngleSharp.Html.Parser;
using Swdm2.Steam.Community;

namespace Swdm2.App.Community;

/// <summary>Immutable community comment display snapshot.</summary>
public sealed record WorkshopComment
{
    public ulong Id { get; init; }
    public string? Author { get; init; }
    public string? Time { get; init; }
    public string Content { get; init; } = string.Empty;
}

/// <summary>Parse independent comment and description DOM subtrees. Missing fields remain empty.</summary>
public static class CommunityCommentParser
{
    public static int CommentTotal(string? html)
    {
        if (string.IsNullOrEmpty(html)) return 0;
        using var document = new HtmlParser().ParseDocument(html);
        var text = document.QuerySelector("[id^='commentthread_'][id$='_totalcount']")?.TextContent;
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var total) && total >= 0
            ? total : 0;
    }

    public static IReadOnlyList<WorkshopComment> ParseComments(string? html, int maxComments = 50)
    {
        if (string.IsNullOrEmpty(html) || maxComments <= 0) return Array.Empty<WorkshopComment>();
        using var document = new HtmlParser().ParseDocument(html);
        var comments = new List<WorkshopComment>();
        var seen = new HashSet<ulong>();
        foreach (var block in document.QuerySelectorAll(".commentthread_comment[id^='comment_']"))
        {
            if (comments.Count >= maxComments) break;
            if (!ulong.TryParse(block.Id?["comment_".Length..], NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var id) || id == 0 || !seen.Add(id)) continue;
            var body = block.QuerySelector(".commentthread_comment_text");
            // A missing text node must never fall back to the entire container (author/date/actions).
            var author = CommunityDomText.Read(block.QuerySelector(".commentthread_author_link"));
            comments.Add(new WorkshopComment
            {
                Id = id,
                Author = string.IsNullOrWhiteSpace(author) ? null : author,
                Time = FormatTimestamp(block.QuerySelector("[data-timestamp]")?.GetAttribute("data-timestamp")),
                Content = CommunityDomText.Read(body),
            });
        }
        return comments;
    }

    /// <summary>Retain description markup for existing rich text consumers, excluding the surrounding container.</summary>
    public static string ParseDescription(string? html)
    {
        if (string.IsNullOrEmpty(html)) return string.Empty;
        using var document = new HtmlParser().ParseDocument(html);
        return document.QuerySelector(".workshopItemDescription#highlightContent, .workshopItemDescription")?.InnerHtml.Trim()
            ?? string.Empty;
    }

    private static string? FormatTimestamp(string? value)
    {
        if (!long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var timestamp)
            || timestamp <= 0) return null;
        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(timestamp).LocalDateTime
                .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }
        catch (ArgumentOutOfRangeException) { return null; }
    }
}
