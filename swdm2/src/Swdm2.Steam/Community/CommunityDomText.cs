using System.Text;
using AngleSharp.Dom;

namespace Swdm2.Steam.Community;

/// <summary>Render the selected content subtree as plain text without sibling metadata or executable content.</summary>
public static class CommunityDomText
{
    public static string Read(INode? node)
    {
        var text = new StringBuilder();
        Append(node, text);
        var lines = text.ToString().Replace("\r", string.Empty).Split('\n')
            .Select(line => string.Join(" ", line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
        return string.Join("\n", lines).Trim();
    }

    private static void Append(INode? node, StringBuilder text)
    {
        if (node is IText value) { text.Append(value.Data); return; }
        if (node is IElement element)
        {
            if (element.LocalName is "script" or "style" or "noscript") return;
            if (element.HasAttribute("hidden") || element.GetAttribute("aria-hidden") == "true") return;
            if (element.LocalName == "br") { text.Append('\n'); return; }
            if (IsBlock(element) && text.Length > 0 && text[^1] != '\n') text.Append('\n');
        }
        if (node is null) return;
        foreach (var child in node.ChildNodes) Append(child, text);
        if (node is IElement block && IsBlock(block))
            text.Append('\n');
    }

    private static bool IsBlock(IElement element) => element.LocalName is
        "p" or "div" or "li" or "blockquote" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" or "tr";
}
