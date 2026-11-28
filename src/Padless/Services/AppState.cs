using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using Padless.Core;
using Padless.Engine;

namespace Padless.Services;

/// <summary>Uygulamanın tek ortak durumu: ayarlar, motor, güncelleme bilgisi.</summary>
public sealed class AppState : INotifyPropertyChanged, IDisposable
{
    public static AppState I { get; private set; } = null!;

    public AppSettings Settings { get; }
    public ControllerOutput Output { get; } = new();
    public InputEngine Engine { get; }
    public Session Play { get; }
    public bool HooksEnabled { get; }

    private readonly DispatcherTimer _saveTimer;
    private TaskCompletionSource<string?>? _capture;
    private CancellationTokenSource? _captureTimeout;

    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>Profil listesi ya da etkin profil değişti (arayüz yenilensin).</summary>
    public event Action? ProfilesChanged;
    public event Action<string>? Notice;

    public AppState(bool enableHooks)
    {
        I = this;
        HooksEnabled = enableHooks;
        Settings = SettingsStore.Load();
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SettingsStore.Save(Settings);
        };

        Output.Connect();
        Engine = new InputEngine(Settings, Output);
        Engine.ActiveChanged += on => Ui(() => OnPropertyChanged(nameof(IsActive)));
        Engine.ProfileCycled += _ => Ui(() =>
        {
            SaveSoon();
            ProfilesChanged?.Invoke();
        });
        Engine.KeyCaptured += key => Ui(() => FinishCapture(key));
        Engine.Notice += msg => Ui(() => Notice?.Invoke(msg));
        Play = new Session(this);
        if (enableHooks) Engine.Start();
    }

    public void RaiseNotice(string msg) => Notice?.Invoke(msg);

    private static void Ui(Action a) => Application.Current?.Dispatcher.BeginInvoke(a);

    public bool IsActive => Engine.IsActive;

    /// <summary>Açıksa durdurur; kapalıysa OYNA akışını başlatır.</summary>
    public void Toggle()
    {
        if (Engine.IsActive || Play.IsBusy) Play.Stop();
        else _ = Play.PlayAsync();
    }

    /// <summary>Herhangi bir ayar değiştiğinde çağrılır: motora anında uygular, kısa süre sonra kaydeder.</summary>
    public void Changed()
    {
        Engine.ApplySettings();
        SaveSoon();
    }

    public void SaveSoon()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void NotifyProfilesChanged()
    {
        Changed();
        ProfilesChanged?.Invoke();
    }

    // ------------------------------------------------------------ tuş yakalama
    /// <summary>Kullanıcının bastığı bir sonraki tuşu/mouse tuşunu döndürür (6 sn içinde basılmazsa null).</summary>
    public Task<string?> CaptureKeyAsync()
    {
        CancelCapture();
        _capture = new TaskCompletionSource<string?>();
        _captureTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        _captureTimeout.Token.Register(() => Ui(() => FinishCapture(null)));
        Engine.BeginCapture();
        return _capture.Task;
    }

    public void CancelCapture() => FinishCapture(null);

    private void FinishCapture(string? key)
    {
        Engine.CancelCapture();
        _captureTimeout?.Dispose();
        _captureTimeout = null;
        var tcs = _capture;
        _capture = null;
        tcs?.TrySetResult(key);
    }

    // ------------------------------------------------------------ sürücü
    public static string DriverInstallerPath => Path.Combine(AppContext.BaseDirectory, "redist", "ViGEmBus_Setup.exe");

    public void InstallDriver()
    {
        if (File.Exists(DriverInstallerPath))
        {
            try
            {
                Process.Start(new ProcessStartInfo(DriverInstallerPath) { UseShellExecute = true });
                return;
            }
            catch (Exception e)
            {
                Log.Write("Sürücü kurulumu başlatılamadı: " + e.Message);
            }
        }
        Updater.OpenUrl("https://github.com/nefarius/ViGEmBus/releases/latest");
    }

    public bool RetryDriver()
    {
        bool ok = Output.Connect();
        OnPropertyChanged(nameof(Output));
        return ok;
    }

    // ------------------------------------------------------------ güncelleme
    private ReleaseInfo? _latest;
    public ReleaseInfo? Latest
    {
        get => _latest;
        set
        {
            _latest = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(UpdateAvailable));
        }
    }

    public bool UpdateAvailable => _latest is not null && Updater.IsNewer(_latest);

    public async Task CheckUpdatesAsync()
    {
        try
        {
            Latest = await Updater.GetLatestAsync();
        }
        catch (Exception e)
        {
            Log.Write("Güncelleme denetlenemedi: " + e.Message);
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _saveTimer.Stop();
        SettingsStore.Save(Settings);
        Play.CloseOverlay();
        Play.Shutdown();
        Engine.Dispose();
        Output.Dispose();
    }
}
