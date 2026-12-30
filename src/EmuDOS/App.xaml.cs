using System.Windows;
using EmuDOS.Services;
using EmuDOS.ViewModels;

namespace EmuDOS;

/// <summary>Interaction logic for App.xaml.</summary>
public partial class App : Application
{
    public AppServices Services { get; private set; } = null!;

    private async Task RefreshCatalogAsync()
    {
        try
        {
            await Services.CatalogReady;
            var result = await Services.CatalogUpdater.UpdateAsync();
            if (result.Installed)
                Services.SystemLog.Info($"Catalog: updated to revision {result.Revision} ({result.Entries} games).");
            else if (result.Error is not null)
                Services.SystemLog.Info($"Catalog: update check failed: {result.Error}");
            else
                Services.SystemLog.Info($"Catalog: up to date (revision {result.Revision}, {result.Entries} games).");
        }
        catch (Exception ex)
        {
            Services.SystemLog.Error($"Catalog: update failed: {ex.Message}");
        }
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        // Import trial boot (no window): EmuDOS --trial-boot <core.dll> <content> <program>.
        if (e.Args is ["--trial-boot", var trialCore, var trialContent, var trialProgram, ..])
        {
            Environment.Exit(TrialBootHost.Run(trialCore, trialContent, trialProgram));
            return;
        }

        base.OnStartup(e);
        CrashLog.Install(this); // record unhandled exceptions (incl. failures during startup below)
        UpdateService.CleanupOldFiles(); // sweep .old/.new left by a previous self-update
        Services = new AppServices();
        Core.Audio.Mt32Synth.RegisterNativeResolver(Services.Paths.CoresDir);
        var viewModel = new MainViewModel(Services);
        var window = new MainWindow { DataContext = viewModel };
        window.RestoreSize();
        window.ApplyShelfFinish();
        window.Show();
        UiFreezeWatchdog.Instance.Start(Dispatcher); // log UI stalls to ui_freezes.log

        // Dev/smoke hooks (env-gated): import then auto-play a game on startup.
        var autoImport = Environment.GetEnvironmentVariable("EMUDOS_AUTOIMPORT");
        if (Environment.GetEnvironmentVariable("EMUDOS_DEV") == "1" || !string.IsNullOrWhiteSpace(autoImport))
        {
            window.Topmost = true;
            window.Activate();
            window.Topmost = false;
        }
        if (!string.IsNullOrWhiteSpace(autoImport))
            await viewModel.ImportPathsAsync(
                autoImport.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (Environment.GetEnvironmentVariable("EMUDOS_AUTOPLAY") == "1")
            await window.PlayFirstAsync();

        // Check GitHub for a newer release and surface it in the bottom bar (best-effort, non-blocking).
        _ = viewModel.CheckForUpdatesAsync();

        // Like the update check, this contacts GitHub only when that is enabled.
        if (Services.Settings.CheckForUpdates)
            _ = Task.Run(RefreshCatalogAsync);

        // Earlier versions could give a sequel the cover of another game in its series.
        await viewModel.RepairSharedCoversAsync();

        // Backfill covers for anything already on the shelf without one.
        await viewModel.FetchMissingArtAsync();

        // Backfill descriptive metadata in the background (it's just text) so cards are pre-populated
        // and the user never waits on a fetch when opening one.
        _ = viewModel.FetchMissingMetadataAsync();
    }
}
