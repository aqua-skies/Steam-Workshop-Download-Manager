// SN-9 R-A 修订核心：core IAsyncCache 工厂信道（Func<CancellationToken, Task<TValue>>）
// 不承载 Result——工厂失败必须映射为本异常抛出：core AsyncCache 对工厂抛出的异常
// 不缓存（只有工厂返回 null 的负缓存），异常直接传播出 GetOrAddAsync；
// 调用方（ItadLookupClient / PriceCache 包装层）catch 本异常转回 Result<,> 失败。
// 这样失败结果永不被 7 天 TTL 缓存成"永久失败"。
namespace Swdm2.Steam.Prices;

using System;

/// <summary>
/// 价格缓存工厂抛出的失败异常。承载具体 PriceError，供外层转回 Result。
/// </summary>
public sealed class PriceCacheFactoryException : Exception
{
    /// <summary>失败的具体错误码（转回 Result 时使用）。</summary>
    public PriceError Error { get; }

    public PriceCacheFactoryException(PriceError error)
        : base($"价格缓存工厂失败：{error}")
    {
        Error = error;
    }

    public PriceCacheFactoryException(PriceError error, string message, Exception? inner = null)
        : base(message, inner)
    {
        Error = error;
    }
}
