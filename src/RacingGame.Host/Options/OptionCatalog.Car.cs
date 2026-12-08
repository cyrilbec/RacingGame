using RacingGame.Frontend;
using RacingGame.Physics.Contracts;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

// Groupe « car » : aides, répartition de freinage, pédale, cartographie moteur, dégâts. Portent sur session.vehicle (hors partie)
// ou sur le véhicule de la partie ; mêmes écritures que CockpitAdjustments.Adjust, par HostSettings.
public sealed partial class OptionCatalog
{
    /// <summary>Véhicule de la partie en cours : le cockpit est déjà configuré par l'hôte.</summary>
    internal sealed record GameBinding(string VehicleId, CockpitSpecs? Cockpit, float DefaultFrontBrakePercent);

    private sealed record VehicleCockpit(CockpitSpecs? Specs, float FrontBrakePercent, float HoodFovDegrees)
    {
        public IReadOnlyList<OptionChoice> EngineMapChoices { get; } = Specs?.EngineMaps is { } maps
            ? [.. maps.Select((m, i) => new OptionChoice(Invariant(i), m.Name.Length > 0 ? m.Name : $"Carte {i + 1}"))] : [];
    }

    private static readonly IReadOnlyList<OptionChoice> DamageChoices =
        [new(nameof(HostDamageMode.Full), "Complets"), new(nameof(HostDamageMode.VisualOnly), "Visuels seulement"), new(nameof(HostDamageMode.Off), "Désactivés")];

    private static readonly IReadOnlyList<OptionChoice> HeadlightChoices =
        [new(nameof(HostHeadlightsMode.Auto), "Automatiques"), new(nameof(HostHeadlightsMode.Always), "Toujours"), new(nameof(HostHeadlightsMode.Never), "Jamais")];

    private readonly Dictionary<string, VehicleCockpit> _cockpits = [];
    private VehicleCockpit? _gameCockpit;

    private VehicleCockpit CurrentCockpit
    {
        get
        {
            if (_game is { } game) return _gameCockpit ??= new(game.Cockpit, game.DefaultFrontBrakePercent, Controls.Cockpit.DefaultHoodFovDegrees);
            string id = VehicleId;
            if (_cockpits.TryGetValue(id, out VehicleCockpit? known)) return known;
            var definition = HostSettings.ReadVehiclePackage(_content, Vehicle.ManifestPath);
            float brake = definition.Physics.ToVehicleSpecs(null, null, ReplayConditionsCodec.ResolveCompound(definition.Physics, null)).DefaultFrontBrakeSharePercent;
            return _cockpits[id] = new(definition.Physics.Cockpit, brake, definition.Visual.ResolveHoodCamera()?.FovDegrees ?? CameraRig.BaseFov);
        }
    }

    private CockpitSpecs? Specs => CurrentCockpit.Specs;

    private UserSettingsView Stored => _settings.Vehicle;

    /// <summary>Hors partie : le réglage du véhicule choisi est lu et écrit sous son identifiant.</summary>
    private void BindCockpit()
    {
        if (_game is not null) return;
        VehicleCockpit cockpit = CurrentCockpit;
        Controls.Cockpit.VehicleId = VehicleId;
        Controls.Cockpit.ConfigureCockpit(cockpit.Specs, cockpit.FrontBrakePercent);
        Controls.Cockpit.DefaultHoodFovDegrees = cockpit.HoodFovDegrees;
    }

    private void RefreshCockpitDescriptors()
    {
        CockpitSpecs? s = Specs;
        UpdateDescriptor("car.abs", d => d with { Max = s?.Abs?.Levels ?? 0 });
        UpdateDescriptor("car.tc", d => d with { Max = s?.TractionControl?.Levels ?? 0 });
        UpdateDescriptor("car.throttle", d => d with { Max = s?.ThrottleShape?.Levels ?? 0 });
        BrakeBiasSpecs bias = s?.BrakeBias ?? new();
        UpdateDescriptor("car.brakeBias", d => d with { Min = bias.MinimumOffsetPercent, Max = bias.MaximumOffsetPercent, Step = bias.StepPercent });
    }

    private void BuildCar()
    {
        Add(new(new("car.abs", "car", "ABS", OptionKind.Integer, OptionApply.Immediate, 0, 0, 1, ""),
            () => OptionValue.Of(Specs?.Abs is { } abs ? abs.Clamp(Stored.AbsLevel ?? abs.DefaultLevel) : 0),
            v => { _settings.SetAbsLevel((int)v.Number); return true; })
        { Visible = () => Specs?.Abs is not null });
        Add(new(new("car.tc", "car", "Antipatinage", OptionKind.Integer, OptionApply.Immediate, 0, 0, 1, ""),
            () => OptionValue.Of(Specs?.TractionControl is { } tc ? tc.Clamp(Stored.TcLevel ?? tc.DefaultLevel) : 0),
            v => { _settings.SetTcLevel((int)v.Number); return true; })
        { Visible = () => Specs?.TractionControl is not null });
        BrakeBiasSpecs bias = new();
        Add(new(new("car.brakeBias", "car", "Répartition de freinage", OptionKind.Real, OptionApply.Immediate,
                bias.MinimumOffsetPercent, bias.MaximumOffsetPercent, bias.StepPercent, "%"),
            () => OptionValue.Of(Specs?.BrakeBias is { } b ? Math.Round(b.Clamp(Stored.BrakeBiasOffsetPercent ?? 0f), 4) : 0),
            v => { _settings.SetBrakeBiasOffset((float)v.Number); return true; })
        { Enabled = () => Specs?.BrakeBias is not null });
        Add(new(new("car.throttle", "car", "Pédale d'accélérateur", OptionKind.Integer, OptionApply.Immediate, 0, 0, 1, ""),
            () => OptionValue.Of(Specs?.ThrottleShape is { } shape ? shape.Clamp(Stored.ThrottleLevel ?? shape.DefaultLevel) : 0),
            v => { _settings.SetThrottleLevel((int)v.Number); return true; })
        { Visible = () => Specs?.ThrottleShape is not null });
        Add(new(new("car.engineMap", "car", "Cartographie moteur", OptionKind.Choice, OptionApply.Immediate, 0, 0, 0, ""),
            () => OptionValue.Of(Invariant(Specs is { EngineMaps: { Length: > 0 } maps } s ? Math.Clamp(Stored.EngineMap ?? s.DefaultEngineMap, 0, maps.Length - 1) : 0)),
            v => { _settings.SetEngineMap(int.Parse(v.Choice!, System.Globalization.CultureInfo.InvariantCulture)); return true; })
        { Choices = () => CurrentCockpit.EngineMapChoices, Visible = () => Specs?.EngineMaps is { Length: > 1 } });
        Add(new(new("car.damage", "car", "Dégâts", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Stored.DamageMode.ToString()),
            v => { _settings.SetDamageMode(Enum.Parse<HostDamageMode>(v.Choice!)); return true; })
        { Choices = () => DamageChoices });
        Add(new(new("car.headlights", "car", "Phares", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_settings.Time.Headlights.ToString()),
            v => _settings.SetTime(_settings.Time with { Headlights = Enum.Parse<HostHeadlightsMode>(v.Choice!) }))
        { Choices = () => HeadlightChoices });
    }
}
