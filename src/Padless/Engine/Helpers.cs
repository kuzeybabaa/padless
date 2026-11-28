using System.Collections.Concurrent;

namespace Padless.Engine;

/// <summary>Ekran PS5'teyken PC'yi göremezsin; durumu sesle bildirir.</summary>
public sealed class Beeper
{
    private readonly BlockingCollection<(int Freq, int Ms)[]> _q = new();
    public bool Enabled { get; set; } = true;

    public Beeper()
    {
        new Thread(() =>
        {
            foreach (var seq in _q.GetConsumingEnumerable())
                foreach (var (f, ms) in seq)
                    try { Console.Beep(f, ms); } catch { /* ses aygıtı yok */ }
        }) { IsBackground = true, Name = "Padless beeper" }.Start();
    }

    private void Play(params (int, int)[] seq)
    {
        if (Enabled) _q.Add(seq);
    }

    public void On() => Play((880, 80), (1320, 110));
    public void Off() => Play((660, 80), (440, 110));
    public void Warn() => Play((300, 140), (300, 140), (300, 140));
    public void Profile(int index) => Play(Enumerable.Repeat((1000, 60), index + 1).ToArray());
    /// <summary>Araca bindi: alçak-yüksek "vrum"; indi: yüksek-alçak.</summary>
    public void Vehicle(bool entered) => Play(entered ? [(500, 60), (750, 90)] : [(750, 60), (500, 90)]);
    public void Tick() => Play((900, 50));
}

/// <summary>"İşaretçi hassasiyetini artır" (fare ivmesi) ayarını geçici olarak kapatır.
/// Kayıt defterine yazılmaz; en kötü ihtimalle oturum kapanınca eski hâline döner.</summary>
public sealed class MouseAcceleration
{
    private readonly int[] _orig = new int[3];
    private bool _off;
    private readonly object _gate = new();

    public MouseAcceleration() => Native.SystemParametersInfoW(Native.SPI_GETMOUSE, 0, _orig, 0);

    public void Disable()
    {
        lock (_gate)
        {
            if (_off) return;
            Native.SystemParametersInfoW(Native.SPI_GETMOUSE, 0, _orig, 0);
            Native.SystemParametersInfoW(Native.SPI_SETMOUSE, 0, [0, 0, 0], 0);
            _off = true;
        }
    }

    public void Restore()
    {
        lock (_gate)
        {
            if (!_off) return;
            Native.SystemParametersInfoW(Native.SPI_SETMOUSE, 0, (int[])_orig.Clone(), 0);
            _off = false;
        }
    }
}

public static class RemotePlayWindow
{
    public static (nint Hwnd, string Title) Find(IReadOnlyList<string> keywords)
    {
        nint found = 0;
        string title = "";
        if (keywords.Count == 0) return (0, "");
        nint self = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
        Native.EnumWindows((h, _) =>
        {
            if (h == self || !Native.IsWindowVisible(h)) return true;
            var t = Native.WindowTitle(h);
            if (t.Length == 0 || t.Contains("Padless", StringComparison.OrdinalIgnoreCase)) return true;
            if (keywords.Any(k => t.Contains(k, StringComparison.OrdinalIgnoreCase)))
            {
                found = h;
                title = t;
                return false;
            }
            return true;
        }, 0);
        return (found, title);
    }

    public static bool IsForeground(IReadOnlyList<string> keywords, out string title)
    {
        title = Native.WindowTitle(Native.GetForegroundWindow());
        var t = title;
        return t.Length > 0 && !t.Contains("Padless", StringComparison.OrdinalIgnoreCase)
                            && keywords.Any(k => t.Contains(k, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Pencereyi öne getirir. Windows başka uygulamanın odak çalmasını engellediği için
    /// önce boş bir Alt basışı gönderilir (bilinen ve zararsız yöntem).</summary>
    public static bool Focus(nint hwnd)
    {
        if (hwnd == 0) return false;
        if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
        Native.keybd_event(Native.VK_MENU, 0, 0, 0);
        Native.keybd_event(Native.VK_MENU, 0, Native.KEYEVENTF_KEYUP, 0);
        return Native.SetForegroundWindow(hwnd);
    }
}
