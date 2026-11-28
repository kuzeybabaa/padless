using System.Windows;
using System.Windows.Threading;
using Padless.Services;

namespace Padless;

public partial class App : Application
{
    private Mutex? _single;
    private AppState? _state;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        int snapIdx = Array.IndexOf(args, "--snapshot");
        string? snapshotDir = snapIdx >= 0 && snapIdx + 1 < args.Length ? args[snapIdx + 1] : null;

        if (snapshotDir is null)
        {
            _single = new Mutex(true, @"Local\Padless.SingleInstance", out bool first);
            if (!first)
            {
                MessageBox.Show("Padless zaten açık. Görev çubuğundaki pencereye bakın.", "Padless",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                Shutdown();
                return;
            }
        }

        Wpf.Ui.Appearance.ApplicationAccentColorManager.Apply(
            System.Windows.Media.Color.FromRgb(0x7B, 0x6B, 0xFF), Wpf.Ui.Appearance.ApplicationTheme.Dark);

        DispatcherUnhandledException += OnUiException;
        AppDomain.CurrentDomain.UnhandledException += (_, ev) =>
            Log.Write("Beklenmeyen hata: " + ev.ExceptionObject);

        _state = new AppState(enableHooks: snapshotDir is null);
        var win = new MainWindow();
        if (args.Contains("--minimized")) win.WindowState = WindowState.Minimized;
        MainWindow = win;
        win.Show();

        if (snapshotDir is not null)
        {
            _ = win.SaveSnapshotsAsync(snapshotDir).ContinueWith(_ => Dispatcher.Invoke(Shutdown));
            return;
        }

        if (_state.Settings.CheckUpdatesOnStart) _ = _state.CheckUpdatesAsync();
    }

    private void OnUiException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Write("Arayüz hatası: " + e.Exception);
        MessageBox.Show("Bir hata oluştu ama Padless çalışmaya devam ediyor.\n\n" + e.Exception.Message,
            "Padless", MessageBoxButton.OK, MessageBoxImage.Warning);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _state?.Dispose();
        _single?.Dispose();
        base.OnExit(e);
    }
}
