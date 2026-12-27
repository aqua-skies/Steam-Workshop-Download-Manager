// SN-9 ITAD history/v2 流水条目（领域 record）。
// 用途：Router 取最近两笔流水比较 deal 金额，算 PriceChange 方向
// （设计 §4.3：> → Increased，< → Decreased，== → Steady，不足两笔 → None）。
namespace Swdm2.Steam.Prices;

using System;
using Swdm2.Core.Domain;

/// <summary>
/// ITAD history/v2 单条价格流水。
/// </summary>
public sealed record ItadHistoryEntry(
    DateTimeOffset TimestampUtc,
    string? ShopId,
    string? ShopName,
    Money Deal,
    Money? Regular,
    int? CutPercent);
