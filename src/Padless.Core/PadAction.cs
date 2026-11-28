namespace Padless.Core;

/// <summary>Bir tuşun kontrolcüde tetikleyebileceği eylemler.</summary>
public enum PadAction
{
    Cross, Circle, Square, Triangle,
    L1, R1, L2, R2, L3, R3,
    Share, Options, PS, Touchpad,
    DpadUp, DpadDown, DpadLeft, DpadRight,
    LsUp, LsDown, LsLeft, LsRight,
    RsUp, RsDown, RsLeft, RsRight,
    Walk,
}

public static class PadActionInfo
{
    public static readonly IReadOnlyDictionary<PadAction, string> Names = new Dictionary<PadAction, string>
    {
        [PadAction.Cross] = "✕  Çarpı",
        [PadAction.Circle] = "○  Daire",
        [PadAction.Square] = "□  Kare",
        [PadAction.Triangle] = "△  Üçgen",
        [PadAction.L1] = "L1",
        [PadAction.R1] = "R1",
        [PadAction.L2] = "L2 (tetik)",
        [PadAction.R2] = "R2 (tetik)",
        [PadAction.L3] = "L3 (sol analog bas)",
        [PadAction.R3] = "R3 (sağ analog bas)",
        [PadAction.Share] = "Share / Create",
        [PadAction.Options] = "Options",
        [PadAction.PS] = "PS tuşu",
        [PadAction.Touchpad] = "Touchpad",
        [PadAction.DpadUp] = "Yön ↑",
        [PadAction.DpadDown] = "Yön ↓",
        [PadAction.DpadLeft] = "Yön ←",
        [PadAction.DpadRight] = "Yön →",
        [PadAction.LsUp] = "Sol analog ↑",
        [PadAction.LsDown] = "Sol analog ↓",
        [PadAction.LsLeft] = "Sol analog ←",
        [PadAction.LsRight] = "Sol analog →",
        [PadAction.RsUp] = "Sağ analog ↑",
        [PadAction.RsDown] = "Sağ analog ↓",
        [PadAction.RsLeft] = "Sağ analog ←",
        [PadAction.RsRight] = "Sağ analog →",
        [PadAction.Walk] = "Yürü (sol analogu yavaşlat)",
    };

    public static string Name(PadAction a) => Names.TryGetValue(a, out var n) ? n : a.ToString();
}
