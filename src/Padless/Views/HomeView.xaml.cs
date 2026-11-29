using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Padless.Core;
using Padless.Engine;
using Padless.Services;
using Padless.UI;
using Wpf.Ui.Controls;

namespace Padless.Views;

public partial class HomeView : UserControl
{
    private static AppState S => AppState.I;
    private static Session P => S.Play;
    private readonly DispatcherTimer _fast = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer _metrics = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private readonly DispatcherTimer _scan = new() { Interval = TimeSpan.FromSeconds(10) };
    private bool _updating;
    private long _lastMoves;
    private DateTime _lastMoveSample = DateTime.Now;
    private double _mouseHz;
    private DateTime _mouseHzAt = DateTime.MinValue;

    public HomeView()
    {
        InitializeComponent();
        _fast.Tick += (_, _) => Preview.Update(S.Engine.LastState);
        _metrics.Tick += async (_, _) =>
        {
            UpdateMetrics();
            await P.PingAsync();
        };
        _scan.Tick += async (_, _) =>
        {
            if (!S.IsActive && !P.IsBusy) await P.RefreshAsync();
        };
        Loaded += async (_, _) =>
        {
            _fast.Start();
            _metrics.Start();
            _scan.Start();
            RefreshAll();
            await P.RefreshAsync();
            await P.PingAsync();
        };
        Unloaded += (_, _) =>
        {
            _fast.Stop();
            _metrics.Stop();
            _scan.Stop();
        };
        S.PropertyChanged += (_, _) => RefreshAll();
        P.PropertyChanged += (_, _) => RefreshAll();
        S.ProfilesChanged += RefreshAll;
    }

    private void RefreshAll()
    {
        bool on = S.IsActive, busy = P.IsBusy;
        var set = S.Settings;
        var prof = set.CurrentProfile;

        // ---- oturum
        bool ready = P.DriverState == StepState.Ok && P.ChiakiState == StepState.Ok && P.Ps5RegisteredState == StepState.Ok;
        HeroDot.State = on ? DotState.Ok : busy ? DotState.Busy : ready ? DotState.Idle : DotState.Warn;
        HeroOverline.Text = on ? "OTURUM AÇIK" : busy ? "HAZIRLANIYOR" : "OTURUM";
        HeroTitle.Text = on ? "Oyundasın" : busy ? "Bağlanıyor…" : ready ? "Oyuna hazır" : "Kurulum gerekli";
        HeroText.Text = on
            ? set.WatchOnPc
                ? $"Klavye ve mouse PS5'e gidiyor. Alt+Tab ile PC'ye geç; oyuna dönünce otomatik devam eder."
                : $"Klavye ve mouse PS5'e gidiyor. {set.ToggleKey} ile PC'ye dönersin; acil durumda {InputKeys.Display(set.EmergencyKey)} tuşunu 2 saniye basılı tut."
            : busy
                ? "chiaki-ng açılıyor ve PS5'e bağlanılıyor. Geri sayım bitince klavye ve mouse PS5'e geçer."
                : ready
                    ? set.WatchOnPc
                        ? $"Oyna'ya bas: Padless PS5'e bağlanır, oyunu bu ekranda açar ve {set.CountdownSeconds} saniye sonra kontrolü devreder. Alt+Tab ile PC'ye geçebilirsin."
                        : $"Oyna'ya bas: Padless PS5'e bağlanır, {set.CountdownSeconds} saniye geri sayar ve kontrolü devreder. Monitörünü bu sırada PS5 girişine al."
                    : "Aşağıdaki kartlarda eksik olan adımı tamamla; her biri tek tıkla çözülür.";
        PlayButton.Content = on || busy ? "Durdur" : "Oyna";
        Ui.SetIcon(PlayButton, on || busy ? SymbolRegular.Stop24 : SymbolRegular.Play24);
        PlayButton.Style = (Style)FindResource(on || busy ? "Btn.HeroStop" : "Btn.Hero");
        CancelButton.Visibility = Visibility.Collapsed;
        BusyRow.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        BusyText.Text = P.Busy;

        _updating = true;
        ViewHdmi.IsChecked = set.HideChiaki;
        ViewPc.IsChecked = !set.HideChiaki;
        _updating = false;

        HeroCover.Preset = prof.Cover;
        HeroGame.Text = prof.Game.ToUpperInvariant();
        HeroProfile.Text = prof.Name;
        _updating = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = set.Profiles;
        ProfileBox.SelectedIndex = set.ActiveProfile;
        _updating = false;
        ProfileHint.Text = $"{set.ProfileKey} ile değiştir" + (set.AutoVehicle ? $" · {InputKeys.Display(set.VehicleToggleKey)} ile araca binince otomatik" : "");

        // ---- PS5
        (Ps5Dot.State, Ps5Value.Text) = P.Ps5NetworkState switch
        {
            StepState.Ok => (DotState.Ok, "Açık"),
            StepState.Working => (DotState.Busy, "Aranıyor"),
            StepState.Missing when P.Ps5Host is not null && !P.Ps5Awake && P.Ps5NetworkText.StartsWith("Uyku") => (DotState.Warn, "Uykuda"),
            StepState.Missing => (DotState.Error, "Bulunamadı"),
            _ => (DotState.Idle, "—"),
        };
        Ps5Detail.Text = P.Ps5Host is { } h ? $"{P.Ps5Nickname ?? "PS5"} · {h}" : "Aynı ağda ve açık olmalı";
        Ps5Detail.ToolTip = P.Ps5NetworkText;
        Ps5Action.Visibility = P.Ps5NetworkState == StepState.Ok ? Visibility.Collapsed : Visibility.Visible;

        // ---- Remote Play
        bool rpOpen = RemotePlayWindow.Find(set.RemotePlayWindowKeywords).Hwnd != 0;
        if (P.ChiakiState == StepState.Missing)
        {
            RpDot.State = DotState.Error;
            RpValue.Text = "Kurulu değil";
            RpDetail.Text = "chiaki-ng gerekli";
        }
        else if (P.Ps5RegisteredState == StepState.Missing)
        {
            RpDot.State = DotState.Warn;
            RpValue.Text = "Kayıt yok";
            RpDetail.Text = "PS5'i chiaki-ng'de bir kez kaydet";
        }
        else
        {
            RpDot.State = rpOpen ? DotState.Ok : P.ChiakiState == StepState.Ok ? DotState.Idle : DotState.Idle;
            RpValue.Text = rpOpen ? "Bağlı" : "Hazır";
            RpDetail.Text = rpOpen ? "PS5'e bağlı · arka planda" : $"Oyna'ya basınca otomatik bağlanır";
        }
        ChiakiInstall.Visibility = P.ChiakiState == StepState.Missing ? Visibility.Visible : Visibility.Collapsed;
        ChiakiOpen.Visibility = P.ChiakiState == StepState.Ok && (!rpOpen || P.Ps5RegisteredState == StepState.Missing) ? Visibility.Visible : Visibility.Collapsed;
        ChiakiReveal.Visibility = rpOpen && !on ? Visibility.Visible : Visibility.Collapsed;
        ChiakiOpen.Content = P.Ps5RegisteredState == StepState.Missing ? "PS5'i kaydet" : "chiaki-ng'yi aç";

        // ---- sürücü
        DrvValue.Text = S.Output.IsConnected ? "Bağlı" : "Yok";
        DrvDetail.Text = S.Output.IsConnected ? "ViGEmBus · sanal DS4" : S.Output.Status;
        DriverActions.Visibility = S.Output.IsConnected ? Visibility.Collapsed : Visibility.Visible;
        TickValue.Text = $"{set.TickHz} Hz";

        // ---- otomasyon
        _updating = true;
        CarSwitch.IsChecked = set.AutoVehicle;
        _updating = false;
        CarText.Text = set.AutoVehicle
            ? $"{InputKeys.Display(set.VehicleToggleKey)} ile binince \"{set.VehicleProfileName}\", inince \"{set.OnFootProfileName}\""
            : "Kapalı — profil F9 ile elle değişir";
        SafetyText.Text = $"Acil çıkış: {InputKeys.Display(set.EmergencyKey)} tuşunu 2 sn basılı tut";

        LiveText.Text = on ? "CANLI" : "BEKLEMEDE";
        LivePill.Background = (System.Windows.Media.Brush)FindResource(on ? "B.SuccessSoft" : "B.Elevated");
        LiveText.Foreground = (System.Windows.Media.Brush)FindResource(on ? "B.Success" : "B.Text2");

        UpdateMetrics();
    }

    private void UpdateMetrics()
    {
        var e = S.Engine;
        // gecikme
        var lat = e.MedianLatencyMs;
        LatValue.Text = lat is { } l ? $"{l:0.00} ms" : "—";
        LatDetail.Text = lat is null ? "oyun sırasında ölçülür" : "tuş → kontrolcü (medyan)";
        PingValue.Text = P.PingMs is { } pm ? $"{pm} ms" : "—";
        PingDetail.Text = P.PingMs is null ? "PS5 yanıt vermiyor" : "PS5'e ping";

        // cihazlar
        var (kbs, mice) = Native.CountInputDevices();
        long now = Environment.TickCount64;
        bool kbRecent = now - e.LastKeyboardTick < 3000 && e.LastKeyboardTick > 0;
        KbDot.State = kbs > 0 ? (kbRecent ? DotState.Ok : DotState.Idle) : DotState.Error;
        KbValue.Text = kbs > 0 ? "Algılandı" : "Yok";
        KbDetail.Text = kbs > 0 ? $"{kbs} giriş aygıtı · {(kbRecent ? "şu an kullanılıyor" : "hazır")}" : "Klavye bulunamadı";

        // mouse yenileme hızı: hareket olay sayısından
        var t = DateTime.Now;
        long moves = e.MouseMoveCount;
        double dt = (t - _lastMoveSample).TotalSeconds;
        if (dt > 0.2)
        {
            double rate = (moves - _lastMoves) / dt;
            if (rate > 60 && rate > _mouseHz * 0.6) { _mouseHz = Math.Max(_mouseHz, rate); _mouseHzAt = t; }
            _lastMoves = moves;
            _lastMoveSample = t;
        }
        bool msRecent = now - e.LastMouseTick < 3000 && e.LastMouseTick > 0;
        MsDot.State = mice > 0 ? (msRecent ? DotState.Ok : DotState.Idle) : DotState.Error;
        MsValue.Text = mice == 0 ? "Yok" : _mouseHz > 0 ? $"~{Nearest(_mouseHz)} Hz" : "Algılandı";
        MsDetail.Text = mice == 0 ? "Mouse bulunamadı"
            : _mouseHz > 0 ? $"{mice} aygıt · ölçülen yenileme hızı" : $"{mice} aygıt · Hz için mouse'u hızlıca oynat";
    }

    /// <summary>Ölçülen hızı yaygın yenileme hızlarına yuvarlar (125/250/500/1000/2000/4000/8000).</summary>
    private static int Nearest(double hz)
    {
        int[] rates = [125, 250, 500, 1000, 2000, 4000, 8000];
        return rates.OrderBy(r => Math.Abs(Math.Log(r / hz))).First();
    }

    private void Play_Click(object sender, RoutedEventArgs e) => S.Toggle();

    private void View_Click(object sender, RoutedEventArgs e)
    {
        if (_updating) return;
        S.Settings.HideChiaki = ViewHdmi.IsChecked == true;
        S.NotifyProfilesChanged();
        // bağlıyken değiştirilirse pencereyi hemen gizle/göster
        var (h, _) = RemotePlayWindow.Find(S.Settings.RemotePlayWindowKeywords);
        if (h != 0)
        {
            if (S.Settings.HideChiaki) RemotePlayWindow.MoveOffscreen(h);
            else if (RemotePlayWindow.IsOffscreen(h)) RemotePlayWindow.Reveal(h);
        }
        Toasts.Show(S.Settings.HideChiaki ? "Görüntü: monitörde (HDMI)" : "Görüntü: PC'de (chiaki-ng)",
            S.Settings.HideChiaki ? "chiaki-ng arka planda gizli çalışır." : "Alt+Tab ile PC'ye geç, oyuna dönünce otomatik devam.", ToastKind.Success, 2600);
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => P.CancelPlay();
    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        await P.RefreshAsync();
        await P.PingAsync();
    }

    private void EditKeys_Click(object sender, RoutedEventArgs e) => (Window.GetWindow(this) as MainWindow)?.OpenMapping();
    private void Mouse_Click(object sender, RoutedEventArgs e) => (Window.GetWindow(this) as MainWindow)?.Navigate("mouse");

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
        Toasts.Show(S.Settings.AutoVehicle ? "Araç algılama açık" : "Araç algılama kapalı", null, ToastKind.Success, 2200);
    }

    private void InstallDriver_Click(object sender, RoutedEventArgs e) => S.InstallDriver();

    private async void RetryDriver_Click(object sender, RoutedEventArgs e)
    {
        if (!S.RetryDriver())
            Toasts.Show("Sürücü hâlâ bulunamadı", "Kurduysan bilgisayarı yeniden başlatıp tekrar dene.", ToastKind.Warning);
        else
            Toasts.Show("Sanal kontrolcü bağlandı", null, ToastKind.Success);
        await P.RefreshAsync(false);
    }

    private async void ChiakiInstall_Click(object sender, RoutedEventArgs e)
    {
        ChiakiInstall.IsEnabled = false;
        ChiakiProgress.Visibility = Visibility.Visible;
        RpDetail.Text = "İndiriliyor (GitHub, resmî sürüm)…";
        try
        {
            await Chiaki.InstallLatestAsync(new Progress<double>(p =>
            {
                ChiakiProgress.Value = p;
                if (p >= 1) RpDetail.Text = "Kurulum penceresini tamamla";
            }), CancellationToken.None);
            Toasts.Show("chiaki-ng kurulumu bitti", "Şimdi PS5'ini bir kez kaydet.", ToastKind.Success);
        }
        catch (Exception ex)
        {
            Toasts.Show("chiaki-ng indirilemedi", ex.Message, ToastKind.Error);
        }
        finally
        {
            ChiakiInstall.IsEnabled = true;
            ChiakiProgress.Visibility = Visibility.Collapsed;
            await P.RefreshAsync(false);
        }
    }

    private void ChiakiReveal_Click(object sender, RoutedEventArgs e) => P.RevealChiaki();

    private void ChiakiOpen_Click(object sender, RoutedEventArgs e)
    {
        var exe = Chiaki.FindExe(S.Settings.ChiakiPath);
        if (exe is null) return;
        Chiaki.StartGui(exe);
        if (P.Ps5RegisteredState == StepState.Missing)
            Toasts.Show("chiaki-ng açıldı", "PSN ile giriş yap ve PS5'teki \"Cihaz Bağla\" kodunu gir. Bitince burada Yenile'ye bas.", ToastKind.Info, 9000);
    }
}
