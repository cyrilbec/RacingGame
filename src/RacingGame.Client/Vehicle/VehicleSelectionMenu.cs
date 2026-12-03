using System.Globalization;
using Godot;
using RacingGame.Client.Controls;
using RacingGame.Client.ControlsUi;
using RacingGame.Client.Gameplay;
using RacingGame.Client.Track;
using RacingGame.Host;

namespace RacingGame.Client.Vehicle;

public partial class VehicleSelectionMenu : Control
{
    [Export] public PackedScene DrivingScene { get; set; } = null!;

    private VehicleCatalog.Entry[] _entries = [];
    private StageCatalog.Entry[] _stages = [];
    private OptionButton _stageSelection = null!;
    private OptionButton _rubberSelection = null!;
    private OptionButton _weatherPreset = null!, _weatherScale = null!, _waterInitial = null!, _tireCompound = null!;
    private HSlider _weatherIntensity = null!;
    private Label _weatherIntensityValue = null!, _weatherIntensityLabel = null!, _weatherSeedLabel = null!;
    private Control _weatherIntensityRow = null!;
    private SpinBox _weatherSeed = null!;
    private ItemList _vehicles = null!;
    private Button _startButton = null!;
    private Label _status = null!;
    private HSlider _fuelSlider = null!;
    private Label _fuelValue = null!;
    private SpinBox _driverMass = null!;
    private bool _updatingFuelSlider;
    private bool _updatingDriver;

    // Choices survive a return to the menu during the session; nothing is saved on disk.
    private static readonly Dictionary<string, float> s_fuelKg = [];
    private static float? s_driverMassKg;

    public override void _Ready()
    {
        _vehicles = GetNode<ItemList>("%Vehicles");
        _stageSelection = GetNode<OptionButton>("%Stages");
        _rubberSelection = GetNode<OptionButton>("%RubberLevel");
        _rubberSelection.AddItem("Neuve");
        _rubberSelection.AddItem("Essais");
        _rubberSelection.AddItem("Course");
        SetUpWeather();
        _startButton = GetNode<Button>("%StartButton");
        _status = GetNode<Label>("%Status");
        GetNode<Button>("%ControlsButton").Pressed += OpenControls;
        GetNode<Button>("%ReplayButton").Pressed += OpenReplayDialog;
        _fuelSlider = GetNode<HSlider>("%FuelSlider");
        _fuelValue = GetNode<Label>("%FuelValue");
        _driverMass = GetNode<SpinBox>("%DriverMass");
        _fuelSlider.ValueChanged += OnFuelChanged;
        _updatingDriver = true;
        _driverMass.Value = s_driverMassKg ?? DefaultDriverKg;
        _updatingDriver = false;
        _driverMass.ValueChanged += value =>
        {
            if (_updatingDriver) return;
            s_driverMassKg = (float)value;
            _status.Text = "";
        };

        _entries = VehicleCatalog.Discover();
        foreach (VehicleCatalog.Entry entry in _entries)
            _vehicles.AddItem(entry.DisplayName);

        _stages = StageCatalog.Discover();
        foreach (StageCatalog.Entry stage in _stages)
            _stageSelection.AddItem(stage.DisplayName);
        _stageSelection.ItemSelected += OnStageSelected;
        _rubberSelection.ItemSelected += index =>
        {
            int stageIndex = _stageSelection.Selected;
            if (stageIndex >= 0 && stageIndex < _stages.Length)
                RubberLevelSettings.Set(_stages[stageIndex].Id, index * .5f);
        };

        // Lancement direct en rejeu : godot --path <client> -- --replay <fichier.rgreplay>.
        if (ReplayLauncher.RequestedPath(OS.GetCmdlineUserArgs()) is { } replayPath)
            Callable.From(() => StartReplay(replayPath)).CallDeferred();

        if (_stages.Length == 0)
        {
            _status.Text = "Aucune spéciale disponible.";
            return;
        }
        if (_entries.Length == 0)
        {
            _status.Text = "Aucun véhicule disponible.";
            return;
        }

        _stageSelection.Select(0);
        OnStageSelected(0);
        _vehicles.ItemSelected += index => { _status.Text = ""; UpdateFuelSlider((int)index); UpdateTireCompounds((int)index); };
        _vehicles.ItemActivated += index => StartStage((int)index);
        _startButton.Pressed += () => StartStage(_vehicles.GetSelectedItems().FirstOrDefault(-1));
        _vehicles.Select(0);
        UpdateFuelSlider(0);
        UpdateTireCompounds(0);
        _vehicles.GrabFocus();
        _startButton.Disabled = false;
    }

    private const float DefaultDriverKg = 80f;

    private static readonly string[] PresetNames =
        ["Sec", "Pluie constante", "Averse passagère", "Pluie qui s'installe", "Séchage", "Aléatoire"];
    private static readonly string[] InitialNames = ["Selon la météo", "Sec", "Humide", "Mouillé", "Détrempé"];

    private void SetUpWeather()
    {
        _weatherPreset = GetNode<OptionButton>("%WeatherPreset");
        _weatherScale = GetNode<OptionButton>("%WeatherScale");
        _waterInitial = GetNode<OptionButton>("%WaterInitial");
        _tireCompound = GetNode<OptionButton>("%TireCompound");
        _weatherIntensity = GetNode<HSlider>("%WeatherIntensity");
        _weatherIntensityValue = GetNode<Label>("%WeatherIntensityValue");
        _weatherIntensityLabel = GetNode<Label>("%WeatherIntensityLabel");
        _weatherIntensityRow = GetNode<Control>("%WeatherIntensityRow");
        _weatherSeedLabel = GetNode<Label>("%WeatherSeedLabel");
        _weatherSeed = GetNode<SpinBox>("%WeatherSeed");
        foreach (string name in PresetNames) _weatherPreset.AddItem(name);
        foreach (double scale in WeatherMenuSettings.Scales) _weatherScale.AddItem(string.Create(CultureInfo.InvariantCulture, $"×{scale:F0}"));
        foreach (string name in InitialNames) _waterInitial.AddItem(name);
        _weatherPreset.Select(WeatherMenuSettings.Preset);
        _weatherScale.Select(WeatherMenuSettings.ScaleIndex);
        _waterInitial.Select(WeatherMenuSettings.InitialIndex);
        _weatherIntensity.Value = WeatherMenuSettings.Intensity;
        _weatherSeed.Value = WeatherMenuSettings.Seed;
        OptionButton quality = GetNode<OptionButton>("%RenderQuality");
        foreach (RenderQuality item in RenderQualitySettings.All) quality.AddItem(item.ToString());
        quality.Select((int)RenderQualitySettings.Current);
        quality.ItemSelected += index => RenderQualitySettings.Save((RenderQuality)(int)index);
        RefreshWeatherRows();
        _weatherPreset.ItemSelected += index => { WeatherMenuSettings.Preset = (int)index; RefreshWeatherRows(); };
        _weatherScale.ItemSelected += index => WeatherMenuSettings.ScaleIndex = (int)index;
        _waterInitial.ItemSelected += index => WeatherMenuSettings.InitialIndex = (int)index;
        _weatherIntensity.ValueChanged += value => { WeatherMenuSettings.Intensity = (int)value; RefreshWeatherRows(); };
        _weatherSeed.ValueChanged += value => WeatherMenuSettings.Seed = (int)value;
        _tireCompound.ItemSelected += index =>
        {
            if (_tireCompound.GetItemMetadata((int)index).AsString() is { Length: > 0 } name) WeatherMenuSettings.Compound = name;
        };
    }

    /// <summary>The intensity only matters for the constant rain and the seed for the random weather.</summary>
    private void RefreshWeatherRows()
    {
        bool constant = WeatherMenuSettings.Preset == (int)HostWeatherPreset.Constant;
        bool random = WeatherMenuSettings.Preset == (int)HostWeatherPreset.Random;
        _weatherIntensityLabel.Visible = constant;
        _weatherIntensityRow.Visible = constant;
        _weatherSeedLabel.Visible = random;
        _weatherSeed.Visible = random;
        _weatherIntensityValue.Text = ((int)_weatherIntensity.Value).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Lists the compounds of the selected vehicle; keeps the remembered one when the car has it, else its default.</summary>
    private void UpdateTireCompounds(int index)
    {
        if (index < 0 || index >= _entries.Length) return;
        VehicleCatalog.Entry entry = _entries[index];
        _tireCompound.Clear();
        string wanted = entry.TireCompounds.Any(c => string.Equals(c.Name, WeatherMenuSettings.Compound, StringComparison.OrdinalIgnoreCase))
            ? WeatherMenuSettings.Compound : entry.DefaultTireCompound;
        int selected = 0;
        for (int i = 0; i < entry.TireCompounds.Count; i++)
        {
            _tireCompound.AddItem(entry.TireCompounds[i].Label);
            _tireCompound.SetItemMetadata(i, entry.TireCompounds[i].Name);
            if (string.Equals(entry.TireCompounds[i].Name, wanted, StringComparison.OrdinalIgnoreCase)) selected = i;
        }
        _tireCompound.Select(selected);
    }

    /// <summary>Weather, initial water and compound of the next session.</summary>
    public HostConditions SelectedConditions =>
        WeatherMenuSettings.Conditions(_tireCompound.ItemCount > 0 ? _tireCompound.GetItemMetadata(_tireCompound.Selected).AsString() : null);

    /// <summary>Selected level to forward to SessionCompositionRequest for the active stage.</summary>
    public float SelectedRubberLevel => _stageSelection.Selected >= 0 && _stageSelection.Selected < _stages.Length
        && _stages[_stageSelection.Selected].HasRubberMap
        ? RubberLevelSettings.Get(_stages[_stageSelection.Selected].Id) : 0f;

    private void OnStageSelected(long index)
    {
        _status.Text = "";
        if (index < 0 || index >= _stages.Length) return;
        StageCatalog.Entry stage = _stages[(int)index];
        _rubberSelection.Disabled = !stage.HasRubberMap;
        _rubberSelection.Select(stage.HasRubberMap
            ? (int)MathF.Round(RubberLevelSettings.Get(stage.Id) * 2f) : 0);
    }

    private static float CapacityLiters(VehicleCatalog.Entry entry) =>
        MathF.Max(1f, MathF.Round(entry.FuelCapacityKg / entry.FuelDensityKgPerLiter));

    private float SliderKg(VehicleCatalog.Entry entry) =>
        MathF.Min((float)_fuelSlider.Value * entry.FuelDensityKgPerLiter, entry.FuelCapacityKg);

    /// <summary>Adapts the slider (litres) to the selected vehicle and reuses its choice of this session.</summary>
    private void UpdateFuelSlider(int index)
    {
        if (index < 0 || index >= _entries.Length) return;
        VehicleCatalog.Entry entry = _entries[index];
        _updatingFuelSlider = true;
        _fuelSlider.Editable = entry.FuelSimulated;
        float capacity = CapacityLiters(entry);
        _fuelSlider.MinValue = 1;
        _fuelSlider.MaxValue = capacity;
        _fuelSlider.Step = 1;
        float kg = s_fuelKg.TryGetValue(entry.ManifestPath, out float stored) ? stored : entry.DefaultFuelKg;
        _fuelSlider.Value = Math.Clamp(MathF.Round(kg / entry.FuelDensityKgPerLiter), 1f, capacity);
        _updatingFuelSlider = false;
        RefreshFuelText(entry);
    }

    private void RefreshFuelText(VehicleCatalog.Entry entry)
    {
        if (!entry.FuelSimulated)
        {
            _fuelValue.Text = "Non simulée";
            return;
        }
        float liters = (float)_fuelSlider.Value;
        float shownKg = s_fuelKg.TryGetValue(entry.ManifestPath, out float chosen) ? chosen : entry.DefaultFuelKg;
        _fuelValue.Text = string.Create(CultureInfo.InvariantCulture,
            $"{liters:F0} L · {shownKg:F1} kg · {shownKg / entry.FuelCapacityKg * 100f:F0} %");
    }

    private void OnFuelChanged(double value)
    {
        if (_updatingFuelSlider) return;
        int index = _vehicles.GetSelectedItems().FirstOrDefault(-1);
        if (index < 0 || !_entries[index].FuelSimulated) return;
        VehicleCatalog.Entry entry = _entries[index];
        float kg = SliderKg(entry);
        s_fuelKg[entry.ManifestPath] = kg;
        _status.Text = "";
        RefreshFuelText(entry);
    }

    private void OpenControls()
    {
        int selected = _vehicles.GetSelectedItems().FirstOrDefault(-1);
        int? gears = selected >= 0 ? _entries[selected].ForwardGearCount
            : _entries.Length == 0 ? null : _entries.Max(entry => entry.ForwardGearCount);
        ControlsScreen.Open(this, ControlsHost.Get(this), gears);
    }

    private FileDialog? _replayDialog;

    private void OpenReplayDialog()
    {
        if (_replayDialog is null)
        {
            _replayDialog = new FileDialog
            {
                Title = "Rejouer un replay",
                FileMode = FileDialog.FileModeEnum.OpenFile,
                Access = FileDialog.AccessEnum.Filesystem,
                UseNativeDialog = true,
                Filters = ["*.rgreplay ; Replay RacingGame"]
            };
            _replayDialog.FileSelected += path => StartReplay(path);
            AddChild(_replayDialog);
        }
        _replayDialog.PopupCenteredRatio(.6f);
    }

    /// <summary>
    /// Starts the replay stored in <paramref name="path"/> with the vehicle and stage named by its header. Returns an empty
    /// string once the driving scene is entered, otherwise the reason (also shown in the menu), and stays on the menu.
    /// </summary>
    public string StartReplay(string path)
    {
        string error;
        if (!ReplayLauncher.TryPrepare(path, out ReplayPlayback? playback, out error) || playback is null)
        {
            GD.PushWarning($"Replay refusé : {error}");
            _status.Text = error;
            return error;
        }

        RacingGameRoot game = DrivingScene.Instantiate<RacingGameRoot>();
        game.Replay = playback;
        try
        {
            // Manifest defaults: the replay does not record the fuel load or the driver chosen at the menu.
            Error result = game.EnterWithPackages(GetTree(), playback.ManifestPath, playback.StageId);
            if (result == Error.Ok) return "";
            error = $"Impossible de démarrer le rejeu ({result}).";
            GD.PushError($"Cannot switch to the driving scene: {result}.");
        }
        catch (Exception exception)
        {
            error = $"Impossible de lancer le rejeu : {exception.Message}";
            GD.PushError($"{exception.GetType().Name} : {exception.Message}");
        }

        game.Free();
        _status.Text = error;
        return error;
    }

    private void StartStage(int index)
    {
        int stageIndex = _stageSelection.Selected;
        if (_startButton.Disabled || index < 0 || stageIndex < 0) return;
        _startButton.Disabled = true;

        VehicleCatalog.Entry entry = _entries[index];
        StageCatalog.Entry stage = _stages[stageIndex];
        RacingGameRoot game = DrivingScene.Instantiate<RacingGameRoot>();
        game.RubberLevel = SelectedRubberLevel;
        game.Conditions = SelectedConditions;
        try
        {
            // Exact manifest defaults until the player touches a control: the half tank is not rounded to the litre.
            float? fuelLoadKg = entry.FuelSimulated && s_fuelKg.TryGetValue(entry.ManifestPath, out float fuelKg) ? fuelKg : null;
            Error result = game.EnterWithPackages(GetTree(), entry.ManifestPath, stage.Id, fuelLoadKg, s_driverMassKg);
            if (result == Error.Ok) return;

            GD.PushError($"Cannot switch to the driving scene: {result}.");
            _status.Text = "Impossible de démarrer la spéciale.";
        }
        catch (Exception exception)
        {
            GD.PushError($"{exception.GetType().Name} : {exception.Message}");
            _status.Text = $"Impossible de lancer « {stage.DisplayName} » avec « {entry.DisplayName} ». {exception.Message}";
        }

        game.Free();
        _startButton.Disabled = false;
    }
}
