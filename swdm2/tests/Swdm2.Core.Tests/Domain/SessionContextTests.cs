using System.Reflection;
using Swdm2.Core.Domain;

namespace Swdm2.Core.Tests.Domain;

/// <summary>
/// C3 "当前游戏"会话原语单测：CurrentGameContext 不可变快照（get-only 无 setter）、
/// AppId 强类型承载、切换=生成新实例（旧实例自然失效）、无 mutable 静态状态。
/// 广播/VM 重建属 sysfeat 域，Core 不持有全局可变 current game 状态（守护测试见下）。
/// </summary>
public sealed class SessionContextTests
{
    private static readonly DateTimeOffset SnapshotAt = new(2026, 10, 9, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CurrentGameContext_Is_Immutable_Snapshot()
    {
        var ctx = new CurrentGameContext(new AppId(440), SnapshotAt, SnapshotAt.AddDays(-1));

        Assert.Equal(new AppId(440), ctx.AppId);
        Assert.Equal(SnapshotAt, ctx.SnapshotAtUtc);
        Assert.Equal(SnapshotAt.AddDays(-1), ctx.LastPlayedUtc);
        Assert.Equal(TimeSpan.Zero, ctx.SnapshotAtUtc.Offset);
    }

    [Fact]
    public void CurrentGameContext_Has_No_Settable_Properties()
    {
        // 无 public setter/init（get-only）：with 表达式无法改写任何字段，编译期强制"切换=新建"
        foreach (var prop in typeof(CurrentGameContext).GetProperties())
        {
            Assert.True(prop.CanRead, $"{prop.Name} 应可读");
            Assert.False(prop.CanWrite, $"{prop.Name} 不应有可写访问器（setter/init）");
        }
    }

    [Fact]
    public void CurrentGameContext_LastPlayed_Is_Optional()
    {
        var ctx = new CurrentGameContext(new AppId(440), SnapshotAt);
        Assert.Null(ctx.LastPlayedUtc);
    }

    [Fact]
    public void CurrentGameContext_Requires_Utc_Timestamps()
    {
        var local = new DateTimeOffset(2026, 10, 9, 10, 0, 0, TimeSpan.FromHours(8));

        Assert.Throws<ArgumentException>(() => new CurrentGameContext(new AppId(440), local));
        Assert.Throws<ArgumentException>(() => new CurrentGameContext(new AppId(440), SnapshotAt, local));
    }

    [Fact]
    public void CurrentGameContext_AppId_Is_Strong_Typed()
    {
        // 构造只接受 AppId：不存在任何接受裸 int（或 int 单参）的公共构造函数
        var ctors = typeof(CurrentGameContext).GetConstructors();
        Assert.DoesNotContain(ctors, c => c.GetParameters().Any(p => p.ParameterType == typeof(int)));
        Assert.Contains(ctors, c => c.GetParameters().Length >= 1 && c.GetParameters()[0].ParameterType == typeof(AppId));
    }

    [Fact]
    public void CurrentGameContext_Switch_Produces_Independent_Instances()
    {
        var first = new CurrentGameContext(new AppId(440), SnapshotAt);
        var second = new CurrentGameContext(new AppId(730), SnapshotAt.AddMinutes(5));

        // 两次构造不同 AppId → 两个独立实例
        Assert.NotEqual(first.AppId, second.AppId);
        Assert.NotEqual(first, second);

        // 旧实例自然失效：first 不因 second 的存在而变化（Core 无全局可变状态可被突变）
        Assert.Equal(new AppId(440), first.AppId);
        Assert.Equal(SnapshotAt, first.SnapshotAtUtc);

        Assert.Equal(new AppId(730), second.AppId);
        Assert.Equal(SnapshotAt.AddMinutes(5), second.SnapshotAtUtc);
    }

    [Fact]
    public void CurrentGameContext_Equality_Is_Value_Based()
    {
        Assert.Equal(new CurrentGameContext(new AppId(440), SnapshotAt),
                     new CurrentGameContext(new AppId(440), SnapshotAt));
        Assert.Equal(new CurrentGameContext(new AppId(440), SnapshotAt).GetHashCode(),
                     new CurrentGameContext(new AppId(440), SnapshotAt).GetHashCode());
        Assert.NotEqual(new CurrentGameContext(new AppId(440), SnapshotAt),
                        new CurrentGameContext(new AppId(730), SnapshotAt));
    }

    [Fact]
    public void CurrentGameContext_Holds_No_Mutable_Static_State()
    {
        // C3 守护：Core 不持有全局可变 current game 状态（广播/VM 重建属 sysfeat 域）
        var staticProps = typeof(CurrentGameContext)
            .GetProperties(BindingFlags.Public | BindingFlags.Static);
        Assert.Empty(staticProps);

        var staticFields = typeof(CurrentGameContext)
            .GetFields(BindingFlags.Public | BindingFlags.Static);
        Assert.Empty(staticFields);
    }
}
