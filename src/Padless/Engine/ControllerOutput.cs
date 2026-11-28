using Nefarius.ViGEm.Client;
using Nefarius.ViGEm.Client.Exceptions;
using Nefarius.ViGEm.Client.Targets;
using Nefarius.ViGEm.Client.Targets.DualShock4;
using Padless.Core;

namespace Padless.Engine;

/// <summary>ViGEmBus üzerinden sanal bir DualShock 4 kontrolcü.</summary>
public sealed class ControllerOutput : IDisposable
{
    private ViGEmClient? _client;
    private IDualShock4Controller? _pad;
    private readonly object _gate = new();

    public bool IsConnected { get; private set; }
    public bool DriverMissing { get; private set; }
    public string Status { get; private set; } = "Bağlanmadı";

    public bool Connect()
    {
        lock (_gate)
        {
            if (IsConnected) return true;
            try
            {
                _client = new ViGEmClient();
                _pad = _client.CreateDualShock4Controller();
                _pad.AutoSubmitReport = false;
                _pad.Connect();
                IsConnected = true;
                DriverMissing = false;
                Status = "Sanal PS4 kontrolcüsü bağlı";
                return true;
            }
            catch (VigemBusNotFoundException)
            {
                DriverMissing = true;
                Status = "ViGEmBus sürücüsü kurulu değil";
            }
            catch (VigemBusVersionMismatchException)
            {
                DriverMissing = true;
                Status = "ViGEmBus sürücüsü çok eski, yeniden kurun";
            }
            catch (Exception e)
            {
                Status = "Sanal kontrolcü açılamadı: " + e.Message;
            }
            Cleanup();
            return false;
        }
    }

    public void Submit(in PadState s)
    {
        var p = _pad;
        if (p is null || !IsConnected) return;
        try
        {
            var b = s.Buttons;
            p.SetButtonState(DualShock4Button.Cross, b.HasFlag(PadButtons.Cross));
            p.SetButtonState(DualShock4Button.Circle, b.HasFlag(PadButtons.Circle));
            p.SetButtonState(DualShock4Button.Square, b.HasFlag(PadButtons.Square));
            p.SetButtonState(DualShock4Button.Triangle, b.HasFlag(PadButtons.Triangle));
            p.SetButtonState(DualShock4Button.ShoulderLeft, b.HasFlag(PadButtons.L1));
            p.SetButtonState(DualShock4Button.ShoulderRight, b.HasFlag(PadButtons.R1));
            p.SetButtonState(DualShock4Button.TriggerLeft, b.HasFlag(PadButtons.L2));
            p.SetButtonState(DualShock4Button.TriggerRight, b.HasFlag(PadButtons.R2));
            p.SetButtonState(DualShock4Button.ThumbLeft, b.HasFlag(PadButtons.L3));
            p.SetButtonState(DualShock4Button.ThumbRight, b.HasFlag(PadButtons.R3));
            p.SetButtonState(DualShock4Button.Share, b.HasFlag(PadButtons.Share));
            p.SetButtonState(DualShock4Button.Options, b.HasFlag(PadButtons.Options));
            p.SetButtonState(DualShock4SpecialButton.Ps, b.HasFlag(PadButtons.PS));
            p.SetButtonState(DualShock4SpecialButton.Touchpad, b.HasFlag(PadButtons.Touchpad));
            p.SetDPadDirection(s.Dpad switch
            {
                DpadDir.North => DualShock4DPadDirection.North,
                DpadDir.NorthEast => DualShock4DPadDirection.Northeast,
                DpadDir.East => DualShock4DPadDirection.East,
                DpadDir.SouthEast => DualShock4DPadDirection.Southeast,
                DpadDir.South => DualShock4DPadDirection.South,
                DpadDir.SouthWest => DualShock4DPadDirection.Southwest,
                DpadDir.West => DualShock4DPadDirection.West,
                DpadDir.NorthWest => DualShock4DPadDirection.Northwest,
                _ => DualShock4DPadDirection.None,
            });
            p.SetSliderValue(DualShock4Slider.LeftTrigger, s.L2);
            p.SetSliderValue(DualShock4Slider.RightTrigger, s.R2);
            p.SetAxisValue(DualShock4Axis.LeftThumbX, s.Lx);
            p.SetAxisValue(DualShock4Axis.LeftThumbY, s.Ly);
            p.SetAxisValue(DualShock4Axis.RightThumbX, s.Rx);
            p.SetAxisValue(DualShock4Axis.RightThumbY, s.Ry);
            p.SubmitReport();
        }
        catch (Exception e)
        {
            IsConnected = false;
            Status = "Sanal kontrolcü bağlantısı koptu: " + e.Message;
        }
    }

    private void Cleanup()
    {
        try { _pad?.Disconnect(); } catch { /* zaten kopuk */ }
        _pad = null;
        try { _client?.Dispose(); } catch { /* yok say */ }
        _client = null;
        IsConnected = false;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (IsConnected) Submit(PadState.Neutral);
            Cleanup();
        }
    }
}
