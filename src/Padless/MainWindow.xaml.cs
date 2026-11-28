using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Padless.Services;
using Padless.UI;
using Padless.Views;
using Wpf.Ui.Controls;

namespace Padless;

public sealed class NavItem : INotifyPropertyChanged
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public required SymbolRegular Icon { get; init; }
    public required Func<UserControl> Create { get; init; }
    public UserControl? Page { get; set; }

    private bool _badge;
    public bool Badge
    {
        get => _badge;
        set
        {
            _badge = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(BadgeVisibility)));
        }
    }

    public Visibility BadgeVisibility => _badge ? Visibility.Visible : Visibility.Collapsed;
    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class MainWindow : FluentWindow
{
    private readonly List<NavItem> _items;
    private static AppState S => AppState.I;
    private bool _updateToastShown;

    public MainWindow()
    {
        InitializeComponent();
        Toasts.Attach(ToastHost);
        Modal.Attach(ModalHost, ModalSlot);

        _items =
        [
            new NavItem { Key = "home", Title = "Genel Bakış", Icon = SymbolRegular.Home24, Create = () => new HomeView() },
            new NavItem { Key = "mapping", Title = "Tuş Atama", Icon = SymbolRegular.Keyboard24, Create = () => new MappingView() },
            new NavItem { Key = "mouse", Title = "Mouse", Icon = SymbolRegular.CursorClick24, Create = () => new MouseView() },
            new NavItem { Key = "profiles", Title = "Profiller", Icon = SymbolRegular.Games24, Create = () => new ProfilesView() },
            new NavItem { Key = "settings", Title = "Ayarlar", Icon = SymbolRegular.Settings24, Create = () => new SettingsView() },
            new NavItem { Key = "update", Title = "Güncellemeler", Icon = SymbolRegular.ArrowSync24, Create = () => new UpdateView() },
            new NavItem { Key = "help", Title = "Rehber", Icon = SymbolRegular.BookOpen24, Create = () => new HelpView() },
        ];
        Nav.ItemsSource = _items;
        Nav.SelectedIndex = 0;

        S.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.IsActive)) RefreshSide();
            if (e.PropertyName is nameof(AppState.UpdateAvailable) or nameof(AppState.Latest)) OnUpdateInfo();
        };
        S.ProfilesChanged += RefreshSide;
        S.Play.PropertyChanged += (_, _) => RefreshSide();
        S.Notice += msg => Toasts.Show("Dikkat", msg, ToastKind.Warning, 6500);
        S.Engine.ProfileCycled += _ => Dispatcher.BeginInvoke(() =>
            Toasts.Show($"Profil: {S.Settings.CurrentProfile.Name}", S.Settings.CurrentProfile.Game, ToastKind.Info, 2500));
        RefreshSide();
    }

    public void Navigate(string key)
    {
        int i = _items.FindIndex(x => x.Key == key);
        if (i >= 0) Nav.SelectedIndex = i;
    }

    /// <summary>Tuş Atama sayfasını belirli bir tuş seçili olarak açar.</summary>
    public void OpenMapping(string? key = null)
    {
        Navigate("mapping");
        if (key is not null && _items.First(x => x.Key == "mapping").Page is MappingView mv) mv.Select(key);
    }

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedItem is not NavItem item) return;
        S.CancelCapture();
        item.Page ??= item.Create();
        PageHost.Content = item.Page;
        PageScroll.ScrollToTop();
        Ui.EnterFromBelow(item.Page);
    }

    private void OnUpdateInfo()
    {
        var upd = _items.First(x => x.Key == "update");
        upd.Badge = S.UpdateAvailable;
        if (S.UpdateAvailable && !_updateToastShown && S.Latest is { } l)
        {
            _updateToastShown = true;
            Toasts.Show($"Yeni sürüm hazır: {l.Tag}", "Güncellemeler sayfasından tek tıkla kurabilirsin.", ToastKind.Info, 7000);
        }
    }

    private void RefreshSide()
    {
        bool on = S.IsActive, busy = S.Play.IsBusy;
        var set = S.Settings;
        SideDot.State = on ? DotState.Ok : busy ? DotState.Busy : DotState.Idle;
        SideStatus.Text = on ? "Oyunda" : busy ? "Bağlanıyor" : "Hazır";
        SideKey.Text = on ? $"{set.ToggleKey} · PC'ye dön" : "";
        var p = set.CurrentProfile;
        SideProfile.Text = p.Name;
        SideGame.Text = p.Game;
        SideCover.Preset = p.Cover;
        SideToggle.Content = on || busy ? "Durdur" : "Oyna";
        Ui.SetIcon(SideToggle, on || busy ? SymbolRegular.Stop24 : SymbolRegular.Play24);
        SideToggle.Style = (Style)FindResource(on || busy ? "Btn.Danger" : "Btn.Primary");
    }

    private void SideToggle_Click(object sender, RoutedEventArgs e) => S.Toggle();

    // ------------------------------------------------------------ geliştirici: ekran görüntüleri
    /// <summary>Her sayfanın PNG'sini kaydeder (arayüzü otomatik kontrol etmek için).</summary>
    public async Task SaveSnapshotsAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        for (int i = 0; i < _items.Count; i++)
        {
            Nav.SelectedIndex = i;
            await Settle(i == 0 ? 2600 : 700);
            Save(Root, Path.Combine(dir, $"{i}_{_items[i].Key}.png"));
            // uzun sayfaların alt kısmı
            if (PageScroll.ScrollableHeight > 40)
            {
                PageScroll.ScrollToVerticalOffset(PageScroll.ScrollableHeight);
                await Settle(300);
                Save(Root, Path.Combine(dir, $"{i}_{_items[i].Key}_alt.png"));
            }
        }

        // tuş atama: bir tuş seçili
        OpenMapping("W");
        await Settle(500);
        Save(Root, Path.Combine(dir, "mapping_selected.png"));

        // bildirim ve onay penceresi
        Navigate("home");
        Toasts.Show("Profil: Araç", "GTA 6", ToastKind.Info, 60000);
        Toasts.Show("Kaydedildi", "Tuş ataması güncellendi.", ToastKind.Success, 60000);
        _ = Modal.ConfirmAsync("Profili sil?", "\"Yaya\" profili kalıcı olarak silinecek. Bu işlem geri alınamaz.", "Sil", danger: true);
        await Settle(900);
        Save(Root, Path.Combine(dir, "dialog_toast.png"));

        // ekran şeridi
        var ov = new OverlayWindow { Left = -4000, Top = -4000 };
        ov.ShowMessage("Padless açık · Araç", "F8 PC'ye döner  ·  Esc tuşunu 2 sn basılı tut: acil çıkış", OverlayWindow.Green);
        await Settle(400);
        if (ov.Content is FrameworkElement fe) Save(fe, Path.Combine(dir, "overlay.png"), 40);
        ov.Close();
    }

    private async Task Settle(int ms)
    {
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(ms);
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static void Save(FrameworkElement el, string path, double extra = 0)
    {
        el.UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(el);
        int w = (int)((el.ActualWidth + extra) * dpi.DpiScaleX), h = (int)((el.ActualHeight + extra) * dpi.DpiScaleY);
        var bmp = new RenderTargetBitmap(w, h, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        bmp.Render(el);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var f = File.Create(path);
        enc.Save(f);
    }
}
