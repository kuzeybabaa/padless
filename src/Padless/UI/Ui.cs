using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Wpf.Ui.Controls;

namespace Padless.UI;

/// <summary>Tasarım sistemi yardımcıları: ekli özellikler ve ortak animasyonlar.</summary>
public static class Ui
{
    // ---- Düğmelerde ikon: <Button ui:Ui.Icon="Play24" />
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached(
        "Icon", typeof(SymbolRegular), typeof(Ui), new FrameworkPropertyMetadata(SymbolRegular.Empty));

    public static SymbolRegular GetIcon(DependencyObject o) => (SymbolRegular)o.GetValue(IconProperty);
    public static void SetIcon(DependencyObject o, SymbolRegular v) => o.SetValue(IconProperty, v);

    // ---- Ayar satırlarında açıklama metni
    public static readonly DependencyProperty HintProperty = DependencyProperty.RegisterAttached(
        "Hint", typeof(string), typeof(Ui), new FrameworkPropertyMetadata(null));

    public static string? GetHint(DependencyObject o) => (string?)o.GetValue(HintProperty);
    public static void SetHint(DependencyObject o, string? v) => o.SetValue(HintProperty, v);

    // ---- Zamanlama (tasarım sistemi: hızlı 120 ms, standart 200 ms, yavaş 320 ms)
    public static readonly Duration Fast = new(TimeSpan.FromMilliseconds(120));
    public static readonly Duration Standard = new(TimeSpan.FromMilliseconds(200));
    public static readonly Duration Slow = new(TimeSpan.FromMilliseconds(320));
    public static readonly IEasingFunction EaseOut = new CubicEase { EasingMode = EasingMode.EaseOut };

    /// <summary>Sayfa girişi: hafif yukarı kayarak belirme.</summary>
    public static void EnterFromBelow(UIElement el, double distance = 10)
    {
        var tt = new TranslateTransform(0, distance);
        el.RenderTransform = tt;
        el.Opacity = 0;
        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Standard) { EasingFunction = EaseOut });
        tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(distance, 0, Slow) { EasingFunction = EaseOut });
    }

    public static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    public static SolidColorBrush B(string hex)
    {
        var b = new SolidColorBrush(C(hex));
        b.Freeze();
        return b;
    }
}
