using System.Windows;
using System.Windows.Controls;
using Swdm2.App.Boot;
using Swdm2.App.News;

namespace Swdm2.App.Ui.Controls;

/// <summary>Start remote cover loading only when the image enters its scroll viewport.</summary>
public sealed class LazyNewsImage : Image
{
    public static readonly DependencyProperty ImageUriProperty = DependencyProperty.Register(
        nameof(ImageUri), typeof(Uri), typeof(LazyNewsImage), new PropertyMetadata(null, (d, _) => ((LazyNewsImage)d).ChangeImage()));
    public Uri? ImageUri { get => (Uri?)GetValue(ImageUriProperty); set => SetValue(ImageUriProperty, value); }
    private ScrollViewer? _scroller;
    private readonly INewsImageService? _images;
    private CancellationTokenSource? _request;
    private long _generation;
    private Uri? _attemptedUri;
    public LazyNewsImage() : this(null) { }
    public LazyNewsImage(INewsImageService? images)
    {
        _images = images;
        Loaded += (_, _) =>
        {
            DependencyObject? parent = this;
            while (parent is not null && parent is not ScrollViewer)
                parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
            _scroller = parent as ScrollViewer;
            if (_scroller is not null) _scroller.ScrollChanged += Scrolled;
            TryLoad();
        };
        Unloaded += (_, _) =>
        {
            if (_scroller is not null) _scroller.ScrollChanged -= Scrolled;
            _scroller = null;
            CancelRequest();
            _attemptedUri = null;
        };
        SizeChanged += (_, _) => TryLoad();
        ImageFailed += (_, _) => { CancelRequest(); Source = null; };
    }
    private void CancelRequest()
    {
        ++_generation;
        var request = _request;
        _request = null;
        request?.Cancel();
    }
    private void ChangeImage()
    {
        CancelRequest();
        Source = null;
        _attemptedUri = null;
        TryLoad();
    }
    private void Scrolled(object sender, ScrollChangedEventArgs e) => TryLoad();
    private async void TryLoad()
    {
        if (!IsLoaded || Source is not null || _request is not null || ImageUri is null || Equals(_attemptedUri, ImageUri)) return;
        if (_scroller is not null)
        {
            Rect bounds;
            try { bounds = TransformToAncestor(_scroller).TransformBounds(new Rect(RenderSize)); }
            catch (InvalidOperationException) { return; }
            if (!bounds.IntersectsWith(new Rect(0, 0, _scroller.ActualWidth, _scroller.ActualHeight))) return;
        }
        await LoadImageAsync();
    }

    internal async Task LoadImageAsync()
    {
        if (_request is not null || ImageUri is not { } uri || Equals(_attemptedUri, uri)) return;
        using var request = new CancellationTokenSource();
        _request = request;
        _attemptedUri = uri;
        var generation = ++_generation;
        try
        {
            var service = _images ?? AppHost.NewsImages;
            var result = await service.LoadAsync(uri, request.Token).WaitAsync(request.Token);
            if (generation != _generation || request.IsCancellationRequested || !Equals(ImageUri, uri)) return;
            Source = result.IsOk ? result.Value : null;
        }
        catch (Exception)
        {
            if (generation == _generation) Source = null;
        }
        finally
        {
            if (ReferenceEquals(_request, request)) _request = null;
        }
    }
}
