using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Padless.Core;
using Wpf.Ui.Controls;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;

namespace Padless.UI;

public enum DotState { Idle, Ok, Warn, Error, Busy }

/// <summary>Bağlantı durumunu gösteren nokta; canlı/çalışıyor durumunda yumuşakça nabız atar.</summary>
public sealed class StatusDot : Grid
{
    private readonly Ellipse _core = new() { Width = 8, Height = 8 };
    private readonly Ellipse _ring = new() { Width = 8, Height = 8, RenderTransformOrigin = new Point(0.5, 0.5) };
    private readonly ScaleTransform _scale = new();
    private DotState _state = (DotState)(-1);

    public StatusDot()
    {
        Width = 18;
        Height = 18;
        _ring.RenderTransform = _scale;
        Children.Add(_ring);
        Children.Add(_core);
        State = DotState.Idle;
    }

    public DotState State
    {
        get => _state;
        set
        {
            if (_state == value) return;
            _state = value;
            var c = value switch
            {
                DotState.Ok => Ui.C("#3DD68C"),
                DotState.Warn => Ui.C("#F2B544"),
                DotState.Error => Ui.C("#F26D6D"),
                DotState.Busy => Ui.C("#9B8FFF"),
                _ => Ui.C("#5A5A68"),
            };
            _core.Fill = new SolidColorBrush(c);
            _ring.Fill = new SolidColorBrush(c);
            bool pulse = value is DotState.Ok or DotState.Busy;
            if (pulse)
            {
                var dur = new Duration(TimeSpan.FromSeconds(value == DotState.Busy ? 1.0 : 2.2));
                var grow = new DoubleAnimation(1, 2.3, dur) { RepeatBehavior = RepeatBehavior.Forever, EasingFunction = Ui.EaseOut };
                _scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                _scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
                _ring.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, 0, dur) { RepeatBehavior = RepeatBehavior.Forever });
            }
            else
            {
                _scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                _scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                _ring.BeginAnimation(OpacityProperty, null);
                _ring.Opacity = 0;
            }
        }
    }
}

/// <summary>İnce, dönen yükleniyor halkası.</summary>
public sealed class Spinner : Grid
{
    public Spinner()
    {
        Width = Height = 16;
        var arc = new Path
        {
            Stroke = new SolidColorBrush(Ui.C("#9B8FFF")),
            StrokeThickness = 2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = Geometry.Parse("M 8,1 A 7,7 0 1 1 1,8"),
            RenderTransformOrigin = new Point(0.5, 0.5),
        };
        var rot = new RotateTransform();
        arc.RenderTransform = rot;
        Children.Add(new Ellipse { Stroke = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)), StrokeThickness = 2 });
        Children.Add(arc);
        IsVisibleChanged += (_, _) =>
            rot.BeginAnimation(RotateTransform.AngleProperty, IsVisible
                ? new DoubleAnimation(0, 360, TimeSpan.FromSeconds(0.9)) { RepeatBehavior = RepeatBehavior.Forever }
                : null);
    }
}

public enum ToastKind { Info, Success, Warning, Error }

/// <summary>Sağ altta beliren bildirimler.</summary>
public static class Toasts
{
    private static Panel? _host;

    public static void Attach(Panel host) => _host = host;

    public static void Show(string title, string? message = null, ToastKind kind = ToastKind.Info, int ms = 4200)
    {
        if (_host is null) return;
        var (accent, icon) = kind switch
        {
            ToastKind.Success => ("#3DD68C", SymbolRegular.CheckmarkCircle24),
            ToastKind.Warning => ("#F2B544", SymbolRegular.Warning24),
            ToastKind.Error => ("#F26D6D", SymbolRegular.ErrorCircle24),
            _ => ("#9B8FFF", SymbolRegular.Info24),
        };
        var text = new StackPanel { Margin = new Thickness(12, 0, 8, 0) };
        text.Children.Add(new TextBlock
        {
            Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13, Foreground = Ui.B("#F4F4F6"),
            TextWrapping = TextWrapping.Wrap,
        });
        if (!string.IsNullOrEmpty(message))
            text.Children.Add(new TextBlock
            {
                Text = message, FontSize = 12.5, Foreground = Ui.B("#A1A1B0"), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 0), LineHeight = 18,
            });
        var close = new Button
        {
            Style = (Style)Application.Current.FindResource("Btn.Icon"), Width = 26, Height = 26,
            VerticalAlignment = VerticalAlignment.Top,
        };
        Ui.SetIcon(close, SymbolRegular.Dismiss24);
        var row = new DockPanel();
        var ico = new SymbolIcon { Symbol = icon, FontSize = 20, Foreground = Ui.B(accent), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) };
        DockPanel.SetDock(ico, Dock.Left);
        DockPanel.SetDock(close, Dock.Right);
        row.Children.Add(ico);
        row.Children.Add(close);
        row.Children.Add(text);
        var card = new Border
        {
            Width = 360,
            Margin = new Thickness(0, 10, 0, 0),
            Padding = new Thickness(14, 12, 8, 12),
            CornerRadius = new CornerRadius(12),
            Background = Ui.B("#1D1D26"),
            BorderBrush = Ui.B("#2F2F3B"),
            BorderThickness = new Thickness(1),
            Effect = (Effect)Application.Current.FindResource("E.Float"),
            Child = row,
            RenderTransform = new TranslateTransform(40, 0),
            Opacity = 0,
        };
        _host.Children.Add(card);
        while (_host.Children.Count > 4) _host.Children.RemoveAt(0);
        card.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, Ui.Standard));
        ((TranslateTransform)card.RenderTransform).BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(0, Ui.Slow) { EasingFunction = Ui.EaseOut });

        void Dismiss()
        {
            var fade = new DoubleAnimation(0, Ui.Standard);
            fade.Completed += (_, _) => _host?.Children.Remove(card);
            card.BeginAnimation(UIElement.OpacityProperty, fade);
        }
        close.Click += (_, _) => Dismiss();
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (card.IsMouseOver)
            {
                timer.Start(); // üzerindeyken kaybolmasın
                return;
            }
            Dismiss();
        };
        timer.Start();
    }
}

/// <summary>Uygulama içi onay ve form pencereleri (karartılmış arka plan + yumuşak açılış).</summary>
public static class Modal
{
    private static Grid? _host;
    private static ContentControl? _slot;

    public static void Attach(Grid host, ContentControl slot)
    {
        _host = host;
        _slot = slot;
    }

    public static Task<bool> ConfirmAsync(string title, string message, string confirm = "Onayla", bool danger = false,
        string cancel = "Vazgeç") =>
        ShowAsync(title, new TextBlock
        {
            Text = message, TextWrapping = TextWrapping.Wrap, FontSize = 13.5, LineHeight = 20, Foreground = Ui.B("#A1A1B0"),
        }, confirm, danger, cancel);

    public static Task<bool> ShowAsync(string title, FrameworkElement body, string confirm = "Kaydet", bool danger = false,
        string cancel = "Vazgeç")
    {
        if (_host is null || _slot is null) return Task.FromResult(false);
        var host = _host;
        var slot = _slot;
        var tcs = new TaskCompletionSource<bool>();

        var ok = new Button { Content = confirm, MinWidth = 110 };
        ok.Style = (Style)Application.Current.FindResource(danger ? "Btn.Danger" : "Btn.Primary");
        var no = new Button { Content = cancel, MinWidth = 96, Margin = new Thickness(0, 0, 10, 0) };
        no.Style = (Style)Application.Current.FindResource("Btn.Ghost");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 24, 0, 0) };
        buttons.Children.Add(no);
        buttons.Children.Add(ok);

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.FindResource("T.H2"), Margin = new Thickness(0, 0, 0, 12) });
        panel.Children.Add(body);
        panel.Children.Add(buttons);

        var card = new Border
        {
            Width = 460,
            Padding = new Thickness(26, 24, 26, 22),
            CornerRadius = new CornerRadius(16),
            Background = Ui.B("#17171E"),
            BorderBrush = Ui.B("#2F2F3B"),
            BorderThickness = new Thickness(1),
            Effect = (Effect)Application.Current.FindResource("E.Float"),
            Child = panel,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(0.96, 0.96),
            Opacity = 0,
        };
        slot.Content = card;
        host.Visibility = Visibility.Visible;
        host.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ui.Standard));
        card.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, Ui.Standard));
        var sc = (ScaleTransform)card.RenderTransform;
        var pop = new DoubleAnimation(1, Ui.Slow) { EasingFunction = new BackEase { Amplitude = 0.25, EasingMode = EasingMode.EaseOut } };
        sc.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        void Close(bool result)
        {
            if (tcs.Task.IsCompleted) return;
            host.PreviewKeyDown -= OnKey;
            var fade = new DoubleAnimation(0, Ui.Fast);
            fade.Completed += (_, _) =>
            {
                host.Visibility = Visibility.Collapsed;
                slot.Content = null;
            };
            host.BeginAnimation(UIElement.OpacityProperty, fade);
            tcs.TrySetResult(result);
        }

        void OnKey(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { Close(false); e.Handled = true; }
            else if (e.Key == Key.Enter && body is not System.Windows.Controls.TextBox) { Close(true); e.Handled = true; }
        }

        ok.Click += (_, _) => Close(true);
        no.Click += (_, _) => Close(false);
        host.PreviewKeyDown += OnKey;
        host.Focusable = true;
        host.Focus();
        return tcs.Task;
    }
}

/// <summary>Mouse hızı → analog eğrisi; altı yumuşak dolgulu.</summary>
public sealed class CurveChart : FrameworkElement
{
    public MouseSettings? Settings { get; set; }
    public double LiveSpeed { get; set; } = -1;

    private static readonly Pen Grid = new(Ui.B("#1FFFFFFF"), 1) { DashStyle = new DashStyle([2, 4], 0) };
    private static readonly Typeface Font = new("Segoe UI Variable Text, Segoe UI");

    public void Refresh() => InvalidateVisual();

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 10 || Settings is null) return;
        const double pad = 2, maxSpeed = 4000;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (int i = 1; i < 4; i++)
        {
            dc.DrawLine(Grid, new Point(0, h * i / 4), new Point(w, h * i / 4));
            dc.DrawLine(Grid, new Point(w * i / 4, 0), new Point(w * i / 4, h));
        }
        var pts = new List<Point>();
        for (int i = 0; i <= 160; i++)
        {
            double sp = maxSpeed * i / 160.0;
            double v = i == 0 ? 0 : PadMapper.StickFromVelocity(sp, 0, Settings).X;
            pts.Add(new Point(w * i / 160.0, h - pad - v * (h - pad * 2)));
        }
        var area = new StreamGeometry();
        using (var g = area.Open())
        {
            g.BeginFigure(new Point(0, h), true, true);
            g.PolyLineTo(pts, true, true);
            g.LineTo(new Point(w, h), true, true);
        }
        area.Freeze();
        var fill = new LinearGradientBrush(Color.FromArgb(70, 0x7B, 0x6B, 0xFF), Color.FromArgb(0, 0x7B, 0x6B, 0xFF), 90);
        dc.DrawGeometry(fill, null, area);
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(pts[0], false, false);
            g.PolyLineTo(pts.Skip(1).ToList(), true, true);
        }
        line.Freeze();
        dc.DrawGeometry(null, new Pen(Application.Current.FindResource("B.FillGradient") as Brush, 2.5) { LineJoin = PenLineJoin.Round }, line);

        if (LiveSpeed >= 0)
        {
            double sp = Math.Min(LiveSpeed, maxSpeed);
            double v = sp <= 0 ? 0 : PadMapper.StickFromVelocity(sp, 0, Settings).X;
            var p = new Point(w * sp / maxSpeed, h - pad - v * (h - pad * 2));
            dc.DrawEllipse(Ui.B("#337B6BFF"), null, p, 9, 9);
            dc.DrawEllipse(Brushes.White, null, p, 4, 4);
            var ft = new FormattedText($"%{v * 100:0}", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Font, 11, Ui.B("#F4F4F6"), dpi);
            dc.DrawText(ft, new Point(Math.Min(p.X + 10, w - ft.Width), Math.Max(0, p.Y - 20)));
        }
    }
}
