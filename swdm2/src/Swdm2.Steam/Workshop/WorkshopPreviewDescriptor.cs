using System.Globalization;

namespace Swdm2.Steam.Workshop;

public enum WorkshopPreviewVariant { Unknown, Tiny, Letterbox, Original }
public enum WorkshopPreviewSource { Unknown, CommunityHtml, StoreSearchTiny }
public enum WorkshopPreviewAvailability { NoPreview, InvalidUrl, Available }

/// <summary>URL request metadata only. Requested dimensions never assert decoded image pixel dimensions.</summary>
public sealed record WorkshopPreviewDescriptor(WorkshopPreviewAvailability Availability,
    WorkshopPreviewVariant Variant, WorkshopPreviewSource Source, int? RequestedWidth, int? RequestedHeight)
{
    public bool HasPreview => Availability == WorkshopPreviewAvailability.Available;
    public static WorkshopPreviewDescriptor FromUrl(string? url, WorkshopPreviewSource source = WorkshopPreviewSource.Unknown)
    {
        if (string.IsNullOrWhiteSpace(url)) return new(WorkshopPreviewAvailability.NoPreview,WorkshopPreviewVariant.Unknown,source,null,null);
        if (!Uri.TryCreate(url,UriKind.Absolute,out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || string.IsNullOrEmpty(uri.Host))
            return new(WorkshopPreviewAvailability.InvalidUrl,WorkshopPreviewVariant.Unknown,source,null,null);
        var query = new Dictionary<string,List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach(var pair in uri.Query.TrimStart('?').Split('&',StringSplitOptions.RemoveEmptyEntries))
        {
            var parts=pair.Split('=',2);
            try
            {
                var key=Uri.UnescapeDataString(parts[0]);
                var value=parts.Length==2?Uri.UnescapeDataString(parts[1]):string.Empty;
                if(!query.TryGetValue(key,out var values))query[key]=values=new List<string>();
                values.Add(value);
            }
            catch(UriFormatException) { }
        }
        string? Single(string key) => query.TryGetValue(key,out var values)&&values.Count==1?values[0]:null;
        int? Dimension(string key) => int.TryParse(Single(key),NumberStyles.None,CultureInfo.InvariantCulture,out var value)&&value>0?value:null;
        var variant=string.Equals(Single("impolicy"),"Letterbox",StringComparison.OrdinalIgnoreCase)
            ? WorkshopPreviewVariant.Letterbox : source==WorkshopPreviewSource.StoreSearchTiny?WorkshopPreviewVariant.Tiny:WorkshopPreviewVariant.Unknown;
        return new(WorkshopPreviewAvailability.Available,variant,source,Dimension("imw"),Dimension("imh"));
    }
}
