using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Swdm2.App.News;
using Swdm2.App.Ui.Controls;
using Swdm2.Core.Results;
using Xunit;

namespace Swdm2.UiTests.Tests.News;

public sealed class NewsImageTests
{
    private static BitmapSource Image(byte value)
    {
        var source = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Gray8, null, new[] { value }, 1);
        source.Freeze(); return source;
    }
    private sealed class ImageService(Func<Uri, CancellationToken, Task<Result<BitmapSource, NewsImageError>>> load) : INewsImageService
    {
        public Task<Result<BitmapSource, NewsImageError>> LoadAsync(Uri uri, CancellationToken ct = default) => load(uri, ct);
    }
    private sealed class Handler(byte[] bytes) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++; Assert.Null(request.Headers.Range);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }
    }
    private sealed class Factory(Handler handler) : Swdm2.Steam.Web.IHttpClientFactory
    {
        public Result<HttpClient, SteamError> CreateClient() => Result<HttpClient, SteamError>.Ok(new HttpClient(handler, disposeHandler: false));
    }
    [WpfFact]
    public async Task Service_Decodes_A_Real_Download_And_Closes_The_Local_File()
    {
        using var png = new MemoryStream();
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(Image(88))); encoder.Save(png);
        var root = Path.Combine(Path.GetTempPath(), "news-image-" + Guid.NewGuid().ToString("N"));
        var handler = new Handler(png.ToArray());
        try
        {
            var result = await new NewsImageService(new Factory(handler), root).LoadAsync(new Uri("https://images.example.test/a.png"));
            Assert.True(result.IsOk); Assert.True(result.Value!.IsFrozen); Assert.True(result.Value.PixelWidth > 0);
            Assert.Equal(1, handler.Calls);
            var file = Assert.Single(Directory.GetFiles(root));
            using var exclusive = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
    [WpfFact]
    public async Task Bad_Image_Or_Broken_Cache_Returns_An_Error_Instead_Of_A_Remote_Bitmap()
    {
        var root = Path.Combine(Path.GetTempPath(), "news-image-bad-" + Guid.NewGuid().ToString("N"));
        try
        {
            var service = new NewsImageService(new Factory(new Handler(new byte[] { 1, 2, 3 })), root);
            var result = await service.LoadAsync(new Uri("https://images.example.test/bad"));
            Assert.Equal(NewsImageError.Decode, result.Error);
            var blockedRoot = Path.Combine(root, "file-instead-of-directory");
            await File.WriteAllTextAsync(blockedRoot, "occupied");
            var broken = await new NewsImageService(new Factory(new Handler(new byte[] { 1 })), blockedRoot)
                .LoadAsync(new Uri("https://images.example.test/a"));
            Assert.Equal(NewsImageError.Storage, broken.Error);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
    [WpfFact]
    public async Task Uri_Change_Clears_Old_Cover_Cancels_Wait_And_Rejects_Late_Noncooperative_Image()
    {
        var oldImage = Image(1); var latestImage = Image(2);
        var pending = new TaskCompletionSource<Result<BitmapSource, NewsImageError>>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken oldToken = default;
        var service = new ImageService((uri, token) =>
        {
            if (uri.AbsolutePath == "/pending") { oldToken = token; return pending.Task; }
            return Task.FromResult(Result<BitmapSource, NewsImageError>.Ok(uri.AbsolutePath == "/old" ? oldImage : latestImage));
        });
        var image = new LazyNewsImage(service) { ImageUri = new Uri("https://images.example.test/old") };
        await image.LoadImageAsync(); Assert.Same(oldImage, image.Source);
        image.ImageUri = new Uri("https://images.example.test/pending");
        Assert.Null(image.Source);
        var oldRun = image.LoadImageAsync();
        image.ImageUri = new Uri("https://images.example.test/latest");
        Assert.Null(image.Source); Assert.True(oldToken.IsCancellationRequested);
        await oldRun.WaitAsync(TimeSpan.FromSeconds(2));
        await image.LoadImageAsync(); Assert.Same(latestImage, image.Source);
        pending.SetResult(Result<BitmapSource, NewsImageError>.Ok(oldImage)); await Task.Yield();
        Assert.Same(latestImage, image.Source);
        image.ImageUri = null; Assert.Null(image.Source);
    }
    [WpfFact]
    public async Task Failed_Current_Image_Leaves_The_Existing_Visual_Placeholder_Uncovered()
    {
        var image = new LazyNewsImage(new ImageService((_, _) =>
            Task.FromResult(Result<BitmapSource, NewsImageError>.Fail(NewsImageError.Unavailable))))
        { Source = Image(5) };
        image.ImageUri = new Uri("https://images.example.test/fail");
        Assert.Null(image.Source);
        await image.LoadImageAsync(); Assert.Null(image.Source);
    }
}
