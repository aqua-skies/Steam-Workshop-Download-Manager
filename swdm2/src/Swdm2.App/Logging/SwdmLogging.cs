using System.IO;
using System.Text;
using Serilog;
using Serilog.Formatting.Display;
using Swdm2.Core.Logging;
using Swdm2.Core.Paths;

namespace Swdm2.App.Logging;

/// <summary>
/// D1.5 日志接桥：Serilog → 脱敏格式化器 → 滚动文件（&lt;Root&gt;/logs/swdm2-*.log 按天，UTF8 无 BOM）。
/// C2：所有日志出口默认经过 <see cref="RedactingTextFormatter"/>（启动期单点装配）。
/// </summary>
public static class SwdmLogging
{
    private static readonly object Gate = new();
    private static readonly ILogger Silent = new LoggerConfiguration().CreateLogger();
    private static ILogger _logger = Silent;
    private static bool _started;
    private static bool _available;
    private static string? _lastError;

    /// <summary>Fixed failure category/type only; never exposes paths, arguments or credentials.</summary>
    public static string? LastError => Volatile.Read(ref _lastError);

    /// <summary>One production pipeline; logging failure never blocks application startup.</summary>
    public static bool Start(IPathService paths)
    {
        lock (Gate)
        {
            if (_started) return _available;
            _started = true;
            try
            {
                _lastError = null;
                // Ordinary Serilog sinks swallow I/O exceptions. Observe the failure category,
                // never the SelfLog message (which can contain unredacted paths or arguments).
                Serilog.Debugging.SelfLog.Enable(_ => Volatile.Write(ref _lastError, "LogSinkFailed"));
                _logger = CreateLogger(paths);
                Log.Logger = _logger;
                _available = true;
                Information("Application logging started");
                if (_lastError is not null)
                {
                    var failed = _logger;
                    _logger = Silent;
                    Log.Logger = Silent;
                    _available = false;
                    (failed as IDisposable)?.Dispose();
                }
            }
            catch (Exception ex)
            {
                _logger = Silent;
                Log.Logger = Silent;
                _available = false;
                _lastError = $"LogInitializationFailed:{ex.GetType().Name}";
                Serilog.Debugging.SelfLog.Disable();
            }
            return _available;
        }
    }

    public static void Information(string message)
    {
        try { Volatile.Read(ref _logger).Information(message); }
        catch (Exception ex) { Volatile.Write(ref _lastError, $"LogWriteFailed:{ex.GetType().Name}"); }
    }

    /// <summary>Callers pass a fixed operation name, never raw command lines/login objects.</summary>
    public static void Warning(Exception exception, string operation)
    {
        try { Volatile.Read(ref _logger).Warning(exception, "{Operation:l} failed", operation); }
        catch (Exception ex) { Volatile.Write(ref _lastError, $"LogWriteFailed:{ex.GetType().Name}"); }
    }

    /// <summary>Synchronous, idempotent flush/dispose, including the WPF async OnExit boundary.</summary>
    public static void Stop()
    {
        lock (Gate)
        {
            var logger = _logger;
            _logger = Silent;
            Log.Logger = Silent;
            _started = false;
            _available = false;
            try { if (!ReferenceEquals(logger, Silent)) (logger as IDisposable)?.Dispose(); }
            catch (Exception ex) { _lastError = $"LogCloseFailed:{ex.GetType().Name}"; }
            finally { Serilog.Debugging.SelfLog.Disable(); }
        }
    }

    /// <summary>默认输出模板（Serilog 标准 + 异常尾巴）。</summary>
    public const string DefaultOutputTemplate =
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}";

    /// <summary>创建默认产品日志：脱敏 + 按天滚动文件 + 共享写（多实例安全）。</summary>
    public static ILogger CreateLogger(IPathService paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        Directory.CreateDirectory(paths.LogDirectory);
        // Check actual write access: Serilog's ordinary sinks otherwise report open errors only to SelfLog.
        var probe = Path.Combine(paths.LogDirectory, $".logging-probe-{Guid.NewGuid():N}.tmp");
        using (var stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write,
                   FileShare.None, 1, FileOptions.DeleteOnClose))
        {
            stream.WriteByte(0);
            stream.Flush(flushToDisk: true);
        }

        var innerFormatter = new MessageTemplateTextFormatter(DefaultOutputTemplate, formatProvider: null);
        var redacting = new RedactingTextFormatter(innerFormatter, new RegexRedactionPolicy());

        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                path: Path.Combine(paths.LogDirectory, "swdm2-.log"),
                formatter: redacting,
                rollingInterval: Serilog.RollingInterval.Day,
                fileSizeLimitBytes: 10 * 1024 * 1024,
                rollOnFileSizeLimit: true,
                retainedFileCountLimit: 14,
                buffered: false,
                shared: true,
                encoding: new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
            .CreateLogger();
    }
}
