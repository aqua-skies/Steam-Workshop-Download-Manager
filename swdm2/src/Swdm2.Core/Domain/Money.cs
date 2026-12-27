using System.Globalization;

namespace Swdm2.Core.Domain;

/// <summary>
/// 货币金额（价格域值对象，C2）。币种=ISO 4217 三字母代码（string），数额=<see cref="decimal"/>
/// （禁 double/float：二进制浮点无法精确表示货币，财务精度必须逐位精确）。
/// 值对象只承载数值与币种——换算/比较等货币运算一律放上层（Core 不含行为）。
/// </summary>
public sealed record Money
{
    private readonly decimal _amount;
    private readonly string _currency = string.Empty;

    /// <summary>金额（非负；构造与 with 克隆时强制校验）。负数被 ctor 拒绝。</summary>
    public decimal Amount
    {
        get => _amount;
        init => _amount = value >= 0
            ? value
            : throw new ArgumentException("Money 金额不能为负数。", nameof(Amount));
    }

    /// <summary>币种（ISO 4217 三字母代码，如 "USD"；构造与 with 克隆时强制校验）。</summary>
    public string Currency
    {
        get => _currency;
        init => _currency = !string.IsNullOrWhiteSpace(value) && value.Length == 3
            ? value
            : throw new ArgumentException("Money 币种须为非空 3 位 ISO 4217 代码。", nameof(Currency));
    }

    /// <summary>主构造（参数顺序对齐 research 落地形态 {value, currency}）。</summary>
    public Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    /// <summary>不变量文化格式（小数点"."，避免区域差异）。</summary>
    public override string ToString() => $"{Amount.ToString(CultureInfo.InvariantCulture)} {Currency}";

    /// <summary>按币种+数额相等（不同币种的同数额金额不相等）。</summary>
    public bool Equals(Money? other)
    {
        if (other is null) return false;
        return Amount == other.Amount && Currency == other.Currency;
    }

    /// <summary>与 <see cref="Equals(Money)"/> 一致的结构性哈希。</summary>
    public override int GetHashCode() => HashCode.Combine(Amount, Currency);
}
