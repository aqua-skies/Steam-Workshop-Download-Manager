using System.IO;
using Microsoft.Extensions.Configuration;
using Swdm2.App.Configuration;
using Xunit;

namespace Swdm2.UiTests.Tests.Configuration;

public sealed class StartupConfigurationTests
{
    [Theory]
    [InlineData("{broken")]
    [InlineData("[]")]
    public void Invalid_Runtime_Configuration_Preserves_Original_Bytes_And_Reports_Recovery(string json)
    {
        var directory = Path.Combine(Path.GetTempPath(), "swdm-startup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "config.json");
        File.WriteAllText(path, json);
        string? warning = null;
        var configuration = SwdmConfiguration.LoadConfiguration(path, message => warning = message);
        try
        {
            Assert.NotNull(configuration["Steam:Proxy"]);
            Assert.Contains("已保留原文件", warning);
            Assert.Equal(json, File.ReadAllText(path));
        }
        finally { (configuration as IDisposable)?.Dispose(); }
    }

    [Fact]
    public void Valid_Runtime_Overrides_Defaults_Without_A_Recovery_Warning()
    {
        var directory = Path.Combine(Path.GetTempPath(), "swdm-startup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "config.json");
        File.WriteAllText(path, "{\"Steam\":{\"BackoffInitialMs\":1234}}");
        var warnings = new List<string>();
        var configuration = SwdmConfiguration.LoadConfiguration(path, warnings.Add);
        try
        {
            Assert.Equal("1234", configuration["Steam:BackoffInitialMs"]);
            Assert.NotNull(configuration["Download:ChunkTimeoutMs"]);
            Assert.Empty(warnings);
        }
        finally { (configuration as IDisposable)?.Dispose(); }
    }
}
