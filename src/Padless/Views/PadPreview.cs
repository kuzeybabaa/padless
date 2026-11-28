using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Padless.Core;

namespace Padless.Views;

/// <summary>Sanal kontrolcünün o anki durumunu canlı çizer.</summary>
public sealed class PadPreview : FrameworkElement
{
    private PadState _state = PadState.Neutral;

    private static readonly Brush Dim = Frozen(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
    private static readonly Brush Ring = Frozen(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF));
    private static readonly Brush Lit = Frozen(Color.FromRgb(0x7C, 0x5C, 0xFF));
    private static readonly Brush Lit2 = Frozen(Color.FromRgb(0x00, 0xC8, 0xFF));
    private static readonly Brush Text = Frozen(Color.FromRgb(0xE8, 0xE8, 0xF0));
    private static readonly Pen RingPen = FrozenPen(Ring, 2);
    private static readonly Typeface Font = new("Segoe UI Semibold");

    private static Brush Frozen(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    private static Pen FrozenPen(Brush b, double t)
    {
        var p = new Pen(b, t);
        p.Freeze();
        return p;
    }

    public PadPreview()
    {
        Width = 560;
        Height = 230;
    }

    public void Update(in PadState s)
    {
        if (s == _state) return;
        _state = s;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        var s = _state;
        bool B(PadButtons b) => s.Buttons.HasFlag(b);

        Stick(dc, new Point(90, 125), s.Lx, s.Ly, "Sol", B(PadButtons.L3));
        Stick(dc, new Point(470, 125), s.Rx, s.Ry, "Sağ (mouse)", B(PadButtons.R3));

        Trigger(dc, new Rect(30, 8, 120, 12), s.L2, "L2");
        Trigger(dc, new Rect(410, 8, 120, 12), s.R2, "R2");
        Pill(dc, new Rect(30, 26, 120, 18), "L1", B(PadButtons.L1));
        Pill(dc, new Rect(410, 26, 120, 18), "R1", B(PadButtons.R1));

        // yön tuşları
        var d = s.Dpad;
        bool up = d is DpadDir.North or DpadDir.NorthEast or DpadDir.NorthWest;
        bool down = d is DpadDir.South or DpadDir.SouthEast or DpadDir.SouthWest;
        bool left = d is DpadDir.West or DpadDir.NorthWest or DpadDir.SouthWest;
        bool right = d is DpadDir.East or DpadDir.NorthEast or DpadDir.SouthEast;
        var dc0 = new Point(215, 125);
        Box(dc, new Rect(dc0.X - 11, dc0.Y - 40, 22, 26), up);
        Box(dc, new Rect(dc0.X - 11, dc0.Y + 14, 22, 26), down);
        Box(dc, new Rect(dc0.X - 40, dc0.Y - 11, 26, 22), left);
        Box(dc, new Rect(dc0.X + 14, dc0.Y - 11, 26, 22), right);

        // yüz tuşları
        var fc = new Point(345, 125);
        Face(dc, new Point(fc.X, fc.Y - 30), "△", B(PadButtons.Triangle));
        Face(dc, new Point(fc.X, fc.Y + 30), "✕", B(PadButtons.Cross));
        Face(dc, new Point(fc.X - 30, fc.Y), "□", B(PadButtons.Square));
        Face(dc, new Point(fc.X + 30, fc.Y), "○", B(PadButtons.Circle));

        // orta tuşlar
        Pill(dc, new Rect(190, 18, 60, 18), "Share", B(PadButtons.Share));
        Pill(dc, new Rect(255, 14, 50, 26), "Pad", B(PadButtons.Touchpad));
        Pill(dc, new Rect(310, 18, 60, 18), "Options", B(PadButtons.Options));
        Pill(dc, new Rect(255, 196, 50, 20), "PS", B(PadButtons.PS));
    }

    private void Stick(DrawingContext dc, Point c, byte x, byte y, string label, bool pressed)
    {
        const double r = 62;
        dc.DrawEllipse(pressed ? Lit : Dim, RingPen, c, r, r);
        double px = (x - 128) / 127.0 * (r - 12), py = (y - 128) / 127.0 * (r - 12);
        var dot = new Point(c.X + px, c.Y + py);
        if (Math.Abs(px) > 0.5 || Math.Abs(py) > 0.5)
            dc.DrawLine(FrozenPen(Lit2, 3), c, dot);
        dc.DrawEllipse(Lit2, null, dot, 11, 11);
        Label(dc, label, new Point(c.X, c.Y + r + 14), 12);
    }

    private void Trigger(DrawingContext dc, Rect r, byte v, string label)
    {
        dc.DrawRoundedRectangle(Dim, null, r, 6, 6);
        if (v > 0) dc.DrawRoundedRectangle(Lit, null, new Rect(r.X, r.Y, r.Width * v / 255.0, r.Height), 6, 6);
        Label(dc, label, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), 10);
    }

    private void Pill(DrawingContext dc, Rect r, string label, bool on)
    {
        dc.DrawRoundedRectangle(on ? Lit : Dim, null, r, r.Height / 2, r.Height / 2);
        Label(dc, label, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), 11);
    }

    private void Box(DrawingContext dc, Rect r, bool on) =>
        dc.DrawRoundedRectangle(on ? Lit : Dim, null, r, 5, 5);

    private void Face(DrawingContext dc, Point c, string sym, bool on)
    {
        dc.DrawEllipse(on ? Lit : Dim, null, c, 16, 16);
        Label(dc, sym, c, 15);
    }

    private void Label(DrawingContext dc, string text, Point center, double size)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Font, size, Text,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }
}
