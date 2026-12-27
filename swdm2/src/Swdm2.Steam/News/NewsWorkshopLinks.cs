using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using AngleSharp.Html.Parser;
using Swdm2.Core.Domain;

namespace Swdm2.Steam.News;

/// <summary>Extract candidates from source markup, before news body formatting discards links.</summary>
public static class NewsWorkshopLinks
{
    private static readonly Regex Url = new(@"(?<![\w:/@%\\.\-])https?://[^\s<>""'\[\]]+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private static readonly Regex Address = new(@"^https?://steamcommunity\.com/(?:sharedfiles|workshop)/filedetails/?\?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static IReadOnlyList<PublishedFileId> Extract(params string?[] sources)
    {
        var result = new List<PublishedFileId>();
        var seen = new HashSet<ulong>();
        foreach (var source in sources)
        {
            if (string.IsNullOrWhiteSpace(source)) continue;
            using var document = new HtmlParser().ParseDocument(source);
            foreach (var active in document.QuerySelectorAll("script, style")) active.Remove();
            foreach (var anchor in document.QuerySelectorAll("a[href]")) Add(anchor.GetAttribute("href"));
            // Text retains BBCode URL targets and plain links, but excludes HTML attributes.
            foreach (Match match in Url.Matches(WebUtility.HtmlDecode(document.Body?.TextContent ?? string.Empty)))
                Add(match.Value);
        }
        return result.AsReadOnly();

        void Add(string? candidate)
        {
            if (TryParse(candidate, out var id) && seen.Add(id.Value)) result.Add(id);
        }
    }

    public static bool TryParse(string? value, out PublishedFileId id)
    {
        id = null!;
        if (string.IsNullOrEmpty(value) || value.Any(char.IsWhiteSpace) || value.Contains('\\')
            || !Address.IsMatch(value) || !Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Host != "steamcommunity.com" || uri.UserInfo.Length != 0 || !uri.IsDefaultPort) return false;
        // Uri.Query normalizes escaped unreserved characters, hiding encoded key aliases.
        // Read the original query and remove exactly its first delimiter instead.
        var queryStart = value.IndexOf('?') + 1;
        var fragmentStart = value.IndexOf('#', queryStart);
        var query = fragmentStart < 0 ? value[queryStart..] : value[queryStart..fragmentStart];
        if (query.Contains(';') || query.Contains('?')) return false;
        string? number = null;
        foreach (var part in query.Split('&'))
        {
            var pair = part.Split('=', 2);
            var key = Uri.UnescapeDataString(pair[0]);
            if (!string.Equals(key, "id", StringComparison.OrdinalIgnoreCase)) continue;
            // Reject duplicate aliases (including encoded/case variants) and malformed values.
            if (number is not null || pair.Length != 2 || pair[0] != "id") return false;
            number = pair[1];
        }
        if (string.IsNullOrEmpty(number) || !number.All(c => c is >= '0' and <= '9')
            || !ulong.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            || parsed == 0) return false;
        id = new PublishedFileId(parsed);
        return true;
    }
}
