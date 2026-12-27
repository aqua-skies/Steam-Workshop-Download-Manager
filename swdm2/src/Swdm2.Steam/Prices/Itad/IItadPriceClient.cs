// SN-9 ITAD 价格客户端契约（overview/v2 + history/v2）。
namespace Swdm2.Steam.Prices;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;

/// <summary>
/// ITAD 价格数据客户端。每次 HTTP 调用经 IItadRateGate 许可、
/// 受熔断器（bucket "itad"）保护；403 → KeyNotConfigured，429 → RateLimited。
/// </summary>
public interface IItadPriceClient
{
    /// <summary>
    /// 查询一组 uuid 的现价/史低（overview/v2）。R-C：请求 country=CN，
    /// 响应币种非 CNY 时以 country=US 重试一次并记录回退标记。
    /// 结果按请求 uuid 顺序对齐；查询级失败（鉴权/限流/网络）→ Fail。
    /// 单条目缺字段不失败，表达为快照可空字段。
    /// </summary>
    Task<Result<IReadOnlyList<ItadPricePack>, PriceError>> GetOverviewAsync(
        IReadOnlyList<string> uuids,
        CancellationToken ct = default);

    /// <summary>
    /// 查询单个 uuid 的价格流水（history/v2），since 之前的流水不返回。
    /// 通道失败 → Fail；空流水返回 Ok(空列表)（调用方按"不足两笔"降级 Change=None）。
    /// </summary>
    Task<Result<IReadOnlyList<ItadHistoryEntry>, PriceError>> GetHistoryAsync(
        string uuid,
        DateTimeOffset since,
        CancellationToken ct = default);
}
