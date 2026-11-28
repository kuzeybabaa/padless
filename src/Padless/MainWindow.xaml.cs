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
        SideStatus.Text = on ? "AÇIK" : "KAPALI";
        SideProfile.Text = $"Profil: {S.Settings.CurrentProfile.Name}   •   {S.Settings.ToggleKey} ile aç/kapat";
        SideToggle.Content = on ? "Durdur" : "Başlat";
        SideToggle.Icon = new SymbolIcon(on ? SymbolRegular.Stop24 : SymbolRegular.Play24);
        SideToggle.Appearance = on ? ControlAppearance.Danger : ControlAppearance.Primary;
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
            await Task.Delay(400);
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
    }
}
