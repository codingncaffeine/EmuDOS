using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using EmuDOS.Metadata;
using EmuDOS.Services;
using EmuDOS.ViewModels;

namespace EmuDOS;

/// <summary>Lists the games <see cref="LibraryCheckup"/> found something about, each with a button that deals with it.</summary>
public partial class LibraryCheckupWindow : Window
{
    private readonly MainViewModel _library;
    private readonly Action<GameTile> _start;
    private CheckupList? _list;

    public LibraryCheckupWindow(MainViewModel library, AppServices services, Action<GameTile> start)
    {
        InitializeComponent();
        DarkChrome.Apply(this);
        _library = library;
        _start = start;
        Loaded += async (_, _) =>
        {
            StatusText.Text = "Looking through your games…";
            try
            {
                _list = await Task.Run(() => CheckupList.Read(services.Library.GetGames(), services.Store));
                SectionList.ItemsSource = _list.Sections;
                ShowCount();
            }
            catch (Exception ex)
            {
                services.SystemLog.Error($"Library checkup failed: {ex}");
                StatusText.Text = "The library couldn't be checked. The log has the details.";
            }
        };
    }

    private void ShowCount()
    {
        int count = _list!.Sections.Sum(s => s.Rows.Count);
        StatusText.Text = count switch
        {
            0 => "Everything looks good.",
            1 => "One entry to look at.",
            _ => $"{count} entries to look at.",
        };
    }

    private void OnAction(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: CheckupRow row } button || _list is null)
            return;
        if (_library.TileFor(row.Finding.GameId) is not { } tile)
        {
            _list.Done(row); // removed on the shelf in the meantime
            ShowCount();
            return;
        }

        button.IsEnabled = false;
        switch (row.Finding.Kind)
        {
            case CheckupKind.WrongTitle:
                if (!_library.Rename(tile, row.Finding.Suggestion!))
                {
                    button.IsEnabled = true;
                    return;
                }
                break;
            case CheckupKind.NotInstalled:
                _start(tile);
                break;
            default:
                if (!ConfirmDialog.Show(this, "Remove game",
                        $"Remove “{tile.Title}” (imported as “{row.Finding.FolderName}”)?\n\n"
                        + "This deletes its files, saves, and save states. It can't be undone.", "Remove"))
                {
                    button.IsEnabled = true;
                    return;
                }
                _library.DeleteGames([tile]);
                break;
        }
        _list.Done(row);
        ShowCount();
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
            Close();
    }
}
