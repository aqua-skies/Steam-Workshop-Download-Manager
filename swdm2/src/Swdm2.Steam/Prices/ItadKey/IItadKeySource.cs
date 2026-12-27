// SN-9 ITAD 密钥来源抽象。
// 密钥纪律（sn09_design.md §10，红线）：
// - 只从本机 %LOCALAPPDATA%\SWDM\itad.key 运行时读取；
// - 内存传递，只以 ITAD-API-Key 请求头发送；
// - 永不落盘/回显/入日志（日志输出必须先经 IRedactionPolicy）。
namespace Swdm2.Steam.Prices;

/// <summary>
/// ITAD API 密钥来源。实现必须只从本机受保护位置读取，
/// 返回内存字符串，不做任何持久化或日志回显。
/// </summary>
public interface IItadKeySource
{
    /// <summary>
    /// 返回去空白后的 API key；未配置（文件缺失/为空/读取失败）时返回 null。
    /// 不抛异常：密钥缺失属于配置状态，由调用方映射为 PriceError.KeyNotConfigured。
    /// </summary>
    string? TryGetKey();
}
