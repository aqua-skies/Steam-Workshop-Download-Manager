// SN-9 ITAD lookup 客户端契约。
namespace Swdm2.Steam.Prices;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;

/// <summary>
/// AppId → ITAD uuid 映射客户端（lookup/id/shop/61/v1）。
/// uuid 映射稳定，客户端内部用 core IAsyncCache 缓存 7 天。
/// </summary>
public interface IItadLookupClient
{
    /// <summary>
    /// 解析单个 AppId 对应的 ITAD uuid。
    /// AppId 无映射（lookup 返回空位）→ Fail(NotFound)；
    /// 通道故障 → Fail(Network/Timeout/RateLimited/…) 错误码。
    /// </summary>
    Task<Result<string, PriceError>> ResolveUuidAsync(AppId appId, CancellationToken ct = default);
}
