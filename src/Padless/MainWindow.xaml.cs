using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Padless.Services;
using Padless.Views;
using Wpf.Ui.Controls;

namespace Padless;

public sealed class NavItem : INotifyPropertyChanged
{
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
    private readonly NavItem _updateItem;
    private static AppState S => AppState.I;

    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = Updater.CurrentText;

        _updateItem = new NavItem { Title = "Güncelleme", Icon = SymbolRegular.ArrowSync24, Create = () => new UpdateView() };
        _items =
        [
            new NavItem { Title = "Ana Sayfa", Icon = SymbolRegular.Home24, Create = () => new HomeView() },
            new NavItem { Title = "Tuşlar", Icon = SymbolRegular.Keyboard24, Create = () => new BindingsView() },
            new NavItem { Title = "Mouse", Icon = SymbolRegular.CursorClick24, Create = () => new MouseView() },
            new NavItem { Title = "Ayarlar", Icon = SymbolRegular.Settings24, Create = () => new SettingsView() },
            _updateItem,
            new NavItem { Title = "Nasıl Kullanılır", Icon = SymbolRegular.QuestionCircle24, Create = () => new HelpView() },
        ];
        Nav.ItemsSource = _items;
        Nav.SelectedIndex = 0;

        S.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(AppState.IsActive)) RefreshSide();
            if (e.PropertyName is nameof(AppState.UpdateAvailable) or nameof(AppState.Latest))
                _updateItem.Badge = S.UpdateAvailable;
        };
        S.ProfilesChanged += RefreshSide;
        S.Play.PropertyChanged += (_, _) => RefreshSide();
        RefreshSide();
    }

    public void Navigate(int index) => Nav.SelectedIndex = index;

    private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Nav.SelectedItem is not NavItem item) return;
        S.CancelCapture();
        item.Page ??= item.Create();
        PageHost.Content = item.Page;
        PageScroll.ScrollToTop();
    }

    private void RefreshSide()
    {
        bool on = S.IsActive;
        SideDot.Fill = (Brush)FindResource(on ? "PadOn" : "PadOff");
        SideStatus.Text = on ? "AÇIK" : S.Play.IsBusy ? "HAZIRLANIYOR" : "KAPALI";
        SideProfile.Text = $"Profil: {S.Settings.CurrentProfile.Name}   •   {S.Settings.ToggleKey} ile aç/kapat";
        SideToggle.Content = on || S.Play.IsBusy ? "Durdur" : "Oyna";
        SideToggle.Icon = new SymbolIcon(on || S.Play.IsBusy ? SymbolRegular.Stop24 : SymbolRegular.Play24);
        SideToggle.Appearance = on || S.Play.IsBusy ? ControlAppearance.Danger : ControlAppearance.Primary;
    }

    private void SideToggle_Click(object sender, RoutedEventArgs e) => S.Toggle();

    // ------------------------------------------------------------ geliştirici: ekran görüntüsü
    /// <summary>Her sayfanın PNG'sini kaydeder (arayüzü otomatik kontrol etmek için).</summary>
    public async Task SaveSnapshotsAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        Root.Background = new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x26));
        for (int i = 0; i < _items.Count; i++)
        {
            Nav.SelectedIndex = i;
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            await Task.Delay(i == 0 ? 2500 : 400);
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            Root.UpdateLayout();
            var dpi = VisualTreeHelper.GetDpi(Root);
            int w = (int)(Root.ActualWidth * dpi.DpiScaleX), h = (int)(Root.ActualHeight * dpi.DpiScaleY);
            var bmp = new RenderTargetBitmap(w, h, dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            bmp.Render(Root);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            await using var f = File.Create(Path.Combine(dir, $"{i}_{_items[i].Title}.png"));
            enc.Save(f);
        }

        // ekran şeridi
        var ov = new OverlayWindow { Left = -4000, Top = -4000 };
        ov.ShowMessage("PADLESS AÇIK · 🚗 Araç", "F8 = PC'ye dön   ·   Esc tuşunu 2 sn basılı tut = acil çıkış", OverlayWindow.Green);
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(300);
        if (ov.Content is FrameworkElement fe)
        {
            var b = new RenderTargetBitmap((int)(fe.ActualWidth + 40), (int)(fe.ActualHeight + 40), 96, 96, PixelFormats.Pbgra32);
            b.Render(fe);
            var e2 = new PngBitmapEncoder();
            e2.Frames.Add(BitmapFrame.Create(b));
            await using var f2 = File.Create(Path.Combine(dir, "overlay.png"));
            e2.Save(f2);
        }
        ov.Close();
    }
}
