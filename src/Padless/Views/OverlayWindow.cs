using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Padless.Views;

/// <summary>
/// Ekranın üstünde duran, tıklamayı geçiren ve odak çalmayan küçük bilgi şeridi.
/// "PADLESS AÇIK · F8 = çık" gibi durumları ve geri sayımı gösterir.
/// </summary>
public sealed class OverlayWindow : Window
{
    private readonly Border _pill;
    private readonly TextBlock _title, _sub;
    private readonly System.Windows.Shapes.Ellipse _dot;
    private readonly DispatcherTimer _hideTimer = new();

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

    [DllImport("user32.dll")] private static extern int GetWindowLong(nint hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(nint hwnd, int index, int value);

    public OverlayWindow()
    {
        Title = "Padless Overlay";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;

        _dot = new System.Windows.Shapes.Ellipse { Width = 12, Height = 12, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        _title = new TextBlock { FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
        _sub = new TextBlock { FontSize = 13.5, Foreground = new SolidColorBrush(Color.FromArgb(0xDD, 0xFF, 0xFF, 0xFF)), Margin = new Thickness(0, 2, 0, 0) };
        var text = new StackPanel();
        text.Children.Add(_title);
        text.Children.Add(_sub);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(_dot);
        row.Children.Add(text);
        _pill = new Border
        {
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(22, 12, 26, 12),
            Margin = new Thickness(20),
            Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x16, 0x14, 0x24)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, 0x7C, 0x5C, 0xFF)),
            BorderThickness = new Thickness(1.5),
            Child = row,
            Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 2, Opacity = 0.5 },
        };
        Content = _pill;

        _hideTimer.Tick += (_, _) =>
        {
            _hideTimer.Stop();
            FadeOut();
        };
        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLong(hwnd, GWL_EXSTYLE,
                GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
        };
        SizeChanged += (_, _) => Reposition();
    }

    private void Reposition()
    {
        var wa = SystemParameters.WorkArea;
        Left = wa.Left + (wa.Width - ActualWidth) / 2;
        Top = wa.Top + 8;
    }

    /// <param name="hideAfterMs">0 ise kalıcı.</param>
    public void ShowMessage(string title, string sub, Color dot, int hideAfterMs = 0)
    {
        _title.Text = title;
        _sub.Text = sub;
        _sub.Visibility = string.IsNullOrEmpty(sub) ? Visibility.Collapsed : Visibility.Visible;
        _dot.Fill = new SolidColorBrush(dot);
        BeginAnimation(OpacityProperty, null);
        Opacity = 1;
        if (!IsVisible) Show();
        Reposition();
        _hideTimer.Stop();
        if (hideAfterMs > 0)
        {
            _hideTimer.Interval = TimeSpan.FromMilliseconds(hideAfterMs);
            _hideTimer.Start();
        }
    }

    public void HideNow()
    {
        _hideTimer.Stop();
        BeginAnimation(OpacityProperty, null);
        Hide();
    }

    private void FadeOut()
    {
        var a = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(350));
        a.Completed += (_, _) =>
        {
            if (Opacity < 0.05) Hide();
        };
        BeginAnimation(OpacityProperty, a);
    }

    public static readonly Color Green = Color.FromRgb(0x2E, 0xE5, 0x9D);
    public static readonly Color Red = Color.FromRgb(0xFF, 0x5C, 0x7A);
    public static readonly Color Purple = Color.FromRgb(0x7C, 0x5C, 0xFF);
    public static readonly Color Amber = Color.FromRgb(0xFF, 0xB8, 0x4D);
}
