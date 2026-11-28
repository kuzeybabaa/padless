using Padless.Core;

namespace Padless.Tests;

public class MapperTests
{
    private static readonly Profile Foot = AppSettings.DefaultOnFoot();
    private static readonly Dictionary<string, List<KeyBinding>> Binds = PadMapper.IndexBindings(Foot);

    private static PadState Press(params string[] keys)
    {
        var pressed = keys.ToDictionary(k => k, _ => 0.0);
        return PadMapper.Compute(PadMapper.ActiveActions(pressed, Binds, 1.0), (0, 0), 0.5);
    }

    [Fact]
    public void Neutral_when_nothing_pressed() => Assert.Equal(PadState.Neutral, Press());

    [Fact]
    public void W_pushes_left_stick_up()
    {
        var s = Press("W");
        Assert.Equal(128, s.Lx);
        Assert.Equal(1, s.Ly); // DS4: 0 yukarı
    }

    [Fact]
    public void Diagonal_is_normalized_to_unit_circle()
    {
        var s = Press("W", "D");
        double x = (s.Lx - 128) / 127.0, y = (s.Ly - 128) / 127.0;
        Assert.InRange(Math.Sqrt(x * x + y * y), 0.98, 1.01);
    }

    [Fact]
    public void Walk_scales_left_stick()
    {
        var s = Press("W", "LALT");
        Assert.InRange(s.Ly, 63, 65);
    }

    [Fact]
    public void Mouse_buttons_are_triggers_with_digital_flag()
    {
        var s = Press(InputKeys.LMB, InputKeys.RMB);
        Assert.Equal(255, s.R2);
        Assert.Equal(255, s.L2);
        Assert.True(s.Buttons.HasFlag(PadButtons.R2));
        Assert.True(s.Buttons.HasFlag(PadButtons.L2));
    }

    [Fact]
    public void Dpad_combines_to_diagonal() => Assert.Equal(DpadDir.NorthEast, Press("UP", "RIGHT").Dpad);

    [Fact]
    public void Turbo_alternates()
    {
        var p = new Profile { Bindings = [new("LSHIFT", PadAction.Cross, 8)] };
        var binds = PadMapper.IndexBindings(p);
        var pressed = new Dictionary<string, double> { ["LSHIFT"] = 0.0 };
        // 8 Hz: 62.5 ms basılı, 62.5 ms bırakık
        Assert.Contains(PadAction.Cross, PadMapper.ActiveActions(pressed, binds, 0.03));
        Assert.DoesNotContain(PadAction.Cross, PadMapper.ActiveActions(pressed, binds, 0.09));
        Assert.Contains(PadAction.Cross, PadMapper.ActiveActions(pressed, binds, 0.13));
    }

    [Fact]
    public void Left_click_punches_and_fires_only_while_aiming()
    {
        var punch = PadMapper.ActiveActions(new Dictionary<string, double> { [InputKeys.LMB] = 0 }, Binds, 1);
        Assert.Contains(PadAction.Square, punch);
        Assert.DoesNotContain(PadAction.R2, punch);

        var fire = PadMapper.ActiveActions(new Dictionary<string, double> { [InputKeys.LMB] = 0, [InputKeys.RMB] = 0 }, Binds, 1);
        Assert.Contains(PadAction.R2, fire);
        Assert.Contains(PadAction.L2, fire);
        Assert.DoesNotContain(PadAction.Square, fire);
    }

    [Fact]
    public void Gta6_default_on_foot_layout()
    {
        PadAction One(string k) => Assert.Single(PadMapper.ActiveActions(new Dictionary<string, double> { [k] = 0 }, Binds, 1));
        Assert.Equal(PadAction.Cross, One("SPACE"));
        Assert.Equal(PadAction.L3, One("LSHIFT"));
        Assert.Equal(PadAction.Circle, One("LCTRL"));
        Assert.Equal(PadAction.Triangle, One("F"));
        Assert.Equal(PadAction.R1, One("Q"));
        Assert.Equal(PadAction.L1, One("TAB"));
        Assert.Equal(PadAction.Touchpad, One("M"));
    }

    [Fact]
    public void Vehicle_profile_maps_w_to_throttle()
    {
        var v = PadMapper.IndexBindings(AppSettings.DefaultVehicle());
        var acts = PadMapper.ActiveActions(new Dictionary<string, double> { ["W"] = 0 }, v, 1);
        Assert.Contains(PadAction.R2, acts);
        Assert.DoesNotContain(PadAction.LsUp, acts);
        var space = PadMapper.ActiveActions(new Dictionary<string, double> { ["SPACE"] = 0 }, v, 1);
        Assert.Contains(PadAction.Cross, space); // el freni
    }

    [Fact]
    public void Reused_set_is_cleared()
    {
        var set = new HashSet<PadAction> { PadAction.PS };
        PadMapper.ActiveActions(new Dictionary<string, double>(), Binds, 0, set);
        Assert.Empty(set);
    }
}

public class MouseTests
{
    private readonly MouseSettings _m = new();

    [Fact]
    public void No_motion_no_stick() => Assert.Equal((0.0, 0.0), PadMapper.StickFromVelocity(0, 0, _m));

    [Fact]
    public void Small_motion_overcomes_deadzone()
    {
        var (x, _) = PadMapper.StickFromVelocity(50, 0, _m);
        Assert.True(x > _m.AntiDeadzone);
        Assert.True(x < 0.35);
    }

    [Fact]
    public void Fast_motion_saturates()
    {
        var (_, y) = PadMapper.StickFromVelocity(0, 100_000, _m);
        Assert.Equal(1.0, y, 6);
    }

    [Fact]
    public void Response_is_monotonic()
    {
        double prev = 0;
        for (int v = 10; v < 5000; v += 10)
        {
            double x = PadMapper.StickFromVelocity(v, 0, _m).X;
            Assert.True(x >= prev);
            prev = x;
        }
    }

    [Fact]
    public void Invert_y_flips_vertical()
    {
        var m = _m.Clone();
        m.InvertY = true;
        Assert.True(PadMapper.StickFromVelocity(0, 1000, m).Y < 0);
    }

    [Fact]
    public void Filter_averages_over_window_and_expires()
    {
        var f = new MouseFilter();
        f.Add(1.000, 5, 0);
        f.Add(1.005, 5, 0);
        Assert.Equal(1000, f.Velocity(1.008, 0.010).Vx, 6);
        Assert.Equal(0, f.Velocity(1.020, 0.010).Vx);
        Assert.True(f.IsEmpty);
    }

    [Fact]
    public void Filter_survives_overflow()
    {
        var f = new MouseFilter();
        for (int i = 0; i < 10_000; i++) f.Add(i * 1e-6, 1, 0);
        var (vx, _) = f.Velocity(0.01, 1);
        Assert.True(vx > 0);
    }
}

public class SettingsTests
{
    [Fact]
    public void Json_round_trip_keeps_everything()
    {
        var s = new AppSettings { ToggleKey = "F7", TickHz = 500 };
        s.Profiles[0].Mouse.Sensitivity = 0.42;
        var back = AppSettings.FromJson(s.ToJson());
        Assert.Equal("F7", back.ToggleKey);
        Assert.Equal(500, back.TickHz);
        Assert.Equal(0.42, back.Profiles[0].Mouse.Sensitivity);
        Assert.Equal(s.Profiles[0].Bindings.Count, back.Profiles[0].Bindings.Count);
        Assert.Contains("\"Action\": \"LsUp\"", s.ToJson());
    }

    [Fact]
    public void Sanitize_repairs_broken_values()
    {
        var json = """
        { "ToggleKey": "BOGUS", "ProfileKey": "BOGUS", "TickHz": 99999, "ActiveProfile": 42,
          "Profiles": [ { "Name": "x", "Mouse": { "Sensitivity": -5 },
                          "Bindings": [ { "Key": "NOPE", "Action": "Cross" }, { "Key": "W", "Action": "LsUp", "TurboHz": 500 } ] } ] }
        """;
        var s = AppSettings.FromJson(json);
        Assert.Equal("F8", s.ToggleKey);
        Assert.Equal("F9", s.ProfileKey);
        Assert.Equal(2000, s.TickHz);
        Assert.Equal(0, s.ActiveProfile);
        Assert.Single(s.Profiles[0].Bindings);
        Assert.Equal(30, s.Profiles[0].Bindings[0].TurboHz);
        Assert.Equal(0.01, s.Profiles[0].Mouse.Sensitivity);
    }

    [Fact]
    public void Empty_profiles_get_defaults() =>
        Assert.Equal(2, AppSettings.FromJson("""{ "Profiles": [] }""").Profiles.Count);

    [Fact]
    public void Replace_with_keeps_reference_but_copies_content()
    {
        var a = new AppSettings();
        var b = new AppSettings { ToggleKey = "F6" };
        b.Profiles.RemoveAt(1);
        a.ReplaceWith(b);
        Assert.Equal("F6", a.ToggleKey);
        Assert.Single(a.Profiles);
        Assert.NotSame(b.Profiles[0], a.Profiles[0]);
    }

    [Fact]
    public void All_default_keys_are_valid()
    {
        foreach (var p in AppSettings.DefaultProfiles())
        foreach (var b in p.Bindings)
            Assert.True(InputKeys.IsValid(b.Key), b.Key);
    }
}

public class VersionTests
{
    [Theory]
    [InlineData("v1.2.3", "1.2.2", true)]
    [InlineData("v1.2.3", "1.2.3", false)]
    [InlineData("1.10.0", "1.9.9", true)]
    [InlineData("v2.0.0-beta", "1.9.0", true)]
    [InlineData("v1.0.0", "1.0.0.0", false)]
    [InlineData("garbage", "1.0.0", false)]
    [InlineData(null, "1.0.0", false)]
    public void Compares_tags(string? tag, string current, bool newer) =>
        Assert.Equal(newer, VersionUtil.IsNewer(tag, Version.Parse(current)));
}
