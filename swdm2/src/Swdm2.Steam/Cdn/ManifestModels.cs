using Swdm2.Core.Domain;

namespace Swdm2.Steam.Cdn;

/// <summary>
/// manifest 解析模型（D4.2,spec §3.2 ISteamCdnClient 返回契约）:
/// - ManifestHandle=文件/chunk 列表快照（不可变；下游 D4.3 chunk 下载的输入）;
/// - DirectFileUrl!=null=发布物走 HTTP 直链（file_url 路径，非 depot chunk);
/// - chunk Id/FileHash=SHA-1 十六进制（DepotDownloader dump 同构）;
/// - D4.3 扩展：DepotKey/CdnAuthToken 随柄携带（chunk 下载+校验直接消费，不二次查询）。
/// </summary>
public sealed record ManifestHandle(
    uint AppId,
    uint DepotId,
    ulong ManifestGid,
    string? DirectFileUrl,
    IReadOnlyList<ManifestFile> Files,
    ulong TotalUncompressedSize)
{
    public ulong? ResolvedWorkshopItemId { get; init; }
    public uint? ResolvedConsumerAppId { get; init; }
    public ulong? ResolvedContentHandle { get; init; }
    public ulong? ResolvedRemoteSize { get; init; }
    public DateTime? ResolvedRemoteUpdatedUtc { get; init; }

    /// <summary>是否 HTTP 直链文件（非 chunk 路径；UI/下载层需区分提示）。</summary>
    public bool IsDirectLink => !string.IsNullOrEmpty(DirectFileUrl);

    /// <summary>depot 解密密钥（chunk 下载必需；D4.2 解析时取得随柄携带）。</summary>
    public byte[]? DepotKey { get; init; }

    /// <summary>CDN auth token（随 Server host 绑定）。</summary>
    public string? CdnAuthToken { get; init; }
}

public sealed record ManifestFile(
    string FileName,
    ulong TotalSize,
    string FileHashHex,
    IReadOnlyList<ManifestChunk> Chunks)
{
    public bool IsDirectory { get; init; }
}

/// <summary>
/// chunk 描述（不可变；ChunkId 原始 SHA-1 字节+Checksum=Adler32 校验，
/// D4.3 下载校验输入：长度+Adler 双重断言=比 IDM 更强的 chunk 完整性纪律）。
/// </summary>
public sealed record ManifestChunk(
    string ChunkIdHex,      // SHA-1 hex（展示用）
    byte[] ChunkID,         // SHA-1 原始 20B（SteamKit ChunkData 直消费）
    uint Checksum,          // Adler32 of uncompressed
    ulong Offset,
    uint CompressedLength,
    uint UncompressedLength);

/// <summary>chunk 下载结果（D4.3;Data=已解密+校验过的原始字节）。</summary>
public sealed record ChunkResult(
    string FileName,
    string ChunkIdHex,
    ulong Offset,
    uint UncompressedLength,
    byte[] Data);

/// <summary>
/// -pubfile/-ugc 区别提示文案（D4.2 acceptance：UI 提示文案；UI 消费在 D5)。
/// 依据 DepotDownloader 源码 Verified 的两条路径（ContentDownloader/Steam3Session):
/// -pubfile: 发布物详情查询路径（CM UnifiedMessages;集合递归/file_url 直链/hcontent→manifest);
/// -ugc: 内容 manifest 直达（跳过发布物详情；匿名账号不可 RequestUGCDetails 走内容路径）。
/// </summary>
public static class UgcKindHint
{
    public const string PubFile =
        "发布物 ID（-pubfile)：先查询 Steam 创意工坊发布物详情；集合类型会递归展开子项，" +
        "直接链文件（file_url）按 HTTP 直链下载，发布物内容（hcontent）转 manifest 下载。";

    public const string Ugc =
        "内容 ID（-ugc)：直接指向内容的 manifest，跳过发布物详情查询；" +
        "匿名账号也能解析（RequestUGCDetails 需账号，匿名直走内容路径）。";

    public const string Difference =
        "区别：-pubfile 是创意工坊页面发布物 ID（可含集合/直链）；-ugc 是底层内容 manifest gid" +
        "（steamcmd 工坊下载同一路径）。两者最终都可能落到同一 manifest 下载。";
}

/// <summary>发布物摘要（CM UnifiedMessages 详情→稳定 record;集合可递归）。</summary>
public sealed record PubFileSummary(
    ulong PublishedFileId,
    int FileType,
    string? FileName,
    string? FileUrl,
    ulong HContentFile,
    bool IsCollection,
    IReadOnlyList<ulong> ChildIds)
{
    public uint? ConsumerAppId { get; init; }
    public ulong? RemoteSize { get; init; }
    public DateTime? RemoteUpdatedUtc { get; init; }
}
