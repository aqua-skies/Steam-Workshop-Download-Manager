using System.Security.Cryptography;

namespace Swdm2.Downloads.Segments;

/// <summary>
/// DL-1 final checksum（分段拼接后整文件校验，PCL2 §1.3 范本落地）:
/// - size 校验：文件长度 == 探测 TotalBytes（=响应头 ContentLength 预检口径）
/// - 段字节范围核算：Done 段并集恰覆盖 [0,total)（无重叠/无缝隙）= 拼接完整性代数核算
/// - 全零内容合法；仅可信哈希能够判定内容损坏，不能把字节模式当作校验。
/// - 显式哈希源：ExpectedSha256 非空时整文件 SHA256 比对（无来源=跳过，不做假校验）
/// 失败=上层 purge 产物+续存后整段重试 ≤3 次（PCL2 "合并失败重试≤3→删文件重下"）。
/// </summary>
public sealed record IntegrityCheck(bool Ok, string? Failure)
{
    public static readonly IntegrityCheck Passed = new(true, null);
    public static IntegrityCheck Failed(string reason) => new(false, reason);
}

public static class DownloadIntegrity
{
    /// <summary>校验长度、范围覆盖与可选可信哈希。全零内容也是合法数据。</summary>
    public static async Task<IntegrityCheck> VerifyAsync(
        string destinationPath, long totalBytes, IReadOnlyList<Segment> segments,
        string? expectedSha256, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(destinationPath);
        ArgumentNullException.ThrowIfNull(segments);

        // 1) size 校验（ContentLength 预检口径）
        var actual = new FileInfo(destinationPath).Length;
        if (actual != totalBytes)
            return IntegrityCheck.Failed($"size mismatch: {actual}/{totalBytes}");

        // 2) 段字节范围核算：Done 段排序后并集恰覆盖 [0,total)
        var ordered = segments.Where(s => s.Done).OrderBy(s => s.Start).ToList();
        var cursor = 0L;
        foreach (var s in ordered)
        {
            if (s.Start > cursor)
                return IntegrityCheck.Failed($"coverage gap @{cursor}..{s.Start}");
            if (s.Start < cursor)
                return IntegrityCheck.Failed($"overlap @{s.Start} (cursor={cursor})");
            cursor = s.End;
        }
        if (cursor != totalBytes)
            return IntegrityCheck.Failed($"coverage ends @{cursor} != total {totalBytes}");

        // Content patterns are not evidence of corruption: valid files can contain zero-filled ranges.
        await using var fs = new FileStream(destinationPath, FileMode.Open, FileAccess.Read,
            FileShare.Read, bufferSize: 64 * 1024, useAsync: true);

        // 4) 显式哈希源 SHA256（无来源=不做；ETag 非内容哈希不顶替）
        if (!string.IsNullOrEmpty(expectedSha256))
        {
            fs.Position = 0;
            using var sha = SHA256.Create();
            var hash = await sha.ComputeHashAsync(fs, ct).ConfigureAwait(false);
            var hex = Convert.ToHexString(hash);
            if (!string.Equals(hex, expectedSha256, StringComparison.OrdinalIgnoreCase))
                return IntegrityCheck.Failed($"sha256 mismatch: got={hex}");
        }

        return IntegrityCheck.Passed;
    }

}
