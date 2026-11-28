using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Padless.Core;

namespace Padless.Services;

public sealed record ReleaseInfo(
    string Tag, string Name, string Notes, string HtmlUrl, string AssetName, string AssetUrl, long AssetSize,
    string? Sha256);

/// <summary>GitHub Releases üzerinden güncelleme denetimi ve kurulumu.</summary>
public static class Updater
{
    public const string Owner = "kuzeybabaa";
    public const string Repo = "padless";
    public static string RepoUrl => $"https://github.com/{Owner}/{Repo}";
    public static string ReleasesUrl => RepoUrl + "/releases";

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Padless-Updater");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public static Version Current =>
        VersionUtil.Normalize(Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0));

    public static string CurrentText => $"v{Current.Major}.{Current.Minor}.{Current.Build}";

    public static async Task<ReleaseInfo?> GetLatestAsync(CancellationToken ct = default)
    {
        using var resp = await Http.GetAsync($"https://api.github.com/repos/{Owner}/{Repo}/releases/latest", ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null; // henüz sürüm yok
        resp.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
        var root = doc.RootElement;
        foreach (var a in root.GetProperty("assets").EnumerateArray())
        {
            var name = a.GetProperty("name").GetString() ?? "";
            if (!name.StartsWith("Padless-Setup", StringComparison.OrdinalIgnoreCase) ||
                !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
            string? sha = null;
            if (a.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String &&
                dg.GetString() is { } d && d.StartsWith("sha256:"))
                sha = d["sha256:".Length..];
            return new ReleaseInfo(
                root.GetProperty("tag_name").GetString() ?? "",
                root.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                root.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "",
                root.GetProperty("html_url").GetString() ?? ReleasesUrl,
                name,
                a.GetProperty("browser_download_url").GetString() ?? "",
                a.GetProperty("size").GetInt64(),
                sha);
        }
        return null;
    }

    public static bool IsNewer(ReleaseInfo r) => VersionUtil.IsNewer(r.Tag, Current);

    public static async Task<string> DownloadAsync(ReleaseInfo r, IProgress<double> progress, CancellationToken ct)
    {
        var dir = Path.Combine(Path.GetTempPath(), "Padless-Update");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, Path.GetFileName(r.AssetName));
        using (var resp = await Http.GetAsync(r.AssetUrl, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            long total = resp.Content.Headers.ContentLength ?? r.AssetSize;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(path);
            var buf = new byte[81920];
            long done = 0;
            int read;
            while ((read = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, read), ct);
                done += read;
                if (total > 0) progress.Report(done / (double)total);
            }
        }
        if (r.Sha256 is not null)
        {
            await using var f = File.OpenRead(path);
            var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(f, ct));
            if (!hash.Equals(r.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(path);
                throw new InvalidDataException("İndirilen dosya bozuk (SHA-256 tutmadı). Tekrar deneyin.");
            }
        }
        return path;
    }

    /// <summary>Kurulumu sessiz modda başlatır; kurulum bitince Padless kendiliğinden yeniden açılır.</summary>
    public static void LaunchInstaller(string path)
    {
        Process.Start(new ProcessStartInfo(path, "/SILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS")
        {
            UseShellExecute = true,
        });
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) { Log.Write("Bağlantı açılamadı: " + e.Message); }
    }
}
