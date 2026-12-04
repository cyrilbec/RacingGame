using System.Numerics;
using RacingGame.Frontend;

namespace RacingGame.Host;

/// <summary>
/// Décide du sens des touches et de la souris pour le rejeu et la caméra libre (contrat-frontiere.md, « Rejeu et caméra libre ») :
/// produit les mêmes <see cref="ReplayCommandKind"/> et <see cref="FreeCameraCommand"/> que le client avant le plan launcher. Aucune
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
        if (!FreeActive) return false;
        switch (code)
        {
            case HostKeys.Tab:
                if (Camera.FreeToggleMode()) SetPan(false);
                return true;
            case HostKeys.End: Camera.FreeToggleCarFrame(); return true;
            case HostKeys.Home: Camera.ResetFreeCamera(); return true;
        }
        return false;
    }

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
                if (IsHeld(HostKeys.Ctrl)) Camera.FreeAdjustFov(-notches);
                else if (_lookDrag && Camera.FreeFlying) Camera.FreeAdjustFlySpeed(notches);
                else if (!Camera.FreeFlying) Camera.FreeZoom(notches);
                break;
            case HostPointerEvent.Move:
                if (_lookDrag) Camera.FreeLook(x, y);
                else if (_panDrag) Camera.FreePan(x, y);
                break;
        }
    }

    /// <summary>À chaque image : entrées continues du vol (W/A/S/D, E monte, Q descend, Maj rapide, Alt lent).</summary>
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
            (IsHeld(HostKeys.D) ? 1f : 0f) - (IsHeld(HostKeys.A) ? 1f : 0f),
            (IsHeld(HostKeys.E) ? 1f : 0f) - (IsHeld(HostKeys.Q) ? 1f : 0f),
            (IsHeld(HostKeys.W) ? 1f : 0f) - (IsHeld(HostKeys.S) ? 1f : 0f));
        _host.SetFreeInput(new FreeCameraInput(true, axes, IsHeld(HostKeys.Shift), IsHeld(HostKeys.Alt)));
    }

    private void SetPan(bool on) => _panDrag = on;
}
