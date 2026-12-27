// SN-9 价格通道路由契约（设计 §5 降级矩阵 R1-R7）。
namespace Swdm2.Steam.Prices;

using System.Threading;
using System.Threading.Tasks;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;

/// <summary>
/// 价格快照统一入口：ITAD 优先、LLM 兜底叠加，返回带来源标注的报价束。
/// 路由顺序（设计 §5）：
///  ① ITAD key 未配置 → KeyNotConfigured（跳过 ITAD），转 LLM 兜底；
///  ② ITAD 请求失败/NotFound → LLM 兜底；
///  ③ ITAD 双字段齐全 → 直接返回（不调 LLM，省配额）；
///  ④ ITAD 部分字段缺失 + LLM 可用 → 字段叠加（只补不覆盖，R4）；
///  双失败 → BothFailed；取消 → Cancelled。
/// </summary>
public interface IPriceChannelRouter
{
    /// <summary>
    /// 获取一个游戏的报价束（快照 + ITAD 伴生上下文 + LLM 补充标记）。
    /// </summary>
    /// <param name="title">游戏标题（可空；供 LLM 通道定位）。</param>
    Task<Result<PriceBundle, PriceError>> GetSnapshotAsync(
        AppId appId,
        string? title,
        CancellationToken ct = default);
}
