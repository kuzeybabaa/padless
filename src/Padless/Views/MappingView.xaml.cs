using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Padless.Core;
using Padless.Services;
using Padless.UI;
using KeyBinding = Padless.Core.KeyBinding;

namespace Padless.Views;

public sealed record ActionItem(PadAction Value, string Name);

/// <summary>Bir tuşa atanmış tek eylemin düzenlenebilir görünümü.</summary>
public sealed class BindingRow(KeyBinding b, Action onChanged) : INotifyPropertyChanged
{
    public static IReadOnlyList<ActionItem> ActionItems { get; } =
        Enum.GetValues<PadAction>().Select(a => new ActionItem(a, PadActionInfo.Name(a))).ToList();

    public static IReadOnlyList<string> Conditions { get; } = ["Her zaman", "Nişan alırken (sağ tık)", "Nişan almıyorken"];

    public KeyBinding B { get; } = b;

    public int Condition
    {
        get => B.HoldKey.Length == 0 ? 0 : B.WhenNotHeld ? 2 : 1;
        set
        {
            B.HoldKey = value == 0 ? "" : InputKeys.RMB;
            B.WhenNotHeld = value == 2;
            Changed();
        }
    }
    private double _lastHz = b.TurboHz > 0 ? b.TurboHz : 10;

    public PadAction Action
    {
        get => B.Action;
        set
        {
            B.Action = value;
            Changed();
        }
    }

    public bool Turbo
    {
        get => B.TurboHz > 0;
        set
        {
            B.TurboHz = value ? _lastHz : 0;
            Notify(nameof(TurboHz));
            Changed();
        }
    }

    public double TurboHz
    {
        get => B.TurboHz > 0 ? B.TurboHz : _lastHz;
        set
        {
            _lastHz = Math.Clamp(value, 1, 30);
            if (B.TurboHz > 0) B.TurboHz = _lastHz;
            Changed();
        }
    }

    private void Changed([CallerMemberName] string? name = null)
    {
        Notify(name);
        onChanged();
    }

    private void Notify(string? name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    public event PropertyChangedEventHandler? PropertyChanged;
}

public partial class MappingView : UserControl
{
    private static AppState S => AppState.I;
    private Profile Current => S.Settings.CurrentProfile;
    private readonly DispatcherTimer _live = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Dictionary<PadAction, ToggleButton> _chips = [];
    private HashSet<string> _prevPressed = [];
    private string? _selected;
    private bool _updating;
    private DateTime _lastSavedToast = DateTime.MinValue;

    private static readonly (string Key, string Name)[] MouseInputs =
    [
        (InputKeys.LMB, "Sol tık"), (InputKeys.RMB, "Sağ tık"), (InputKeys.MMB, "Tekerlek tık"),
        (InputKeys.WheelUp, "Tekerlek ↑"), (InputKeys.WheelDown, "Tekerlek ↓"),
        (InputKeys.MB4, "Yan tuş (geri)"), (InputKeys.MB5, "Yan tuş (ileri)"),
    ];

    public MappingView()
    {
        InitializeComponent();
        BuildChips();
        Keyboard.KeyClicked += Select;
        MouseDiag.RegionClicked += Select;
        _live.Tick += (_, _) => LiveTick();
        Loaded += (_, _) =>
        {
            Refresh();
            _live.Start();
        };
        Unloaded += (_, _) => _live.Stop();
        S.ProfilesChanged += () =>
        {
            if (IsLoaded) Refresh();
        };
    }

    // ------------------------------------------------------------------ çizim
    private void Refresh()
    {
        _updating = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = S.Settings.Profiles;
        ProfileBox.SelectedIndex = S.Settings.ActiveProfile;
        _updating = false;

        var info = ActionLabels.Build(Current);
        Keyboard.Assignments = info;
        MouseDiag.Assignments = info;
        Keyboard.Selected = MouseDiag.Selected = _selected;
        Keyboard.Refresh();
        MouseDiag.Refresh();
        CountText.Text = $"{info.Count} tuş atanmış · {Current.Name}";

        MouseList.ItemsSource = MouseInputs.Select(m => new
        {
            m.Key, m.Name, Action = info.TryGetValue(m.Key, out var k) ? k.Short : "—",
        }).ToList();
        AllList.ItemsSource = Current.Bindings.Where(b => b.Key.Length > 0).GroupBy(b => b.Key).Select(g => new
        {
            g.Key,
            Name = KeyLegend(g.Key),
            Action = string.Join(", ", g.Select(b => PadActionInfo.Name(b.Action) + (b.TurboHz > 0 ? " (turbo)" : "")
                + (b.HoldKey.Length == 0 ? "" : b.WhenNotHeld ? " · nişan yokken" : " · nişanda"))),
        }).OrderBy(x => x.Name).ToList();
        RefreshInspector();
    }

    private void RefreshInspector()
    {
        if (_selected is null)
        {
            EmptyState.Visibility = Visibility.Visible;
            Inspector.Visibility = Visibility.Collapsed;
            return;
        }
        EmptyState.Visibility = Visibility.Collapsed;
        Inspector.Visibility = Visibility.Visible;
        CapText.Text = KeyLegend(_selected);
        bool charKey = _selected.Length <= 3 || _selected.StartsWith("OEM");
        KeyTitle.Text = charKey && !InputKeys.MouseInputs.Contains(_selected) ? $"{KeyLegend(_selected)} tuşu" : KeyLegend(_selected);
        bool onBoard = Keyboard.Contains(_selected) || InputKeys.MouseInputs.Contains(_selected);
        KeySubtitle.Text = InputKeys.MouseInputs.Contains(_selected) ? "Mouse girişi" : onBoard ? "Klavye tuşu" : "Klavye tuşu (çizimde yok)";

        var binds = Current.Bindings.Where(b => b.Key == _selected).ToList();
        Rows.ItemsSource = binds.Select(b => new BindingRow(b, OnEdited)).ToList();
        NoRows.Visibility = binds.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _updating = true;
        foreach (var (a, chip) in _chips) chip.IsChecked = binds.Any(b => b.Action == a);
        _updating = false;
    }

    private static string KeyLegend(string key) => KeyboardView.LegendFor(key);

    private void BuildChips()
    {
        foreach (var (title, actions) in ActionLabels.Groups)
        {
            ChipGroups.Children.Add(new TextBlock
            {
                Text = title, Style = (Style)FindResource("T.Caption"), Margin = new Thickness(0, 4, 0, 6),
            });
            var wrap = new WrapPanel();
            foreach (var a in actions)
            {
                var chip = new ToggleButton
                {
                    Content = ActionLabels.Chip(a),
                    ToolTip = PadActionInfo.Name(a),
                    Style = (Style)FindResource("Chip"),
                    Tag = a,
                };
                chip.Click += Chip_Click;
                _chips[a] = chip;
                wrap.Children.Add(chip);
            }
            ChipGroups.Children.Add(wrap);
        }
    }

    // ------------------------------------------------------------------ etkileşim
    public void Select(string key)
    {
        _selected = key;
        Keyboard.Selected = MouseDiag.Selected = key;
        Keyboard.Refresh();
        MouseDiag.Refresh();
        RefreshInspector();
    }

    /// <summary>Gerçek klavyede basılan tuşlar çizimde canlı yanar; yeni basılan tuş seçilir.</summary>
    private void LiveTick()
    {
        if (S.IsActive) return;
        var now = S.Engine.PhysicalPressed.ToHashSet();
        if (!now.SetEquals(_prevPressed))
        {
            Keyboard.Pressed = now;
            MouseDiag.Pressed = now;
            Keyboard.Refresh();
            MouseDiag.Refresh();
            bool typing = System.Windows.Input.Keyboard.FocusedElement is TextBox;
            if (!typing && !S.Engine.IsCapturing && IsVisible)
            {
                var fresh = now.Except(_prevPressed)
                    .FirstOrDefault(k => k is not (InputKeys.LMB or InputKeys.RMB) && InputKeys.IsValid(k));
                if (fresh is not null && fresh != _selected) Select(fresh);
            }
            _prevPressed = now;
        }
    }

    private void Chip_Click(object sender, RoutedEventArgs e)
    {
        if (_updating || _selected is null || sender is not ToggleButton { Tag: PadAction a } chip) return;
        if (chip.IsChecked == true)
            Current.Bindings.Add(new KeyBinding(_selected, a));
        else
            Current.Bindings.RemoveAll(b => b.Key == _selected && b.Action == a);
        OnEdited();
        RefreshInspector();
    }

    private void RemoveRow_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not BindingRow row) return;
        Current.Bindings.Remove(row.B);
        OnEdited();
        RefreshInspector();
    }

    private void ClearKey_Click(object sender, RoutedEventArgs e)
    {
        if (_selected is null) return;
        int n = Current.Bindings.RemoveAll(b => b.Key == _selected);
        if (n > 0) OnEdited();
        RefreshInspector();
    }

    private void OnEdited()
    {
        S.Changed();
        var info = ActionLabels.Build(Current);
        Keyboard.Assignments = info;
        MouseDiag.Assignments = info;
        Keyboard.Refresh();
        MouseDiag.Refresh();
        CountText.Text = $"{info.Count} tuş atanmış · {Current.Name}";
        Dispatcher.BeginInvoke(() => Refresh(), DispatcherPriority.Background);
        if (DateTime.Now - _lastSavedToast > TimeSpan.FromSeconds(4))
        {
            _lastSavedToast = DateTime.Now;
            Toasts.Show("Kaydedildi", "Değişiklik anında geçerli.", ToastKind.Success, 1800);
        }
    }

    private void MouseItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string k) Select(k);
    }

    private void AllItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string k) Select(k);
    }

    private async void Capture_Click(object sender, RoutedEventArgs e)
    {
        CaptureButton.Content = "Bir tuşa bas…";
        CaptureButton.Style = (Style)FindResource("Btn.Primary");
        var key = await S.CaptureKeyAsync();
        CaptureButton.Content = "Tuş yakala";
        CaptureButton.Style = (Style)FindResource("Btn.Secondary");
        if (key is not null) Select(key);
    }

    private void ProfileBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updating || ProfileBox.SelectedIndex < 0) return;
        S.Settings.ActiveProfile = ProfileBox.SelectedIndex;
        S.NotifyProfilesChanged();
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        var onFoot = new RadioButton { Content = "Yaya (GTA tarzı)", IsChecked = Current.Name != "Araç", Style = (Style)FindResource("Chip"), GroupName = "def" };
        var vehicle = new RadioButton { Content = "Araç (GTA tarzı)", IsChecked = Current.Name == "Araç", Style = (Style)FindResource("Chip"), GroupName = "def" };
        var body = new StackPanel();
        body.Children.Add(new TextBlock
        {
            Text = $"\"{Current.Name}\" profilinin tüm tuşları ve mouse ayarları seçtiğin varsayılana döner.",
            Style = (Style)FindResource("T.Body"), Margin = new Thickness(0, 0, 0, 14),
        });
        var row = new WrapPanel();
        row.Children.Add(onFoot);
        row.Children.Add(vehicle);
        body.Children.Add(row);
        if (!await Modal.ShowAsync("Varsayılana dön", body, "Sıfırla", danger: true)) return;
        var def = vehicle.IsChecked == true ? AppSettings.DefaultVehicle() : AppSettings.DefaultOnFoot();
        Current.Bindings = def.Bindings;
        Current.Mouse = def.Mouse;
        S.NotifyProfilesChanged();
        Toasts.Show("Profil sıfırlandı", Current.Name, ToastKind.Success);
    }
}
