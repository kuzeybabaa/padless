using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Padless.Core;
using Padless.Services;
using Wpf.Ui.Controls;

namespace Padless.Views;

public partial class HomeView : UserControl
{
    private static AppState S => AppState.I;
    private static Session P => S.Play;
    private readonly DispatcherTimer _fast = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer _slow = new() { Interval = TimeSpan.FromSeconds(10) };
    private bool _updating;

    public HomeView()
    {
        InitializeComponent();
        NoticeBar.IsOpen = false;
        _fast.Tick += (_, _) => Preview.Update(S.Engine.LastState);
        _slow.Tick += async (_, _) =>
        {
            if (!S.IsActive && !P.IsBusy) await P.RefreshAsync();
        };
        Loaded += async (_, _) =>
        {
            _fast.Start();
            _slow.Start();
            RefreshAll();
            await P.RefreshAsync();
        };
        Unloaded += (_, _) =>
        {
            _fast.Stop();
            _slow.Stop();
        };
        S.PropertyChanged += (_, _) => RefreshAll();
        P.PropertyChanged += (_, _) => RefreshAll();
        S.ProfilesChanged += RefreshAll;
        S.Notice += msg =>
        {
            NoticeBar.Message = msg;
            NoticeBar.IsOpen = true;
        };
    }

    private Brush R(string key) => (Brush)FindResource(key);

    private Brush StateBrush(StepState s) => s switch
    {
        StepState.Ok => R("PadOn"),
        StepState.Missing => R("PadOff"),
        StepState.Working => new SolidColorBrush(Color.FromRgb(0xFF, 0xB8, 0x4D)),
        _ => R("PadMuted"),
    };

    private void RefreshAll()
    {
        bool on = S.IsActive;
        var set = S.Settings;

        // durum kartı
        StatusText.Text = on ? "AÇIK" : P.IsBusy ? "HAZIRLANIYOR" : "KAPALI";
        StatusDot.Fill = on ? R("PadOn") : P.IsBusy ? new SolidColorBrush(Color.FromRgb(0xFF, 0xB8, 0x4D)) : R("PadOff");
        StatusHint.Text = on
            ? $"Klavye ve mouse şu an PS5'e gidiyor. PC'ye dönmek için {set.ToggleKey}'e bas " +
              $"(acil durumda {InputKeys.Display(set.EmergencyKey)} tuşunu 2 saniye basılı tut)."
            : P.IsBusy
                ? P.Busy
                : "OYNA'ya bas: Padless PS5'e bağlanır, 3 saniye geri sayar ve klavye/mouse'u PS5'e verir. " +
                  $"Oyundayken {set.ToggleKey} ile PC'ye dönersin.";
        PlayButton.Content = on ? "DURDUR" : P.IsBusy ? "..." : "OYNA";
        PlayButton.Icon = new SymbolIcon(on ? SymbolRegular.Stop24 : SymbolRegular.Play24);
        PlayButton.IsEnabled = !P.IsBusy || on;
        CancelButton.Visibility = P.IsBusy ? Visibility.Visible : Visibility.Collapsed;
        ProfileKeyHint.Text = $"({set.ProfileKey} ile değiştir)";

        _updating = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = set.Profiles;
        ProfileBox.SelectedIndex = set.ActiveProfile;
        _updating = false;

        // hazırlık
        var driverOk = S.Output.IsConnected;
        DriverDot.Fill = StateBrush(driverOk ? StepState.Ok : StepState.Missing);
        DriverText.Text = S.Output.Status;
        DriverActions.Visibility = driverOk ? Visibility.Collapsed : Visibility.Visible;

        ChiakiDot.Fill = StateBrush(P.ChiakiState);
        ChiakiText.Text = P.ChiakiState == StepState.Ok
            ? "Kurulu. OYNA'ya basınca otomatik açılır ve PS5'e bağlanır."
            : P.ChiakiState == StepState.Missing ? "Kurulu değil — \"Otomatik kur\"a bas." : P.ChiakiText;
        ChiakiInstall.Visibility = P.ChiakiState == StepState.Ok ? Visibility.Collapsed : Visibility.Visible;
        ChiakiOpen.Visibility = P.ChiakiState == StepState.Ok ? Visibility.Visible : Visibility.Collapsed;

        RegDot.Fill = StateBrush(P.Ps5RegisteredState);
        RegText.Text = P.Ps5RegisteredState == StepState.Missing
            ? "Bir kerelik: chiaki-ng'de PSN ile giriş yap ve PS5'teki \"Cihaz Bağla\" kodunu gir."
            : P.Ps5RegisteredText;
        RegButton.Visibility = P.Ps5RegisteredState == StepState.Missing && P.ChiakiState == StepState.Ok
            ? Visibility.Visible
            : Visibility.Collapsed;

        NetDot.Fill = StateBrush(P.Ps5NetworkState);
        NetText.Text = P.Ps5NetworkText.Length > 0 ? P.Ps5NetworkText : "Kontrol edilmedi";

        CarDot.Fill = StateBrush(set.AutoVehicle ? StepState.Ok : StepState.Unknown);
        bool profilesOk = set.ProfileIndex(set.OnFootProfileName) >= 0 && set.ProfileIndex(set.VehicleProfileName) >= 0;
        CarText.Text = !set.AutoVehicle
            ? "Kapalı. Profili F9 ile elle değiştirirsin."
            : profilesOk
                ? $"{InputKeys.Display(set.VehicleToggleKey)} ile araca binince \"{set.VehicleProfileName}\", inince \"{set.OnFootProfileName}\" profiline geçer (sesli)."
                : "Profil adları bulunamadı — Ayarlar'dan yaya ve araç profillerini seç.";
        _updating = true;
        CarSwitch.IsChecked = set.AutoVehicle;
        _updating = false;

        UpdText.Text = S.UpdateAvailable && S.Latest is { } l ? $"⬆ Yeni sürüm var: {l.Tag}" : Updater.CurrentText;
        UpdText.Foreground = S.UpdateAvailable ? R("PadAccent2") : R("PadMuted");
    }

    private void Play_Click(object sender, RoutedEventArgs e) => S.Toggle();

    private void Cancel_Click(object sender, RoutedEventArgs e) => P.CancelPlay();

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await P.RefreshAsync();

    private void ProfileBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || ProfileBox.SelectedIndex < 0) return;
        S.Settings.ActiveProfile = ProfileBox.SelectedIndex;
        S.NotifyProfilesChanged();
    }

    private void CarSwitch_Click(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        S.Settings.AutoVehicle = CarSwitch.IsChecked == true;
        S.Changed();
        RefreshAll();
    }

    private void InstallDriver_Click(object sender, RoutedEventArgs e) => S.InstallDriver();

    private async void RetryDriver_Click(object sender, RoutedEventArgs e)
    {
        if (!S.RetryDriver())
        {
            NoticeBar.Message = "Sürücü hâlâ bulunamadı. Kurduysan bilgisayarı yeniden başlatıp tekrar dene.";
            NoticeBar.IsOpen = true;
        }
        await P.RefreshAsync(false);
    }

    private async void ChiakiInstall_Click(object sender, RoutedEventArgs e)
    {
        ChiakiInstall.IsEnabled = false;
        ChiakiProgress.Visibility = Visibility.Visible;
        ChiakiText.Text = "İndiriliyor (GitHub, resmi sürüm)...";
        try
        {
            await Chiaki.InstallLatestAsync(new Progress<double>(p =>
            {
                ChiakiProgress.Value = p;
                if (p >= 1) ChiakiText.Text = "Kurulum penceresi açıldı — oradan kurulumu tamamla.";
            }), CancellationToken.None);
        }
        catch (Exception ex)
        {
            NoticeBar.Message = "chiaki-ng indirilemedi: " + ex.Message;
            NoticeBar.IsOpen = true;
        }
        finally
        {
            ChiakiInstall.IsEnabled = true;
            ChiakiProgress.Visibility = Visibility.Collapsed;
            await P.RefreshAsync(false);
        }
    }

    private void ChiakiOpen_Click(object sender, RoutedEventArgs e)
    {
        var exe = Chiaki.FindExe(S.Settings.ChiakiPath);
        if (exe is not null) Chiaki.StartGui(exe);
    }

    private void Upd_Click(object sender, MouseButtonEventArgs e) =>
        (Window.GetWindow(this) as MainWindow)?.Navigate(4);
}
