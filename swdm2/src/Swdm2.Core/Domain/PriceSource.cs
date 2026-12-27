namespace Swdm2.Core.Domain;

/// <summary>
/// 价格来源（C2：来源诚实标注铁律的类型层落地——"LLM 幻觉不得呈现为确定事实"）。
/// "LLM:&lt;model&gt;" 形态用强类型表达：本枚举（类型安全）+ <see cref="PriceSnapshot.ModelName"/>
/// （仅 LLM 来源有值），比裸字符串拼接更安全。
/// </summary>
public enum PriceSource
{
    /// <summary>isthereanydeal.com 公用 API（权威来源）。</summary>
    Itad,

    /// <summary>本地/在线大模型自由搜索（不确定来源：UI 必须以"不确定"呈现）。</summary>
    LLM,

    /// <summary>未知/兜底（来源不可辨时）。</summary>
    Unknown,
}
