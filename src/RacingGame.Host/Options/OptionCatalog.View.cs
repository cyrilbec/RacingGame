using RacingGame.Controls;

namespace RacingGame.Host;

// Groupe « view » : champs de vision, mouvements de vue, rétroviseurs, remises à zéro. Portent sur le véhicule choisi (hors partie)
// ou sur celui de la partie, par HostSettings (VehicleSettingsSession).
public sealed partial class OptionCatalog
{
    private const double MirrorStepDegrees = 0.5;

    private static readonly (string Id, string Label, HostMirror Mirror)[] Mirrors =
        [("left", "gauche", HostMirror.Left), ("right", "droit", HostMirror.Right), ("center", "central", HostMirror.Center)];

    private static MirrorView MirrorOf(UserSettingsView s, HostMirror m) => m switch
    {
        HostMirror.Left => s.MirrorLeft, HostMirror.Right => s.MirrorRight, _ => s.MirrorCenter,
    };

    private void BuildView()
    {
        Add(new(new("view.fov", "view", "Champ de vision", OptionKind.Integer, OptionApply.Immediate,
                VehicleUserSettings.MinInteriorFovDegrees, VehicleUserSettings.MaxInteriorFovDegrees, 1, "°"),
            () => OptionValue.Of(Math.Round(Stored.InteriorFovDegrees)), v => { _settings.SetInteriorFov((float)v.Number); return true; }));
        Add(new(new("view.hoodFov", "view", "Champ de vision du capot", OptionKind.Integer, OptionApply.Immediate,
                VehicleUserSettings.MinHoodFovDegrees, VehicleUserSettings.MaxHoodFovDegrees, 1, "°"),
            () => OptionValue.Of(Math.Round(Stored.HoodFovDegrees ?? Controls.Cockpit.DefaultHoodFovDegrees)),
            v => { _settings.SetHoodFov((float)v.Number); return true; }));
        Add(new(new("view.motion", "view", "Mouvements de vue", OptionKind.Integer, OptionApply.Immediate,
                0, VehicleUserSettings.MaxViewMotionPercent, 1, "%"),
            () => OptionValue.Of(Math.Round(Stored.ViewMotionPercent)), v => { _settings.SetViewMotion((float)v.Number); return true; }));
        foreach ((string id, string label, HostMirror mirror) in Mirrors)
        {
            Add(new(new($"view.mirror.{id}.yaw", "view", $"Rétroviseur {label} : lacet", OptionKind.Real, OptionApply.Immediate,
                    -MirrorAdjustment.MaxDegrees, MirrorAdjustment.MaxDegrees, MirrorStepDegrees, "°"),
                () => OptionValue.Of(Math.Round(MirrorOf(Stored, mirror).YawDegrees, 4)),
                v => { _settings.SetMirror(mirror, (float)v.Number, MirrorOf(Stored, mirror).PitchDegrees); return true; }));
            Add(new(new($"view.mirror.{id}.pitch", "view", $"Rétroviseur {label} : tangage", OptionKind.Real, OptionApply.Immediate,
                    -MirrorAdjustment.MaxDegrees, MirrorAdjustment.MaxDegrees, MirrorStepDegrees, "°"),
                () => OptionValue.Of(Math.Round(MirrorOf(Stored, mirror).PitchDegrees, 4)),
                v => { _settings.SetMirror(mirror, MirrorOf(Stored, mirror).YawDegrees, (float)v.Number); return true; }));
        }

        foreach ((string id, string label, HostMirror mirror) in Mirrors.Take(2))
            Add(new(new($"view.mirror.{id}.custom", "view", $"Rétroviseur {label} réglé", OptionKind.Toggle, OptionApply.Immediate, 0, 1, 1, ""),
                () => OptionValue.Of((mirror == HostMirror.Left ? Stored.MirrorLeftCustom : Stored.MirrorRightCustom)
                    ?? MirrorOf(Stored, mirror) != default),
                v => { _settings.SetMirrorCustom(mirror, v.AsBool); return true; }));
        AddCommand("view.resetFov", "Champ de vision par défaut", hs => hs.ResetFov());
        AddCommand("view.resetSeat", "Siège par défaut", hs => hs.ResetSeat());
        AddCommand("view.resetMirrors", "Rétroviseurs par défaut", hs => hs.ResetMirrors());
        BuildViewFeel();
    }

    private void AddCommand(string id, string label, Action<HostSettings> run) =>
        Add(new(new(id, "view", label, OptionKind.Command, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(false), _ => { run(_settings); return true; }));
}
