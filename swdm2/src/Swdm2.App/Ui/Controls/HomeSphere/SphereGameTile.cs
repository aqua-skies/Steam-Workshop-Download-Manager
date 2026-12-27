using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace Swdm2.App.Ui.Controls.HomeSphere;

/// <summary>
/// 球体主页贴图游戏瓦片（D5.15;t2 v1.4 §2.8.1「部分三角面贴游戏图标」）。
/// 使用完整 UV，Steam 横幅按已知比例预留曲面。
/// </summary>
public sealed record SphereGameTile
{
    /// <summary>游戏 AppId（点击跳该游戏的 mod 选择页）。</summary>
    public int AppId { get; init; }

    /// <summary>游戏名（对话泡泡显示文本）。</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>贴图源，未就绪时显示游戏名。</summary>
    public ImageSource? Icon { get; init; }

    internal bool IsSteamHeader { get; init; }
    internal const double HeaderAspect = 215d / 460;

    internal bool HasUsableImage => Icon switch
    {
        null => false,
        BitmapSource bitmap => !bitmap.IsDownloading && bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0
            // A failed network bitmap can retain WPF's one-pixel download placeholder.
            && (!IsSteamHeader || (bitmap.PixelWidth > 1 && bitmap.PixelHeight > 1)),
        _ => true
    };

    internal double SurfaceAspect(Vector3D normal, Vector3D right)
    {
        if (IsSteamHeader)
        {
            var up = Vector3D.CrossProduct(normal, right);
            return HeaderAspect * Math.Abs(right.X / up.Y);
        }
        return Icon is BitmapSource bitmap && HasUsableImage
            ? (double)bitmap.PixelHeight / bitmap.PixelWidth : HeaderAspect;
    }

    /// <summary>绑定的三角面索引集合（在 SphereGeometry.TriangleIndices 中的三角形序号）。</summary>
    public IReadOnlyList<int> AssignedTriangles { get; init; } = Array.Empty<int>();
}
