using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Swdm2.Core.Domain;
using Swdm2.Core.Results;
using Swdm2.Downloads.Events;
using Swdm2.Downloads.Providers;
using Swdm2.Downloads.Queue;
using Swdm2.Steam.Cdn;
using Xunit;

namespace Swdm2.Downloads.Tests.Providers;

public sealed class CdnPublicationTests
{
    internal sealed class Session : ISteamSessionManager
    {
        public SteamSession? Current => new("anonymous",true,0,DateTimeOffset.UtcNow);
        public Task<Result<SteamSession,SteamError>> LoginAsync(SteamSessionLogin login,CancellationToken ct=default)
            => Task.FromResult(Result<SteamSession,SteamError>.Ok(Current!));
    }
    internal sealed class Client(string mode, CancellationTokenSource cancellation) : ISteamCdnClient
    {
        public bool ChunksStarted { get; private set; }
        public Task<Result<ManifestHandle,SteamError>> ResolveUgcManifestAsync(AppId app,PublishedFileId item,CancellationToken ct=default)
        {
            var file=new ManifestFile("nested/payload.bin",2,Convert.ToHexString(SHA1.HashData(new byte[]{1,2})),
                new[]{new ManifestChunk("aa",Array.Empty<byte>(),0,0,2,2)});
            var manifest = new ManifestHandle(4000,4000,123,null,new[]{file},2);
            if (mode is "proof" or "mismatch" or "browse" or "missing-size" or "missing-time") manifest = manifest with
            {
                ResolvedWorkshopItemId=135509255,ResolvedConsumerAppId=4000,
                ResolvedContentHandle=mode=="mismatch"?456UL:123UL,ResolvedRemoteSize=mode=="missing-size"?null:2UL,
                ResolvedRemoteUpdatedUtc=mode=="missing-time"?null:new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc)
            };
            return Task.FromResult(Result<ManifestHandle,SteamError>.Ok(manifest));
        }
        public Task<Result<ManifestHandle,SteamError>> ResolvePubFileManifestAsync(AppId app,UgcId id,CancellationToken ct=default)
            => throw new NotSupportedException();
        public async IAsyncEnumerable<Result<ChunkResult,SteamError>> DownloadChunksAsync(ManifestHandle manifest,[EnumeratorCancellation] CancellationToken ct=default)
        {
            ChunksStarted = true;
            await Task.Yield();
            yield return Result<ChunkResult,SteamError>.Ok(new("nested/payload.bin","aa",0,2,mode=="bad"?new byte[]{9,9}:new byte[]{1,2}));
            if(mode=="cancel")cancellation.Cancel();
        }
    }
    [Theory]
    [InlineData("success")]
    [InlineData("bad")]
    [InlineData("proof")]
    [InlineData("mismatch")]
    [InlineData("browse")]
    [InlineData("missing-size")]
    [InlineData("missing-time")]
    [InlineData("cancel")]
    public async Task Provider_Publishes_Observation_Only_After_Complete_Validation(string mode)
    {
        var root=Path.Combine(TempRoot.Root,"cdn-provider-"+Guid.NewGuid().ToString("N"));
        var destination=Path.Combine(root,"installed");Directory.CreateDirectory(destination);
        var old=Path.Combine(destination,"old.txt");File.WriteAllText(old,"retained");
        try
        {
            using var cancellation=new CancellationTokenSource();
            await using var bus=new DownloadEventBus(1);
            var provider=new SteamKitCdnProvider(new Session(),new Client(mode,cancellation),bus);
            var item=new WorkshopItem(new PublishedFileId(135509255),new AppId(4000),"Prop Hunt")
            {ContentHandle=123,FileSize=2,LastUpdatedUtc=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc)};
            if(mode is "browse" or "missing-size" or "missing-time") item=item with
            {ContentHandle=null,FileSize=null,LastUpdatedUtc=null};
            var entry=new DownloadTaskEntry(new DownloadTask(DownloadTaskId.New(),item,new AppId(4000),destination));
            if(mode=="cancel")await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>provider.ExecuteAsync(entry,cancellation.Token));
            else Assert.Equal(mode is "success" or "proof" or "mismatch" or "browse" or "missing-size" or "missing-time",await provider.ExecuteAsync(entry,cancellation.Token));
            if(mode is "success" or "proof" or "mismatch" or "browse" or "missing-size" or "missing-time")
            {
                var baseline=InstalledModBaseline.Read(destination,new AppId(4000),item.Id);
                Assert.NotNull(baseline);Assert.Equal("Prop Hunt",baseline.Title);Assert.Equal(mode is "proof" or "browse",baseline.VerifiedInstalledVersion);
                if(mode=="browse")
                {
                    Assert.Equal(123UL,baseline.ContentHandle);Assert.Equal(2UL,baseline.RemoteSize);
                    Assert.Equal(new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc),baseline.RemoteUpdatedUtc);
                }
                Assert.False(File.Exists(old));Assert.Equal(new byte[]{1,2},File.ReadAllBytes(Path.Combine(destination,"nested","payload.bin")));
            }
            else
            {
                Assert.Equal("retained",File.ReadAllText(old));Assert.False(File.Exists(Path.Combine(destination,InstalledModBaseline.FileName)));
                if(mode=="bad")Assert.Equal(SteamError.CorruptAsset,Assert.IsType<DownloadProviderException>(provider.LastError).Error);
            }
        }
        finally{Directory.Delete(root,true);}
    }
}
