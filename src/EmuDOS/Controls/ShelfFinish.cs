using System.Windows.Media.Imaging;

namespace EmuDOS.Controls;

/// <summary>A wood finish for the bookcase. Every finish has its own artwork, all drawn to the
/// positions in <see cref="ShelfLayout"/>.</summary>
public sealed record ShelfFinish(string Name, string FileName)
{
    public static IReadOnlyList<ShelfFinish> All { get; } =
    [
        new("Walnut", "shelf-walnut.jpg"),
        new("Light oak", "shelf-light-oak.jpg"),
        new("Mahogany", "shelf-mahogany.jpg"),
        new("Espresso", "shelf-espresso.jpg"),
    ];

    /// <summary>The finish with this name, or the default when there is none.</summary>
    public static ShelfFinish Named(string? name) =>
        All.FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    public override string ToString() => Name;

    public BitmapSource Load()
    {
        var art = new BitmapImage();
        art.BeginInit();
        art.UriSource = new Uri($"pack://application:,,,/Assets/{FileName}");
        art.CacheOption = BitmapCacheOption.OnLoad;
        art.EndInit();
        art.Freeze();
        return art;
    }
}
