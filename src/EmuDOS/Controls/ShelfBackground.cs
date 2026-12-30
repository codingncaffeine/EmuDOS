using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace EmuDOS.Controls;

/// <summary>Draws the bookcase behind the boxes: the bays <see cref="ShelfLayout"/> picked for the
/// current width and as many shelves as fit the height, on the same grid <see cref="ShelfPanel"/> places boxes on.</summary>
public sealed class ShelfBackground : FrameworkElement
{
    private readonly Dictionary<Int32Rect, BitmapSource> _strips = [];
    private BitmapSource? _art;
    private ShelfFinish _finish = ShelfFinish.All[0];

    public ShelfBackground() => RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);

    public ShelfFinish Finish
    {
        get => _finish;
        set
        {
            if (_finish == value)
                return;
            _finish = value;
            _art = null;
            _strips.Clear();
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext context)
    {
        // Edges sit on whole device pixels, so neighboring strips meet without a hairline between them.
        double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double Snap(double v) => Math.Round(v * scale) / scale;

        var layout = ShelfLayout.For(ActualWidth);
        for (int shelf = 0; ShelfLayout.Top(shelf) < ActualHeight; shelf++)
        {
            // The base closes a bookcase that ends exactly here. One with room to spare (few games, tall
            // window) simply runs past the bottom edge.
            bool isBase = shelf > 0 && Math.Abs(ShelfLayout.HeightOf(shelf + 1) - ActualHeight) < 1;
            var (sourceY, height) = ShelfLayout.Source(shelf, isBase);
            double y = Snap(ShelfLayout.Top(shelf)), bottom = Snap(ShelfLayout.Top(shelf) + height);
            foreach (var s in layout.Slices)
            {
                double x = Snap(s.X), right = Snap(s.X + s.Width);
                context.DrawImage(
                    Strip(new Int32Rect((int)s.SourceX, (int)sourceY, (int)s.SourceWidth, (int)height)),
                    new Rect(x, y, right - x, bottom - y));
            }
            if (isBase)
                break;
        }
    }

    private BitmapSource Strip(Int32Rect source)
    {
        if (_strips.TryGetValue(source, out var strip))
            return strip;
        strip = new CroppedBitmap(_art ??= _finish.Load(), source);
        strip.Freeze();
        return _strips[source] = strip;
    }
}
