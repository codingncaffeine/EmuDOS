using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using EmuDOS.Metadata;

namespace EmuDOS;

/// <summary>A cover in the picker, shown once its picture has arrived.</summary>
public sealed record CoverItem(CoverChoice Choice, BitmapSource Picture)
{
    public string Title => Choice.Title;
    public string Source => Choice.Source;
}

/// <summary>Shows the covers every art source has for a title and lets the user pick one.
/// <see cref="Pick"/> returns the chosen image, or null if cancelled.</summary>
public partial class ChooseCoverWindow : Window
{
    private readonly ArtService _art;
    private readonly ObservableCollection<CoverItem> _covers = [];
    private CancellationTokenSource _search = new();
    private bool _downloading;
    private byte[]? _image;

    private ChooseCoverWindow(ArtService art, string title)
    {
        InitializeComponent();
        DarkChrome.Apply(this);
        _art = art;
        Title = $"Choose cover — {title}";
        SearchBox.Text = title;
        Covers.ItemsSource = _covers;
        Loaded += (_, _) => _ = SearchAsync();
        Closed += (_, _) => _search.Cancel();
    }

    public static byte[]? Pick(Window owner, ArtService art, string title)
    {
        var window = new ChooseCoverWindow(art, title) { Owner = owner };
        return window.ShowDialog() == true ? window._image : null;
    }

    private async Task SearchAsync()
    {
        var text = SearchBox.Text.Trim();
        if (string.IsNullOrEmpty(text))
            return;

        _search.Cancel();
        var search = _search = new CancellationTokenSource();
        _covers.Clear();
        StatusText.Text = "Searching…";

        using var slots = new SemaphoreSlim(4);
        var results = await Task.WhenAll(_art.SearchCovers(text, search.Token).Select(async source =>
        {
            try
            {
                var choices = await source;
                await Task.WhenAll(choices.Select(choice => AddAsync(choice, slots, search.Token)));
                return true;
            }
            catch (Exception)
            {
                return false; // this source is unreachable; the others may answer
            }
        }));

        if (search.IsCancellationRequested)
            return;
        var missed = results.Contains(false) ? " Not every source could be reached." : "";
        StatusText.Text = (_covers.Count == 0 ? "No covers found. Try a shorter title." : $"{_covers.Count} covers found.") + missed;
    }

    private async Task AddAsync(CoverChoice choice, SemaphoreSlim slots, CancellationToken ct)
    {
        await slots.WaitAsync(ct);
        try
        {
            var picture = await Task.Run(async () =>
            {
                var bytes = await _art.DownloadCoverAsync(choice.ThumbnailUrl, ct);
                return bytes is null ? null : Decode(bytes);
            }, ct);
            if (picture is not null && !ct.IsCancellationRequested)
                _covers.Add(new CoverItem(choice, picture));
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // one picture that can't be read; the rest still show
        }
        finally
        {
            slots.Release();
        }
    }

    private async Task UseAsync()
    {
        if (_downloading || Covers.SelectedItem is not CoverItem item)
            return;

        _downloading = true;
        UseButton.IsEnabled = false;
        StatusText.Text = "Downloading the cover…";
        byte[]? image = null;
        try
        {
            image = await _art.DownloadCoverAsync(item.Choice.Url, _search.Token);
        }
        catch (Exception)
        {
            // reported below
        }
        _downloading = false;

        if (!IsVisible)
            return; // closed while the cover was on its way

        if (image is not null)
        {
            _image = image;
            DialogResult = true;
            return;
        }
        StatusText.Text = "That cover couldn't be downloaded. Try again or pick another.";
        UseButton.IsEnabled = Covers.SelectedItem is not null;
    }

    private static BitmapSource Decode(byte[] bytes)
    {
        var picture = new BitmapImage();
        picture.BeginInit();
        picture.StreamSource = new MemoryStream(bytes);
        picture.CacheOption = BitmapCacheOption.OnLoad;
        picture.DecodePixelHeight = 380;
        picture.EndInit();
        picture.Freeze(); // decoded off the UI thread
        return picture;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) =>
        UseButton.IsEnabled = !_downloading && Covers.SelectedItem is not null;

    private void OnSearch(object sender, RoutedEventArgs e) => _ = SearchAsync();
    private void OnUse(object sender, RoutedEventArgs e) => _ = UseAsync();
    private void OnCancel(object sender, RoutedEventArgs e) => Close();

    private void OnCoverDoubleClick(object sender, MouseButtonEventArgs e)
    {
        // Only on a cover: a double-click on the scroll bar also arrives here.
        if (ItemsControl.ContainerFromElement(Covers, (DependencyObject)e.OriginalSource) is ListBoxItem)
            _ = UseAsync();
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
            return;
        e.Handled = true;
        _ = SearchAsync();
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            Close();
    }
}
