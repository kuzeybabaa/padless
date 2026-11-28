namespace Padless.Core;

/// <summary>Klavye/mouse girişlerinin adları ve Windows sanal tuş kodları.</summary>
public static class InputKeys
{
    public const string LMB = "LMB", RMB = "RMB", MMB = "MMB", MB4 = "MB4", MB5 = "MB5";
    public const string WheelUp = "WHEEL_UP", WheelDown = "WHEEL_DOWN";

    public static readonly IReadOnlyDictionary<string, int> VkByName;
    public static readonly IReadOnlyDictionary<int, string> NameByVk;
    public static readonly IReadOnlySet<string> MouseInputs =
        new HashSet<string> { LMB, RMB, MMB, MB4, MB5, WheelUp, WheelDown };

    static InputKeys()
    {
        var d = new Dictionary<string, int>();
        for (char c = 'A'; c <= 'Z'; c++) d[c.ToString()] = c;
        for (int i = 0; i <= 9; i++) d[i.ToString()] = 0x30 + i;
        for (int i = 1; i <= 24; i++) d[$"F{i}"] = 0x6F + i;
        for (int i = 0; i <= 9; i++) d[$"NUM{i}"] = 0x60 + i;
        foreach (var (k, v) in new (string, int)[]
                 {
                     ("SPACE", 0x20), ("TAB", 0x09), ("ENTER", 0x0D), ("ESC", 0x1B), ("BACKSPACE", 0x08),
                     ("CAPSLOCK", 0x14), ("LSHIFT", 0xA0), ("RSHIFT", 0xA1), ("LCTRL", 0xA2), ("RCTRL", 0xA3),
                     ("LALT", 0xA4), ("RALT", 0xA5), ("UP", 0x26), ("DOWN", 0x28), ("LEFT", 0x25),
                     ("RIGHT", 0x27), ("HOME", 0x24), ("END", 0x23), ("INSERT", 0x2D), ("DELETE", 0x2E),
                     ("PAGEUP", 0x21), ("PAGEDOWN", 0x22), ("NUM*", 0x6A), ("NUM+", 0x6B), ("NUM-", 0x6D),
                     ("NUM.", 0x6E), ("NUM/", 0x6F), ("OEM1", 0xBA), ("OEM_PLUS", 0xBB), ("OEM_COMMA", 0xBC),
                     ("OEM_MINUS", 0xBD), ("OEM_PERIOD", 0xBE), ("OEM2", 0xBF), ("OEM3", 0xC0),
                     ("OEM4", 0xDB), ("OEM5", 0xDC), ("OEM6", 0xDD), ("OEM7", 0xDE), ("OEM8", 0xDF), ("OEM102", 0xE2),
                 })
            d[k] = v;
        VkByName = d;
        NameByVk = d.ToDictionary(kv => kv.Value, kv => kv.Key);
    }

    public static bool IsValid(string name) => VkByName.ContainsKey(name) || MouseInputs.Contains(name);

    /// <summary>Arayüzde gösterilecek kısa ad.</summary>
    public static string Display(string name) => name switch
    {
        LMB => "Sol Tık",
        RMB => "Sağ Tık",
        MMB => "Orta Tık",
        MB4 => "Mouse 4",
        MB5 => "Mouse 5",
        WheelUp => "Tekerlek ↑",
        WheelDown => "Tekerlek ↓",
        "SPACE" => "Boşluk",
        "LSHIFT" => "Sol Shift",
        "RSHIFT" => "Sağ Shift",
        "LCTRL" => "Sol Ctrl",
        "RCTRL" => "Sağ Ctrl",
        "LALT" => "Sol Alt",
        "RALT" => "AltGr",
        "UP" => "↑",
        "DOWN" => "↓",
        "LEFT" => "←",
        "RIGHT" => "→",
        "BACKSPACE" => "Geri Sil",
        "CAPSLOCK" => "Caps Lock",
        _ => name,
    };
}
