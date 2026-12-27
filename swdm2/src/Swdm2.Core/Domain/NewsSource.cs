namespace Swdm2.Core.Domain;

/// <summary>
/// 新闻来源（两通道形态，照 <see cref="DownloadProvider"/> 枚举形态）。
/// research 实测：两通道均零账号零 key（ISteamNews 匿名 200 + store RSS 匿名 200），
/// C1 无凭据依赖。
/// </summary>
public enum NewsSource
{
    /// <summary>ISteamNews 接口（社区新闻聚合，gid 主键形态）。</summary>
    SteamNews,

    /// <summary>Steam 商店 RSS（游戏专属新闻，guid 主键形态）。</summary>
    StoreRss,
}
