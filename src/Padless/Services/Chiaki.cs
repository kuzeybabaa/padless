using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Padless.Core;

namespace Padless.Services;

/// <summary>chiaki-ng'yi bulur, kurar ve PS5'e yayını başlatır.</summary>
public static class Chiaki
{
    public const string ReleasesUrl = "https://github.com/streetpea/chiaki-ng/releases/latest";
    private const string InstallerAsset = "chiaki-ng-win_x64-MSYS2-installer.exe";

    public static string IniPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Chiaki", "Chiaki.ini");

    public static string? FindExe(string? custom)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        string?[] candidates =
        [
            custom,
            Path.Combine(local, "Programs", "chiaki-ng", "chiaki.exe"),
            Path.Combine(pf, "chiaki-ng", "chiaki.exe"),
            Path.Combine(pf86, "chiaki-ng", "chiaki.exe"),
            Path.Combine(local, "Programs", "chiaki-ng", "chiaki-ng.exe"),
            Path.Combine(pf, "chiaki-ng", "chiaki-ng.exe"),
        ];
        return candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && File.Exists(c));
    }

    public static ChiakiConfig ReadConfig()
    {
        try
        {
            return File.Exists(IniPath) ? ChiakiConfig.Parse(File.ReadAllText(IniPath)) : ChiakiConfig.Empty;
        }
        catch (Exception e)
        {
            Log.Write("chiaki-ng ayarları okunamadı: " + e.Message);
            return ChiakiConfig.Empty;
        }
    }

    public static bool IsRunning()
    {
        try { return Process.GetProcessesByName("chiaki").Length > 0 || Process.GetProcessesByName("chiaki-ng").Length > 0; }
        catch { return false; }
    }

    public static void StartGui(string exe) =>
        Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) });

    /// <summary>Doğrudan PS5'e bağlanır; yayın bitince chiaki-ng kendiliğinden kapanır.
    /// chiaki-ng kontrolcüyü SDL ile okur; SDL'e "pencere arkadayken de girişi al" denir ki
    /// penceresi gizliyken de tuşlar PS5'e gitsin.</summary>
    public static Process? StartStream(string exe, string nickname, string host, bool fullscreen = false)
    {
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exe),
            CreateNoWindow = true,
        };
        psi.Environment["SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS"] = "1";
        psi.ArgumentList.Add("stream");
        psi.ArgumentList.Add(nickname);
        psi.ArgumentList.Add(host);
        psi.ArgumentList.Add("--exit-app-on-stream-exit");
        if (fullscreen) psi.ArgumentList.Add("--fullscreen");
        return Process.Start(psi);
    }

    /// <summary>Uyku modundaki PS5'i uyandırır (chiaki-ng'nin kendi "wakeup" komutuyla).
    /// Kayıt anahtarı yalnızca bu bilgisayardaki chiaki-ng ayarından okunur ve sadece PS5'e gider.</summary>
    public static async Task<bool> WakeAsync(string exe, string nickname, string host)
    {
        var key = ReadRegistKey(nickname);
        if (key is null) return false;
        var psi = new ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(exe),
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var a in new[] { "wakeup", "-h", host, "-r", key, "--ps5" }) psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return false;
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await p.WaitForExitAsync(cts.Token);
            return p.ExitCode == 0;
        }
        catch (Exception e)
        {
            Log.Write("PS5 uyandırılamadı: " + e.Message);
            return false;
        }
    }

    private static string? ReadRegistKey(string nickname)
    {
        try
        {
            if (!File.Exists(IniPath)) return null;
            var lines = File.ReadAllLines(IniPath);
            string section = "", index = "";
            var keys = new Dictionary<string, string>();
            foreach (var raw in lines)
            {
                var l = raw.Trim();
                if (l.StartsWith('[')) { section = l; continue; }
                if (section != "[registered_hosts]") continue;
                int eq = l.IndexOf('=');
                if (eq <= 0) continue;
                var k = l[..eq];
                var v = l[(eq + 1)..].Trim('"');
                if (k.EndsWith("\\server_nickname") && v == nickname) index = k[..k.IndexOf('\\')];
                if (k.EndsWith("\\rp_regist_key")) keys[k[..k.IndexOf('\\')]] = v;
            }
            if (index.Length == 0 || !keys.TryGetValue(index, out var raw2)) return null;
            return DecodeRegistKey(raw2);
        }
        catch
        {
            return null;
        }
    }

    public static string? DecodeRegistKey(string v) => ChiakiConfig.DecodeRegistKey(v);

    public static void Close(Process? p)
    {
        try
        {
            Process[] procs = p is { HasExited: false } ? [p] : Process.GetProcessesByName("chiaki");
            foreach (var x in procs)
            {
                x.CloseMainWindow();
                if (!x.WaitForExit(2500)) x.Kill();
            }
        }
        catch (Exception e)
        {
            Log.Write("chiaki-ng kapatılamadı: " + e.Message);
        }
    }

    /// <summary>chiaki-ng'nin son sürümünü GitHub'dan indirir (SHA-256 doğrulamalı) ve kurulumunu açar.</summary>
    public static async Task InstallLatestAsync(IProgress<double> progress, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Padless-Updater");
        var json = await http.GetStringAsync("https://api.github.com/repos/streetpea/chiaki-ng/releases/latest", ct);
        using var doc = JsonDocument.Parse(json);
        var asset = doc.RootElement.GetProperty("assets").EnumerateArray()
            .First(a => a.GetProperty("name").GetString() == InstallerAsset);
        var url = asset.GetProperty("browser_download_url").GetString()!;
        string? sha = asset.TryGetProperty("digest", out var d) && d.GetString() is { } s && s.StartsWith("sha256:")
            ? s["sha256:".Length..]
            : null;

        var dir = Path.Combine(Path.GetTempPath(), "Padless-chiaki");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, InstallerAsset);
        using (var resp = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? asset.GetProperty("size").GetInt64();
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(path);
            var buf = new byte[81920];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                done += n;
                if (total > 0) progress.Report(done / (double)total);
            }
        }
        if (sha is not null)
        {
            await using var f = File.OpenRead(path);
            var h = Convert.ToHexStringLower(await SHA256.HashDataAsync(f, ct));
            if (!h.Equals(sha, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("İndirilen chiaki-ng dosyası bozuk (SHA-256 tutmadı).");
        }
        var p = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        if (p is not null) await p.WaitForExitAsync(ct);
    }
}

/// <summary>Yerel ağdaki PS5'i bulur ve açık mı / uykuda mı olduğunu söyler.</summary>
public static class Ps5Discovery
{
    public static async Task<List<Ps5Info>> FindAsync(IEnumerable<string> knownHosts, int timeoutMs = 1200)
    {
        var found = new Dictionary<string, Ps5Info>();
        using var udp = new UdpClient(AddressFamily.InterNetwork);
        udp.EnableBroadcast = true;
        var msg = Encoding.ASCII.GetBytes(Ps5Protocol.SearchMessage);
        var targets = new List<IPAddress> { IPAddress.Broadcast };
        foreach (var h in knownHosts)
            if (IPAddress.TryParse(h, out var ip)) targets.Add(ip);

        try
        {
            foreach (var t in targets)
                await udp.SendAsync(msg, msg.Length, new IPEndPoint(t, Ps5Protocol.Ps5Port));
        }
        catch (Exception e)
        {
            Log.Write("PS5 araması gönderilemedi: " + e.Message);
            return [];
        }

        using var cts = new CancellationTokenSource(timeoutMs);
        try
        {
            while (true)
            {
                var r = await udp.ReceiveAsync(cts.Token);
                var addr = r.RemoteEndPoint.Address.ToString();
                var info = Ps5Protocol.ParseResponse(Encoding.UTF8.GetString(r.Buffer), addr);
                if (info is not null) found[addr] = info;
            }
        }
        catch (OperationCanceledException)
        {
            // süre doldu
        }
        catch (Exception e)
        {
            Log.Write("PS5 araması: " + e.Message);
        }
        return found.Values.ToList();
    }
}
