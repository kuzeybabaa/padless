using System.Diagnostics;
using Padless.Core;

namespace Padless.Engine;

/// <summary>
/// Klavye/mouse'u yakalar ve sanal kontrolcüye yazar.
///
/// Gecikmeyi düşük tutmak için:
///  * Hook'lar arayüzden bağımsız, yüksek öncelikli kendi thread'inde çalışır
///    (arayüz meşgulken bile giriş bekletilmez).
///  * Çıkış thread'i her girişte anında uyandırılır; sabit aralık beklenmez.
///    Ayrıca mouse yumuşatması ve turbo için ~1 ms aralıkla kendiliğinden döner.
///  * Çıkış thread'i Windows'un "Games" multimedya önceliğiyle çalışır.
///  * Kontrolcüye sadece durum değiştiğinde yazılır.
/// </summary>
public sealed unsafe class InputEngine : IDisposable
{
    private sealed record Snapshot(
        Dictionary<string, List<KeyBinding>> Binds, MouseSettings Mouse, string ToggleKey, string ProfileKey,
        string[] Keywords, int TickHz, double WalkScale, bool DisableAccel, bool AutoFocus,
        bool RequireRemotePlay, bool AutoVehicle, string VehicleKey, int OnFootIdx, int VehicleIdx,
        string EmergencyKey, bool WatchOnPc);

    private readonly AppSettings _settings;
    private readonly ControllerOutput _output;
    private readonly Beeper _beeper = new();
    private readonly MouseAcceleration _accel = new();
    private volatile Snapshot _snap = null!;

    private readonly object _lock = new();
    private readonly Dictionary<string, double> _pressed = [];
    private readonly Dictionary<string, double> _wheelUntil = [];
    private readonly MouseFilter _mouse = new();
    private readonly AutoResetEvent _signal = new(false);
    private volatile bool _active, _capturing, _stop;
    private long _centerPacked;

    // yalnızca hook thread'inde kullanılır
    private readonly HashSet<string> _heldHotkeys = [];
    private readonly HashSet<string> _swallowUp = [];

    private Thread? _hookThread, _outThread;
    private uint _hookThreadId;
    private readonly Native.HookProc _kbProc, _msProc;
    private object _lastState = PadState.Neutral;

    // ---- arayüz için gerçek ölçümler (oyunu etkilemez)
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> _physical = new();
    private long _mouseMoves, _lastKbTick, _lastMouseTick;
    private double _pendingStamp;
    private double _lastMoveT, _moveIntervalEma = 0.001; // mouse raporları arası süre (sn)
    private readonly float[] _latency = new float[256];
    private int _latencyCount, _latencyPos;
    private readonly object _latLock = new();

    public event Action<bool>? ActiveChanged;
    public event Action<int>? ProfileCycled;
    public event Action<string>? KeyCaptured;
    public event Action<string>? Notice;
    /// <summary>Açma isteği reddedildi (ör. Remote Play açık değil).</summary>
    public event Action<string>? ActivationRefused;
    /// <summary>PC'de izlerken Alt+Tab ile çıkıldı (oyuna dönünce otomatik devam edilebilir).</summary>
    public event Action? AltTabbed;

    public bool IsActive => _active;
    public bool IsCapturing => _capturing;
    public PadState LastState => (PadState)_lastState;
    public ControllerOutput Output => _output;
    public Beeper Sound => _beeper;

    /// <summary>Şu an fiziksel olarak basılı tuşlar (Padless kapalıyken de; sadece arayüz için).</summary>
    public ICollection<string> PhysicalPressed => _physical.Keys;
    /// <summary>Toplam mouse hareket olayı sayısı (yenileme hızını ölçmek için).</summary>
    public long MouseMoveCount => Interlocked.Read(ref _mouseMoves);
    public long LastKeyboardTick => Interlocked.Read(ref _lastKbTick);
    public long LastMouseTick => Interlocked.Read(ref _lastMouseTick);

    /// <summary>Tuşa basılmasından sanal kontrolcünün güncellenmesine kadar geçen sürenin medyanı (ms).</summary>
    public double? MedianLatencyMs
    {
        get
        {
            float[] copy;
            lock (_latLock)
            {
                if (_latencyCount == 0) return null;
                copy = _latency.Take(_latencyCount).ToArray();
            }
            Array.Sort(copy);
            return copy[copy.Length / 2];
        }
    }

    private void Physical(string name, bool down, bool mouse)
    {
        if (down) _physical[name] = 1;
        else _physical.TryRemove(name, out _);
        if (mouse) Interlocked.Exchange(ref _lastMouseTick, Environment.TickCount64);
        else Interlocked.Exchange(ref _lastKbTick, Environment.TickCount64);
    }

    public InputEngine(AppSettings settings, ControllerOutput output)
    {
        _settings = settings;
        _output = output;
        _kbProc = KbProc;
        _msProc = MsProc;
        ApplySettings();
    }

    private static double Now() => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

    // ------------------------------------------------------------------ yaşam döngüsü
    public void Start()
    {
        var ready = new ManualResetEventSlim();
        string? error = null;
        _hookThread = new Thread(() =>
        {
            _hookThreadId = Native.GetCurrentThreadId();
            var hmod = Native.GetModuleHandleW(null);
            var kb = Native.SetWindowsHookExW(Native.WH_KEYBOARD_LL, _kbProc, hmod, 0);
            var ms = Native.SetWindowsHookExW(Native.WH_MOUSE_LL, _msProc, hmod, 0);
            if (kb == 0 || ms == 0) error = "Klavye/mouse yakalanamadı.";
            ready.Set();
            while (Native.GetMessageW(out _, 0, 0, 0) > 0) { }
            if (kb != 0) Native.UnhookWindowsHookEx(kb);
            if (ms != 0) Native.UnhookWindowsHookEx(ms);
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Padless input hooks" };
        _hookThread.Start();
        ready.Wait(3000);
        if (error is not null) Notice?.Invoke(error);

        _outThread = new Thread(OutputLoop)
            { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Padless controller output" };
        _outThread.Start();
    }

    public void Dispose()
    {
        SetActive(false, quiet: true);
        _stop = true;
        _signal.Set();
        _outThread?.Join(1000);
        if (_hookThreadId != 0) Native.PostThreadMessageW(_hookThreadId, Native.WM_QUIT, 0, 0);
        _hookThread?.Join(1000);
        _accel.Restore();
    }

    /// <summary>Arayüzde yapılan değişiklikleri motora uygular (anında, yeniden başlatmadan).</summary>
    public void ApplySettings()
    {
        var s = _settings;
        var prof = s.CurrentProfile.Clone();
        _beeper.Enabled = s.Sounds;
        _snap = new Snapshot(PadMapper.IndexBindings(prof), prof.Mouse, s.ToggleKey, s.ProfileKey,
            s.RemotePlayWindowKeywords.ToArray(), s.TickHz, s.WalkScale, s.DisableMouseAcceleration,
            s.AutoFocusRemotePlay, s.RequireRemotePlay, s.AutoVehicle, s.VehicleToggleKey,
            s.ProfileIndex(s.OnFootProfileName), s.ProfileIndex(s.VehicleProfileName), s.EmergencyKey, s.WatchOnPc);
        if (_active)
        {
            if (s.DisableMouseAcceleration) _accel.Disable();
            else _accel.Restore();
        }
        _signal.Set();
    }

    // ------------------------------------------------------------------ açma / kapama
    public void Toggle() => SetActive(!_active);

    public void SetActive(bool on, bool quiet = false)
    {
        if (on && !_output.IsConnected)
        {
            _beeper.Warn();
            Refuse("Sanal kontrolcü bağlı değil. Önce ViGEmBus sürücüsünü kurun (Ana Sayfa).");
            return;
        }
        if (on && _snap.RequireRemotePlay && RemotePlayWindow.Find(_snap.Keywords).Hwnd == 0)
        {
            // Remote Play yokken klavye/mouse'u kilitlemek kullanıcıyı PC'de mahsur bırakır.
            Refuse("Remote Play (chiaki-ng) açık değil, o yüzden başlatılmadı. Ana Sayfa'daki OYNA düğmesi her şeyi senin için açar.");
            return;
        }
        lock (_lock)
        {
            if (_active == on) return;
            _active = on;
            _pressed.Clear();
            _wheelUntil.Clear();
            _mouse.Clear();
        }
        var snap = _snap;
        if (on)
        {
            if (snap.DisableAccel) _accel.Disable();
            RefreshCenter();
        }
        else
        {
            _accel.Restore();
        }
        _signal.Set();
        if (quiet) return;

        ThreadPool.QueueUserWorkItem(state =>
        {
            if (on)
            {
                if (snap.AutoFocus && !RemotePlayWindow.IsForeground(snap.Keywords, out _))
                {
                    var (hwnd, _) = RemotePlayWindow.Find(snap.Keywords);
                    if (hwnd != 0)
                    {
                        RemotePlayWindow.Focus(hwnd);
                        Thread.Sleep(60);
                    }
                }
                if (RemotePlayWindow.IsForeground(snap.Keywords, out var title))
                {
                    _beeper.On();
                }
                else
                {
                    _beeper.Warn();
                    Notice?.Invoke(string.IsNullOrEmpty(title)
                        ? "Remote Play penceresi bulunamadı. chiaki-ng açık mı?"
                        : $"Öndeki pencere Remote Play değil: \"{title}\". Remote Play penceresine tıklayıp tekrar açın.");
                }
            }
            else
            {
                _beeper.Off();
            }
            ActiveChanged?.Invoke(on);
        });
    }

    private void Refuse(string msg)
    {
        _beeper.Warn();
        ThreadPool.QueueUserWorkItem(_ =>
        {
            Notice?.Invoke(msg);
            ActivationRefused?.Invoke(msg);
        });
    }

    public void BeginCapture() => _capturing = true;
    public void CancelCapture() => _capturing = false;

    private void RefreshCenter()
    {
        int cx = Native.GetSystemMetrics(Native.SM_CXSCREEN) / 2;
        int cy = Native.GetSystemMetrics(Native.SM_CYSCREEN) / 2;
        Interlocked.Exchange(ref _centerPacked, ((long)cx << 32) | (uint)cy);
        if (_active) Native.SetCursorPos(cx, cy);
    }

    private (int X, int Y) Center()
    {
        long p = Interlocked.Read(ref _centerPacked);
        return ((int)(p >> 32), (int)(p & 0xFFFFFFFF));
    }

    private void CycleProfile()
    {
        var s = _settings;
        if (s.Profiles.Count == 0) return;
        SwitchProfile((s.ActiveProfile + 1) % s.Profiles.Count);
        _beeper.Profile(s.ActiveProfile);
    }

    private void SwitchProfile(int idx)
    {
        var s = _settings;
        if (idx < 0 || idx >= s.Profiles.Count) return;
        s.ActiveProfile = idx;
        ApplySettings();
        ThreadPool.QueueUserWorkItem(_ => ProfileCycled?.Invoke(idx));
    }

    /// <summary>Araca bin/in tuşuna yeni basıldığında yaya ↔ araç profilini değiştirir.</summary>
    private void OnNewPress(string name)
    {
        var snap = _snap;
        if (!snap.AutoVehicle || name != snap.VehicleKey) return;
        int next = VehicleSwitch.Next(_settings.ActiveProfile, snap.OnFootIdx, snap.VehicleIdx);
        if (next < 0) return;
        SwitchProfile(next);
        _beeper.Vehicle(next == snap.VehicleIdx);
    }

    // ------------------------------------------------------------------ hook'lar
    /// <summary>Yakalama ve kısayol tuşları. true dönerse olay yutulur.</summary>
    private bool HandleCommon(string name, bool down)
    {
        if (!down && _swallowUp.Remove(name)) return true;

        if (_capturing && down)
        {
            _capturing = false;
            if (name is not (InputKeys.WheelUp or InputKeys.WheelDown)) _swallowUp.Add(name);
            ThreadPool.QueueUserWorkItem(_ => KeyCaptured?.Invoke(name));
            return true;
        }

        var snap = _snap;
        if (name != snap.ToggleKey && name != snap.ProfileKey) return false;
        if (!down)
        {
            _heldHotkeys.Remove(name);
            return true;
        }
        if (!_heldHotkeys.Add(name)) return true; // basılı tutma tekrarı
        if (name == snap.ToggleKey) SetActive(!_active);
        else CycleProfile();
        return true;
    }

    private void SetInput(string name, bool down)
    {
        bool fresh = false;
        lock (_lock)
        {
            double t = Now();
            if (down) fresh = _pressed.TryAdd(name, t);
            else _pressed.Remove(name);
            if (_pendingStamp == 0) _pendingStamp = t;
        }
        _signal.Set();
        if (fresh) OnNewPress(name);
    }

    private nint KbProc(int nCode, nint wParam, nint lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                var kb = (Native.KBDLLHOOKSTRUCT*)lParam;
                if ((kb->flags & Native.LLKHF_INJECTED) == 0)
                {
                    bool down = wParam is Native.WM_KEYDOWN or Native.WM_SYSKEYDOWN;
                    if (InputKeys.NameByVk.TryGetValue((int)kb->vkCode, out var name))
                    {
                        Physical(name, down, false);
                        if (HandleCommon(name, down)) return 1;
                        if (_active && down && name == "TAB" && _snap.WatchOnPc && _physical.ContainsKey("LALT"))
                        {
                            // PC'de izlerken Alt+Tab: kontrolü bırak ve Windows'un pencere değiştiricisini aç.
                            // Alt tuşunun basılışı daha önce yutulduğu için Alt+Tab'ı kendimiz gönderiyoruz;
                            // kullanıcı Alt'ı bırakınca (artık yutulmaz) geçiş tamamlanır.
                            SetActive(false, quiet: true);
                            _beeper.Off();
                            ThreadPool.QueueUserWorkItem(_ =>
                            {
                                Native.keybd_event(Native.VK_MENU, 0, 0, 0);
                                Native.keybd_event(Native.VK_TAB, 0, 0, 0);
                                Native.keybd_event(Native.VK_TAB, 0, Native.KEYEVENTF_KEYUP, 0);
                                ActiveChanged?.Invoke(false);
                                AltTabbed?.Invoke();
                            });
                            return 1;
                        }
                        if (_active)
                        {
                            SetInput(name, down);
                            return 1;
                        }
                    }
                    else if (_active || _capturing)
                    {
                        return 1; // açıkken hiçbir tuş PC'ye gitmez
                    }
                }
            }
        }
        catch
        {
            // hook içinde asla istisna fırlatma; Windows hook'u düşürür
        }
        return Native.CallNextHookEx(0, nCode, wParam, lParam);
    }

    private nint MsProc(int nCode, nint wParam, nint lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                var ms = (Native.MSLLHOOKSTRUCT*)lParam;
                if ((ms->flags & Native.LLMHF_INJECTED) != 0)
                    return Native.CallNextHookEx(0, nCode, wParam, lParam);

                int msg = (int)wParam;
                string? button = msg switch
                {
                    Native.WM_LBUTTONDOWN or Native.WM_LBUTTONUP => InputKeys.LMB,
                    Native.WM_RBUTTONDOWN or Native.WM_RBUTTONUP => InputKeys.RMB,
                    Native.WM_MBUTTONDOWN or Native.WM_MBUTTONUP => InputKeys.MMB,
                    Native.WM_XBUTTONDOWN or Native.WM_XBUTTONUP =>
                        ((ms->mouseData >> 16) & 0xFFFF) == 1 ? InputKeys.MB4 : InputKeys.MB5,
                    _ => null,
                };

                if (button is not null)
                {
                    bool down = msg is Native.WM_LBUTTONDOWN or Native.WM_RBUTTONDOWN or Native.WM_MBUTTONDOWN
                        or Native.WM_XBUTTONDOWN;
                    Physical(button, down, true);
                    if (HandleCommon(button, down)) return 1;
                    if (_active)
                    {
                        SetInput(button, down);
                        return 1;
                    }
                }
                else if (msg == Native.WM_MOUSEWHEEL)
                {
                    short delta = (short)((ms->mouseData >> 16) & 0xFFFF);
                    string name = delta > 0 ? InputKeys.WheelUp : InputKeys.WheelDown;
                    if (HandleCommon(name, true)) return 1;
                    if (_active)
                    {
                        double now = Now();
                        lock (_lock)
                        {
                            _wheelUntil[name] = now + 0.08;
                            _pressed.TryAdd(name, now);
                        }
                        _signal.Set();
                        return 1;
                    }
                }
                else if (msg == Native.WM_MOUSEMOVE && !_active)
                {
                    Interlocked.Increment(ref _mouseMoves);
                    Interlocked.Exchange(ref _lastMouseTick, Environment.TickCount64);
                }
                else if (_active && msg == Native.WM_MOUSEMOVE)
                {
                    Interlocked.Increment(ref _mouseMoves);
                    var (cx, cy) = Center();
                    int dx = ms->pt.X - cx, dy = ms->pt.Y - cy;
                    if (dx != 0 || dy != 0)
                    {
                        lock (_lock)
                        {
                            double t = Now();
                            double gap = t - _lastMoveT;
                            if (gap is > 0 and < 0.05) _moveIntervalEma = _moveIntervalEma * 0.92 + gap * 0.08;
                            _lastMoveT = t;
                            _mouse.Add(t, dx, dy);
                            if (_pendingStamp == 0) _pendingStamp = t;
                        }
                        _signal.Set();
                    }
                    return 1; // imleç yerinde kalır
                }
                else if (_active)
                {
                    return 1;
                }
            }
        }
        catch
        {
            // yok say
        }
        return Native.CallNextHookEx(0, nCode, wParam, lParam);
    }

    private void RecordLatency(double ms)
    {
        lock (_latLock)
        {
            _latency[_latencyPos] = (float)ms;
            _latencyPos = (_latencyPos + 1) % _latency.Length;
            if (_latencyCount < _latency.Length) _latencyCount++;
        }
    }

    // ------------------------------------------------------------------ çıkış
    private void OutputLoop()
    {
        nint av = 0;
        try
        {
            uint idx = 0;
            av = Native.AvSetMmThreadCharacteristicsW("Games", ref idx);
        }
        catch
        {
            // avrt yoksa normal öncelikle devam
        }
        Native.timeBeginPeriod(1);

        var acts = new HashSet<PadAction>();
        var expired = new List<string>(4);
        var last = PadState.Neutral;
        bool first = true;
        double nextCenter = 0;
        try
        {
            while (!_stop)
            {
                var snap = _snap;
                bool active = _active;
                _signal.WaitOne(active ? Math.Max(1, 1000 / Math.Max(1, snap.TickHz)) : 100);
                if (_stop) break;

                PadState st;
                double stamp = 0;
                if (_active)
                {
                    double now = Now();
                    (double Vx, double Vy) v;
                    lock (_lock)
                    {
                        if (_wheelUntil.Count > 0)
                        {
                            expired.Clear();
                            foreach (var (k, until) in _wheelUntil)
                                if (now >= until) expired.Add(k);
                            foreach (var k in expired)
                            {
                                _wheelUntil.Remove(k);
                                _pressed.Remove(k);
                            }
                        }
                        if (_pressed.TryGetValue(snap.EmergencyKey, out var heldSince) && now - heldSince > 2.0)
                        {
                            _pressed.Remove(snap.EmergencyKey);
                            ThreadPool.QueueUserWorkItem(_ => SetActive(false));
                        }
                        PadMapper.ActiveActions(_pressed, snap.Binds, now, acts);
                        // pencere en az ayar kadar; mouse yavaş raporluyorsa (125/250 Hz) iki rapor aralığını kapsar,
                        // böylece analog raporlar arasında sıfıra düşüp titremez.
                        double window = Math.Clamp(Math.Max(snap.Mouse.SmoothingMs / 1000.0, _moveIntervalEma * 2.2), 0.001, 0.04);
                        v = _mouse.Velocity(now, window);
                        stamp = _pendingStamp;
                        _pendingStamp = 0;
                    }
                    var stick = PadMapper.StickFromVelocity(v.Vx, v.Vy, snap.Mouse);
                    st = PadMapper.Compute(acts, stick, snap.WalkScale);
                    if (now >= nextCenter)
                    {
                        RefreshCenter(); // ekran çözünürlüğü değişirse
                        nextCenter = now + 1.0;
                    }
                }
                else
                {
                    st = PadState.Neutral;
                }

                if (first || st != last)
                {
                    _output.Submit(st);
                    last = st;
                    first = false;
                    _lastState = st;
                    if (stamp > 0) RecordLatency((Now() - stamp) * 1000.0);
                }
            }
        }
        finally
        {
            _output.Submit(PadState.Neutral);
            _lastState = PadState.Neutral;
            Native.timeEndPeriod(1);
            if (av != 0) Native.AvRevertMmThreadCharacteristics(av);
        }
    }
}
