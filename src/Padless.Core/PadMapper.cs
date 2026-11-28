namespace Padless.Core;

[Flags]
public enum PadButtons : uint
{
    None = 0,
    Cross = 1 << 0, Circle = 1 << 1, Square = 1 << 2, Triangle = 1 << 3,
    L1 = 1 << 4, R1 = 1 << 5, L2 = 1 << 6, R2 = 1 << 7, L3 = 1 << 8, R3 = 1 << 9,
    Share = 1 << 10, Options = 1 << 11, PS = 1 << 12, Touchpad = 1 << 13,
}

public enum DpadDir { None, North, NorthEast, East, SouthEast, South, SouthWest, West, NorthWest }

/// <summary>Sanal kontrolcünün bir anlık durumu. Analoglar 0-255, 128 orta, Y için 0 yukarı.</summary>
public readonly record struct PadState(
    PadButtons Buttons, DpadDir Dpad, byte L2, byte R2, byte Lx, byte Ly, byte Rx, byte Ry)
{
    public static readonly PadState Neutral = new(PadButtons.None, DpadDir.None, 0, 0, 128, 128, 128, 128);
}

/// <summary>Son birkaç milisaniyedeki mouse hareketinden hız hesaplar. Thread-safe değildir.</summary>
public sealed class MouseFilter
{
    private readonly (double T, int Dx, int Dy)[] _buf = new (double, int, int)[4096];
    private int _head, _count;

    public void Add(double t, int dx, int dy)
    {
        _buf[(_head + _count) % _buf.Length] = (t, dx, dy);
        if (_count < _buf.Length) _count++;
        else _head = (_head + 1) % _buf.Length;
    }

    public void Clear() => _head = _count = 0;

    public bool IsEmpty => _count == 0;

    /// <summary>Sayım/saniye cinsinden hız.</summary>
    public (double Vx, double Vy) Velocity(double now, double windowS)
    {
        double cutoff = now - windowS;
        while (_count > 0 && _buf[_head].T < cutoff)
        {
            _head = (_head + 1) % _buf.Length;
            _count--;
        }
        if (_count == 0) return (0, 0);
        long sx = 0, sy = 0;
        for (int i = 0; i < _count; i++)
        {
            var e = _buf[(_head + i) % _buf.Length];
            sx += e.Dx;
            sy += e.Dy;
        }
        return (sx / windowS, sy / windowS);
    }
}

public static class PadMapper
{
    /// <summary>Mouse hızını (sayım/sn, ekran yönü, y aşağı +) analog değerine (-1..1) çevirir.</summary>
    public static (double X, double Y) StickFromVelocity(double vx, double vy, MouseSettings m)
    {
        vy *= m.YMultiplier * (m.InvertY ? -1 : 1);
        double speed = Math.Sqrt(vx * vx + vy * vy);
        if (speed < 1e-6) return (0, 0);
        double raw = m.Sensitivity * speed / 1000.0;
        double mag = Math.Pow(Math.Min(1.0, raw), m.Curve);
        mag = Math.Min(1.0, m.AntiDeadzone + (1.0 - m.AntiDeadzone) * mag);
        return (vx / speed * mag, vy / speed * mag);
    }

    /// <summary>Basılı girişlerden (giriş adı -> basılma zamanı) o an aktif eylemleri çıkarır.</summary>
    public static HashSet<PadAction> ActiveActions(
        Dictionary<string, double> pressed, IReadOnlyDictionary<string, List<KeyBinding>> binds, double now,
        HashSet<PadAction>? into = null)
    {
        var acts = into ?? new HashSet<PadAction>();
        acts.Clear();
        foreach (var (input, t0) in pressed)
        {
            if (!binds.TryGetValue(input, out var list)) continue;
            foreach (var b in list)
            {
                if (b.HoldKey.Length > 0 && pressed.ContainsKey(b.HoldKey) == b.WhenNotHeld)
                    continue; // koşul tutmadı (ör. nişan alırken / almıyorken)
                if (b.TurboHz > 0 && ((long)((now - t0) * b.TurboHz * 2) & 1) == 1)
                    continue; // turbo'nun "bırak" yarısı
                acts.Add(b.Action);
            }
        }
        return acts;
    }

    public static Dictionary<string, List<KeyBinding>> IndexBindings(Profile p)
    {
        var d = new Dictionary<string, List<KeyBinding>>();
        foreach (var b in p.Bindings)
        {
            if (!d.TryGetValue(b.Key, out var list)) d[b.Key] = list = [];
            list.Add(b);
        }
        return d;
    }

    private static readonly (PadAction A, PadButtons B)[] ButtonMap =
    [
        (PadAction.Cross, PadButtons.Cross), (PadAction.Circle, PadButtons.Circle),
        (PadAction.Square, PadButtons.Square), (PadAction.Triangle, PadButtons.Triangle),
        (PadAction.L1, PadButtons.L1), (PadAction.R1, PadButtons.R1),
        (PadAction.L2, PadButtons.L2), (PadAction.R2, PadButtons.R2),
        (PadAction.L3, PadButtons.L3), (PadAction.R3, PadButtons.R3),
        (PadAction.Share, PadButtons.Share), (PadAction.Options, PadButtons.Options),
        (PadAction.PS, PadButtons.PS), (PadAction.Touchpad, PadButtons.Touchpad),
    ];

    public static PadState Compute(ISet<PadAction> acts, (double X, double Y) mouse, double walkScale)
    {
        double D(PadAction a) => acts.Contains(a) ? 1.0 : 0.0;

        var (lx, ly) = ClampCircle(D(PadAction.LsRight) - D(PadAction.LsLeft), D(PadAction.LsDown) - D(PadAction.LsUp));
        if (acts.Contains(PadAction.Walk)) { lx *= walkScale; ly *= walkScale; }

        var (rx, ry) = ClampCircle(
            D(PadAction.RsRight) - D(PadAction.RsLeft) + mouse.X,
            D(PadAction.RsDown) - D(PadAction.RsUp) + mouse.Y);

        int dx = (int)(D(PadAction.DpadRight) - D(PadAction.DpadLeft));
        int dy = (int)(D(PadAction.DpadDown) - D(PadAction.DpadUp));
        var dpad = (dx, dy) switch
        {
            (0, -1) => DpadDir.North, (1, -1) => DpadDir.NorthEast, (1, 0) => DpadDir.East,
            (1, 1) => DpadDir.SouthEast, (0, 1) => DpadDir.South, (-1, 1) => DpadDir.SouthWest,
            (-1, 0) => DpadDir.West, (-1, -1) => DpadDir.NorthWest, _ => DpadDir.None,
        };

        var buttons = PadButtons.None;
        foreach (var (a, b) in ButtonMap)
            if (acts.Contains(a)) buttons |= b;

        return new PadState(buttons, dpad,
            acts.Contains(PadAction.L2) ? (byte)255 : (byte)0,
            acts.Contains(PadAction.R2) ? (byte)255 : (byte)0,
            Axis(lx), Axis(ly), Axis(rx), Axis(ry));
    }

    public static byte Axis(double v) => (byte)Math.Clamp(Math.Round(128 + v * 127), 0, 255);

    private static (double, double) ClampCircle(double x, double y)
    {
        double m = Math.Sqrt(x * x + y * y);
        return m > 1.0 ? (x / m, y / m) : (x, y);
    }
}
