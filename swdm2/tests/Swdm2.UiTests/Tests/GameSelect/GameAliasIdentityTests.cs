using Swdm2.App.ViewModels;
using Swdm2.Core.Domain;
using Xunit;

namespace Swdm2.UiTests.Tests.GameSelect;

public sealed class GameAliasIdentityTests
{
    [Theory]
    [InlineData("The Elder Scrolls V: Skyrim", 72850)]
    [InlineData("skyrim", 72850)]
    [InlineData("上古卷轴5", 72850)]
    [InlineData("天际省", 72850)]
    [InlineData("Space Engineers", 244850)]
    [InlineData("太空工程师", 244850)]
    [InlineData("空间工程师", 244850)]
    [InlineData("Green Hell", 815370)]
    [InlineData("绿色地狱", 815370)]
    [InlineData("The Forest", 242760)]
    [InlineData("森林", 242760)]
    [InlineData("Tabletop Simulator", 286160)]
    [InlineData("方桌模拟器", 286160)]
    [InlineData("桌上模拟器", 286160)]
    [InlineData("桌游模拟器", 286160)]
    public void Offline_Exact_Name_Or_Alias_Maps_To_The_Official_Game(string term, int expectedId)
    {
        var game = Assert.Single(GameAliasTable.Match(term));
        Assert.Equal(new AppId(expectedId), game.Id);
    }
}
