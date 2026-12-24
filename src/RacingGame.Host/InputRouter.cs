using System.Numerics;
using RacingGame.Controls;
using RacingGame.Frontend;

namespace RacingGame.Host;

/// <summary>
/// Décide du sens des touches et de la souris pour le rejeu et la caméra libre :
/// produit les <see cref="ReplayCommandKind"/> et <see cref="FreeCameraCommand"/>. Aucune
/// allocation par image ni par événement.
/// </summary>
internal sealed class InputRouter
{
    private readonly GameHost _host;
    private bool _lookDrag, _panDrag;

    public InputRouter(GameHost host) => _host = host;

    /// <summary>Vrai pendant un glisser (bouton secondaire ou du milieu) : le client capture alors la souris.</summary>
    public bool Dragging => _lookDrag || _panDrag;

    private CameraRig Camera => _host.Camera;
    private bool FreeActive => Camera.FreeActive;
    private bool Blocked => _host.IsEditingInput;

    private bool IsHeld(int code) => _host.IsKeyHeld(code);

    /// <summary>Appui de touche. Vrai si la touche est consommée (elle n'atteint pas les liaisons).</summary>
    public bool OnKey(int code)
    {
        if (Blocked) return false;
        if (_host.HasReplay)
        {
            switch (code)
            {
                case HostKeys.Space: _host.ApplyReplay(new ReplayCommand(ReplayCommandKind.TogglePause)); return true;
                case HostKeys.PageUp: _host.ApplyReplay(new ReplayCommand(ReplayCommandKind.SpeedUp)); return true;
                case HostKeys.PageDown: _host.ApplyReplay(new ReplayCommand(ReplayCommandKind.SpeedDown)); return true;
                case HostKeys.Backspace: _host.ApplyReplay(new ReplayCommand(ReplayCommandKind.Restart)); return true;
            }
        }
        // La vue libre détachée s'ouvre depuis n'importe quelle vue.
        foreach (ActionBindings row in _host.InputProfile.Bindings)
        {
            if (row.Action.Kind != ControlActionKind.FreeCameraFly || !IsKey(row.Primary, code) && !IsKey(row.Secondary, code)) continue;
            Camera.ToggleFreeFlight();
            return true;
        }
        if (!FreeActive) return false;
        foreach (ActionBindings row in _host.InputProfile.Bindings)
        {
            if (row.Action.Kind is not (ControlActionKind.FreeCameraToggleMode or ControlActionKind.FreeCameraToggleFrame
                    or ControlActionKind.FreeCameraRecenter) || !IsKey(row.Primary, code) && !IsKey(row.Secondary, code)) continue;
            RunFreeCameraAction(row.Action.Kind);
            return true;
        }
        return false;
    }

    private static bool IsKey(DigitalBinding? binding, int code) => binding is { Kind: InputKind.Key } && binding.Code == code;

    /// <summary>Action ponctuelle de la caméra libre (touche, ou bouton d'un périphérique) ; sans effet hors caméra libre.</summary>
    public void RunFreeCameraAction(ControlActionKind kind)
    {
        if (!FreeActive || Blocked) return;
        switch (kind)
        {
            case ControlActionKind.FreeCameraToggleMode:
                if (Camera.FreeToggleMode()) _panDrag = false;
                break;
            case ControlActionKind.FreeCameraToggleFrame: Camera.FreeToggleCarFrame(); break;
            case ControlActionKind.FreeCameraRecenter: Camera.ResetFreeCamera(); break;
        }
    }

    /// <summary>Vrai si une des entrées affectées à l'action est tenue. Sans allocation.</summary>
    internal bool IsActionHeld(ControlActionKind kind)
    {
        List<ActionBindings> rows = _host.InputProfile.Bindings;
        for (int i = 0; i < rows.Count; i++)
            if (rows[i].Action.Kind == kind) return IsBindingHeld(rows[i].Primary) || IsBindingHeld(rows[i].Secondary);
        return false;
    }

    private bool IsBindingHeld(DigitalBinding? binding)
    {
        if (binding is null) return false;
        if (binding.Kind == InputKind.Key) return IsHeld(binding.Code);
        IReadOnlyList<DeviceSample> samples = _host.InputSamples;
        for (int i = 0; i < samples.Count; i++)
            if (samples[i].Device.Identity.ReferencesSameDevice(binding.Device) &&
                samples[i].TryRead(InputKind.Button, binding.Code, out float value) && value > 0.5f) return true;
        return false;
    }

    private float Axis(ControlActionKind positive, ControlActionKind negative) =>
        (IsActionHeld(positive) ? 1f : 0f) - (IsActionHeld(negative) ? 1f : 0f);

    public void OnPointer(HostPointerEvent kind, float x, float y)
    {
        if (!FreeActive || Blocked)
        {
            if (Dragging) _lookDrag = _panDrag = false;
            return;
        }
        switch (kind)
        {
            case HostPointerEvent.SecondaryDown: _lookDrag = true; break;
            case HostPointerEvent.SecondaryUp: _lookDrag = false; break;
            case HostPointerEvent.MiddleDown: _panDrag = !Camera.FreeFlying; break;
            case HostPointerEvent.MiddleUp: _panDrag = false; break;
            case HostPointerEvent.Wheel:
                float notches = y;
                if (IsActionHeld(ControlActionKind.FreeCameraFovModifier)) Camera.FreeAdjustFov(-notches);
                else if (_lookDrag && Camera.FreeFlying) Camera.FreeAdjustFlySpeed(notches);
                else if (!Camera.FreeFlying) Camera.FreeZoom(notches);
                break;
            case HostPointerEvent.Move:
                if (_lookDrag) Camera.FreeLook(x, y);
                else if (_panDrag) Camera.FreePan(x, y);
                break;
        }
    }

    /// <summary>À chaque image : entrées continues du vol, selon les affectations du profil.</summary>
    public void Tick()
    {
        if (!FreeActive || Blocked)
        {
            if (Dragging) _lookDrag = _panDrag = false;
            _host.SetFreeInput(default);
            return;
        }
        if (!_lookDrag || !Camera.FreeFlying)
        {
            _host.SetFreeInput(default);
            return;
        }
        Vector3 axes = new(
            Axis(ControlActionKind.FreeCameraRight, ControlActionKind.FreeCameraLeft),
            Axis(ControlActionKind.FreeCameraUp, ControlActionKind.FreeCameraDown),
            Axis(ControlActionKind.FreeCameraForward, ControlActionKind.FreeCameraBackward));
        _host.SetFreeInput(new FreeCameraInput(true, axes, IsActionHeld(ControlActionKind.FreeCameraFast), IsActionHeld(ControlActionKind.FreeCameraSlow)));
    }
}
