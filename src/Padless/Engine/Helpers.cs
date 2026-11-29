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
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);

    private static readonly Dictionary<uint, string> NameCache = [];

    /// <summary>Pencerenin ait olduğu programın adı (ör. "chiaki").</summary>
    private static string ProcessName(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out uint pid);
        lock (NameCache)
        {
            if (NameCache.TryGetValue(pid, out var n)) return n;
            try { n = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; }
            catch { n = ""; }
            if (NameCache.Count > 512) NameCache.Clear();
            NameCache[pid] = n;
            return n;
        }
    }

    /// <summary>Remote Play penceresi mi? Başlığa değil program adına bakılır
    /// (başlığında "remote play" geçen başka pencereler yanlışlıkla eşleşmesin).</summary>
    private static bool Matches(nint hwnd, IReadOnlyList<string> keywords)
    {
        var name = ProcessName(hwnd).Replace(" ", "").Replace("-", "");
        if (name.Length == 0 || name.Equals("Padless", StringComparison.OrdinalIgnoreCase)) return false;
        foreach (var k in keywords)
        {
            var kk = k.Replace(" ", "").Replace("-", "");
            if (kk.Length > 0 && name.Contains(kk, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public static (nint Hwnd, string Title) Find(IReadOnlyList<string> keywords)
    {
        nint found = 0;
        string title = "";
        if (keywords.Count == 0) return (0, "");
        Native.EnumWindows((h, _) =>
        {
            if (!Native.IsWindowVisible(h)) return true;
            var t = Native.WindowTitle(h);
            if (t.Length == 0 || !Matches(h, keywords)) return true;
            found = h;
            title = t;
            return false;
        }, 0);
        return (found, title);
    }

    public static bool IsForeground(IReadOnlyList<string> keywords, out string title)
    {
        var h = Native.GetForegroundWindow();
        title = Native.WindowTitle(h);
        return h != 0 && Matches(h, keywords);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);

    private const uint SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;

    /// <summary>Pencereyi görünmez ama çalışır durumda tutmak için ekranın dışına taşır.</summary>
    public static void MoveOffscreen(nint hwnd)
    {
        if (hwnd == 0) return;
        if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
        int left = Native.GetSystemMetrics(76); // SM_XVIRTUALSCREEN
        SetWindowPos(hwnd, 0, left - 6000, 40, 640, 360, SWP_NOZORDER | SWP_NOACTIVATE);
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hwnd, out RECT r);

    /// <summary>Pencere ekranların dışında mı (Padless tarafından gizlenmiş mi)?</summary>
    public static bool IsOffscreen(nint hwnd)
    {
        if (hwnd == 0 || !GetWindowRect(hwnd, out var r)) return false;
        int left = Native.GetSystemMetrics(76); // SM_XVIRTUALSCREEN
        return r.Right < left;
    }

    /// <summary>Gizlenmiş pencereyi ana ekranın ortasına geri getirir.</summary>
    public static void Reveal(nint hwnd)
    {
        if (hwnd == 0) return;
        int w = 1280, h = 720;
        int sw = Native.GetSystemMetrics(Native.SM_CXSCREEN), sh = Native.GetSystemMetrics(Native.SM_CYSCREEN);
        SetWindowPos(hwnd, 0, (sw - w) / 2, (sh - h) / 2, w, h, SWP_NOZORDER);
        Focus(hwnd);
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
