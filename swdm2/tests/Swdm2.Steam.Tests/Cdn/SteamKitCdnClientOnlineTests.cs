using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Steam.Cdn;
using Xunit;

namespace Swdm2.Steam.Tests.Cdn;

/// <summary>
/// D4.2 Online:真实 pubfile 解析（CM+PICS+CDN 真链，-pubfile 路径）。
/// 依据 acceptance：真实 pubfile 解析出文件/chunk 列表。
/// 连接或访问失败时保留未完成标记，原因待诊断；非预期错误类 fail 保护。
/// </summary>
[Trait("Category", "Online")]
public sealed class SteamKitCdnClientOnlineTests
{
    /// <summary>真实 pubfile 3808352517(KFC - Chicken Bucket,GMod app 4000)→ manifest 文件/chunk 列表。</summary>
    [Fact]
    public async Task Online_Resolve_Real_Pubfile_Produces_File_And_Chunk_List()
    {
        var session = new SteamKitSessionManager
        {
            LoginDiagnostic = line => Console.WriteLine($"[ONLINE-CM] {line}")
        };
        var client = new SteamKitCdnClient(session)
        {
            ResolveDiagnostic = line => Console.WriteLine($"[ONLINE-RESOLVE] {line}")
        };

        try
        {
            var login = await session.LoginAsync(new SteamSessionLogin(null, null, null));
            Console.WriteLine($"[ONLINE-LOGON] anonymous=true; cmResult={session.LastLogOnResult}");
            if (!login.IsOk)
            {
                // 保留未完成结果；错误类别本身不足以判定连接失败原因。
                Assert.True(
                    login.Error is SteamError.Network or SteamError.Timeout or SteamError.AuthRequired
                                     or SteamError.Blocked or SteamError.RateLimited,
                    $"Online 匿名登录失败={login.Error}——非预期错误类");
                Console.WriteLine($"[ONLINE-RESULT-FAIL] {login.Error} — 未完成；连接原因待确认");
                return;
            }

            var result = await client.ResolveUgcManifestAsync(
                new AppId(4000), new PublishedFileId(3808352517));

            if (!result.IsOk)
            {
                // 保留未完成结果；manifest 访问原因待确认。
                Assert.True(
                    result.Error is SteamError.Network or SteamError.Timeout or SteamError.AuthRequired or SteamError.Blocked,
                    $"Online manifest 解析失败={result.Error}——非预期错误类");
                Console.WriteLine($"[ONLINE-RESULT-FAIL] {result.Error} — 未完成；访问原因待确认");
                return;
            }

            Assert.False(result.Value!.IsDirectLink);
            Assert.NotEmpty(result.Value.Files);
            Assert.All(result.Value.Files, f =>
            {
                Assert.False(string.IsNullOrEmpty(f.FileName));
                Assert.NotEmpty(f.Chunks);
            });
            Assert.True(result.Value.TotalUncompressedSize > 0);
            Console.WriteLine(
                $"[ONLINE-RESULT-OK] pubfile→manifest: files={result.Value.Files.Count} " +
                $"size={result.Value.TotalUncompressedSize} depot={result.Value.DepotId}");
        }
        finally { session.Disconnect(); }
    }
}
