using System.Windows;
using System.Windows.Media;

namespace Padless.UI;

/// <summary>
/// Profil kartları için özgün, kod ile çizilen kapak görselleri.
/// (Hiçbir oyunun resmî görseli kullanılmaz.)
/// </summary>
public sealed class CoverArt : FrameworkElement
{
    public static readonly DependencyProperty PresetProperty = DependencyProperty.Register(
        nameof(Preset), typeof(string), typeof(CoverArt),
        new FrameworkPropertyMetadata("aurora", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
        nameof(CornerRadius), typeof(double), typeof(CoverArt),
        new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>true ise sadece üst köşeler yuvarlanır (kartın üst görseli için).</summary>
    public bool TopOnly { get; set; }

    public string Preset
    {
        get => (string)GetValue(PresetProperty);
        set => SetValue(PresetProperty, value);
    }

    public double CornerRadius
    {
        get => (double)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    public static string DisplayName(string preset) => preset switch
    {
        "vice" => "Gün batımı",
        "vice-night" => "Gece yolu",
        "aurora" => "Aurora",
        "ember" => "Kor",
        "steel" => "Çelik",
        "ocean" => "Okyanus",
        _ => preset,
    };

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 4 || h < 4) return;
        var bounds = new Rect(0, 0, w, h);
        Geometry clip = new RectangleGeometry(bounds, CornerRadius, CornerRadius);
        if (TopOnly)
            clip = new CombinedGeometry(GeometryCombineMode.Union, clip, new RectangleGeometry(new Rect(0, h / 2, w, h / 2)));
        dc.PushClip(clip);
        switch (Preset)
        {
            case "vice": Sunset(dc, w, h); break;
            case "vice-night": NightRoad(dc, w, h); break;
            case "ember": Ember(dc, w, h); break;
            case "steel": Steel(dc, w, h); break;
            case "ocean": Ocean(dc, w, h); break;
            default: Aurora(dc, w, h); break;
        }
        // ince kenar ışığı
        if (!TopOnly)
            dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)), 1),
                new Rect(0.5, 0.5, w - 1, h - 1), CornerRadius, CornerRadius);
        dc.Pop();
    }

    private static Brush V(params (string C, double O)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        foreach (var (c, o) in stops) b.GradientStops.Add(new GradientStop(Ui.C(c), o));
        b.Freeze();
        return b;
    }

    private static SolidColorBrush S(string c, byte a = 255)
    {
        var col = Ui.C(c);
        col.A = a;
        var b = new SolidColorBrush(col);
        b.Freeze();
        return b;
    }

    // ---- Gün batımı: kumsal, güneş ve palmiyeler
    private static void Sunset(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(V(("#1B0B33", 0), ("#5B1E5E", 0.35), ("#E2466E", 0.62), ("#FF9E6B", 0.78)), null, new Rect(0, 0, w, h));
        double horizon = h * 0.72;
        // güneş (alttan çizgilerle kesilmiş)
        var sun = new EllipseGeometry(new Point(w * 0.62, horizon - h * 0.02), h * 0.26, h * 0.26);
        var cut = new GeometryGroup();
        for (int i = 0; i < 6; i++)
            cut.Children.Add(new RectangleGeometry(new Rect(0, horizon - h * 0.16 + i * h * 0.03, w, h * (0.004 + i * 0.0035))));
        var sunCut = new CombinedGeometry(GeometryCombineMode.Exclude, sun,
            new CombinedGeometry(GeometryCombineMode.Union, cut, new RectangleGeometry(new Rect(0, horizon, w, h))));
        dc.DrawGeometry(V(("#FFE29A", 0), ("#FF7A7A", 1)), null, sunCut);
        // deniz
        dc.DrawRectangle(V(("#2A0D3A", 0), ("#0D0716", 1)), null, new Rect(0, horizon, w, h - horizon));
        var glint = S("#FF9E9E", 90);
        for (int i = 0; i < 5; i++)
        {
            double y = horizon + 4 + i * (h - horizon) / 6;
            double len = w * (0.18 - i * 0.025);
            dc.DrawRectangle(glint, null, new Rect(w * 0.62 - len / 2, y, len, 1.5));
        }
        // palmiyeler
        Palm(dc, w * 0.14, horizon + 2, h * 0.58, -0.2);
        Palm(dc, w * 0.27, horizon + 2, h * 0.44, 0.15);
        Palm(dc, w * 0.93, horizon + 2, h * 0.5, 0.25);
    }

    private static void Palm(DrawingContext dc, double x, double groundY, double height, double lean)
    {
        var ink = S("#0A0612");
        var top = new Point(x + height * lean, groundY - height);
        var trunk = new StreamGeometry();
        using (var g = trunk.Open())
        {
            g.BeginFigure(new Point(x - height * 0.02, groundY), true, true);
            g.QuadraticBezierTo(new Point(x + height * lean * 0.2, groundY - height * 0.5), new Point(top.X - height * 0.01, top.Y), true, true);
            g.LineTo(new Point(top.X + height * 0.012, top.Y), true, true);
            g.QuadraticBezierTo(new Point(x + height * lean * 0.2 + height * 0.03, groundY - height * 0.5), new Point(x + height * 0.025, groundY), true, true);
        }
        trunk.Freeze();
        dc.DrawGeometry(ink, null, trunk);
        for (int i = 0; i < 7; i++)
        {
            double a = -Math.PI * 0.95 + i * Math.PI * 0.95 / 6 + lean * 0.4;
            double len = height * (0.36 + (i % 2) * 0.06);
            var end = new Point(top.X + Math.Cos(a) * len, top.Y + Math.Sin(a) * len * 0.55 + len * 0.28);
            var mid = new Point(top.X + Math.Cos(a) * len * 0.55, top.Y + Math.Sin(a) * len * 0.55 - len * 0.12);
            var leaf = new StreamGeometry();
            using (var g = leaf.Open())
            {
                g.BeginFigure(top, true, true);
                g.QuadraticBezierTo(new Point(mid.X, mid.Y - height * 0.03), end, true, true);
                g.QuadraticBezierTo(new Point(mid.X, mid.Y + height * 0.04), top, true, true);
            }
            leaf.Freeze();
            dc.DrawGeometry(ink, null, leaf);
        }
    }

    // ---- Gece yolu: şehir silueti ve ışık izleri
    private static void NightRoad(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(V(("#05081A", 0), ("#1C1245", 0.6), ("#3A1A5E", 0.74)), null, new Rect(0, 0, w, h));
        double horizon = h * 0.66;
        var rnd = new Random(7);
        var bldg = S("#0A0A1A");
        var win = S("#FFC98A", 150);
        var win2 = S("#7FD6FF", 120);
        double x = 0;
        while (x < w)
        {
            double bw = w * (0.04 + rnd.NextDouble() * 0.06);
            double bh = h * (0.12 + rnd.NextDouble() * 0.38);
            dc.DrawRectangle(bldg, null, new Rect(x, horizon - bh, bw + 1, bh));
            for (double wy = horizon - bh + 5; wy < horizon - 4; wy += 6)
                for (double wx = x + 3; wx < x + bw - 3; wx += 5)
                    if (rnd.NextDouble() < 0.22)
                        dc.DrawRectangle(rnd.NextDouble() < 0.7 ? win : win2, null, new Rect(wx, wy, 1.6, 2.2));
            x += bw;
        }
        dc.DrawRectangle(V(("#120A26", 0), ("#050309", 1)), null, new Rect(0, horizon, w, h - horizon));
        // yol perspektifi ve ışık izleri
        var vp = new Point(w * 0.5, horizon);
        var road = new StreamGeometry();
        using (var g = road.Open())
        {
            g.BeginFigure(new Point(w * 0.47, horizon), true, true);
            g.LineTo(new Point(w * 0.53, horizon), true, true);
            g.LineTo(new Point(w * 0.95, h), true, true);
            g.LineTo(new Point(w * 0.05, h), true, true);
        }
        road.Freeze();
        dc.DrawGeometry(S("#0D0A18"), null, road);
        dc.DrawLine(new Pen(S("#FF5E8A", 200), 2), new Point(w * 0.49, horizon), new Point(w * 0.2, h));
        dc.DrawLine(new Pen(S("#FF5E8A", 90), 5), new Point(w * 0.49, horizon), new Point(w * 0.2, h));
        dc.DrawLine(new Pen(S("#5ED0FF", 200), 2), new Point(w * 0.51, horizon), new Point(w * 0.8, h));
        dc.DrawLine(new Pen(S("#5ED0FF", 90), 5), new Point(w * 0.51, horizon), new Point(w * 0.8, h));
        for (int i = 0; i < 5; i++)
        {
            double t0 = 0.1 + i * 0.2, t1 = t0 + 0.08;
            dc.DrawLine(new Pen(S("#FFFFFF", 70), 1.5),
                new Point(vp.X, vp.Y + (h - vp.Y) * t0 * t0), new Point(vp.X, vp.Y + (h - vp.Y) * t1 * t1));
        }
        dc.DrawEllipse(S("#F4F1FF", 220), null, new Point(w * 0.82, h * 0.16), h * 0.05, h * 0.05);
    }

    // ---- Aurora: akan yumuşak bantlar
    private static void Aurora(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(V(("#070712", 0), ("#0F0B24", 1)), null, new Rect(0, 0, w, h));
        Band(dc, w, h, 0.35, "#5B4BDB", 0.3, 120);
        Band(dc, w, h, 0.55, "#2BB6B0", 0.22, 90);
        Band(dc, w, h, 0.7, "#9B8FFF", 0.18, 70);
    }

    private static void Band(DrawingContext dc, double w, double h, double y, string color, double thick, byte alpha)
    {
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(-10, h * y), true, true);
            c.BezierTo(new Point(w * 0.3, h * (y - 0.25)), new Point(w * 0.6, h * (y + 0.2)), new Point(w + 10, h * (y - 0.1)), true, true);
            c.LineTo(new Point(w + 10, h * (y - 0.1 + thick)), true, true);
            c.BezierTo(new Point(w * 0.6, h * (y + 0.2 + thick)), new Point(w * 0.3, h * (y - 0.25 + thick)), new Point(-10, h * (y + thick)), true, true);
        }
        g.Freeze();
        var col = Ui.C(color);
        var brush = new LinearGradientBrush(Color.FromArgb(alpha, col.R, col.G, col.B), Color.FromArgb(0, col.R, col.G, col.B), 90);
        brush.Freeze();
        dc.DrawGeometry(brush, null, g);
    }

    // ---- Kor: sıcak ışık ve ızgara
    private static void Ember(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(V(("#0B0706", 0), ("#1E0D06", 1)), null, new Rect(0, 0, w, h));
        var glow = new RadialGradientBrush(Color.FromArgb(160, 0xFF, 0x6A, 0x2B), Color.FromArgb(0, 0xFF, 0x6A, 0x2B))
            { Center = new Point(0.7, 0.9), GradientOrigin = new Point(0.7, 0.9), RadiusX = 0.8, RadiusY = 0.9 };
        glow.Freeze();
        dc.DrawRectangle(glow, null, new Rect(0, 0, w, h));
        var pen = new Pen(S("#FF8A4C", 30), 1);
        for (double gx = 0; gx < w; gx += 14) dc.DrawLine(pen, new Point(gx, 0), new Point(gx, h));
        for (double gy = 0; gy < h; gy += 14) dc.DrawLine(pen, new Point(0, gy), new Point(w, gy));
    }

    // ---- Çelik: geometrik tek renk
    private static void Steel(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(V(("#1A1B20", 0), ("#0B0B0E", 1)), null, new Rect(0, 0, w, h));
        var pen = new Pen(S("#FFFFFF", 22), 1);
        for (int i = -10; i < 30; i++)
            dc.DrawLine(pen, new Point(i * 16, 0), new Point(i * 16 + h, h));
        var hi = new LinearGradientBrush(Color.FromArgb(40, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 45);
        hi.Freeze();
        dc.DrawRectangle(hi, null, new Rect(0, 0, w, h));
    }

    // ---- Okyanus: dalgalar
    private static void Ocean(DrawingContext dc, double w, double h)
    {
        dc.DrawRectangle(V(("#031426", 0), ("#06304F", 1)), null, new Rect(0, 0, w, h));
        for (int i = 0; i < 5; i++)
        {
            var g = new StreamGeometry();
            double y = h * (0.45 + i * 0.12);
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(0, y), true, true);
                for (double x = 0; x <= w + 20; x += 20)
                    c.QuadraticBezierTo(new Point(x + 10, y - 6 + (i % 2) * 3), new Point(x + 20, y), true, true);
                c.LineTo(new Point(w + 20, h), true, true);
                c.LineTo(new Point(0, h), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(S("#1C8FD6", (byte)(30 + i * 18)), null, g);
        }
    }
}
