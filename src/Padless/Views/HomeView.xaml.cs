using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Padless.Engine;
using Padless.Services;
using Wpf.Ui.Controls;

namespace Padless.Views;

public partial class HomeView : UserControl
{
    private static AppState S => AppState.I;
    private readonly DispatcherTimer _fast = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly DispatcherTimer _slow = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _updating;

    public HomeView()
    {
        InitializeComponent();
        NoticeBar.IsOpen = false;
        _fast.Tick += (_, _) => Preview.Update(S.Engine.LastState);
        _slow.Tick += (_, _) => RefreshRemotePlay();
        Loaded += (_, _) =>
        {
            _fast.Start();
            _slow.Start();
            RefreshAll();
        };
        Unloaded += (_, _) =>
        {
            _fast.Stop();
            _slow.Stop();
        };
        S.PropertyChanged += (_, _) => RefreshAll();
        S.ProfilesChanged += RefreshAll;
        S.Notice += msg =>
        {
            NoticeBar.Message = msg;
            NoticeBar.IsOpen = true;
        };
    }

    private Brush R(string key) => (Brush)FindResource(key);

    private void RefreshAll()
    {
        bool on = S.IsActive;
        var set = S.Settings;
        StatusText.Text = on ? "AÇIK" : "KAPALI";
        StatusDot.Fill = R(on ? "PadOn" : "PadOff");
        StatusHint.Text = on
            ? $"Klavye ve mouse şu an PS5'e gidiyor. Bırakmak için {set.ToggleKey}'e bas."
            : $"{set.ToggleKey}'e basınca klavye ve mouse PS5'e gider. Önce Remote Play'i (chiaki-ng) aç.";
        BigToggle.Content = on ? "Durdur" : "Başlat";
        BigToggle.Icon = new SymbolIcon(on ? SymbolRegular.Stop24 : SymbolRegular.Play24);
        ProfileKeyHint.Text = $"({set.ProfileKey} ile değiştir)";

        _updating = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = set.Profiles;
        ProfileBox.SelectedIndex = set.ActiveProfile;
        _updating = false;

        var o = S.Output;
        DriverDot.Fill = R(o.IsConnected ? "PadOn" : "PadOff");
        DriverText.Text = o.Status;
        DriverActions.Visibility = o.IsConnected ? Visibility.Collapsed : Visibility.Visible;

        if (S.UpdateAvailable && S.Latest is { } l)
        {
            UpdDot.Fill = R("PadAccent2");
            UpdText.Text = $"Yeni sürüm var: {l.Tag}";
            UpdButton.Content = "Güncelle";
            UpdButton.Appearance = ControlAppearance.Primary;
        }
        else
        {
            UpdDot.Fill = R("PadOn");
            UpdText.Text = $"Güncel ({Updater.CurrentText})";
            UpdButton.Content = "Güncellemeye git";
            UpdButton.Appearance = ControlAppearance.Secondary;
        }
        RefreshRemotePlay();
    }

    private void RefreshRemotePlay()
    {
        var (hwnd, title) = RemotePlayWindow.Find(S.Settings.RemotePlayWindowKeywords);
        bool found = hwnd != 0;
        RpDot.Fill = R(found ? "PadOn" : "PadOff");
        RpText.Text = found ? $"Bulundu: {title}" : "Açık değil — chiaki-ng'yi açıp PS5'e bağlan";
        RpText.ToolTip = RpText.Text;
        ChiakiButton.Visibility = found ? Visibility.Collapsed : Visibility.Visible;
    }

    private void BigToggle_Click(object sender, RoutedEventArgs e) => S.Toggle();

    private void ProfileBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || ProfileBox.SelectedIndex < 0) return;
        S.Settings.ActiveProfile = ProfileBox.SelectedIndex;
        S.NotifyProfilesChanged();
    }

    private void InstallDriver_Click(object sender, RoutedEventArgs e) => S.InstallDriver();

    private void RetryDriver_Click(object sender, RoutedEventArgs e)
    {
        if (!S.RetryDriver())
        {
            NoticeBar.Message = "Sürücü hâlâ bulunamadı. Kurduysan bilgisayarı yeniden başlatıp tekrar dene.";
            NoticeBar.IsOpen = true;
        }
        RefreshAll();
    }

    private void Chiaki_Click(object sender, RoutedEventArgs e) =>
        Updater.OpenUrl("https://github.com/streetpea/chiaki-ng/releases/latest");

    private void Upd_Click(object sender, RoutedEventArgs e) =>
        (Window.GetWindow(this) as MainWindow)?.Navigate(4);
}
