namespace Padless.Core;

/// <summary>Araca bin/in tuşuna göre yaya ↔ araç profili seçimi.</summary>
public static class VehicleSwitch
{
    /// <summary>Yeni profil indeksini döndürür; değişiklik yoksa -1.</summary>
    public static int Next(int current, int onFoot, int vehicle)
    {
        if (onFoot < 0 || vehicle < 0 || onFoot == vehicle) return -1;
        if (current == onFoot) return vehicle;
        if (current == vehicle) return onFoot;
        return -1;
    }
}

/// <summary>chiaki-ng'nin Chiaki.ini dosyasından (QSettings INI) kayıtlı PS5 adlarını ve elle girilen adresleri okur.
/// Anahtar/şifre alanlarına dokunmaz.</summary>
public sealed record ChiakiConfig(IReadOnlyList<string> RegisteredNicknames, IReadOnlyList<string> ManualHosts)
{
    public static readonly ChiakiConfig Empty = new([], []);

    public static ChiakiConfig Parse(string ini)
    {
        var nicks = new List<string>();
        var hosts = new List<string>();
        string section = "";
        foreach (var raw in ini.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                section = line[1..^1];
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line[..eq].Trim();
            var val = Unquote(line[(eq + 1)..].Trim());
            if (section == "registered_hosts" && key.EndsWith("\\server_nickname") && val.Length > 0)
                nicks.Add(val);
            else if (section == "manual_hosts" && key.EndsWith("\\host") && val.Length > 0)
                hosts.Add(val);
        }
        return new ChiakiConfig(nicks, hosts);
    }

    /// <summary>chiaki-ng kayıt anahtarı iki biçimde saklanabilir: @ByteArray(1a2b3c4d...) ya da baytların hex'i.</summary>
    public static string? DecodeRegistKey(string v)
    {
        var m = System.Text.RegularExpressions.Regex.Match(v, @"@ByteArray\(([0-9a-fA-F]{1,8})");
        if (m.Success) return m.Groups[1].Value;
        if (v.Length >= 2 && v.Length % 2 == 0 && System.Text.RegularExpressions.Regex.IsMatch(v, "^[0-9a-fA-F]+$"))
        {
            var text = System.Text.Encoding.ASCII.GetString(Convert.FromHexString(v)).Split('\0')[0];
            if (System.Text.RegularExpressions.Regex.IsMatch(text, "^[0-9a-fA-F]{1,8}$")) return text;
        }
        return null;
    }

    private static string Unquote(string v)
    {
        if (v.Length >= 2 && v[0] == '"' && v[^1] == '"') v = v[1..^1].Replace("\\\"", "\"").Replace("\\\\", "\\");
        return v;
    }
}

/// <summary>PS5 yerel ağ keşif yanıtı ("SRCH" protokolü).</summary>
public sealed record Ps5Info(string Address, string Name, bool Awake, string Type);

public static class Ps5Protocol
{
    public const int Ps5Port = 9302;
    public const string SearchMessage = "SRCH * HTTP/1.1\ndevice-discovery-protocol-version:00030010\n";

    public static Ps5Info? ParseResponse(string text, string fromAddress)
    {
        var lines = text.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0 || !lines[0].StartsWith("HTTP/1.1", StringComparison.Ordinal)) return null;
        bool awake = lines[0].Contains(" 200", StringComparison.Ordinal);
        string name = "", type = "";
        foreach (var l in lines.Skip(1))
        {
            int c = l.IndexOf(':');
            if (c <= 0) continue;
            var k = l[..c].Trim().ToLowerInvariant();
            var v = l[(c + 1)..].Trim();
            if (k == "host-name") name = v;
            else if (k == "host-type") type = v;
        }
        return new Ps5Info(fromAddress, name, awake, type);
    }
}
