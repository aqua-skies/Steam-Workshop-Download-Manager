// SN-9 ITAD API 端点常量（实活核验：steamnet_v2_report_01.md）。
// 拓扑事实：本机对 https://api.isthereanydeal.com/ 直连可用（匿名探测 200/403/405 均为可达证据）。
namespace Swdm2.Steam.Prices;

using System;

/// <summary>
/// ITAD REST API 端点常量。BaseUrl 可由构造注入覆盖（供测试指向 loopback 桩），
/// 默认始终指向官方域，永不硬编码到任何持久配置。
/// </summary>
public static class ItadApiConstants
{
    /// <summary>ITAD API 根地址。</summary>
    public const string BaseUrl = "https://api.isthereanydeal.com/";

    /// <summary> Steam 商店在 ITAD 的 shop id（lookup/search 限定商店范围）。</summary>
    public const int SteamShopId = 61;

    /// <summary>lookup/v1：商店条目 ID 数组 → 按条目 ID 索引的 UUID 对象。</summary>
    public const string LookupIdPath = "/lookup/id/shop/61/v1";

    /// <summary> overview/v2：uuid 数组 → 现价/史低条目（POST，query 带 country）。</summary>
    public const string OverviewPath = "/games/overview/v2";

    /// <summary> history/v2：单 uuid → 价格流水（GET，query 带 id/country/since）。</summary>
    public const string HistoryPath = "/games/history/v2";

    /// <summary>uuid 缓存 TTL：7 天（uuid 对 app 稳定，实测映射稳定无漂移）。</summary>
    public static readonly TimeSpan UuidCacheTtl = TimeSpan.FromDays(7);

    /// <summary>ITAD HTTP 超时：15s（界面用户可容忍的单轮等待上限）。</summary>
    public static readonly TimeSpan HttpTimeout = TimeSpan.FromSeconds(15);
}
