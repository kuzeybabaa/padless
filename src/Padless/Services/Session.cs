using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using Padless.Core;
using Padless.Engine;
using Padless.Views;

namespace Padless.Services;

/// <summary>Bir hazırlık adımının durumu (Ana Sayfa'daki kontrol listesi).</summary>
public enum StepState { Ok, Missing, Working, Unknown }

/// <summary>
/// "OYNA" akışı: sürücü → chiaki-ng → PS5'e bağlan → geri sayım → klavye/mouse PS5'e.
/// Ayrıca ekran şeridini (overlay) ve güvenlik bekçisini yönetir.
/// </summary>
public sealed class Session : INotifyPropertyChanged
{
    private readonly AppState _s;
    private OverlayWindow? _overlay;
    private readonly DispatcherTimer _watchdog = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private DateTime _lastRefocus = DateTime.MinValue, _lastHide = DateTime.MinValue;
    private CancellationTokenSource? _playCts;

    public event PropertyChangedEventHandler? PropertyChanged;

    // ---- hazırlık durumu
    public StepState DriverState { get; private set; } = StepState.Unknown;
    public StepState ChiakiState { get; private set; } = StepState.Unknown;
    public StepState Ps5RegisteredState { get; private set; } = StepState.Unknown;
    public StepState Ps5NetworkState { get; private set; } = StepState.Unknown;
    public string ChiakiText { get; private set; } = "";
    public string Ps5RegisteredText { get; private set; } = "";
    public string Ps5NetworkText { get; private set; } = "";
    public string? ChiakiExe { get; private set; }
    public string? Ps5Nickname { get; private set; }
    public string? Ps5Host { get; private set; }
    public bool Ps5Awake { get; private set; }

    /// <summary>OYNA akışının o anki adımı (boşsa çalışmıyor).</summary>
    public string Busy { get; private set; } = "";
    public bool IsBusy => Busy.Length > 0;

    public Session(AppState s)
    {
        _s = s;
        _watchdog.Tick += (_, _) => Watch();
        _watchdog.Start();
        s.Engine.ActiveChanged += on => Ui(() => OnActiveChanged(on));
        s.Engine.ProfileCycled += _ => Ui(OnProfileChanged);
        s.Engine.AltTabbed += () => Ui(() => _wasForeground = false);
        s.Engine.ActivationRefused += msg => Ui(() =>
            Overlay()?.ShowMessage("Başlatılmadı", msg, OverlayWindow.Red, 5000));
    }

    private static void Ui(Action a) => Application.Current?.Dispatcher.BeginInvoke(a);

    private OverlayWindow? Overlay()
    {
        if (!_s.Settings.ShowOverlay || !_s.HooksEnabled) return null;
        return _overlay ??= new OverlayWindow();
    }

    // ------------------------------------------------------------------ hazırlık
    public async Task RefreshAsync(bool scanNetwork = true)
    {
        DriverState = _s.Output.IsConnected ? StepState.Ok : StepState.Missing;

        ChiakiExe = Chiaki.FindExe(_s.Settings.ChiakiPath);
        ChiakiState = ChiakiExe is null ? StepState.Missing : StepState.Ok;
        ChiakiText = ChiakiExe is null ? "Kurulu değil" : "Kurulu";

        var cfg = Chiaki.ReadConfig();
        Ps5Nickname = cfg.RegisteredNicknames.FirstOrDefault();
        Ps5RegisteredState = Ps5Nickname is null ? StepState.Missing : StepState.Ok;
        Ps5RegisteredText = Ps5Nickname is null
            ? "chiaki-ng'de henüz kayıtlı PS5 yok"
            : $"Kayıtlı: {Ps5Nickname}";

        var manual = string.IsNullOrWhiteSpace(_s.Settings.Ps5Address)
            ? cfg.ManualHosts.ToList()
            : [_s.Settings.Ps5Address];
        Ps5Host = manual.FirstOrDefault() ?? Ps5Host;
        Notify();

        if (!scanNetwork) return;
        Ps5NetworkState = StepState.Working;
        Ps5NetworkText = "Ağda aranıyor...";
        Notify();
        var found = await Ps5Discovery.FindAsync(manual);
        var ps5 = found.FirstOrDefault(f => manual.Contains(f.Address)) ?? found.FirstOrDefault();
        if (ps5 is not null)
        {
            Ps5Host = ps5.Address;
            Ps5Awake = ps5.Awake;
            Ps5NetworkState = ps5.Awake ? StepState.Ok : StepState.Missing;
            Ps5NetworkText = ps5.Awake
                ? $"Açık — {ps5.Address}"
                : $"Uyku modunda — {ps5.Address}. PS5'i aç (ya da chiaki-ng'den uyandır).";
        }
        else
        {
            Ps5Awake = false;
            Ps5NetworkState = StepState.Missing;
            Ps5NetworkText = Ps5Host is null
                ? "Bulunamadı. PS5 açık ve aynı ağda mı?"
                : $"Yanıt vermiyor ({Ps5Host}). PS5 açık mı?";
        }
        Notify();
    }

    /// <summary>PS5'e son ölçülen ping (ms); yanıt yoksa null.</summary>
    public long? PingMs { get; private set; }

    public async Task PingAsync()
    {
        long? result = null;
        if (Ps5Host is { } host)
        {
            try
            {
                using var ping = new System.Net.NetworkInformation.Ping();
                var r = await ping.SendPingAsync(host, 800);
                if (r.Status == System.Net.NetworkInformation.IPStatus.Success) result = r.RoundtripTime;
            }
            catch
            {
                // ağ yok
            }
        }
        if (result == PingMs) return;
        PingMs = result;
        Notify();
    }

    public bool AllReady =>
        DriverState == StepState.Ok && ChiakiState == StepState.Ok && Ps5RegisteredState == StepState.Ok;

    // ------------------------------------------------------------------ OYNA
    private System.Diagnostics.Process? _chiaki;

    /// <summary>Tek düğmeyle her şeyi açar ve klavye/mouse'u PS5'e verir. chiaki-ng arka planda, gizli çalışır.</summary>
    public async Task PlayAsync()
    {
        if (_s.Engine.IsActive || IsBusy) return;
        _playCts = new CancellationTokenSource();
        var ct = _playCts.Token;
        try
        {
            // 1) sürücü
            if (!_s.Output.IsConnected && !_s.RetryDriver())
            {
                Fail("Sanal kontrolcü sürücüsü (ViGEmBus) yok. Kurulum açılıyor; bitince bilgisayarı yeniden başlat.");
                _s.InstallDriver();
                return;
            }

            var keywords = _s.Settings.RemotePlayWindowKeywords;
            if (RemotePlayWindow.Find(keywords).Hwnd == 0)
            {
                // 2) chiaki-ng ve PS5 kaydı
                SetBusy("Hazırlık kontrol ediliyor…");
                await RefreshAsync();
                if (ChiakiExe is null)
                {
                    Fail("chiaki-ng kurulu değil. Genel Bakış'taki Remote Play kartından \"Otomatik kur\"a bas.");
                    return;
                }
                if (Ps5Nickname is null)
                {
                    Chiaki.StartGui(ChiakiExe);
                    Fail("PS5'ini bir kez kaydetmen gerekiyor: açılan pencerede PSN ile giriş yap ve PS5'teki Cihaz Bağla kodunu gir. Sonra tekrar Oyna'ya bas.");
                    return;
                }
                if (Ps5Host is null)
                {
                    Fail("PS5 ağda bulunamadı. PS5'in açık (ya da dinlenme modunda) ve aynı ağda olduğundan emin ol.");
                    return;
                }

                // 3) uykudaysa uyandır
                if (!Ps5Awake)
                {
                    SetBusy("PS5 uyandırılıyor…");
                    Overlay()?.ShowMessage("PS5 uyandırılıyor…", $"{Ps5Nickname} · {Ps5Host}", OverlayWindow.Amber);
                    await Chiaki.WakeAsync(ChiakiExe, Ps5Nickname, Ps5Host);
                    var wakeUntil = DateTime.Now.AddSeconds(45);
                    while (DateTime.Now < wakeUntil)
                    {
                        await Task.Delay(2000, ct);
                        var f = await Ps5Discovery.FindAsync([Ps5Host], 900);
                        if (f.FirstOrDefault(x => x.Address == Ps5Host) is { Awake: true })
                        {
                            Ps5Awake = true;
                            break;
                        }
                    }
                    if (!Ps5Awake)
                    {
                        Fail("PS5 uyanmadı. PS5'i elle açıp tekrar Oyna'ya bas.");
                        return;
                    }
                    await Task.Delay(3000, ct); // Remote Play servisinin hazırlanması için
                }

                // 4) PS5'e bağlan (chiaki-ng gizli)
                SetBusy($"PS5'e bağlanılıyor ({Ps5Host})…");
                Overlay()?.ShowMessage("PS5'e bağlanılıyor…", $"{Ps5Nickname} · {Ps5Host}", OverlayWindow.Amber);
                _chiaki = Chiaki.StartStream(ChiakiExe, Ps5Nickname, Ps5Host, _s.Settings.WatchOnPc && _s.Settings.ChiakiFullscreen);
                var until = DateTime.Now.AddSeconds(30);
                nint win = 0;
                while ((win = RemotePlayWindow.Find(keywords).Hwnd) == 0)
                {
                    if (_chiaki is { HasExited: true } || DateTime.Now > until)
                    {
                        Fail("PS5'e bağlanılamadı. PS5 açık mı, Uzaktan Oynatma etkin mi? Aynı ağda olduğunuzdan emin ol.");
                        return;
                    }
                    await Task.Delay(150, ct);
                }
                if (_s.Settings.HideChiaki) RemotePlayWindow.MoveOffscreen(win);

                // bağlantının oturmasını bekle; bu sürede chiaki-ng kapanırsa bağlantı kurulamamıştır
                for (int i = 0; i < 25; i++)
                {
                    await Task.Delay(100, ct);
                    if (_chiaki is { HasExited: true })
                    {
                        Fail("PS5 bağlantıyı reddetti ya da yanıt vermedi. PS5'te Uzaktan Oynatma'nın etkin olduğunu kontrol et.");
                        return;
                    }
                    if (_s.Settings.HideChiaki && RemotePlayWindow.Find(keywords).Hwnd is var h && h != 0) RemotePlayWindow.MoveOffscreen(h);
                }
            }
            else if (_s.Settings.HideChiaki)
            {
                RemotePlayWindow.MoveOffscreen(RemotePlayWindow.Find(keywords).Hwnd);
            }
            else if (RemotePlayWindow.IsOffscreen(RemotePlayWindow.Find(keywords).Hwnd))
            {
                RemotePlayWindow.Reveal(RemotePlayWindow.Find(keywords).Hwnd); // önceden gizlenmişse geri getir
            }

            // 5) geri sayım
            int n = Math.Clamp(_s.Settings.CountdownSeconds, 0, 10);
            for (int i = n; i > 0; i--)
            {
                if (_s.Engine.IsActive) break; // kullanıcı F8'le erken açtı
                SetBusy($"{i} saniye sonra klavye ve mouse PS5'e geçiyor…");
                Overlay()?.ShowMessage($"{i}…", $"Klavye ve mouse PS5'e geçiyor · {_s.Settings.ToggleKey} ile PC'ye dönersin",
                    OverlayWindow.Purple);
                _s.Engine.Sound.Tick();
                await Task.Delay(1000, ct);
            }

            // 6) Remote Play'i öne al ve aç
            var (hwnd, _) = RemotePlayWindow.Find(keywords);
            if (hwnd == 0)
            {
                Fail("Remote Play bağlantısı kapandı.");
                return;
            }
            RemotePlayWindow.Focus(hwnd);
            await Task.Delay(80, ct);
            if (!_s.Engine.IsActive) _s.Engine.SetActive(true);
            _armed = true;
            _wasForeground = true;
        }
        catch (OperationCanceledException)
        {
            Overlay()?.ShowMessage("İptal edildi", "", OverlayWindow.Red, 2000);
        }
        catch (Exception e)
        {
            Log.Write("OYNA akışı: " + e);
            Fail("Bir şeyler ters gitti: " + e.Message);
        }
        finally
        {
            SetBusy("");
        }
    }

    public void CancelPlay() => _playCts?.Cancel();

    /// <summary>Oturumu bitirir: klavye/mouse PC'ye döner ve PS5 bağlantısı (chiaki-ng) kapanır.</summary>
    public void Stop()
    {
        _armed = false;
        CancelPlay();
        _s.Engine.SetActive(false);
        if (RemotePlayWindow.Find(_s.Settings.RemotePlayWindowKeywords).Hwnd != 0)
        {
            var p = _chiaki;
            _chiaki = null;
            Task.Run(() => Chiaki.Close(p));
        }
    }

    /// <summary>Sorun giderme: gizli chiaki-ng penceresini gösterir.</summary>
    public void RevealChiaki() => RemotePlayWindow.Reveal(RemotePlayWindow.Find(_s.Settings.RemotePlayWindowKeywords).Hwnd);

    /// <summary>Padless kapanırken kendi açtığı chiaki-ng'yi de kapatır.</summary>
    public void Shutdown()
    {
        if (_chiaki is { HasExited: false } p) Chiaki.Close(p);
    }

    private void Fail(string msg)
    {
        _s.RaiseNotice(msg);
        Overlay()?.ShowMessage("Başlatılamadı", msg, OverlayWindow.Red, 6000);
        _s.Engine.Sound.Warn();
    }

    private void SetBusy(string text)
    {
        Busy = text;
        Notify();
    }

    // ------------------------------------------------------------------ bekçi ve şerit
    private bool _armed, _wasForeground;

    private void Watch()
    {
        var keywords = _s.Settings.RemotePlayWindowKeywords;
        if (!_s.Engine.IsActive)
        {
            // PC'de izlerken: Alt+Tab ile çıkıp chiaki-ng'ye geri dönünce kendiliğinden devam et.
            if (!_armed || !_s.Settings.WatchOnPc || IsBusy) return;
            bool fg = RemotePlayWindow.IsForeground(keywords, out _);
            if (RemotePlayWindow.Find(keywords).Hwnd == 0)
            {
                _armed = false;
                return;
            }
            if (fg && !_wasForeground)
            {
                _s.Engine.SetActive(true);
                Overlay()?.ShowMessage("Oyuna dönüldü", "Klavye ve mouse yeniden PS5'te.", OverlayWindow.Green, 1800);
            }
            _wasForeground = fg;
            return;
        }
        _wasForeground = true;
        var (hwnd, _) = RemotePlayWindow.Find(keywords);
        if (hwnd == 0)
        {
            _s.Engine.SetActive(false);
            Overlay()?.ShowMessage("Remote Play kapandı", "Klavye ve mouse PC'ye geri verildi.", OverlayWindow.Red, 5000);
            _s.RaiseNotice("Remote Play kapandığı için Padless durdu; klavye ve mouse PC'ye döndü.");
            return;
        }
        if (_s.Settings.HideChiaki && DateTime.Now - _lastHide > TimeSpan.FromSeconds(2))
        {
            _lastHide = DateTime.Now;
            RemotePlayWindow.MoveOffscreen(hwnd); // chiaki-ng pencereyi geri getirirse tekrar gizle
        }
        if (_s.Settings.AutoFocusRemotePlay && !RemotePlayWindow.IsForeground(keywords, out _) &&
            DateTime.Now - _lastRefocus > TimeSpan.FromSeconds(1.5))
        {
            _lastRefocus = DateTime.Now;
            RemotePlayWindow.Focus(hwnd);
        }
    }

    private void OnActiveChanged(bool on)
    {
        if (on) ShowActiveOverlay();
        else Overlay()?.ShowMessage("Padless kapalı", "Klavye ve mouse PC'de.", OverlayWindow.Red, 2500);
        Notify();
    }

    private void OnProfileChanged()
    {
        if (_s.Engine.IsActive) ShowActiveOverlay();
    }

    private void ShowActiveOverlay()
    {
        var set = _s.Settings;
        var p = set.CurrentProfile.Name;
        bool vehicle = string.Equals(p, set.VehicleProfileName, StringComparison.OrdinalIgnoreCase);
        Overlay()?.ShowMessage($"Padless açık · {p}",
            set.WatchOnPc
                ? $"Alt+Tab ile PC'ye geç, oyuna dönünce otomatik devam  ·  {set.ToggleKey} kapat/aç"
                : $"{set.ToggleKey} PC'ye döner  ·  {InputKeys.Display(set.EmergencyKey)} tuşunu 2 sn basılı tut: acil çıkış",
            OverlayWindow.Green, set.WatchOnPc ? 2600 : 0); // PC'de izlerken oyunun üstünde kalmasın
    }

    public void CloseOverlay() => _overlay?.Close();

    private void Notify([CallerMemberName] string? _ = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
