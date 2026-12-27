using System.Net;
using System.Security.Cryptography;
using System.Text;
using Swdm2.Core.Results;

namespace Swdm2.Downloads.Providers;

public sealed record DirectFileRequest(Uri Source);
public sealed record DirectFileReceipt(string Path, long Bytes);
public enum DirectFileError { InvalidRequest, TooLarge, Empty, Network, Timeout, Cancelled, LocalStorage, Blocked, NotFound, RateLimited }

public sealed partial class HttpDirectProvider
{
    public const int SmallFileLimit = 1024 * 1024 - 1;

    public static bool IsSafeSmallFileUrl(Uri? uri) => uri is { IsAbsoluteUri: true, Scheme: "http" or "https" }
        && string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Fragment)
        && uri.HostNameType == UriHostNameType.Dns && !uri.IsLoopback
        && !uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
        && !uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
        && !uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase);

    /// <summary>DL-4: one bounded GET, independent of mod routing, queue, bus and segment planner.</summary>
    public static async Task<Result<DirectFileReceipt, DirectFileError>> DownloadSmallAsync(
        DirectFileRequest request, HttpClient client, string cacheDirectory,
        TimeSpan? timeout = null, CancellationToken ct = default)
    {
        if (request is null || client is null || !IsSafeSmallFileUrl(request.Source)
            || string.IsNullOrWhiteSpace(cacheDirectory) || !Path.IsPathFullyQualified(cacheDirectory))
            return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.InvalidRequest);
        var totalTimeout = timeout ?? TimeSpan.FromSeconds(20);
        if (totalTimeout <= TimeSpan.Zero || totalTimeout.TotalMilliseconds > uint.MaxValue - 1)
            return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.InvalidRequest);
        using var deadline = new CancellationTokenSource(totalTimeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        var token = linked.Token;
        string? part = null;
        try
        {
            token.ThrowIfCancellationRequested();
            var root = Path.GetFullPath(cacheDirectory);
            RejectDirectoryLinks(root);
            Directory.CreateDirectory(root);
            RejectDirectoryLinks(root);
            // URL path/query never becomes a file name. Unique parts avoid concurrent writer collisions.
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.Source.AbsoluteUri)));
            var target = Path.Combine(root, key + ".img");
            part = Path.Combine(root, key + "." + Guid.NewGuid().ToString("N") + ".part");
            using var message = new HttpRequestMessage(HttpMethod.Get, request.Source);
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, token)
                .WaitAsync(token).ConfigureAwait(false);
            if (response.RequestMessage?.RequestUri is { } final && !IsSafeSmallFileUrl(final))
                return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.Blocked);
            if (!response.IsSuccessStatusCode)
                return Result<DirectFileReceipt, DirectFileError>.Fail(response.StatusCode switch
                {
                    HttpStatusCode.NotFound => DirectFileError.NotFound,
                    HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized => DirectFileError.Blocked,
                    HttpStatusCode.TooManyRequests => DirectFileError.RateLimited,
                    _ => DirectFileError.Network
                });
            if (response.Content.Headers.ContentLength is > SmallFileLimit)
                return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.TooLarge);
            long bytes = 0;
            await using (var input = await response.Content.ReadAsStreamAsync(token).WaitAsync(token).ConfigureAwait(false))
            await using (var output = new FileStream(part, FileMode.CreateNew, FileAccess.Write, FileShare.None, 16384, true))
            {
                var buffer = new byte[16384];
                while (true)
                {
                    int read;
                    try { read = await input.ReadAsync(buffer.AsMemory(), token).AsTask().WaitAsync(token).ConfigureAwait(false); }
                    catch (IOException ex) { throw new HttpRequestException("Image response body failed.", ex); }
                    if (read == 0) break;
                    bytes += read;
                    if (bytes > SmallFileLimit)
                        return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.TooLarge);
                    await output.WriteAsync(buffer.AsMemory(0, read), token).AsTask().WaitAsync(token).ConfigureAwait(false);
                }
                await output.FlushAsync(token).WaitAsync(token).ConfigureAwait(false);
            }
            if (bytes == 0) return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.Empty);
            if (response.Content.Headers.ContentLength is { } expected && expected != bytes)
                return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.Network);
            token.ThrowIfCancellationRequested();
            RejectDirectoryLinks(root);
            if (File.Exists(target) && (File.GetAttributes(target) & FileAttributes.ReparsePoint) != 0)
                return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.LocalStorage);
            File.Move(part, target, overwrite: true);
            return Result<DirectFileReceipt, DirectFileError>.Ok(new DirectFileReceipt(target, bytes));
        }
        catch (OperationCanceledException)
        { return Result<DirectFileReceipt, DirectFileError>.Fail(ct.IsCancellationRequested ? DirectFileError.Cancelled : DirectFileError.Timeout); }
        catch (HttpRequestException) { return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.Network); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { return Result<DirectFileReceipt, DirectFileError>.Fail(DirectFileError.LocalStorage); }
        finally
        {
            if (part is not null)
            {
                try { File.Delete(part); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private static void RejectDirectoryLinks(string path)
    {
        for (DirectoryInfo? directory = new(path); directory is not null; directory = directory.Parent)
            if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Image cache must not contain directory links.");
    }
}
