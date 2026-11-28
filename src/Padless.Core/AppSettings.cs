using System.Text.Json;
using System.Text.Json.Serialization;

namespace Padless.Core;

public sealed class MouseSettings
{
    /// <summary>1000 sayım/sn mouse hızında analogun ne kadar ittirileceği.</summary>
    public double Sensitivity { get; set; } = 0.35;
    /// <summary>1'den küçükse küçük hareketler daha hassas olur.</summary>
    public double Curve { get; set; } = 0.8;
    /// <summary>Oyunun analog ölü bölgesini atlamak için eklenen taban değer.</summary>
    public double AntiDeadzone { get; set; } = 0.15;
    public double SmoothingMs { get; set; } = 8;
    public double YMultiplier { get; set; } = 1.0;
    public bool InvertY { get; set; }

    public MouseSettings Clone() => (MouseSettings)MemberwiseClone();
}

public sealed class KeyBinding
{
    public string Key { get; set; } = "";
    public PadAction Action { get; set; }
    /// <summary>0 ise basılı tutulur; değilse saniyede bu kadar kez bas-bırak yapılır.</summary>
    public double TurboHz { get; set; }

    public KeyBinding() { }
    public KeyBinding(string key, PadAction action, double turboHz = 0)
    {
        Key = key;
        Action = action;
        TurboHz = turboHz;
    }

    public KeyBinding Clone() => (KeyBinding)MemberwiseClone();
}

public sealed class Profile
{
    public static readonly string[] Covers = ["vice", "vice-night", "aurora", "ember", "steel", "ocean"];

    public string Name { get; set; } = "Yeni profil";
    /// <summary>Profilin ait olduğu oyun (kartlarda gösterilir).</summary>
    public string Game { get; set; } = "";
    /// <summary>Kapak görseli teması (bkz. <see cref="Covers"/>).</summary>
    public string Cover { get; set; } = "";
    public MouseSettings Mouse { get; set; } = new();
    public List<KeyBinding> Bindings { get; set; } = [];

    public Profile Clone(string? newName = null) => new()
    {
        Name = newName ?? Name,
        Game = Game,
        Cover = Cover,
        Mouse = Mouse.Clone(),
        Bindings = Bindings.Select(b => b.Clone()).ToList(),
    };
}

public sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public string ToggleKey { get; set; } = "F8";
    public string ProfileKey { get; set; } = "F9";
    /// <summary>Mouse yumuşatması için kontrolcüyü saniyede en az kaç kez güncelleyelim.</summary>
    public int TickHz { get; set; } = 1000;
    public double WalkScale { get; set; } = 0.5;
    public bool DisableMouseAcceleration { get; set; } = true;
    public bool Sounds { get; set; } = true;
    public bool AutoFocusRemotePlay { get; set; } = true;
    public bool CheckUpdatesOnStart { get; set; } = true;
    public bool StartWithWindows { get; set; }
    /// <summary>Remote Play programlarının işlem adları (chiaki.exe, RemotePlay.exe...).</summary>
    public List<string> RemotePlayWindowKeywords { get; set; } = ["chiaki", "remoteplay"];
    public int ActiveProfile { get; set; }
    public List<Profile> Profiles { get; set; } = DefaultProfiles();

    // ------------------------------------------------------------ otomatik araç algılama
    /// <summary>Araca bin/in tuşuna basınca yaya ↔ araç profili otomatik değişsin.</summary>
    public bool AutoVehicle { get; set; } = true;
    public string VehicleToggleKey { get; set; } = "F";
    public string OnFootProfileName { get; set; } = "Yaya";
    public string VehicleProfileName { get; set; } = "Araç";

    // ------------------------------------------------------------ oyna akışı / güvenlik
    /// <summary>Remote Play penceresi yokken açılmayı reddet (kilitlenmeyi önler).</summary>
    public bool RequireRemotePlay { get; set; } = true;
    /// <summary>"Oyna" düğmesine basınca kontrol PS5'e geçmeden önceki geri sayım.</summary>
    public int CountdownSeconds { get; set; } = 3;
    public bool ShowOverlay { get; set; } = true;
    /// <summary>Bu tuşu 2 saniye basılı tutmak her zaman Padless'ı durdurur.</summary>
    public string EmergencyKey { get; set; } = "ESC";
    /// <summary>Boşsa chiaki-ng otomatik bulunur.</summary>
    public string ChiakiPath { get; set; } = "";
    /// <summary>Boşsa chiaki-ng ayarlarından / ağ taramasından bulunur.</summary>
    public string Ps5Address { get; set; } = "";

    public int ProfileIndex(string name) =>
        Profiles.FindIndex(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    public Profile CurrentProfile
    {
        get
        {
            if (Profiles.Count == 0) Profiles = DefaultProfiles();
            ActiveProfile = Math.Clamp(ActiveProfile, 0, Profiles.Count - 1);
            return Profiles[ActiveProfile];
        }
    }

    // ------------------------------------------------------------ varsayılanlar
    /// <summary>GTA V'in PlayStation düzenine göre tahmini yaya tuşları.</summary>
    public static Profile DefaultOnFoot() => new()
    {
        Name = "Yaya",
        Game = "GTA 6",
        Cover = "vice",
        Mouse = new MouseSettings(),
        Bindings =
        [
            new("W", PadAction.LsUp), new("S", PadAction.LsDown),
            new("A", PadAction.LsLeft), new("D", PadAction.LsRight),
            new("LALT", PadAction.Walk),
            new(InputKeys.LMB, PadAction.R2), new(InputKeys.RMB, PadAction.L2),
            new(InputKeys.MMB, PadAction.R3),
            new(InputKeys.WheelUp, PadAction.DpadLeft), new(InputKeys.WheelDown, PadAction.DpadRight),
            new("LSHIFT", PadAction.Cross, 8),
            new("SPACE", PadAction.Square),
            new("F", PadAction.Triangle),
            new("R", PadAction.Circle),
            new("Q", PadAction.R1),
            new("TAB", PadAction.L1),
            new("LCTRL", PadAction.L3),
            new("C", PadAction.R3),
            new("UP", PadAction.DpadUp), new("DOWN", PadAction.DpadDown),
            new("LEFT", PadAction.DpadLeft), new("RIGHT", PadAction.DpadRight),
            new("T", PadAction.DpadUp), new("E", PadAction.DpadRight), new("X", PadAction.DpadDown),
            new("ENTER", PadAction.Cross), new("BACKSPACE", PadAction.Circle),
            new("ESC", PadAction.Options), new("M", PadAction.Touchpad),
            new("F1", PadAction.Share), new("HOME", PadAction.PS),
        ],
    };

    /// <summary>Araç: W gaz (R2), S fren (L2), Boşluk el freni (R1).</summary>
    public static Profile DefaultVehicle()
    {
        var p = DefaultOnFoot().Clone("Araç");
        p.Cover = "vice-night";
        p.Mouse.Sensitivity = 0.3;
        p.Bindings.RemoveAll(b => b.Key is "W" or "S" or "SPACE" or "LSHIFT" or InputKeys.LMB or InputKeys.RMB);
        p.Bindings.InsertRange(0,
        [
            new("W", PadAction.R2), new("S", PadAction.L2), new("SPACE", PadAction.R1),
            new("LSHIFT", PadAction.Cross), new("H", PadAction.L3),
        ]);
        return p;
    }

    public static List<Profile> DefaultProfiles() => [DefaultOnFoot(), DefaultVehicle()];

    // ------------------------------------------------------------ JSON
    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static AppSettings FromJson(string json)
    {
        var s = JsonSerializer.Deserialize<AppSettings>(json, Json) ?? new AppSettings();
        s.Sanitize();
        return s;
    }

    /// <summary>Bu nesnenin içeriğini başka bir ayar nesnesiyle değiştirir (referans aynı kalır).</summary>
    public void ReplaceWith(AppSettings o)
    {
        o.Sanitize();
        ToggleKey = o.ToggleKey;
        ProfileKey = o.ProfileKey;
        TickHz = o.TickHz;
        WalkScale = o.WalkScale;
        DisableMouseAcceleration = o.DisableMouseAcceleration;
        Sounds = o.Sounds;
        AutoFocusRemotePlay = o.AutoFocusRemotePlay;
        CheckUpdatesOnStart = o.CheckUpdatesOnStart;
        StartWithWindows = o.StartWithWindows;
        RemotePlayWindowKeywords = [.. o.RemotePlayWindowKeywords];
        Profiles = o.Profiles.Select(p => p.Clone()).ToList();
        ActiveProfile = o.ActiveProfile;
        AutoVehicle = o.AutoVehicle;
        VehicleToggleKey = o.VehicleToggleKey;
        OnFootProfileName = o.OnFootProfileName;
        VehicleProfileName = o.VehicleProfileName;
        RequireRemotePlay = o.RequireRemotePlay;
        CountdownSeconds = o.CountdownSeconds;
        ShowOverlay = o.ShowOverlay;
        EmergencyKey = o.EmergencyKey;
        ChiakiPath = o.ChiakiPath;
        Ps5Address = o.Ps5Address;
    }

    /// <summary>Elle bozulmuş ayar dosyasını kullanılabilir hâle getirir.</summary>
    public void Sanitize()
    {
        if (!InputKeys.IsValid(ToggleKey)) ToggleKey = "F8";
        if (!InputKeys.IsValid(ProfileKey) || ProfileKey == ToggleKey) ProfileKey = ToggleKey == "F9" ? "F10" : "F9";
        TickHz = Math.Clamp(TickHz, 125, 2000);
        if (!InputKeys.IsValid(VehicleToggleKey ?? "")) VehicleToggleKey = "F";
        if (!InputKeys.IsValid(EmergencyKey ?? "")) EmergencyKey = "ESC";
        OnFootProfileName ??= "Yaya";
        VehicleProfileName ??= "Araç";
        ChiakiPath ??= "";
        Ps5Address = (Ps5Address ?? "").Trim();
        CountdownSeconds = Math.Clamp(CountdownSeconds, 0, 10);
        WalkScale = Math.Clamp(WalkScale, 0.1, 1.0);
        RemotePlayWindowKeywords = (RemotePlayWindowKeywords ?? []).Where(k => !string.IsNullOrWhiteSpace(k))
            .Select(k => k.Trim().Equals("remote play", StringComparison.OrdinalIgnoreCase) ? "remoteplay" : k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (RemotePlayWindowKeywords.Count == 0) RemotePlayWindowKeywords = ["chiaki", "remoteplay"];
        Profiles ??= [];
        if (Profiles.Count == 0) Profiles = DefaultProfiles();
        foreach (var p in Profiles)
        {
            p.Mouse ??= new MouseSettings();
            p.Name = string.IsNullOrWhiteSpace(p.Name) ? "Profil" : p.Name.Trim();
            p.Game = (p.Game ?? "").Trim();
            if (p.Game.Length == 0) p.Game = p.Name is "Yaya" or "Araç" ? "GTA 6" : "Genel";
            if (!Profile.Covers.Contains(p.Cover))
                p.Cover = p.Name == "Araç" ? "vice-night" : p.Game == "GTA 6" ? "vice" : "aurora";
            p.Bindings = (p.Bindings ?? []).Where(b => b is not null && InputKeys.IsValid(b.Key)
                                                       && Enum.IsDefined(b.Action)).ToList();
            foreach (var b in p.Bindings) b.TurboHz = Math.Clamp(b.TurboHz, 0, 30);
            var m = p.Mouse;
            m.Sensitivity = Math.Clamp(m.Sensitivity, 0.01, 5);
            m.Curve = Math.Clamp(m.Curve, 0.2, 2);
            m.AntiDeadzone = Math.Clamp(m.AntiDeadzone, 0, 0.6);
            m.SmoothingMs = Math.Clamp(m.SmoothingMs, 1, 50);
            m.YMultiplier = Math.Clamp(m.YMultiplier, 0.2, 3);
        }
        ActiveProfile = Math.Clamp(ActiveProfile, 0, Profiles.Count - 1);
    }
}
