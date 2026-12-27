using System.Security.Cryptography;
using Swdm2.Downloads.Providers;
using Swdm2.Steam.Cdn;
using Xunit;

namespace Swdm2.Downloads.Tests.Providers;

public sealed class CdnContentAssemblyTests : IDisposable
{
    private readonly string _root = Path.Combine(TempRoot.Root, "cdn-assembly-" + Guid.NewGuid().ToString("N"));
    private string Destination => Path.Combine(_root, "installed");
    private static ManifestChunk Chunk(string id, ulong offset, uint length) => new(id, Array.Empty<byte>(), 0, offset, length, length);
    private static ManifestFile FileSpec(string name, byte[] bytes, params ManifestChunk[] chunks)
        => new(name, (ulong)bytes.Length, Convert.ToHexString(SHA1.HashData(bytes)), chunks);
    private static ManifestHandle Manifest(params ManifestFile[] files)
        => new(4000, 4000, 123, null, files, files.Aggregate(0UL, (sum, f) => sum + f.TotalSize));
    private static ChunkResult Data(string file, string id, ulong offset, params byte[] bytes)
        => new(file, id, offset, (uint)bytes.Length, bytes);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Multiple_Files_OutOfOrder_Chunks_Are_Verified_And_Published_Atomically(bool trailingSeparator)
    {
        var manifest = Manifest(FileSpec("nested/a.bin", new byte[]{1,2,3,4}, Chunk("a",0,2),Chunk("b",2,2)),
            FileSpec("b.bin",new byte[]{5},Chunk("c",0,1)));
        Directory.CreateDirectory(Destination);
        System.IO.File.WriteAllText(Path.Combine(Destination,"old.txt"),"old");
        var destination = trailingSeparator ? Destination + Path.DirectorySeparatorChar : Destination;
        using var assembly = new CdnContentAssembly(destination, manifest);
        await assembly.WriteAsync(Data("nested/a.bin","b",2,3,4),default);
        await assembly.WriteAsync(Data("b.bin","c",0,5),default);
        await assembly.WriteAsync(Data("nested/a.bin","a",0,1,2),default);
        await assembly.VerifyAsync(default);
        Assert.True(System.IO.File.Exists(Path.Combine(Destination,"old.txt")));
        SteamCmdContentPublisher.Publish(assembly.ItemDirectory,destination);
        Assert.Equal(new byte[]{1,2,3,4},System.IO.File.ReadAllBytes(Path.Combine(Destination,"nested","a.bin")));
        Assert.Equal(new byte[]{5},System.IO.File.ReadAllBytes(Path.Combine(Destination,"b.bin")));
        Assert.False(System.IO.File.Exists(Path.Combine(Destination,"old.txt")));
    }

    [Fact]
    public void Directory_Metadata_Is_Validated_And_Cannot_Hide_A_File_Collision()
    {
        var payload=FileSpec("payload",new byte[]{1},Chunk("a",0,1));
        var directory=new ManifestFile("../outside",0,string.Empty,Array.Empty<ManifestChunk>()) {IsDirectory=true};
        Assert.Throws<InvalidDataException>(()=>new CdnContentAssembly(Destination,Manifest(payload,directory)));
        Assert.Throws<InvalidDataException>(()=>new CdnContentAssembly(Destination,Manifest(payload,directory with {FileName="PAYLOAD"})));
        using var valid=new CdnContentAssembly(Destination,Manifest(payload,directory with {FileName="nested/"}));
        Assert.True(Directory.Exists(Path.Combine(valid.ItemDirectory,"nested")));
    }

    [Theory]
    [InlineData("overlap")]
    [InlineData("bounds")]
    [InlineData("collision")]
    [InlineData("traversal")]
    public void Unsafe_Manifest_Is_Rejected_Before_Installed_Content_Is_Touched(string problem)
    {
        var file=FileSpec("a",new byte[]{1,2},Chunk("a",0,2));
        var files=problem switch {
            "overlap" => new[]{file with {Chunks=new[]{Chunk("a",0,2),Chunk("b",1,1)}}},
            "bounds" => new[]{file with {Chunks=new[]{Chunk("a",0,3)}}},
            "collision" => new[]{file,file with {FileName="A/child"}},
            _ => new[]{file with {FileName="../escape"}}
        };
        Directory.CreateDirectory(Destination);
        var old=Path.Combine(Destination,"old.txt");System.IO.File.WriteAllText(old,"retained");
        Assert.Throws<InvalidDataException>(()=>new CdnContentAssembly(Destination,Manifest(files)));
        Assert.Equal("retained",System.IO.File.ReadAllText(old));
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("sha1")]
    public async Task Incomplete_Or_Corrupt_Download_Preserves_Installed_Version(string problem)
    {
        Directory.CreateDirectory(Destination);
        var old=Path.Combine(Destination,"old.txt");System.IO.File.WriteAllText(old,"retained");
        using(var assembly=new CdnContentAssembly(Destination,Manifest(FileSpec("a",new byte[]{1},Chunk("a",0,1)))))
        {
            if(problem!="missing")await assembly.WriteAsync(Data("a","a",0,problem=="sha1"?(byte)2:(byte)1),default);
            if(problem=="duplicate")await Assert.ThrowsAsync<InvalidDataException>(()=>assembly.WriteAsync(Data("a","a",0,1),default));
            else await Assert.ThrowsAsync<InvalidDataException>(()=>assembly.VerifyAsync(default));
        }
        Assert.Equal("retained",System.IO.File.ReadAllText(old));
    }
    public void Dispose(){if(Directory.Exists(_root))Directory.Delete(_root,true);}
}
