using System.IO;
using System.Windows.Media.Imaging;
using Swdm2.Core.Results;
using Swdm2.Downloads.Providers;
using Swdm2.Steam.Web;

namespace Swdm2.App.News;

public enum NewsImageError { Unavailable, InvalidUrl, TooLarge, Timeout, Cancelled, Storage, Decode }
public interface INewsImageService
{
    Task<Result<BitmapSource, NewsImageError>> LoadAsync(Uri uri, CancellationToken ct = default);
}

/// <summary>Images use the configured proxy/client policy and the isolated DL-4 single-stream path.</summary>
public sealed class NewsImageService(IHttpClientFactory factory, string cacheDirectory, TimeSpan? timeout = null) : INewsImageService
{
    public async Task<Result<BitmapSource, NewsImageError>> LoadAsync(Uri uri, CancellationToken ct = default)
    {
        if (!HttpDirectProvider.IsSafeSmallFileUrl(uri)) return Result<BitmapSource, NewsImageError>.Fail(NewsImageError.InvalidUrl);
        var clientResult = factory.CreateClient();
        if (!clientResult.IsOk) return Result<BitmapSource, NewsImageError>.Fail(NewsImageError.Unavailable);
        using var client = clientResult.Value!;
        var file = await HttpDirectProvider.DownloadSmallAsync(new DirectFileRequest(uri), client, cacheDirectory, timeout, ct).ConfigureAwait(false);
        if (!file.IsOk) return Result<BitmapSource, NewsImageError>.Fail(file.Error switch
        {
            DirectFileError.Cancelled => NewsImageError.Cancelled,
            DirectFileError.Timeout => NewsImageError.Timeout,
            DirectFileError.TooLarge => NewsImageError.TooLarge,
            DirectFileError.InvalidRequest => NewsImageError.Storage,
            DirectFileError.LocalStorage => NewsImageError.Storage,
            _ => NewsImageError.Unavailable
        });
        try
        {
            var image = await Task.Run<BitmapSource>(() =>
            {
                ct.ThrowIfCancellationRequested();
                using var stream = File.OpenRead(file.Value!.Path);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = 640;
                bitmap.DecodePixelHeight = 360;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }, ct).WaitAsync(ct).ConfigureAwait(false);
            return Result<BitmapSource, NewsImageError>.Ok(image);
        }
        catch (OperationCanceledException) { return Result<BitmapSource, NewsImageError>.Fail(NewsImageError.Cancelled); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException
            or System.IO.FileFormatException or InvalidOperationException)
        { return Result<BitmapSource, NewsImageError>.Fail(NewsImageError.Decode); }
    }
}
