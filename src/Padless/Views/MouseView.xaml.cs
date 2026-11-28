using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Padless.Core;
using Padless.Services;

namespace Padless.Views;

public partial class MouseView : UserControl
{
    private static AppState S => AppState.I;
    private bool _binding;

    public MouseView()
    {
        InitializeComponent();
        Loaded += (_, _) => Bind();
        S.ProfilesChanged += () =>
        {
            if (IsLoaded) Bind();
        };
        Form.AddHandler(RangeBase.ValueChangedEvent,
            new RoutedPropertyChangedEventHandler<double>((s, e) => OnEdited(s, e)), true);
        Form.AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(OnEdited), true);
        Form.AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(OnEdited), true);
    }

    private void Bind()
    {
        _binding = true;
        Form.DataContext = S.Settings.CurrentProfile.Mouse;
        Subtitle.Text = $"Profil: {S.Settings.CurrentProfile.Name}. Mouse hareketi PS5'e sağ analog olarak gider; " +
                        "ayarlar anında geçerli olur, oyunda deneyerek ince ayar yap.";
        _binding = false;
        DrawChart();
    }

    private void OnEdited(object sender, RoutedEventArgs e)
    {
        if (_binding) return;
        // bağlama kaynağı güncellendikten sonra çalışsın
        Dispatcher.BeginInvoke(() =>
        {
            S.Changed();
            DrawChart();
        }, DispatcherPriority.Background);
    }

    private void DrawChart()
    {
        Chart.Children.Clear();
        double w = Chart.Width, h = Chart.Height;
        var grid = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));
        for (int i = 1; i < 4; i++)
        {
            Chart.Children.Add(new Line { X1 = 0, X2 = w, Y1 = h * i / 4, Y2 = h * i / 4, Stroke = grid });
            Chart.Children.Add(new Line { X1 = w * i / 4, X2 = w * i / 4, Y1 = 0, Y2 = h, Stroke = grid });
        }
        var m = S.Settings.CurrentProfile.Mouse;
        const double maxSpeed = 4000; // sayım/sn
        var line = new Polyline
        {
            Stroke = (Brush)FindResource("PadGradient"),
            StrokeThickness = 3.5,
            StrokeLineJoin = PenLineJoin.Round,
        };
        for (int i = 0; i <= 120; i++)
        {
            double speed = maxSpeed * i / 120.0;
            double v = i == 0 ? 0 : PadMapper.StickFromVelocity(speed, 0, m).X;
            line.Points.Add(new Point(w * i / 120.0, h - v * (h - 4) - 2));
        }
        Chart.Children.Add(line);
    }
}
