namespace Padless.Core;

public static class VersionUtil
{
    /// <summary>"v1.2.3" ya da "1.2.3-beta" gibi etiketleri Version'a çevirir.</summary>
    public static Version? ParseTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var s = tag.Trim().TrimStart('v', 'V');
        int cut = s.IndexOfAny(['-', '+', ' ']);
        if (cut >= 0) s = s[..cut];
        if (!Version.TryParse(s, out var v)) return null;
        return Normalize(v);
    }

    public static Version Normalize(Version v) =>
        new(v.Major, Math.Max(v.Minor, 0), Math.Max(v.Build, 0));

    public static bool IsNewer(string? remoteTag, Version current)
    {
        var r = ParseTag(remoteTag);
        return r is not null && r > Normalize(current);
    }
}
