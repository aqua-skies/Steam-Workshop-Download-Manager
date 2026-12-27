namespace Swdm2.Core.Domain;

/// <summary>
/// 新闻条目（元数据快照，C1）。record 不可变；集合属性只读，ctor 与 init setter 双路径防御拷贝
/// （修 L5 模式：新类型不带旧债——经 new T{...}/with{...} init setter 注入的集合同样拷贝，外部突变不污染实例）。
/// 1.x 学费同 <see cref="WorkshopItem"/>：缓存/UI 一律换值不换位。
/// </summary>
public sealed record NewsItem
{
    /// <summary>新闻条目主键（ISteamNews gid / store RSS guid，D4 收藏/已读基础）。</summary>
    public NewsId Id { get; init; }

    /// <summary>所属游戏 AppId（IA 重构：新闻为该游戏下级分区）。</summary>
    public AppId AppId { get; init; }

    /// <summary>标题（UI 主文本）。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>摘要（可空：来源未提供时）。</summary>
    public string? Summary { get; init; }

    /// <summary>来源提供的正文纯文本；null 表示仅有摘要，不保证外部来源提供全文。</summary>
    public string? Body { get; init; }

    /// <summary>正文/商店页 URL（可空）。</summary>
    public string? Url { get; init; }

    /// <summary>作者名（可空）。</summary>
    public string? Author { get; init; }

    /// <summary>发布时间（UTC，可空：来源未提供时）。</summary>
    public DateTime? PublishedUtc { get; init; }

    /// <summary>feedlabel（ISteamNews 原样承载；来源徽章供 UI 使用，D6）。</summary>
    public string? FeedLabel { get; init; }

    /// <summary>来源（来源徽章承载；两通道均匿名，C1 无凭据依赖）。</summary>
    public NewsSource Source { get; init; } = NewsSource.SteamNews;

    private readonly IReadOnlyList<string> _tags = Array.AsReadOnly(Array.Empty<string>());
    private readonly IReadOnlyList<PublishedFileId> _relatedModIds = Array.Empty<PublishedFileId>();

    /// <summary>Source-linked workshop IDs; metadata is fetched only upon an explicit download click.</summary>
    public IReadOnlyList<PublishedFileId> RelatedModIds
    {
        get => _relatedModIds;
        init => _relatedModIds = Array.AsReadOnly((value ?? Array.Empty<PublishedFileId>())
            .Where(id => id is not null).Distinct().ToArray());
    }

    /// <summary>标签（只读；ctor 与 init setter 双路径防御拷贝，C1 修 L5）。</summary>
    public IReadOnlyList<string> Tags
    {
        get => _tags;
        init => _tags = Array.AsReadOnly((value ?? Array.Empty<string>()).ToArray());
    }

    /// <summary>主构造：标签列表 ctor 路径防御拷贝（外部 List 的突变不污染本实例）。</summary>
    public NewsItem(NewsId id, AppId appId, string title, IReadOnlyList<string>? tags = null)
    {
        Id = id;
        AppId = appId;
        Title = title;
        _tags = Array.AsReadOnly((tags ?? Enumerable.Empty<string>()).ToArray());
    }

    /// <summary>
    /// 结构性相等：集合成员逐元素比较（缓存语义——缓存深拷贝出的副本必须与原值相等，
    /// 默认引用比较会让"同一条新闻的两个快照"不相等，破坏缓存命中判定）。
    /// </summary>
    public bool Equals(NewsItem? other)
    {
        if (other is null) return false;
        return Id == other.Id
            && AppId == other.AppId
            && Title == other.Title
            && Summary == other.Summary
            && Body == other.Body
            && Url == other.Url
            && Author == other.Author
            && PublishedUtc == other.PublishedUtc
            && FeedLabel == other.FeedLabel
            && Source == other.Source
            && Tags.SequenceEqual(other.Tags)
            && RelatedModIds.SequenceEqual(other.RelatedModIds);
    }

    /// <summary>与 <see cref="Equals(NewsItem)"/> 一致的结构性哈希（标签按元素计入）。</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Id);
        hash.Add(AppId);
        hash.Add(Title);
        hash.Add(Summary);
        hash.Add(Body);
        hash.Add(Url);
        hash.Add(Author);
        hash.Add(PublishedUtc);
        hash.Add(FeedLabel);
        hash.Add(Source);
        foreach (var tag in Tags)
            hash.Add(tag);
        foreach (var id in RelatedModIds)
            hash.Add(id);
        return hash.ToHashCode();
    }
}
