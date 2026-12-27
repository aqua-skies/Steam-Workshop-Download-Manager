namespace Swdm2.Core.Domain;

/// <summary>
/// 新闻条目主键（强类型包装，string 承载）。
/// 两通道主键形态不同：ISteamNews 条目 gid 为数值字符串、store RSS 条目 guid 为 URL 字符串，
/// 故以 string 承载（gid 亦可作为稳定主键，D4 收藏/已读基础）。
/// </summary>
/// <remarks>C1：新建 string 承载 ID 模板——AppId 数值模板不直接适用；守卫=非空非空白（Trim 后非空）。</remarks>
public sealed record NewsId
{
    private readonly string _value = string.Empty;

    /// <summary>主键字符串（规范形式=Trim 后）。构造与 with 克隆时强制非空非空白。</summary>
    public string Value
    {
        get => _value;
        init => _value = !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : throw new ArgumentException("NewsId 不能为空或空白。", nameof(Value));
    }

    public NewsId(string value) => Value = value;

    /// <summary>解析字符串形式（ISteamNews gid 或 store RSS guid）。失败返回 false。</summary>
    public static bool TryParse(string? text, out NewsId id)
    {
        id = default!;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        id = new NewsId(text);
        return true;
    }

    public override string ToString() => _value;

    /// <summary>显式取字符串（对齐其余强 ID 的显式转换运算符约定）。</summary>
    public static explicit operator string(NewsId id) => id._value;

    /// <summary>按内容相等（序数比较）。</summary>
    public bool Equals(NewsId? other)
        => other is not null && string.Equals(_value, other._value, StringComparison.Ordinal);

    /// <summary>与 <see cref="Equals(NewsId)"/> 一致的结构性哈希。</summary>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(_value);
}
