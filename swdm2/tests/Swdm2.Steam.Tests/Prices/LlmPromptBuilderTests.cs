// SN-9 Prices.Llm 子域测试：LlmPromptBuilder 三铁律 prompt 文本（internal 可见，InternalsVisibleTo）。
// 三铁律：①金额必带 ISO 4217 币种 ②不知道输出 unknown ③必带 sources + knowledge_cutoff(YYYY-MM)。
using Swdm2.Core.Domain;
using Swdm2.Steam.Prices;
using Xunit;

namespace Swdm2.Steam.Tests.Prices;

public class LlmPromptBuilderTests
{
    private static readonly DateTime UtcNow =
        new(2026, 10, 2, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void BuildSystemPrompt_StatesThreeRules()
    {
        var prompt = LlmPromptBuilder.BuildSystemPrompt();

        Assert.Contains("ISO 4217", prompt);       // 铁律①币种
        Assert.Contains("unknown", prompt);         // 铁律②
        Assert.Contains("sources", prompt);         // 铁律③
        Assert.Contains("knowledge_cutoff", prompt);// 铁律③
    }

    [Fact]
    public void BuildSystemPrompt_IncludesOutputJsonContract()
    {
        var prompt = LlmPromptBuilder.BuildSystemPrompt();

        Assert.Contains("\"current\"", prompt);
        Assert.Contains("\"historical_low\"", prompt);
        Assert.Contains("\"confidence\"", prompt);
        Assert.Contains("YYYY-MM", prompt); // 契约里是 "<YYYY-MM>"（尖括号)，按 YYYY-MM 子串断言
    }

    [Fact]
    public void BuildSystemPrompt_PrefersCny()
    {
        Assert.Contains("CNY", LlmPromptBuilder.BuildSystemPrompt());
    }

    [Theory]
    [InlineData("Half-Life 2", "Half-Life 2")]
    [InlineData("  ", "标题未知")]   // 空白标题回落
    [InlineData(null, "标题未知")]    // null 标题回落
    public void BuildUserPrompt_IncludesAppIdAndTitle(string? title, string expectedTitle)
    {
        var prompt = LlmPromptBuilder.BuildUserPrompt(new AppId(4000), title, UtcNow);

        Assert.Contains("4000", prompt);
        Assert.Contains(expectedTitle, prompt);
    }

    [Theory]
    [InlineData("2026-10-02")]
    [InlineData("2026-01-31")]
    public void BuildUserPrompt_IncludesUtcDate(string dateString)
    {
        var utc = DateTime.Parse(dateString, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal);
        var prompt = LlmPromptBuilder.BuildUserPrompt(new AppId(730), "Counter-Strike 2", utc);

        Assert.Contains(dateString, prompt); // 当前日期（UTC）供模型定位"当前"
        Assert.Contains("730", prompt);
    }

    [Fact]
    public void BuildUserPrompt_RequestsCurrentAndHistoricalLow()
    {
        var prompt = LlmPromptBuilder.BuildUserPrompt(new AppId(4000), "Half-Life 2", UtcNow);

        Assert.Contains("current", prompt);
        Assert.Contains("historical_low", prompt);
    }
}
