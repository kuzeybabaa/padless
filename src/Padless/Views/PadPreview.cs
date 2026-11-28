using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Padless.Core;
using Padless.UI;

namespace Padless.Views;

/// <summary>Sanal kontrolcünün o anki durumunu, kumanda silueti üzerinde canlı çizer.</summary>
public sealed class PadPreview : FrameworkElement
{
    private PadState _state = PadState.Neutral;
    private static readonly Geometry BodyGeo;

    private static readonly Brush BodyFill = Grad("#1E1E26", "#141419");
    private static readonly Pen BodyPen = P("#2C2C37", 1.2);
    private static readonly Brush Idle = Ui.B("#262630");
    private static readonly Brush IdleDeep = Ui.B("#101015");
    private static readonly Brush Lit = Ui.B("#7B6BFF");
    private static readonly Brush StickDot = Ui.B("#B3A9FF");
    private static readonly Brush Label = Ui.B("#A1A1B0");
    private static readonly Brush LabelLit = Ui.B("#FFFFFF");
    private static readonly Pen RingPen = P("#34343F", 1.5);
    private static readonly Pen TrailPen = P("#807B6BFF", 3);
    private static readonly Typeface Font = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal,
        FontWeights.SemiBold, FontStretches.Normal);

    static PadPreview()
    {
        var center = new RectangleGeometry(new Rect(110, 44, 340, 104), 44, 44);
        var left = new EllipseGeometry(new Point(170, 150), 72, 82);
        var right = new EllipseGeometry(new Point(390, 150), 72, 82);
        var g = new CombinedGeometry(GeometryCombineMode.Union,
            new CombinedGeometry(GeometryCombineMode.Union, center, left), right);
        BodyGeo = g.GetFlattenedPathGeometry();
        BodyGeo.Freeze();
    }

    private static Brush Grad(string a, string b)
    {
        var br = new LinearGradientBrush(Ui.C(a), Ui.C(b), 90);
        br.Freeze();
        return br;
    }

    private static Pen P(string c, double t)
    {
        var p = new Pen(Ui.B(c), t);
        p.Freeze();
        return p;
    }

    public PadPreview()
    {
        Width = 560;
        Height = 250;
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

        // tetikler ve omuz tuşları (gövdenin üstünde)
        Trigger(dc, new Rect(120, 4, 110, 10), s.L2, "L2");
        Trigger(dc, new Rect(330, 4, 110, 10), s.R2, "R2");
        Pill(dc, new Rect(120, 20, 110, 16), "L1", B(PadButtons.L1));
        Pill(dc, new Rect(330, 20, 110, 16), "R1", B(PadButtons.R1));

        dc.DrawGeometry(BodyFill, BodyPen, BodyGeo);

        // dokunmatik yüzey + share/options
        dc.DrawRoundedRectangle(B(PadButtons.Touchpad) ? Lit : IdleDeep, RingPen, new Rect(232, 52, 96, 50), 10, 10);
        Pill(dc, new Rect(196, 58, 28, 12), "", B(PadButtons.Share));
        Pill(dc, new Rect(336, 58, 28, 12), "", B(PadButtons.Options));
        Text(dc, "Create", new Point(210, 80), 9, B(PadButtons.Share));
        Text(dc, "Options", new Point(350, 80), 9, B(PadButtons.Options));

        // yön tuşları
        var d = s.Dpad;
        bool up = d is DpadDir.North or DpadDir.NorthEast or DpadDir.NorthWest;
        bool down = d is DpadDir.South or DpadDir.SouthEast or DpadDir.SouthWest;
        bool left = d is DpadDir.West or DpadDir.NorthWest or DpadDir.SouthWest;
        bool right = d is DpadDir.East or DpadDir.NorthEast or DpadDir.SouthEast;
        var dp = new Point(160, 100);
        dc.DrawRoundedRectangle(up ? Lit : Idle, null, new Rect(dp.X - 9, dp.Y - 32, 18, 22), 4, 4);
        dc.DrawRoundedRectangle(down ? Lit : Idle, null, new Rect(dp.X - 9, dp.Y + 10, 18, 22), 4, 4);
        dc.DrawRoundedRectangle(left ? Lit : Idle, null, new Rect(dp.X - 32, dp.Y - 9, 22, 18), 4, 4);
        dc.DrawRoundedRectangle(right ? Lit : Idle, null, new Rect(dp.X + 10, dp.Y - 9, 22, 18), 4, 4);

        // yüz tuşları
        var fc = new Point(400, 100);
        Face(dc, new Point(fc.X, fc.Y - 26), "△", B(PadButtons.Triangle));
        Face(dc, new Point(fc.X, fc.Y + 26), "✕", B(PadButtons.Cross));
        Face(dc, new Point(fc.X - 26, fc.Y), "□", B(PadButtons.Square));
        Face(dc, new Point(fc.X + 26, fc.Y), "○", B(PadButtons.Circle));

        // analoglar
        Stick(dc, new Point(222, 168), s.Lx, s.Ly, B(PadButtons.L3));
        Stick(dc, new Point(338, 168), s.Rx, s.Ry, B(PadButtons.R3));
        Text(dc, "L3", new Point(222, 214), 10, B(PadButtons.L3));
        Text(dc, "R3 · mouse", new Point(338, 214), 10, B(PadButtons.R3));

        // PS
        dc.DrawEllipse(B(PadButtons.PS) ? Lit : IdleDeep, RingPen, new Point(280, 150), 11, 11);
        Text(dc, "PS", new Point(280, 150), 8.5, B(PadButtons.PS));
    }

    private void Stick(DrawingContext dc, Point c, byte x, byte y, bool pressed)
    {
        const double r = 30;
        dc.DrawEllipse(IdleDeep, RingPen, c, r, r);
        double px = (x - 128) / 127.0 * (r - 9), py = (y - 128) / 127.0 * (r - 9);
        var dot = new Point(c.X + px, c.Y + py);
        if (Math.Abs(px) > 0.5 || Math.Abs(py) > 0.5) dc.DrawLine(TrailPen, c, dot);
        dc.DrawEllipse(pressed ? Lit : Idle, RingPen, dot, 16, 16);
        dc.DrawEllipse(StickDot, null, dot, 4, 4);
    }

    private void Trigger(DrawingContext dc, Rect r, byte v, string label)
    {
        dc.DrawRoundedRectangle(Idle, null, r, 5, 5);
        if (v > 0) dc.DrawRoundedRectangle(Lit, null, new Rect(r.X, r.Y, r.Width * v / 255.0, r.Height), 5, 5);
        Text(dc, label, new Point(r.X - 14, r.Y + r.Height / 2), 9.5, v > 0);
    }

    private void Pill(DrawingContext dc, Rect r, string label, bool on)
    {
        dc.DrawRoundedRectangle(on ? Lit : Idle, null, r, r.Height / 2, r.Height / 2);
        if (label.Length > 0) Text(dc, label, new Point(r.X + r.Width / 2, r.Y + r.Height / 2), 10, on);
    }

    private void Face(DrawingContext dc, Point c, string sym, bool on)
    {
        dc.DrawEllipse(on ? Lit : Idle, null, c, 13, 13);
        Text(dc, sym, c, 13, on);
    }

    private void Text(DrawingContext dc, string text, Point center, double size, bool lit)
    {
        var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Font, size,
            lit ? LabelLit : Label, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }
}
