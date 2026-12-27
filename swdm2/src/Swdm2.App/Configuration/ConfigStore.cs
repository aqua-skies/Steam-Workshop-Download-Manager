using System.Collections.Concurrent;
using System.IO;
using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Swdm2.Core.Paths;
using Swdm2.Core.Results;

namespace Swdm2.App.Configuration;

/// <summary>
/// 配置读写错误码（S0.1）。写失败对调用方显式可见（Result 双参），不再静默吞。
/// </summary>
public enum ConfigError
{
    /// <summary>无错误（预留默认值；业务禁止用它表示成功，成功走 Result.Ok）。</summary>
    None,

    /// <summary>读阶段 IO 失败（文件存在但不可读等）。</summary>
    ReadFailed,

    /// <summary>配置文件 JSON 结构损坏（解析失败/根非对象/节反序列化不匹配）。</summary>
    ParseFailed,

    /// <summary>写阶段失败（目录创建/临时文件写入/原子替换）。</summary>
    WriteFailed,
}

/// <summary>
/// 配置统一单写者（S0.1；修 2.0.2 DefaultGame×Settings 互擦 latent bug）：
/// - <see cref="UpdateSection{TSection}"/> = 读全量 config.json → 节级 merge（仅替换指定节，
///   其余节原样保留=与历史两写者各自的"节整体替换"语义兼容）→ 临时文件 + File.Replace 原子替换（防半写损坏）；
/// - <see cref="ReadSection{TSection}"/> = 读指定节（缺失/文件缺失=Ok(null) 空态诚实，不造假）。
/// - 写失败以 <see cref="Result{T,TErr}"/> 错误态显式返回（调用方必须处理，禁止静默）。
/// 同一进程内，规范化完整配置路径相同的实例共享锁，串行执行整个读-改-写；不同文件独立。
/// 读取也共享锁，避免读句柄阻止替换。锁等待最多 500ms，超时显式返回对应读写失败。
/// 写锁等待与共享冲突重试共用 500ms 等待预算（不包含操作系统文件 I/O 的不可中断执行时间）。
/// 跨进程写入与符号链接路径别名不在此保护范围内。
/// 节键约定：DefaultGame{AppId,Title,IconUrl} / Steam{Proxy,CustomProxyUrl} / Appearance{Theme}
/// （与 2.0.2 落盘结构逐字一致；PascalCase 序列化=兼容存量 config.json）。
/// </summary>
public sealed class ConfigStore
{
    private readonly IPathService _paths;

    private static readonly ConcurrentDictionary<string, object> FileLocks = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private static readonly TimeSpan LockTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>写选项：缩进 + 非 ASCII 原样（中文名不转义 \uXXXX；与 2.0.2 两写者编码口径对齐）。</summary>
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>读选项：属性名大小写不敏感（容忍存量文件风格差异）。</summary>
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public ConfigStore(IPathService paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _paths = paths;
    }

    /// <summary>
    /// 读取指定节。
    /// 文件缺失/节缺失=Ok(null)（未配置空态诚实）；JSON 损坏=Fail(ParseFailed)；
    /// IO 失败=Fail(ReadFailed)。调用方据此区分"未配置"与"损坏"（S1.1 将消费此区分）。
    /// </summary>
    public Result<TSection?, ConfigError> ReadSection<TSection>(string sectionName) where TSection : class
    {
        ArgumentNullException.ThrowIfNull(sectionName);
        string configFile;
        try
        {
            configFile = Path.GetFullPath(_paths.ConfigFile);
        }
        catch (Exception)
        {
            return Result<TSection?, ConfigError>.Fail(ConfigError.ReadFailed);
        }

        var gate = FileLocks.GetOrAdd(configFile, static _ => new object());
        if (!Monitor.TryEnter(gate, LockTimeout))
            return Result<TSection?, ConfigError>.Fail(ConfigError.ReadFailed);
        try
        {
            return ReadSectionCore<TSection>(configFile, sectionName);
        }
        finally
        {
            Monitor.Exit(gate);
        }
    }

    private static Result<TSection?, ConfigError> ReadSectionCore<TSection>(
        string configFile, string sectionName) where TSection : class
    {
        try
        {
            if (!File.Exists(configFile))
                return Result<TSection?, ConfigError>.Ok(null);
            var json = File.ReadAllText(configFile);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return Result<TSection?, ConfigError>.Fail(ConfigError.ParseFailed);
            if (!doc.RootElement.TryGetProperty(sectionName, out var node))
                return Result<TSection?, ConfigError>.Ok(null);
            return Result<TSection?, ConfigError>.Ok(node.Deserialize<TSection>(ReadOptions));
        }
        catch (JsonException)
        {
            return Result<TSection?, ConfigError>.Fail(ConfigError.ParseFailed);
        }
        catch (Exception)
        {
            return Result<TSection?, ConfigError>.Fail(ConfigError.ReadFailed);
        }
    }

    /// <summary>
    /// 节级 merge 写入：读全量 JSON → 整体替换指定节（其余节保留）→ 临时文件 + 原子替换。
    /// 文件缺失=新建仅含本节的文档；JSON 损坏=Fail(ParseFailed)（不静默覆盖残存结构）；
    /// 写失败=Fail(WriteFailed)（写失败不阻断调用方内存态，但错误显式可见，由调用方决定提示/重试）。
    /// 成功返回 Ok(patch)。
    /// </summary>
    public Result<TSection, ConfigError> UpdateSection<TSection>(string sectionName, TSection patch)
        where TSection : class
    {
        ArgumentNullException.ThrowIfNull(sectionName);
        ArgumentNullException.ThrowIfNull(patch);
        var operationStarted = Stopwatch.GetTimestamp();

        string configFile;
        try
        {
            configFile = Path.GetFullPath(_paths.ConfigFile);
        }
        catch (Exception)
        {
            return Result<TSection, ConfigError>.Fail(ConfigError.ReadFailed);
        }

        var gate = FileLocks.GetOrAdd(configFile, static _ => new object());
        var lockRemaining = LockTimeout - Stopwatch.GetElapsedTime(operationStarted);
        if (lockRemaining <= TimeSpan.Zero || !Monitor.TryEnter(gate, lockRemaining))
            return Result<TSection, ConfigError>.Fail(ConfigError.WriteFailed);
        try
        {
            return UpdateSectionCore(configFile, sectionName, patch, operationStarted);
        }
        finally
        {
            Monitor.Exit(gate);
        }
    }

    private static Result<TSection, ConfigError> UpdateSectionCore<TSection>(
        string configFile, string sectionName, TSection patch, long operationStarted) where TSection : class
    {
        JsonObject root;
        bool replaceExisting;
        try
        {
            replaceExisting = File.Exists(configFile);
            root = replaceExisting
                ? JsonNode.Parse(File.ReadAllText(configFile)) as JsonObject
                  ?? throw new JsonException() // 根非 JSON 对象=结构损坏（如裸字符串/数组）
                : new JsonObject();
        }
        catch (JsonException)
        {
            return Result<TSection, ConfigError>.Fail(ConfigError.ParseFailed);
        }
        catch (Exception)
        {
            return Result<TSection, ConfigError>.Fail(ConfigError.ReadFailed);
        }

        string? tmp = null;
        var ownsTemp = false;
        var writeStage = "Serialize";
        try
        {
            root[sectionName] = JsonSerializer.SerializeToNode(patch, WriteOptions);
            writeStage = "CreateDirectory";
            var dir = Path.GetDirectoryName(configFile);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            // 同目录唯一临时文件，独占创建；失败只清理本次拥有的文件。
            tmp = configFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
            writeStage = "CreateTemporary";
            var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            ownsTemp = true;
            writeStage = "WriteTemporary";
            using (var writer = new StreamWriter(stream))
                writer.Write(root.ToJsonString(WriteOptions));
            writeStage = "Replace";
            CommitTemporaryFile(tmp, configFile, replaceExisting, operationStarted);
            ownsTemp = false;
        }
        catch (Exception ex)
        {
            ReportWriteFailure(writeStage, ex);
            return Result<TSection, ConfigError>.Fail(ConfigError.WriteFailed);
        }
        finally
        {
            if (ownsTemp && tmp is not null)
            {
                try { File.Delete(tmp); }
                catch (Exception) { /* 清理失败不能掩盖原始 WriteFailed。 */ }
            }
        }

        return Result<TSection, ConfigError>.Ok(patch);
    }

    private static void CommitTemporaryFile(string temporary, string target, bool replaceExisting, long operationStarted)
    {
        if (!replaceExisting)
        {
            // No overwrite fallback: a file created by another process must not be silently lost.
            File.Move(temporary, target, overwrite: false);
            return;
        }

        for (var retry = 0; ; retry++)
        {
            try
            {
                // Preserve the target's ACL and allow old readers which grant Delete sharing.
                File.Replace(temporary, target, destinationBackupFileName: null);
                return;
            }
            catch (IOException ex) when (retry < 4 && ex.HResult is unchecked((int)0x80070020) or unchecked((int)0x80070021))
            {
                ReportWriteFailure("Replace", ex);
                var delay = TimeSpan.FromMilliseconds(5 << retry);
                if (LockTimeout - Stopwatch.GetElapsedTime(operationStarted) < delay) throw;
                // Only diagnosed transient sharing/lock violations get these four bounded waits.
                Thread.Sleep(delay);
            }
        }
    }

    private static void ReportWriteFailure(string stage, Exception exception)
    {
        // Never trace the payload, exception text, path, or section contents.
        try { Trace.TraceWarning("ConfigStore {0} failed (HResult=0x{1:X8})", stage, exception.HResult); }
        catch (Exception) { /* A diagnostic listener cannot alter the Result contract. */ }
    }
}
