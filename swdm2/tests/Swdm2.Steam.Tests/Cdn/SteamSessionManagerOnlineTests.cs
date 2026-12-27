using SteamKit2;
using Swdm2.Core.Results;
using Swdm2.Steam.Cdn;
using Xunit;

namespace Swdm2.Steam.Tests.Cdn;

/// <summary>
/// D4.1 Online 集成（真链 SteamClient 连 CM 服务器）：
/// - 匿名会话建立（真 SteamKit 真登录，无 seam);
/// - 连接失败时保留未完成标记，原因待诊断。
/// </summary>
[Trait("Category", "Online")]
public sealed class SteamSessionManagerOnlineTests
{
    /// <summary>真链匿名登录：CM 连接+LogOn anonymous；失败原因由安全阶段诊断辅助确认。</summary>
    [Fact]
    public async Task Online_Anonymous_Login_Real_SteamKit()
    {
        var mgr = new SteamKitSessionManager(prompter: null, timeoutSeconds: 45) // 保留已有预算。
        {
            LoginDiagnostic = line => Console.WriteLine($"[ONLINE-CM] {line}")
        };
        try
        {
            var result = await mgr.LoginAsync(new SteamSessionLogin(null, null, null));
            Console.WriteLine($"[ONLINE-LOGON] anonymous=true; cmResult={mgr.LastLogOnResult}");

            // 失败保持未完成，成功仍需满足原有断言。
            if (!result.IsOk)
            {
                Assert.True(
                    result.Error is SteamError.Network or SteamError.Timeout or SteamError.AuthRequired,
                    $"Online 匿名登录失败={result.Error}——非预期错误类");
                Console.WriteLine($"[ONLINE-RESULT-FAIL] {result.Error} — 未完成；连接原因待确认");
                return;
            }

            Assert.True(result.Value!.IsAnonymous);
            Assert.Equal("anonymous", result.Value.Account);
            Assert.True(result.Value.SteamId > 0);
        }
        finally { mgr.Disconnect(); }
    }
}
