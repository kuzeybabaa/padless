using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Padless.Core;
using Padless.Services;
using Padless.UI;

namespace Padless.Views;

public partial class MouseView : UserControl
{
    private static AppState S => AppState.I;
    private static MouseSettings M => S.Settings.CurrentProfile.Mouse;
    private bool _loading = true;
    private readonly MouseFilter _filter = new();
    private Point? _last;
    private readonly DispatcherTimer _decay = new() { Interval = TimeSpan.FromMilliseconds(16) };

    private static readonly (string Key, string Name)[] Inputs =
    [
        (InputKeys.LMB, "Sol tık"), (InputKeys.RMB, "Sağ tık"), (InputKeys.MMB, "Tekerlek tık"),
        (InputKeys.WheelUp, "Tekerlek ↑"), (InputKeys.WheelDown, "Tekerlek ↓"),
        (InputKeys.MB4, "Yan tuş (geri)"), (InputKeys.MB5, "Yan tuş (ileri)"),
    ];

    public MouseView()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
        S.ProfilesChanged += () =>
        {
            if (IsLoaded) Load();
        };
        MouseDiag.RegionClicked += k => (Window.GetWindow(this) as MainWindow)?.OpenMapping(k);
        _decay.Tick += (_, _) => UpdateTest();
    }

    private static double Now() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    private void Load()
    {
        _loading = true;
        ProfileBox.ItemsSource = null;
        ProfileBox.ItemsSource = S.Settings.Profiles;
        ProfileBox.SelectedIndex = S.Settings.ActiveProfile;
        var m = M;
        SensX.Value = m.Sensitivity;
        SensY.Value = m.Sensitivity * m.YMultiplier;
        LinkBox.IsChecked = Math.Abs(m.YMultiplier - 1) < 0.001;
        SensY.IsEnabled = LinkBox.IsChecked != true;
        InvertBox.IsChecked = m.InvertY;
        Curve.Value = m.Curve;
        Dz.Value = m.AntiDeadzone;
        Smooth.Value = m.SmoothingMs;
        Smooth.Minimum = 1;
        _loading = false;
        UpdateLabels();

        var info = ActionLabels.Build(S.Settings.CurrentProfile);
        MouseDiag.Assignments = info;
        MouseDiag.Refresh();
        MouseList.ItemsSource = Inputs.Select(i => new
        {
            i.Key, i.Name, Action = info.TryGetValue(i.Key, out var k) ? k.Short : "—",
        }).ToList();
    }

    private void UpdateLabels()
    {
        var m = M;
        SensXVal.Text = $"{m.Sensitivity:0.00}";
        SensYVal.Text = $"{m.Sensitivity * m.YMultiplier:0.00}";
        CurveVal.Text = $"{m.Curve:0.00}";
        DzVal.Text = $"{m.AntiDeadzone:0.00}";
        SmoothVal.Text = $"{m.SmoothingMs:0} ms";
        MarkPreset();
        Chart.Settings = m;
        Chart.Refresh();
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        var m = M;
        if (sender == SensX)
        {
            double y = m.Sensitivity * m.YMultiplier;
            m.Sensitivity = Math.Round(SensX.Value, 2);
            if (LinkBox.IsChecked == true) m.YMultiplier = 1;
            else m.YMultiplier = Math.Clamp(y / m.Sensitivity, 0.2, 3);
            _loading = true;
            SensY.Value = m.Sensitivity * m.YMultiplier;
            _loading = false;
        }
        else if (sender == SensY)
        {
            m.YMultiplier = Math.Clamp(Math.Round(SensY.Value, 2) / m.Sensitivity, 0.2, 3);
        }
        else if (sender == Curve) m.Curve = Math.Round(Curve.Value, 2);
        else if (sender == Dz) m.AntiDeadzone = Math.Round(Dz.Value, 2);
        else if (sender == Smooth) m.SmoothingMs = Math.Round(Smooth.Value);
        S.Changed();
        UpdateLabels();
    }

    private static readonly Dictionary<string, (double Sens, double Curve, double Dz, double Smooth)> Presets = new()
    {
        ["precise"] = (0.42, 0.6, 0.22, 4),
        ["balanced"] = (0.55, 0.75, 0.2, 4),
        ["fast"] = (0.8, 0.9, 0.18, 3),
    };

    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string key } || !Presets.TryGetValue(key, out var p)) return;
        var m = M;
        m.Sensitivity = p.Sens;
        m.Curve = p.Curve;
        m.AntiDeadzone = p.Dz;
        m.SmoothingMs = p.Smooth;
        m.YMultiplier = 1;
        S.Changed();
        Load();
        Toasts.Show("Hazır ayar uygulandı", ((ContentControl)sender).Content?.ToString(), ToastKind.Success, 2000);
    }

    private void MarkPreset()
    {
        var m = M;
        foreach (var (btn, key) in new[] { (PresetPrecise, "precise"), (PresetBalanced, "balanced"), (PresetFast, "fast") })
        {
            var p = Presets[key];
            btn.IsChecked = Math.Abs(m.Sensitivity - p.Sens) < 0.005 && Math.Abs(m.Curve - p.Curve) < 0.005
                            && Math.Abs(m.AntiDeadzone - p.Dz) < 0.005 && Math.Abs(m.YMultiplier - 1) < 0.005;
        }
    }

    private void Link_Click(object sender, RoutedEventArgs e)
    {
        bool linked = LinkBox.IsChecked == true;
        SensY.IsEnabled = !linked;
        if (linked)
        {
            M.YMultiplier = 1;
            _loading = true;
            SensY.Value = M.Sensitivity;
            _loading = false;
            S.Changed();
        }
        UpdateLabels();
    }

    private void Toggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        M.InvertY = InvertBox.IsChecked == true;
        S.Changed();
        UpdateLabels();
    }

    private void ProfileBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ProfileBox.SelectedIndex < 0) return;
        S.Settings.ActiveProfile = ProfileBox.SelectedIndex;
        S.NotifyProfilesChanged();
    }

    private void MouseItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string k) (Window.GetWindow(this) as MainWindow)?.OpenMapping(k);
    }

    // ------------------------------------------------------------------ test alanı
    private void TestPad_MouseMove(object sender, MouseEventArgs e)
    {
        var p = e.GetPosition(TestPad);
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(TestPad);
        if (_last is { } l)
        {
            int dx = (int)Math.Round((p.X - l.X) * dpi.DpiScaleX), dy = (int)Math.Round((p.Y - l.Y) * dpi.DpiScaleY);
            if (dx != 0 || dy != 0) _filter.Add(Now(), dx, dy);
        }
        _last = p;
        if (!_decay.IsEnabled) _decay.Start();
    }

    private void TestPad_MouseLeave(object sender, MouseEventArgs e) => _last = null;

    private void UpdateTest()
    {
        var m = M;
        var (vx, vy) = _filter.Velocity(Now(), Math.Max(0.016, m.SmoothingMs / 1000.0));
        var (x, y) = PadMapper.StickFromVelocity(vx, vy, m);
        Canvas.SetLeft(TestDot, 46 + x * 46);
        Canvas.SetTop(TestDot, 46 + y * 46);
        double speed = Math.Sqrt(vx * vx + vy * vy);
        double mag = Math.Sqrt(x * x + y * y);
        TestText.Text = mag > 0.001 ? $"analog %{mag * 100:0}" : "sağ analog";
        Chart.LiveSpeed = speed > 1 ? speed : -1;
        LiveLabel.Text = speed > 1 ? "CANLI" : "TEST ALANI";
        Chart.Refresh();
        if (_filter.IsEmpty && _last is null) _decay.Stop();
    }
}
