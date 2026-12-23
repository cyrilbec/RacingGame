using RacingGame.Race.Protocol;
using RacingGame.Race.Udp;

namespace RacingGame.Host;

// Groupe « session » : véhicule, spéciale, composé, carburant, masse, gomme, adversaires. Valeurs tenues en mémoire (requête)
// ou dans les magasins météo et gomme.
public sealed partial class OptionCatalog
{
    private static readonly (string Id, string Label, float Level)[] RubberLevels =
        [("new", "Neuve", 0f), ("practice", "Essais", 0.5f), ("race", "Course", 1f)];

    private static readonly IReadOnlyList<OptionChoice> RubberChoices = [.. RubberLevels.Select(r => new OptionChoice(r.Id, r.Label))];

    private VehicleOption[] _vehicles = [];
    private string[] _vehicleIds = [];
    private StageOption[] _stages = [];
    private IReadOnlyList<OptionChoice> _vehicleChoices = NoChoices, _stageChoices = NoChoices;
    private Dictionary<string, IReadOnlyList<OptionChoice>> _compoundChoices = [], _liveryChoices = [];
    private int _vehicleIndex, _stageIndex, _opponents, _raceLaps, _netLatencyMs, _netLossPercent;
    private bool _ghost = true, _aiPipeline;
    private int _aiLevel = 80;
    private string _multiplayer = "aucun", _joinCode = "";
    private int _hostPort = DefaultHostPort;
    private double? _fuelLiters, _driverKg;
    private string? _opponentVehicle;

    private const int DefaultHostPort = 47800;

    private static readonly IReadOnlyList<OptionChoice> MultiplayerChoices =
        [new("aucun", "Aucun / IA locale"), new("heberger", "Héberger"), new("rejoindre", "Rejoindre")];

    private bool Hosting => _multiplayer == "heberger";

    private bool Joining => _multiplayer == "rejoindre";

    private MultiplayerMode Mode => Hosting ? MultiplayerMode.Host : Joining ? MultiplayerMode.Join : MultiplayerMode.None;

    /// <summary>Clé enregistrée de la partie hébergée ; tirée et enregistrée au premier besoin.</summary>
    private string EnsureHostKey()
    {
        if (_settings.HostKey is { } key) return key;
        key = Multiplayer.HostKeys.New();
        _settings.SetHostKey(key);
        return key;
    }

    private string ConnectionCodeText()
    {
        byte[] key = new byte[ConnectionCode.KeyBytes];
        return _settings.HostKey is { } text && ConnectionCode.TryDecodeKey(text, key) ? ConnectionCode.Format(LocalAddress.Find(), _hostPort, key) : "";
    }

    private VehicleOption Vehicle => _vehicles[_vehicleIndex];

    private string VehicleId => _vehicleIds[_vehicleIndex];

    private StageOption Stage => _stages[_stageIndex];

    private static string IdOf(VehicleOption vehicle) =>
        Path.GetFileName(Path.GetDirectoryName(vehicle.ManifestPath.Replace('/', Path.DirectorySeparatorChar)))!;

    private static double Density(VehicleOption v) => v.FuelDensityKgPerLiter > 0 ? v.FuelDensityKgPerLiter : 1;

    private static double FuelMaxLiters(VehicleOption v) => Math.Max(1, v.FuelCapacityKg / Density(v));

    private double FuelLiters => Math.Clamp(_fuelLiters ?? Vehicle.DefaultFuelKg / Density(Vehicle), 1, FuelMaxLiters(Vehicle));

    private double DriverKg => Math.Clamp(_driverKg ?? Vehicle.DefaultDriverKg, OptionBounds.DriverMassMinKg, OptionBounds.DriverMassMaxKg);

    private string OpponentVehicleId => _opponentVehicle is { } id && _vehicleIds.Contains(id) ? id : VehicleId;

    private string Compound
    {
        get
        {
            string saved = _settings.Weather.Compound;
            return Vehicle.TireCompounds.Any(c => c.Name == saved) ? saved : Vehicle.DefaultTireCompound;
        }
    }

    /// <summary>Livrée du véhicule : le choix enregistré s'il existe encore dans le manifeste, sinon la livrée par défaut ; vide sans livrées.</summary>
    private string Livery
    {
        get
        {
            string? saved = _settings.Vehicle.LiveryId;
            return Vehicle.Liveries?.Any(l => l.Id == saved) == true ? saved! : Vehicle.DefaultLivery;
        }
    }

    private void BuildSession()
    {
        _vehicles = HostSettings.Vehicles(_content);
        _stages = HostSettings.Stages(_content);
        if (_vehicles.Length == 0 || _stages.Length == 0) throw new InvalidOperationException("Le contenu ne contient aucun véhicule ou aucune spéciale.");
        _vehicleIds = [.. _vehicles.Select(IdOf)];
        _vehicleChoices = [.. _vehicles.Select((v, i) => new OptionChoice(_vehicleIds[i], v.DisplayName))];
        _stageChoices = [.. _stages.Select(s => new OptionChoice(s.Id, s.DisplayName))];
        for (int i = 0; i < _vehicles.Length; i++)
            _compoundChoices[_vehicleIds[i]] = [.. _vehicles[i].TireCompounds.Select(c => new OptionChoice(c.Name, c.Label))];

        Add(new(new("session.vehicle", "session", "Véhicule", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(VehicleId), v => { SetVehicle(Array.IndexOf(_vehicleIds, v.Choice)); return true; })
        { Choices = () => _vehicleChoices, InRequest = true });
        Add(new(new("session.stage", "session", "Spéciale", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Stage.Id), v => { _stageIndex = Array.FindIndex(_stages, s => s.Id == v.Choice); ProposeFromClimate(); return true; })
        { Choices = () => _stageChoices, InRequest = true });
        Add(new(new("session.compound", "session", "Gommes", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Compound), v => WriteWeather(w => w with { Compound = v.Choice! }))
        { Choices = () => _compoundChoices[VehicleId], InRequest = true });
        for (int i = 0; i < _vehicles.Length; i++)
            _liveryChoices[_vehicleIds[i]] = [.. (_vehicles[i].Liveries ?? []).Select(l => new OptionChoice(l.Id, l.Label))];
        Add(new(new("session.livery", "session", "Livrée", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(Livery), v => { _settings.SetLivery(v.Choice == Vehicle.DefaultLivery ? null : v.Choice); return true; })
        { Choices = () => _liveryChoices[VehicleId], Visible = () => Vehicle.Liveries is { Count: > 1 }, InRequest = true });
        Add(new(new("session.fuel", "session", "Carburant", OptionKind.Real, OptionApply.NextStart, 1, FuelMaxLiters(Vehicle), 1, "L"),
            () => OptionValue.Of(FuelLiters), v => { _fuelLiters = v.Number; return true; })
        { Enabled = () => Vehicle.FuelSimulated, InRequest = true });
        Add(new(new("session.driverMass", "session", "Masse du pilote", OptionKind.Real, OptionApply.NextStart,
                OptionBounds.DriverMassMinKg, OptionBounds.DriverMassMaxKg, 1, "kg"),
            () => OptionValue.Of(DriverKg), v => { _driverKg = v.Number; return true; })
        { InRequest = true });
        Add(new(new("session.rubber", "session", "Gomme sur la piste", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(RubberId(_settings.RubberLevel(Stage.Id))),
            v => _settings.SetRubberLevel(Stage.Id, RubberLevels.First(r => r.Id == v.Choice).Level))
        { Choices = () => RubberChoices, Enabled = () => Stage.HasRubberMap, InRequest = true });
        Add(new(new("session.opponents", "session", "Adversaires", OptionKind.Integer, OptionApply.NextStart, 0, OpponentViews.MaxOpponents, 1, ""),
            () => OptionValue.Of(_opponents), v => { _opponents = (int)v.Number; return true; })
        { Visible = () => !Joining, InRequest = true });
        Add(new(new("session.raceLaps", "session", "Tours de course (0 = libre)", OptionKind.Integer, OptionApply.NextStart, 0, RacingGame.Race.Protocol.RaceFormat.MaxLaps, 1, ""),
            () => OptionValue.Of(_raceLaps), v => { _raceLaps = (int)v.Number; return true; })
        { Visible = () => !Joining, InRequest = true });
        Add(new(new("session.netLatencyMs", "session", "Latence réseau simulée (ms)", OptionKind.Integer, OptionApply.NextStart, 0, 300, 10, ""),
            () => OptionValue.Of(_netLatencyMs), v => { _netLatencyMs = (int)v.Number; return true; })
        { Visible = () => _multiplayer == "aucun", InRequest = true });
        Add(new(new("session.netLossPercent", "session", "Pertes réseau simulées (%)", OptionKind.Integer, OptionApply.NextStart, 0, 10, 1, ""),
            () => OptionValue.Of(_netLossPercent), v => { _netLossPercent = (int)v.Number; return true; })
        { Visible = () => _multiplayer == "aucun", InRequest = true });
        Add(new(new("session.aiPipeline", "session", "Monde des IA en pipeline", OptionKind.Toggle, OptionApply.NextStart, 0, 1, 1, ""),
            () => OptionValue.Of(_aiPipeline), v => { _aiPipeline = v.AsBool; return true; })
        { Visible = () => _opponents > 0 && _multiplayer == "aucun", InRequest = true });
        Add(new(new("session.aiLevel", "session", "Niveau des IA", OptionKind.Integer, OptionApply.NextStart, 0, 100, 1, ""),
            () => OptionValue.Of(_aiLevel), v => { _aiLevel = (int)v.Number; return true; })
        { Visible = () => _opponents > 0 && !Joining, InRequest = true });
        Add(new(new("session.ghost", "session", "Fantôme du meilleur tour", OptionKind.Toggle, OptionApply.NextStart, 0, 1, 1, ""),
            () => OptionValue.Of(_ghost), v => { _ghost = v.AsBool; return true; })
        { Visible = () => _opponents == 0 && _raceLaps == 0 && _multiplayer == "aucun", InRequest = true });
        Add(new(new("session.opponentVehicle", "session", "Véhicule des adversaires", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(OpponentVehicleId), v => { _opponentVehicle = v.Choice; return true; })
        { Choices = () => _vehicleChoices, Visible = () => _opponents > 0 && !Joining, InRequest = true });
        Add(new(new("session.tireBlankets", "session", "Couvertures chauffantes (°C, 0 = sans)", OptionKind.Integer, OptionApply.NextStart,
                OptionBounds.TireBlanketMin, OptionBounds.TireBlanketMax, 1, "°C"),
            () => OptionValue.Of(_settings.Weather.TireBlanketC),
            v => WriteWeather(w => w with { TireBlanketC = (int)v.Number is > 0 and < 40 ? 40 : (int)v.Number }))
        { InRequest = true });
        Add(new(new("session.multiplayer", "session", "Multijoueur", OptionKind.Choice, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_multiplayer),
            v =>
            {
                _multiplayer = v.Choice!;
                if (Hosting) EnsureHostKey();
                return true;
            })
        { Choices = () => MultiplayerChoices, InRequest = true });
        Add(new(new("session.joinCode", "session", "Code de connexion", OptionKind.Text, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(_joinCode), v => { _joinCode = v.Choice!; return true; })
        { Visible = () => Joining, InRequest = true });
        Add(new(new("session.hostPort", "session", "Port d'écoute", OptionKind.Integer, OptionApply.NextStart, 1024, 65535, 1, ""),
            () => OptionValue.Of(_hostPort), v => { _hostPort = (int)v.Number; return true; })
        { Visible = () => Hosting, InRequest = true });
        Add(new(new("session.connectionCode", "session", "Code à communiquer", OptionKind.Text, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(ConnectionCodeText()), _ => false)
        { Visible = () => Hosting, Enabled = () => false });
        Add(new(new("session.newHostKey", "session", "Nouveau code", OptionKind.Command, OptionApply.NextStart, 0, 0, 0, ""),
            () => OptionValue.Of(false), _ => _settings.SetHostKey(Multiplayer.HostKeys.New()))
        { Visible = () => Hosting, InRequest = true });
    }

    private static string RubberId(float level) => RubberLevels.MinBy(r => Math.Abs(r.Level - level)).Id;

    /// <summary>Change de véhicule : composé, carburant et masse reprennent les défauts du nouveau véhicule ; les listes sont en cache.</summary>
    private void SetVehicle(int index)
    {
        _vehicleIndex = index;
        _fuelLiters = null;
        _driverKg = null;
        _setupName = "";
        if (_settings.Weather.Compound != Compound) WriteWeather(w => w with { Compound = Compound });
        RefreshVehicleDescriptors();
        BindCockpit();
    }

    /// <summary>Requête de session issue des valeurs en cours.</summary>
    public SessionRequest BuildRequest() => new()
    {
        VehicleId = VehicleId,
        StageId = Stage.Id,
        FuelLoadKg = Vehicle.FuelSimulated ? (float)(FuelLiters * Density(Vehicle)) : null,
        DriverMassKg = (float)DriverKg,
        LiveryId = Vehicle.Liveries is { Count: > 0 } ? Livery : null,
        RubberLevel = _settings.RubberLevel(Stage.Id),
        Opponents = [.. Enumerable.Repeat(OpponentVehicleId, _opponents)],
        RaceLaps = _raceLaps,
        NetLatencyMs = _netLatencyMs,
        NetLossPercent = _netLossPercent,
        AiPipeline = _aiPipeline,
        AiLevel = _aiLevel,
        Ghost = _ghost,
        Multiplayer = Mode,
        JoinCode = Joining ? _joinCode : null,
        HostPort = Hosting ? _hostPort : 0,
        HostKey = Hosting ? _settings.HostKey : null,
        Conditions = _settings.Conditions(Compound),
        Birds = _settings.Wildlife.Birds,
    };
}
