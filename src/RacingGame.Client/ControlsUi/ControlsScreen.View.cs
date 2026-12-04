using Godot;
using RacingGame.Controls;

namespace RacingGame.Client.ControlsUi;

// Réglages de vue du véhicule courant (FOV intérieur et capot, siège, mouvements de la vue), onglet des profils.
internal sealed partial class ControlsScreen
{
    private void BuildViewSettings()
    {
        HBoxContainer fov = Row(_content, 10);
        Text(fov, "Champ de vision vertical — vue intérieure (°, échelle LMU, véhicule courant)", 15, Muted);
        _interiorFov = new SpinBox
        {
            Name = "InteriorFov", MinValue = VehicleUserSettings.MinInteriorFovDegrees, MaxValue = VehicleUserSettings.MaxInteriorFovDegrees,
            Step = 1, Value = VehicleUserSettings.DefaultInteriorFovDegrees, CustomMinimumSize = new(130, 0)
        };
        _interiorFov.ValueChanged += value => { if (!_updating) _host.Cockpit.SetInteriorFov((float)value); };
        fov.AddChild(_interiorFov);
        Button resetFov = new() { Name = "ResetFov", Text = "Réinitialiser le FOV (véhicule courant)" };
        resetFov.Pressed += () => { _host.Cockpit.ResetFov(); RefreshVehicleSettings(); };
        fov.AddChild(resetFov);
        HBoxContainer hoodFov = Row(_content, 10);
        Text(hoodFov, "Champ de vision vertical — vue capot (°, véhicule courant)", 15, Muted);
        _hoodFov = new SpinBox
        {
            Name = "HoodFov", MinValue = VehicleUserSettings.MinHoodFovDegrees, MaxValue = VehicleUserSettings.MaxHoodFovDegrees,
            Step = 1, Value = VehicleUserSettings.DefaultHoodFovDegrees, CustomMinimumSize = new(130, 0)
        };
        _hoodFov.ValueChanged += value => { if (!_updating) _host.Cockpit.SetHoodFov((float)value); };
        hoodFov.AddChild(_hoodFov);
        Button resetSeat = new() { Name = "ResetSeat", Text = "Réinitialiser le siège (véhicule courant)" };
        resetSeat.Pressed += () =>
        {
            _host.Cockpit.ResetSeat();
        };
        fov.AddChild(resetSeat);
        HBoxContainer motion = Row(_content, 10);
        Text(motion, "Mouvements de la vue cockpit et des harnais (%, 0 = fixe, véhicule courant)", 15, Muted);
        _viewMotion = new SpinBox
        {
            Name = "ViewMotion", MinValue = 0, MaxValue = VehicleUserSettings.MaxViewMotionPercent,
            Step = 5, Value = VehicleUserSettings.DefaultViewMotionPercent, CustomMinimumSize = new(130, 0)
        };
        _viewMotion.ValueChanged += value => { if (!_updating) _host.Cockpit.SetViewMotion((float)value); };
        motion.AddChild(_viewMotion);
    }
}
