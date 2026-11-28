using System.IO;
using Microsoft.Win32;
using Padless.Core;

namespace Padless.Services;

public static class SettingsStore
{
    public static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Padless");

    public static string FilePath => Path.Combine(Dir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath)) return AppSettings.FromJson(File.ReadAllText(FilePath));
        }
        catch (Exception e)
        {
            Log.Write("Ayar dosyası okunamadı, varsayılanlar kullanılıyor: " + e.Message);
            try { File.Copy(FilePath, Path.Combine(Dir, "settings.bozuk.json"), true); } catch { /* yok say */ }
        }
        return new AppSettings();
    }

    public static void Save(AppSettings s)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, s.ToJson());
            File.Move(tmp, FilePath, true);
        }
        catch (Exception e)
        {
            Log.Write("Ayarlar kaydedilemedi: " + e.Message);
        }
    }
}

public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Padless";

    public static void Apply(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
            if (enabled)
                key.SetValue(Name, $"\"{Environment.ProcessPath}\" --minimized");
            else if (key.GetValue(Name) is not null)
                key.DeleteValue(Name);
        }
        catch (Exception e)
        {
            Log.Write("Başlangıç ayarı yapılamadı: " + e.Message);
        }
    }
}

public static class Log
{
    private static readonly object Gate = new();

    public static void Write(string msg)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(SettingsStore.Dir);
                var path = Path.Combine(SettingsStore.Dir, "padless.log");
                if (File.Exists(path) && new FileInfo(path).Length > 512 * 1024) File.Delete(path);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {msg}{Environment.NewLine}");
            }
        }
        catch
        {
            // günlük yazılamazsa sessizce geç
        }
    }
}
