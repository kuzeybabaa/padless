using Padless.Core;

namespace Padless.Tests;

public class VehicleSwitchTests
{
    [Theory]
    [InlineData(0, 0, 1, 1)]   // yaya -> araç
    [InlineData(1, 0, 1, 0)]   // araç -> yaya
    [InlineData(2, 0, 1, -1)]  // başka profil: dokunma
    [InlineData(0, -1, 1, -1)] // profil yok
    [InlineData(0, 0, 0, -1)]  // aynı profil
    public void Toggles_between_on_foot_and_vehicle(int cur, int foot, int car, int expected) =>
        Assert.Equal(expected, VehicleSwitch.Next(cur, foot, car));

    [Fact]
    public void Default_settings_resolve_both_profiles()
    {
        var s = new AppSettings();
        Assert.Equal(0, s.ProfileIndex(s.OnFootProfileName));
        Assert.Equal(1, s.ProfileIndex(s.VehicleProfileName));
        Assert.True(s.AutoVehicle);
        Assert.Equal("F", s.VehicleToggleKey);
    }

    [Fact]
    public void Vehicle_key_is_bound_to_triangle_in_both_profiles()
    {
        // araca binen tuş iki profilde de △ göndermeli ki binme/inme oyunda da olsun
        foreach (var p in AppSettings.DefaultProfiles())
            Assert.Contains(p.Bindings, b => b.Key == "F" && b.Action == PadAction.Triangle);
    }

    [Fact]
    public void Sanitize_repairs_new_fields()
    {
        var s = AppSettings.FromJson("""{ "VehicleToggleKey": "??", "EmergencyKey": "", "CountdownSeconds": 99 }""");
        Assert.Equal("F", s.VehicleToggleKey);
        Assert.Equal("ESC", s.EmergencyKey);
        Assert.Equal(10, s.CountdownSeconds);
    }
}

public class ChiakiConfigTests
{
    private const string Ini = """
        [General]
        foo=bar

        [registered_hosts]
        size=2
        1\server_nickname=PS5
        1\rp_key=@ByteArray(SECRET)
        2\server_nickname="Salon PS5"

        [manual_hosts]
        size=1
        1\host=192.168.1.5
        1\registered=true

        [settings]
        resolution=720
        """;

    [Fact]
    public void Reads_nicknames_and_hosts_only()
    {
        var c = ChiakiConfig.Parse(Ini.Replace("\n", "\r\n"));
        Assert.Equal(["PS5", "Salon PS5"], c.RegisteredNicknames);
        Assert.Equal(["192.168.1.5"], c.ManualHosts);
    }

    [Fact]
    public void Empty_file_is_empty() => Assert.Empty(ChiakiConfig.Parse("").RegisteredNicknames);
}

public class Ps5ProtocolTests
{
    [Fact]
    public void Parses_awake_ps5()
    {
        var r = Ps5Protocol.ParseResponse(
            "HTTP/1.1 200 Ok\nhost-id:ABC\nhost-type:PS5\nhost-name:PS5-123\nhost-request-port:997\n", "192.168.1.5");
        Assert.NotNull(r);
        Assert.True(r.Awake);
        Assert.Equal("PS5-123", r.Name);
        Assert.Equal("PS5", r.Type);
        Assert.Equal("192.168.1.5", r.Address);
    }

    [Fact]
    public void Parses_standby_ps5()
    {
        var r = Ps5Protocol.ParseResponse("HTTP/1.1 620 Server Standby\r\nhost-type:PS5\r\nhost-name:PS5\r\n", "10.0.0.2");
        Assert.NotNull(r);
        Assert.False(r.Awake);
    }

    [Fact]
    public void Ignores_garbage() => Assert.Null(Ps5Protocol.ParseResponse("hello", "1.2.3.4"));
}

public class ProfileMetaTests
{
    [Fact]
    public void Old_settings_get_game_and_cover()
    {
        var s = AppSettings.FromJson("""{ "Profiles": [ { "Name": "Yaya" }, { "Name": "Araç" }, { "Name": "Benim" } ] }""");
        Assert.Equal("GTA 6", s.Profiles[0].Game);
        Assert.Equal("vice", s.Profiles[0].Cover);
        Assert.Equal("vice-night", s.Profiles[1].Cover);
        Assert.Equal("Genel", s.Profiles[2].Game);
        Assert.Contains(s.Profiles[2].Cover, Profile.Covers);
    }

    [Fact]
    public void Clone_keeps_meta()
    {
        var p = AppSettings.DefaultVehicle().Clone("x");
        Assert.Equal("GTA 6", p.Game);
        Assert.Equal("vice-night", p.Cover);
    }
}

public class KeywordMigrationTests
{
    [Fact]
    public void Old_title_keyword_becomes_process_name() =>
        Assert.Equal(["chiaki", "remoteplay"], AppSettings.FromJson("""{ "RemotePlayWindowKeywords": ["chiaki", "remote play"] }""").RemotePlayWindowKeywords);
}

public class MigrationTests
{
    [Fact]
    public void V1_gta_profiles_move_to_gta6_layout_but_custom_profiles_stay()
    {
        var json = """
        { "SchemaVersion": 1, "Profiles": [
            { "Name": "Yaya", "Game": "GTA 6", "Bindings": [ { "Key": "LMB", "Action": "R2" } ] },
            { "Name": "Benim", "Game": "GTA 6", "Bindings": [ { "Key": "LMB", "Action": "R2" } ] } ] }
        """;
        var s = AppSettings.FromJson(json);
        Assert.Equal(AppSettings.CurrentSchema, s.SchemaVersion);
        Assert.Contains(s.Profiles[0].Bindings, b => b.Key == "LMB" && b.Action == PadAction.Square && b.WhenNotHeld);
        Assert.Single(s.Profiles[1].Bindings);
    }

    [Fact]
    public void Conditional_binding_survives_json() =>
        Assert.Contains(AppSettings.FromJson(new AppSettings().ToJson()).Profiles[0].Bindings,
            b => b.HoldKey == InputKeys.RMB && b.Action == PadAction.R2);
}

public class RegistKeyTests
{
    [Theory]
    [InlineData("@ByteArray(1a2b3c4d\\0\\0\\0\\0)", "1a2b3c4d")]
    [InlineData("31613262336334640000000000000000", "1a2b3c4d")]
    [InlineData("zz", null)]
    public void Decodes_both_formats(string raw, string? expected) =>
        Assert.Equal(expected, ChiakiConfig.DecodeRegistKey(raw));
}
