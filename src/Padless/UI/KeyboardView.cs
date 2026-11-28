using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Padless.Core;

namespace Padless.UI;

/// <summary>
/// Gerçek bir mekanik klavye gibi çizilen, tıklanabilir tuş haritası.
/// Tuşlar fiziksel konumlarına (tarama kodu) göre yerleşir; üzerlerindeki yazılar
/// kullanıcının etkin klavye düzeninden okunur (ör. Türkçe Q'da Ş, Ğ, Ü...).
/// </summary>
public sealed class KeyboardView : FrameworkElement
{
    private sealed record Key(string? Name, string Legend, double X, double Y, double W, bool Enabled);

    private const double TotalUnits = 18.25, RowsUnits = 6.4;
    private readonly List<Key> _keys;
    private string? _hover;

    public IReadOnlyDictionary<string, KeyInfo> Assignments { get; set; } = new Dictionary<string, KeyInfo>();
    public string? Selected { get; set; }
    public ICollection<string> Pressed { get; set; } = [];
    public event Action<string>? KeyClicked;

    public KeyboardView()
    {
        _keys = BuildLayout();
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
    }

    public void Refresh() => InvalidateVisual();

    protected override Size MeasureOverride(Size available)
    {
        double w = double.IsInfinity(available.Width) ? 900 : available.Width;
        return new Size(w, w / TotalUnits * RowsUnits);
    }

    // ------------------------------------------------------------------ düzen
    [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code, uint mapType);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetKeyNameTextW(int lParam, StringBuilder sb, int size);

    /// <summary>Karakter tuşu: tarama kodundan VK ve etkin düzendeki yazıyı bul.</summary>
    private static Key Char(int scan, double x, double y, double w = 1)
    {
        uint vk = MapVirtualKeyW((uint)scan, 1); // MAPVK_VSC_TO_VK
        InputKeys.NameByVk.TryGetValue((int)vk, out var name);
        var sb = new StringBuilder(32);
        GetKeyNameTextW(scan << 16, sb, sb.Capacity);
        var legend = sb.ToString();
        if (legend.Length == 0) legend = name ?? "?";
        if (legend.Length > 3) legend = legend[..1];
        return new Key(name, legend.ToUpper(new CultureInfo("tr-TR")), x, y, w, name is not null);
    }

    private static Key Named(string name, string legend, double x, double y, double w = 1) =>
        new(name, legend, x, y, w, true);

    private static Key Dead(string legend, double x, double y, double w = 1) => new(null, legend, x, y, w, false);

    private static List<Key> BuildLayout()
    {
        var k = new List<Key>();
        // fonksiyon sırası
        k.Add(Named("ESC", "Esc", 0, 0));
        for (int i = 0; i < 4; i++) k.Add(Named($"F{i + 1}", $"F{i + 1}", 2 + i, 0));
        for (int i = 0; i < 4; i++) k.Add(Named($"F{i + 5}", $"F{i + 5}", 6.5 + i, 0));
        for (int i = 0; i < 4; i++) k.Add(Named($"F{i + 9}", $"F{i + 9}", 11 + i, 0));

        const double r1 = 1.35, r2 = 2.35, r3 = 3.35, r4 = 4.35, r5 = 5.35;
        // sayı sırası
        k.Add(Char(0x29, 0, r1));
        for (int i = 0; i < 10; i++) k.Add(Char(0x02 + i, 1 + i, r1));
        k.Add(Char(0x0C, 11, r1));
        k.Add(Char(0x0D, 12, r1));
        k.Add(Named("BACKSPACE", "⌫", 13, r1, 2));
        // Q sırası
        k.Add(Named("TAB", "Tab", 0, r2, 1.5));
        for (int i = 0; i < 10; i++) k.Add(Char(0x10 + i, 1.5 + i, r2));
        k.Add(Char(0x1A, 11.5, r2));
        k.Add(Char(0x1B, 12.5, r2));
        k.Add(Char(0x2B, 13.5, r2, 1.5));
        // A sırası
        k.Add(Named("CAPSLOCK", "Caps", 0, r3, 1.75));
        for (int i = 0; i < 9; i++) k.Add(Char(0x1E + i, 1.75 + i, r3));
        k.Add(Char(0x27, 10.75, r3));
        k.Add(Char(0x28, 11.75, r3));
        k.Add(Named("ENTER", "Enter", 12.75, r3, 2.25));
        // Z sırası (ISO)
        k.Add(Named("LSHIFT", "Shift", 0, r4, 1.25));
        k.Add(Char(0x56, 1.25, r4));
        for (int i = 0; i < 7; i++) k.Add(Char(0x2C + i, 2.25 + i, r4));
        k.Add(Char(0x33, 9.25, r4));
        k.Add(Char(0x34, 10.25, r4));
        k.Add(Char(0x35, 11.25, r4));
        k.Add(Named("RSHIFT", "Shift", 12.25, r4, 2.75));
        // alt sıra
        k.Add(Named("LCTRL", "Ctrl", 0, r5, 1.25));
        k.Add(Dead("Win", 1.25, r5, 1.25));
        k.Add(Named("LALT", "Alt", 2.5, r5, 1.25));
        k.Add(Named("SPACE", "", 3.75, r5, 6.25));
        k.Add(Named("RALT", "AltGr", 10, r5, 1.25));
        k.Add(Dead("Win", 11.25, r5, 1.25));
        k.Add(Dead("☰", 12.5, r5, 1.25));
        k.Add(Named("RCTRL", "Ctrl", 13.75, r5, 1.25));
        // gezinme bloğu
        k.Add(Named("INSERT", "Ins", 15.25, r1));
        k.Add(Named("HOME", "Home", 16.25, r1));
        k.Add(Named("PAGEUP", "PgUp", 17.25, r1));
        k.Add(Named("DELETE", "Del", 15.25, r2));
        k.Add(Named("END", "End", 16.25, r2));
        k.Add(Named("PAGEDOWN", "PgDn", 17.25, r2));
        k.Add(Named("UP", "↑", 16.25, r4));
        k.Add(Named("LEFT", "←", 15.25, r5));
        k.Add(Named("DOWN", "↓", 16.25, r5));
        k.Add(Named("RIGHT", "→", 17.25, r5));
        return k;
    }

    // ------------------------------------------------------------------ çizim
    private static readonly Brush Skirt = Ui.B("#060608");
    private static readonly Pen BodyPen = Freeze(new Pen(Ui.B("#2C2C37"), 1));
    private static readonly Pen AssignedPen = Freeze(new Pen(Ui.B("#557B6BFF"), 1));
    private static readonly Pen SelectPen = Freeze(new Pen(Ui.B("#9B8FFF"), 2));
    private static readonly Brush Body = Grad("#24242D", "#1A1A21");
    private static readonly Brush Face = Grad("#2B2B35", "#23232B");
    private static readonly Brush FaceHover = Grad("#33333F", "#2A2A33");
    private static readonly Brush FaceAssigned = Grad("#2D2A44", "#25233A");
    private static readonly Brush FacePressed = Grad("#4A3FB0", "#3B3290");
    private static readonly Brush FaceDead = Grad("#1B1B21", "#17171C");
    private static readonly Brush Legend = Ui.B("#E9E9EE");
    private static readonly Brush LegendDim = Ui.B("#5A5A68");
    private static readonly Brush ActionText = Ui.B("#A99DFF");
    private static readonly Brush TurboDot = Ui.B("#F2B544");
    private static readonly Typeface LegendFont = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private static Pen Freeze(Pen p)
    {
        p.Freeze();
        return p;
    }

    private static Brush Grad(string top, string bottom)
    {
        var b = new LinearGradientBrush(Ui.C(top), Ui.C(bottom), 90);
        b.Freeze();
        return b;
    }

    private double U => ActualWidth / TotalUnits;

    private Rect KeyRect(Key k)
    {
        double u = U, g = Math.Max(3, u * 0.09);
        return new Rect(k.X * u + g / 2, k.Y * u + g / 2, k.W * u - g, u - g);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth < 50) return;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // fare olayları için
        double u = U;
        double r = Math.Max(4, u * 0.14);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        foreach (var k in _keys)
        {
            var rect = KeyRect(k);
            bool pressed = k.Name is not null && Pressed.Contains(k.Name);
            bool hover = k.Enabled && k.Name == _hover;
            bool selected = k.Name is not null && k.Name == Selected;
            Assignments.TryGetValue(k.Name ?? "", out var info);
            bool assigned = info is not null;

            double press = pressed ? u * 0.05 : 0;
            // etek (tuşun altındaki koyu gölge)
            dc.DrawRoundedRectangle(Skirt, null, new Rect(rect.X, rect.Y + u * 0.07, rect.Width, rect.Height), r, r);
            var body = new Rect(rect.X, rect.Y + press, rect.Width, rect.Height - u * 0.02);
            dc.DrawRoundedRectangle(Body, assigned ? AssignedPen : BodyPen, body, r, r);
            // üst yüz (hafif içbükey görünüm)
            double inset = u * 0.07;
            var face = new Rect(body.X + inset, body.Y + inset * 0.6, body.Width - inset * 2, body.Height - inset * 2.1);
            var faceBrush = !k.Enabled ? FaceDead : pressed ? FacePressed : hover ? FaceHover : assigned ? FaceAssigned : Face;
            dc.DrawRoundedRectangle(faceBrush, null, face, r * 0.8, r * 0.8);

            if (selected)
            {
                var ring = body;
                ring.Inflate(2.5, 2.5);
                dc.DrawRoundedRectangle(null, SelectPen, ring, r + 2, r + 2);
            }

            // tuş yazısı
            double fs = Math.Clamp(u * 0.24, 9, 14);
            if (k.Legend.Length > 0)
            {
                var ft = new FormattedText(k.Legend, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LegendFont,
                    k.Legend.Length > 2 ? fs * 0.82 : fs, k.Enabled ? Legend : LegendDim, dpi);
                dc.DrawText(ft, new Point(face.X + u * 0.09, face.Y + u * 0.05));
            }
            // atanmış eylem
            if (info is not null)
            {
                var at = new FormattedText(info.Short, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, LegendFont,
                    Math.Clamp(u * 0.2, 8, 12), ActionText, dpi)
                {
                    MaxTextWidth = Math.Max(10, face.Width - u * 0.12),
                    MaxLineCount = 1,
                    Trimming = TextTrimming.CharacterEllipsis,
                };
                dc.DrawText(at, new Point(face.X + u * 0.09, face.Bottom - at.Height - u * 0.04));
                if (info.Turbo)
                    dc.DrawEllipse(TurboDot, null, new Point(face.Right - u * 0.12, face.Y + u * 0.12), u * 0.05, u * 0.05);
            }
        }
    }

    // ------------------------------------------------------------------ etkileşim
    private Key? HitTest(Point p) => _keys.FirstOrDefault(k => k.Enabled && KeyRect(k).Contains(p));

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var name = HitTest(e.GetPosition(this))?.Name;
        if (name == _hover) return;
        _hover = name;
        Cursor = name is null ? Cursors.Arrow : Cursors.Hand;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _hover = null;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var k = HitTest(e.GetPosition(this));
        if (k?.Name is { } n) KeyClicked?.Invoke(n);
    }

    private static readonly Dictionary<string, string> ShortNames = new()
    {
        ["ESC"] = "Esc", ["TAB"] = "Tab", ["CAPSLOCK"] = "Caps", ["LSHIFT"] = "Sol Shift", ["RSHIFT"] = "Sağ Shift",
        ["LCTRL"] = "Sol Ctrl", ["RCTRL"] = "Sağ Ctrl", ["LALT"] = "Alt", ["RALT"] = "AltGr", ["SPACE"] = "Boşluk",
        ["ENTER"] = "Enter", ["BACKSPACE"] = "Geri sil", ["INSERT"] = "Ins", ["DELETE"] = "Del", ["HOME"] = "Home",
        ["END"] = "End", ["PAGEUP"] = "PgUp", ["PAGEDOWN"] = "PgDn", ["UP"] = "↑", ["DOWN"] = "↓", ["LEFT"] = "←",
        ["RIGHT"] = "→", [InputKeys.LMB] = "Sol tık", [InputKeys.RMB] = "Sağ tık", [InputKeys.MMB] = "Orta tık",
        [InputKeys.MB4] = "Mouse 4", [InputKeys.MB5] = "Mouse 5", [InputKeys.WheelUp] = "Tekerlek ↑",
        [InputKeys.WheelDown] = "Tekerlek ↓", ["NUM*"] = "Num *", ["NUM+"] = "Num +", ["NUM-"] = "Num -",
        ["NUM."] = "Num ,", ["NUM/"] = "Num /",
    };

    /// <summary>Bir giriş adının kullanıcının klavye düzenindeki okunur adı (ör. OEM1 → Ş).</summary>
    public static string LegendFor(string name)
    {
        if (ShortNames.TryGetValue(name, out var s)) return s;
        if (name.StartsWith("NUM") && name.Length == 4) return "Num " + name[3];
        if (name.Length <= 3 && !name.StartsWith("OEM")) return name;
        if (InputKeys.VkByName.TryGetValue(name, out var vk))
        {
            uint scan = MapVirtualKeyW((uint)vk, 0); // MAPVK_VK_TO_VSC
            if (scan != 0)
            {
                var sb = new StringBuilder(32);
                GetKeyNameTextW((int)(scan << 16), sb, sb.Capacity);
                var t = sb.ToString();
                if (t.Length is > 0 and <= 3) return t.ToUpper(new CultureInfo("tr-TR"));
            }
        }
        return name;
    }

    /// <summary>Ekranda bu tuş var mı (yoksa "diğer tuşlar" listesinde gösterilir).</summary>
    public bool Contains(string name) => _keys.Any(k => k.Name == name);
}

/// <summary>Bir tuşa atanmış eylemlerin kısa gösterimi.</summary>
public sealed record KeyInfo(string Short, bool Turbo);
