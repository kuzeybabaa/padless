using Padless.Core;

namespace Padless.UI;

/// <summary>Eylemlerin kısa (tuş üstü) adları ve hızlı seçim grupları.</summary>
public static class ActionLabels
{
    public static string Short(PadAction a) => a switch
    {
        PadAction.Cross => "✕",
        PadAction.Circle => "○",
        PadAction.Square => "□",
        PadAction.Triangle => "△",
        PadAction.DpadUp => "D↑",
        PadAction.DpadDown => "D↓",
        PadAction.DpadLeft => "D←",
        PadAction.DpadRight => "D→",
        PadAction.LsUp => "LS↑",
        PadAction.LsDown => "LS↓",
        PadAction.LsLeft => "LS←",
        PadAction.LsRight => "LS→",
        PadAction.RsUp => "RS↑",
        PadAction.RsDown => "RS↓",
        PadAction.RsLeft => "RS←",
        PadAction.RsRight => "RS→",
        PadAction.Share => "Create",
        PadAction.Options => "Opt",
        PadAction.Touchpad => "Pad",
        PadAction.Walk => "Yürü",
        _ => a.ToString(),
    };

    /// <summary>Hızlı seçim düğmesindeki yazı.</summary>
    public static string Chip(PadAction a) => a switch
    {
        PadAction.Cross => "✕  Çarpı",
        PadAction.Circle => "○  Daire",
        PadAction.Square => "□  Kare",
        PadAction.Triangle => "△  Üçgen",
        PadAction.L2 => "L2 tetik",
        PadAction.R2 => "R2 tetik",
        PadAction.Options => "Options",
        _ => Short(a),
    };

    public static readonly (string Title, PadAction[] Actions)[] Groups =
    [
        ("Yüz tuşları", [PadAction.Cross, PadAction.Circle, PadAction.Square, PadAction.Triangle]),
        ("Omuz ve tetik", [PadAction.L1, PadAction.R1, PadAction.L2, PadAction.R2, PadAction.L3, PadAction.R3]),
        ("Yön tuşları", [PadAction.DpadUp, PadAction.DpadDown, PadAction.DpadLeft, PadAction.DpadRight]),
        ("Sol analog", [PadAction.LsUp, PadAction.LsDown, PadAction.LsLeft, PadAction.LsRight, PadAction.Walk]),
        ("Sağ analog", [PadAction.RsUp, PadAction.RsDown, PadAction.RsLeft, PadAction.RsRight]),
        ("Sistem", [PadAction.Options, PadAction.Share, PadAction.Touchpad, PadAction.PS]),
    ];

    /// <summary>Profildeki atamaları tuş başına kısa etikete çevirir.</summary>
    public static Dictionary<string, KeyInfo> Build(Profile p) =>
        p.Bindings.Where(b => b.Key.Length > 0).GroupBy(b => b.Key).ToDictionary(
            g => g.Key,
            g => new KeyInfo(string.Join(g.Any(b => b.HoldKey.Length > 0) ? "/" : " ", g.Select(b => Short(b.Action))),
                g.Any(b => b.TurboHz > 0)));
}
