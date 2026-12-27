// SN-9 密钥源测试：文件读取、修剪、缺失/空/IO 失败降级、默认路径。
// 密钥纪律：全程只读写测试临时文件（占位串），永不回显真实 key 入日志/输出。
using Swdm2.Steam.Prices;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public class ItadKeyFileSourceTests
{
    [Fact]
    public void TryGetKey_读取并修剪首尾空白()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "  test-key-placeholder  ");
            var source = new ItadKeyFileSource(path);
            Assert.Equal("test-key-placeholder", source.TryGetKey());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryGetKey_文件缺失返回null()
    {
        var path = Path.Combine(Path.GetTempPath(), "swdm-itad-missing-" + Guid.NewGuid().ToString("N") + ".key");
        var source = new ItadKeyFileSource(path);
        Assert.Null(source.TryGetKey());
    }

    [Fact]
    public void TryGetKey_空文件返回null()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, string.Empty);
            var source = new ItadKeyFileSource(path);
            Assert.Null(source.TryGetKey());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryGetKey_纯空白文件返回null()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "   \r\n\t  ");
            var source = new ItadKeyFileSource(path);
            Assert.Null(source.TryGetKey());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryGetKey_IO异常降级为null()
    {
        // 独占打开 → 其他读取触发 IOException/UnauthorizedAccessException → 降级 null（配置态，不抛）。
        var path = Path.GetTempFileName();
        try
        {
            using var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            var source = new ItadKeyFileSource(path);
            Assert.Null(source.TryGetKey());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void FilePath_自定义路径原样保留()
    {
        var path = Path.Combine(Path.GetTempPath(), "custom-itad.key");
        var source = new ItadKeyFileSource(path);
        Assert.Equal(path, source.FilePath);
    }

    [Fact]
    public void FilePath_默认指向LocalAppDataSWDM()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SWDM",
            "itad.key");
        Assert.Equal(expected, new ItadKeyFileSource().FilePath);
    }
}
