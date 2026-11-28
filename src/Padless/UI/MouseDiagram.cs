using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Padless.Core;

namespace Padless.UI;

/// <summary>Tıklanabilir mouse çizimi: sol/sağ tık, tekerlek (yukarı/tık/aşağı) ve yan tuşlar.</summary>
public sealed class MouseDiagram : FrameworkElement
{
    private const double W = 150, H = 230;
    private readonly (string Name, Geometry Geo)[] _regions;
    private readonly Geometry _body;
    private string? _hover;

    public IReadOnlyDictionary<string, KeyInfo> Assignments { get; set; } = new Dictionary<string, KeyInfo>();
    public string? Selected { get; set; }
    public ICollection<string> Pressed { get; set; } = [];
    public event Action<string>? RegionClicked;

    public MouseDiagram()
    {
        Width = W;
        Height = H;
        Cursor = Cursors.Hand;
        _body = new RectangleGeometry(new Rect(14, 6, 122, 218), 61, 74);
        _body.Freeze();
        var top = new Rect(14, 6, 122, 92);
        var left = new CombinedGeometry(GeometryCombineMode.Intersect, _body, new RectangleGeometry(new Rect(top.X, top.Y, 60, top.Height)));
        var right = new CombinedGeometry(GeometryCombineMode.Intersect, _body, new RectangleGeometry(new Rect(77, top.Y, 59, top.Height)));
        _regions =
        [
            (InputKeys.LMB, left),
            (InputKeys.RMB, right),
            (InputKeys.WheelUp, new RectangleGeometry(new Rect(66, 22, 18, 16), 5, 5)),
            (InputKeys.MMB, new RectangleGeometry(new Rect(66, 40, 18, 16), 3, 3)),
            (InputKeys.WheelDown, new RectangleGeometry(new Rect(66, 58, 18, 16), 5, 5)),
            (InputKeys.MB5, new RectangleGeometry(new Rect(9, 108, 9, 26), 3, 3)),
            (InputKeys.MB4, new RectangleGeometry(new Rect(9, 138, 9, 26), 3, 3)),
        ];
        foreach (var r in _regions) r.Geo.Freeze();
    }

    public void Refresh() => InvalidateVisual();

    private static readonly Brush BodyFill = new LinearGradientBrush(Ui.C("#25252E"), Ui.C("#16161C"), 90);
    private static readonly Pen BodyPen = new(Ui.B("#34343F"), 1.2);
    private static readonly Pen SplitPen = new(Ui.B("#0B0B0F"), 2);
    private static readonly Brush Idle = Ui.B("#00FFFFFF");
    private static readonly Brush Hover = Ui.B("#14FFFFFF");
    private static readonly Brush Assigned = Ui.B("#227B6BFF");
    private static readonly Brush Sel = Ui.B("#557B6BFF");
    private static readonly Brush Press = Ui.B("#AA7B6BFF");
    private static readonly Brush WheelFill = Ui.B("#0E0E12");
    private static readonly Pen SelPen = new(Ui.B("#9B8FFF"), 1.6);

    static MouseDiagram()
    {
        BodyFill.Freeze();
        BodyPen.Freeze();
        SplitPen.Freeze();
        SelPen.Freeze();
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, W, H));
        dc.DrawGeometry(BodyFill, BodyPen, _body);
        dc.DrawLine(SplitPen, new Point(75, 7), new Point(75, 98));
        dc.DrawLine(SplitPen, new Point(15, 98), new Point(135, 98));
        dc.DrawRoundedRectangle(WheelFill, null, new Rect(63, 18, 24, 60), 9, 9);
        foreach (var (name, geo) in _regions)
        {
            bool pressed = Pressed.Contains(name);
            bool sel = name == Selected;
            Brush fill = pressed ? Press : sel ? Sel : name == _hover ? Hover : Assignments.ContainsKey(name) ? Assigned : Idle;
            dc.DrawGeometry(fill, sel ? SelPen : null, geo);
        }
        // tekerlek çizgileri
        dc.DrawLine(SplitPen, new Point(67, 39), new Point(83, 39));
        dc.DrawLine(SplitPen, new Point(67, 57), new Point(83, 57));
    }

    private string? HitTest(Point p)
    {
        foreach (var (name, geo) in _regions.Reverse())
            if (geo.FillContains(p)) return name;
        return null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var n = HitTest(e.GetPosition(this));
        if (n == _hover) return;
        _hover = n;
        Cursor = n is null ? Cursors.Arrow : Cursors.Hand;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        _hover = null;
        InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (HitTest(e.GetPosition(this)) is { } n) RegionClicked?.Invoke(n);
    }
}
