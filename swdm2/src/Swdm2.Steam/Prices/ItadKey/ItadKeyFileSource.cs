// SN-9 ITAD 密钥文件来源：从 %LOCALAPPDATA%\SWDM\itad.key 读取。
// 纪律：只读、内存返回、不日志回显；IO 故障视为未配置（null），不抛。
namespace Swdm2.Steam.Prices;

using System;
using System.IO;

/// <summary>
/// 从单个文件读取 ITAD API key 的默认实现。
/// 默认路径 = %LOCALAPPDATA%\SWDM\itad.key（可构造注入覆盖，供测试）。
/// </summary>
public sealed class ItadKeyFileSource : IItadKeySource
{
    /// <summary>默认密钥目录：%LOCALAPPDATA%\SWDM。</summary>
    public static readonly string DefaultDirectory =
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SWDM");

    /// <summary>默认密钥文件名。</summary>
    public const string KeyFileName = "itad.key";

    private readonly string _filePath;

    /// <summary>实际读取的密钥文件绝对路径（测试观察与装配诊断用；不得写日志）。</summary>
    internal string FilePath => _filePath;

    /// <param name="filePath">密钥文件全路径；null 时用默认 %LOCALAPPDATA%\SWDM\itad.key。</param>
    public ItadKeyFileSource(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(DefaultDirectory, KeyFileName);
    }

    /// <summary>
    /// 读取并裁剪空白。文件不存在/为空/IO 或权限失败都返回 null（未配置语义）。
    /// 永不抛出，永不把 key 内容写入任何日志。
    /// </summary>
    public string? TryGetKey()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            var raw = File.ReadAllText(_filePath);
            var key = raw.Trim();
            return key.Length == 0 ? null : key;
        }
        catch (IOException)
        {
            // 读取失败视为未配置：Router 走 KeyNotConfigured 降级，不传播 IO 异常。
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }
}
