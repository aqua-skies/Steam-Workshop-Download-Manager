namespace Swdm2.Core.Domain;

/// <summary>
/// 价格变动标记（C2：相对上次快照的变动方向，供 UI 涨跌呈现）。
/// </summary>
public enum PriceChange
{
    /// <summary>未比较/未知（默认）。</summary>
    None,

    /// <summary>较上次上涨。</summary>
    Increased,

    /// <summary>较上次下跌。</summary>
    Decreased,

    /// <summary>比较后持平。</summary>
    Steady,
}

/// <summary>
/// 价格快照（C2）。**单一实例=单一来源的快照**：Current/HistoricalLow/Change 均来自同一
/// <see cref="Source"/>；混合来源由上层组合两个快照（ToS ③：LLM 字段只能叠加、来源独立标注、
/// 不得覆盖 ITAD 同名字段）。ITAD 值原样存（ToS ②：不可变值对象天然满足）。
/// 货币运算（换算/比较）、徽章/颜色双编码与相对化时效为上层（sysfeat/gui）职责，Core 只保证枚举值可映射。
/// </summary>
public sealed record PriceSnapshot
{
    private readonly PriceSource _source;
    private readonly DateTimeOffset _fetchedAt;
    private readonly bool _isAuthoritative;
    private readonly string? _modelName;

    /// <summary>价格来源（必填；与 <see cref="ModelName"/> 共同表达 "ITAD" / "LLM:&lt;model&gt;"）。</summary>
    public PriceSource Source
    {
        get => _source;
        init => _source = value;
    }

    /// <summary>现价（可空：来源未提供时，UI 诚实显示未知）。</summary>
    public Money? Current { get; init; }

    /// <summary>史低（可空：来源未提供时）。</summary>
    public Money? HistoricalLow { get; init; }

    /// <summary>变动标记（默认 None：未与上次快照比较）。</summary>
    public PriceChange Change { get; init; } = PriceChange.None;

    /// <summary>抓取时间（强制 Utc：吸取 DownloadTask.cs:38 默认时间戳教训，ctor 与 with 克隆均校验 Offset 为零）。</summary>
    public DateTimeOffset FetchedAt
    {
        get => _fetchedAt;
        init => _fetchedAt = value.Offset == TimeSpan.Zero
            ? value
            : throw new ArgumentException("PriceSnapshot 时间戳必须为 UTC（Offset 为零）。", nameof(FetchedAt));
    }

    /// <summary>置信标记（来源诚实标注契约：ITAD=true、LLM/Unknown=false；UI 据此区分"确定"与"不确定"呈现，LLM 幻觉不得呈现为确定事实）。</summary>
    public bool IsAuthoritative
    {
        get => _isAuthoritative;
        init => _isAuthoritative = value;
    }

    /// <summary>
    /// 模型名（仅 LLM 来源有值：承载 "LLM:&lt;model&gt;" 的 model 部分）。
    /// 非 LLM 来源设置非空值将抛 ArgumentException——类型层禁止同字段异来源覆盖。
    /// 注意：with/对象初始化器按书写顺序应用，先 <see cref="Source"/> 后 <see cref="ModelName"/>。
    /// </summary>
    public string? ModelName
    {
        get => _modelName;
        init => _modelName = Source == PriceSource.LLM || value is null
            ? value
            : throw new ArgumentException("ModelName 仅允许 LLM 来源携带。", nameof(ModelName));
    }

    /// <summary>主构造：来源+时间戳+置信必填（强制调用方显式声明来源与置信，诚实标注铁律）。</summary>
    public PriceSnapshot(PriceSource source, DateTimeOffset fetchedAt, bool isAuthoritative)
    {
        Source = source;
        FetchedAt = fetchedAt;
        IsAuthoritative = isAuthoritative;
        ModelName = null;
    }

    /// <summary>结构性相等（来源+时间戳+置信+模型名+金额字段+变动标记）。</summary>
    public bool Equals(PriceSnapshot? other)
    {
        if (other is null) return false;
        return Source == other.Source
            && FetchedAt == other.FetchedAt
            && IsAuthoritative == other.IsAuthoritative
            && ModelName == other.ModelName
            && Current == other.Current
            && HistoricalLow == other.HistoricalLow
            && Change == other.Change;
    }

    /// <summary>与 <see cref="Equals(PriceSnapshot)"/> 一致的结构性哈希。</summary>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Source);
        hash.Add(FetchedAt);
        hash.Add(IsAuthoritative);
        hash.Add(ModelName);
        hash.Add(Current);
        hash.Add(HistoricalLow);
        hash.Add(Change);
        return hash.ToHashCode();
    }
}
