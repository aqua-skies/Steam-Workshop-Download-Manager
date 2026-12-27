// SN-9 LLM 报价候选（设计 §3.2 + §6）。
namespace Swdm2.Steam.Prices;

using System.Collections.Generic;
using Swdm2.Core.Domain;

/// <summary>
/// LLM 自陈置信度（模型输出契约字段）。
/// None = 模型自陈"不知道"（实质拒答，映射 LlmRefused）。
/// </summary>
public enum LlmConfidence
{
    /// <summary>模型自陈不知道/拒答。</summary>
    None = 0,

    /// <summary>低置信。</summary>
    Low = 1,

    /// <summary>中置信。</summary>
    Medium = 2,

    /// <summary>高置信。</summary>
    High = 3,
}

/// <summary>
/// LLM 通道返回的报价候选：core 快照（Source=LLM、IsAuthoritative=false、
/// ModelName=options.ModelId）+ 元信息（置信度/来源列表/知识截止）。
/// 与 ITAD 结果按设计 R4 叠加规则合并（只补不覆盖）。
/// </summary>
public sealed record LlmPriceCandidate(
    PriceSnapshot Snapshot,
    LlmConfidence Confidence,
    IReadOnlyList<string> Sources,
    string? KnowledgeCutoff);
