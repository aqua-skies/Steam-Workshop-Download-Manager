// SN-9 价格快照缓存契约（R-B：core IAsyncCache 无 peek/stale，子域自持旁路状态）。
namespace Swdm2.Steam.Prices;

using System;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;

/// <summary>缓存种类 → TTL 分档（设计 §7）。</summary>
public enum PriceCacheKind
{
    /// <summary>当前价快照（含 Itad/LLM 合并结果）。TTL 10 分钟。</summary>
    Current,

    /// <summary>历史最低价快照。TTL 24 小时。</summary>
    HistoricalLow,

    /// <summary>LLM 单源报价。TTL 1 小时。</summary>
    Llm,
}

/// <summary>
/// 价格快照缓存：按 key+kind 存 PriceSnapshot，TTL 过期后返回旧值并触发后台单飞刷新（stale-while-revalidate）。
/// 工厂失败不缓存（R-A）；有旧值时工厂失败返回旧值（Ok+IsStale=true）。
/// </summary>
public interface IPriceCache
{
    /// <param name="factory">取数工厂（R-A：失败抛 PriceCacheFactoryException，不缓存）。</param>
    Task<Result<PriceSnapshot, PriceError>> GetSnapshotAsync(
        string key,
        PriceCacheKind kind,
        Func<CancellationToken, Task<PriceSnapshot>> factory,
        CancellationToken ct = default);

    /// <summary>测试/管理用：清空旁路状态。</summary>
    void Clear();
}
