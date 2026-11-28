using Godot;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;
using RacingGame.Session;
using NVector2 = System.Numerics.Vector2;

namespace RacingGame.Client.Gameplay;

/// <summary>Small in-game speed, RPM, gear and controls display.</summary>
public partial class MinimalHud : CanvasLayer
{
    private Label? _speed;
    private Label? _rpm;
    private Label? _gear;
    private Label? _status;
    private Label? _activeAero;
    private Label? _fuel;
    private Label? _weather;
    private Label? _stageLine;
    private Label? _tireOptimalLabel;
    private Control? _inputBars;
    private ProgressBar? _steeringLeft;
    private ProgressBar? _steeringRight;
    private Label? _steeringAngle;
    private readonly ProgressBar[] _pedals = new ProgressBar[4];
    private readonly TireUDisplay[] _tireDrawings = new TireUDisplay[4];
    private readonly Label[] _tireTempLabels = new Label[4];
    private readonly Label[] _tireWearLabels = new Label[4];
    private static readonly string[] TireNames = ["AVG", "AVD", "ARG", "ARD"];
    private static readonly string[] InputNames = ["GAZ", "FREIN", "EMBR.", "MAIN"];
    public event Action? OptionsRequested;
    private Label? _notice;
    private double _noticeRemaining;
    private SuspensionHubView? _suspensionHub;

    /// <summary>Suspension hub drawing: shown only on request, and then fed with the pose published by the solver. Hidden, nothing is read.</summary>
    internal void PresentSuspensionHub(bool visible, in VehiclePresentation presentation, in System.Numerics.Quaternion orientation, double delta)
    {
        if (_suspensionHub is null) return;
        _suspensionHub.SetShown(visible);
        if (visible && presentation.SuspensionHub is { } hub)
            _suspensionHub.Present(in hub, in orientation, presentation.WheelSpeedsRadPerSec, delta);
    }

    /// <summary>Shows a short message, for example a camera adjustment, for about 1.5 s.</summary>
    internal void ShowNotice(string text)
    {
        if (_notice is null) return;
        _notice.Text = text;
        _notice.Show();
        _noticeRemaining = 1.5;
    }

    public override void _Process(double delta)
    {
        if (_notice is { Visible: true } && (_noticeRemaining -= delta) <= 0) _notice.Hide();
    }

    public override void _Ready()
    {
        _notice = new Label
        {
            Name = "Notice",
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1f, AnchorBottom = 1f,
            OffsetLeft = -150f, OffsetRight = 150f, OffsetTop = -110f, OffsetBottom = -80f,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visible = false
        };
        _notice.AddThemeFontSizeOverride("font_size", 20);
        _notice.AddThemeColorOverride("font_outline_color", Colors.Black);
        _notice.AddThemeConstantOverride("outline_size", 6);
        AddChild(_notice);
        _suspensionHub = new SuspensionHubView
        {
            Name = "SuspensionHub",
            AnchorLeft = 1f, AnchorRight = 1f,
            OffsetLeft = -18f - 3f * 216f - 12f, OffsetRight = -18f, OffsetTop = 18f, OffsetBottom = 18f + 170f
        };
        AddChild(_suspensionHub);
        PanelContainer panel = new()
        {
            Name = "TelemetryPanel",
            Position = new Vector2(18f, 18f),
            CustomMinimumSize = new Vector2(310f, 142f)
        };
        StyleBoxFlat panelStyle = new()
        {
            BgColor = new Color(0.035f, 0.045f, 0.05f, 0.82f),
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7,
            CornerRadiusBottomRight = 7,
            ContentMarginLeft = 14,
            ContentMarginRight = 14,
            ContentMarginTop = 9,
            ContentMarginBottom = 9
        };
        panel.AddThemeStyleboxOverride("panel", panelStyle);
        AddChild(panel);

        VBoxContainer rows = new();
        panel.AddChild(rows);
        _speed = AddLine(rows, "000 km/h", 28, Colors.White);
        _rpm = AddLine(rows, "RPM  0000", 16, new Color(0.90f, 0.76f, 0.50f));
        _gear = AddLine(rows, "GEAR  1", 16, new Color(0.90f, 0.76f, 0.50f));
        _stageLine = AddLine(rows, "SPÉCIALE  Prêt", 16, new Color(0.78f, 0.93f, 0.72f));
        _status = AddLine(rows, "Automatique", 12, new Color(0.80f, 0.83f, 0.82f));
        _activeAero = AddLine(rows, "", 11, new Color(0.62f, 0.84f, 0.94f));
        _activeAero.Name = "ActiveAero";
        _activeAero.Hide();
        _fuel = AddLine(rows, "ESSENCE", 12, new Color(0.80f, 0.83f, 0.82f));
        _fuel.Name = "Fuel";
        _fuel.Hide();
        _weather = AddLine(rows, "", 12, new Color(0.62f, 0.84f, 0.94f));
        _weather.Name = "Weather";
        _weather.Hide();
        Button options = new() { Name = "OptionsButton", Text = "Options → Commandes · Échap", FocusMode = Control.FocusModeEnum.None };
        options.Pressed += () => OptionsRequested?.Invoke();
        rows.AddChild(options);

        PanelContainer tirePanel = new()
        {
            Name = "TireTemperaturePanel",
            AnchorLeft = 1f, AnchorRight = 1f, AnchorTop = 1f, AnchorBottom = 1f,
            OffsetLeft = -292f, OffsetRight = -18f, OffsetTop = -214f, OffsetBottom = -18f,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        StyleBoxFlat tirePanelStyle = new()
        {
            BgColor = new Color(0.035f, 0.045f, 0.05f, 0.84f),
            CornerRadiusTopLeft = 7, CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7, CornerRadiusBottomRight = 7,
            ContentMarginLeft = 10, ContentMarginRight = 10,
            ContentMarginTop = 7, ContentMarginBottom = 7
        };
        tirePanel.AddThemeStyleboxOverride("panel", tirePanelStyle);
        AddChild(tirePanel);
        VBoxContainer tireRows = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
        tireRows.AddThemeConstantOverride("separation", 2);
        tirePanel.AddChild(tireRows);
        Label tireTitle = AddLine(tireRows, "PNEUS · TEMPÉRATURE / USURE", 11, new Color(0.92f, 0.94f, 0.93f));
        tireTitle.CustomMinimumSize = new Vector2(238f, 15f);
        for (int i = 0; i < _tireDrawings.Length; i++)
        {
            HBoxContainer row = new() { CustomMinimumSize = new Vector2(238f, 32f), MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", 4);
            tireRows.AddChild(row);
            Label corner = AddLine(row, TireNames[i], 9, new Color(0.82f, 0.85f, 0.84f));
            corner.CustomMinimumSize = new Vector2(28f, 28f);
            TireUDisplay drawing = new() { Name = $"TireDrawing_{TireNames[i]}", CustomMinimumSize = new Vector2(65f, 28f), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
                MouseFilter = Control.MouseFilterEnum.Ignore };
            row.AddChild(drawing);
            _tireDrawings[i] = drawing;
            Label value = AddLine(row, "—°", 9, Colors.White);
            value.HorizontalAlignment = HorizontalAlignment.Right;
            value.CustomMinimumSize = new Vector2(37f, 14f);
            _tireTempLabels[i] = value;
            Label wear = AddLine(row, "—%", 9, new Color(0.93f, 0.70f, 0.36f));
            wear.HorizontalAlignment = HorizontalAlignment.Right;
            wear.CustomMinimumSize = new Vector2(40f, 14f);
            _tireWearLabels[i] = wear;
        }
        Label optimal = AddLine(tireRows, "AV — · AR — °C", 8, new Color(0.52f, 0.91f, 0.56f));
        optimal.Name = "TireOptimalWindows";
        optimal.CustomMinimumSize = new Vector2(238f, 12f);
        _tireOptimalLabel = optimal;
        Label legend = AddLine(tireRows, "I/C/E int./centre/ext. · max par bande · bleu froid → vert optimal → rouge chaud", 7, new Color(0.78f, 0.81f, 0.80f));
        legend.Name = "TireTemperatureLegend";
        legend.CustomMinimumSize = new Vector2(238f, 11f);

        VBoxContainer gauges = new() { Name = "InputBars", Visible = false,
            AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 1f, AnchorBottom = 1f,
            OffsetLeft = -92f, OffsetRight = 92f, OffsetTop = -132f, OffsetBottom = -12f,
            MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(gauges);
        _inputBars = gauges;
        Color[] colors = [new(0.40f, 0.82f, 0.50f), new(0.91f, 0.43f, 0.36f), new(0.45f, 0.68f, 0.91f), new(0.91f, 0.70f, 0.36f)];
        gauges.AddThemeConstantOverride("separation", 5);
        Color steeringColor = new(0.40f, 0.75f, 0.95f);
        HBoxContainer steeringRow = new() { CustomMinimumSize = new Vector2(184, 18), Alignment = BoxContainer.AlignmentMode.Center };
        gauges.AddChild(steeringRow);
        Label steeringLabel = AddLine(steeringRow, "VOLANT", 9, Colors.White);
        steeringLabel.CustomMinimumSize = new Vector2(44, 14);
        ProgressBar left = new() { MinValue = 0, MaxValue = 100, ShowPercentage = false, FillMode = (int)ProgressBar.FillModeEnum.EndToBegin, CustomMinimumSize = new Vector2(48, 10) };
        left.AddThemeStyleboxOverride("fill", Flat(steeringColor));
        left.AddThemeStyleboxOverride("background", Flat(new Color(0.05f, 0.06f, 0.07f, 0.8f)));
        steeringRow.AddChild(left);
        ColorRect centerMark = new() { Color = new Color(0.85f, 0.88f, 0.88f), CustomMinimumSize = new Vector2(2, 14), MouseFilter = Control.MouseFilterEnum.Ignore };
        steeringRow.AddChild(centerMark);
        ProgressBar right = new() { MinValue = 0, MaxValue = 100, ShowPercentage = false, FillMode = (int)ProgressBar.FillModeEnum.BeginToEnd, CustomMinimumSize = new Vector2(48, 10) };
        right.AddThemeStyleboxOverride("fill", Flat(steeringColor));
        right.AddThemeStyleboxOverride("background", Flat(new Color(0.05f, 0.06f, 0.07f, 0.8f)));
        steeringRow.AddChild(right);
        _steeringLeft = left;
        _steeringRight = right;
        _steeringAngle = AddLine(gauges, "VOLANT 0° · ROUES 0,0°", 9, new Color(0.80f, 0.90f, 0.96f));
        _steeringAngle.Name = "SteeringAngle";
        _steeringAngle.HorizontalAlignment = HorizontalAlignment.Center;
        HBoxContainer pedalRow = new() { Alignment = BoxContainer.AlignmentMode.Center };
        pedalRow.AddThemeConstantOverride("separation", 4);
        gauges.AddChild(pedalRow);
        for (int i = 0; i < InputNames.Length; i++)
        {
            VBoxContainer item = new() { CustomMinimumSize = new Vector2(34, 0), Alignment = BoxContainer.AlignmentMode.Center };
            pedalRow.AddChild(item);
            ProgressBar bar = new() { MinValue = 0, MaxValue = 100, ShowPercentage = false,
                FillMode = (int)ProgressBar.FillModeEnum.BottomToTop, CustomMinimumSize = new Vector2(18, 70), SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter };
            bar.AddThemeStyleboxOverride("fill", Flat(colors[i]));
            bar.AddThemeStyleboxOverride("background", Flat(new Color(0.05f, 0.06f, 0.07f, 0.8f)));
            item.AddChild(bar);
            _pedals[i] = bar;
            Label label = AddLine(item, InputNames[i], 8, new Color(0.88f, 0.90f, 0.90f));
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.CustomMinimumSize = new Vector2(34, 13);
        }
    }

    /// <summary>Weather line: intensity, trend, state of the track under the car and mounted compound. Hidden when <paramref name="text"/> is null.</summary>
    internal void PresentWeather(string? text)
    {
        if (_weather is null) return;
        _weather.Visible = text is not null;
        if (text is not null) _weather.Text = text;
    }

    /// <summary>Text of the weather line, e.g. <c>PLUIE 45% ↗ · Mouillé · pneus pluie</c>.</summary>
    internal static string WeatherText(float intensity, RacingGame.Physics.Weather.RainTrend trend,
        RacingGame.Physics.Weather.TrackWaterLevel level, string? compound)
        => $"PLUIE {Math.Clamp(intensity, 0f, 100f):0}% {RacingGame.Physics.Weather.RainHudStatus.Arrow(trend)} · " +
           $"{RacingGame.Physics.Weather.RainHudStatus.Label(level)} · {(string.IsNullOrEmpty(compound) ? "pneus par défaut" : compound)}";

    internal void PresentInputs(float steering, float throttle, float brake, float clutch, float handbrake, bool visible)
    {
        // The steering bar shows the angle applied to the car (PresentSteering), not the raw axis.
        if (_inputBars is not null) _inputBars.Visible = visible;
        float[] values = [throttle, brake, clutch, handbrake];
        for (int i = 0; i < values.Length; i++)
        {
            _pedals[i].Value = Math.Clamp(values[i], 0f, 1f) * 100f;
        }
    }

    /// <param name="steeringWheelAngleRad">Steering-wheel angle applied to the solver, positive to the left.</param>
    /// <param name="vehicleLockRad">Steering-wheel angle at the vehicle's maximum lock.</param>
    /// <param name="roadWheelAngleRad">Mean front road-wheel angle from the solver.</param>
    internal void PresentSteering(float steeringWheelAngleRad, float vehicleLockRad, float roadWheelAngleRad)
    {
        float fraction = vehicleLockRad > 0f && float.IsFinite(steeringWheelAngleRad)
            ? Math.Clamp(steeringWheelAngleRad / vehicleLockRad, -1f, 1f) * 100f : 0f;
        if (_steeringLeft is not null) _steeringLeft.Value = Math.Max(0f, fraction);
        if (_steeringRight is not null) _steeringRight.Value = Math.Max(0f, -fraction);
        if (_steeringAngle is not null) _steeringAngle.Text = SteeringText(steeringWheelAngleRad, roadWheelAngleRad);
    }

    internal static string SteeringText(float steeringWheelAngleRad, float roadWheelAngleRad)
    {
        float wheel = float.IsFinite(steeringWheelAngleRad) ? MathF.Round(steeringWheelAngleRad * 180f / MathF.PI) : 0f;
        float road = float.IsFinite(roadWheelAngleRad) ? MathF.Round(roadWheelAngleRad * 1800f / MathF.PI) / 10f : 0f;
        return string.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"),
            $"VOLANT {MathF.Abs(wheel):0}°{Side(wheel)} · ROUES {MathF.Abs(road):0.0}°{Side(road)}");

        static string Side(float value) => value > 0f ? " G" : value < 0f ? " D" : "";
    }

    private static StyleBoxFlat Flat(Color color) => new() { BgColor = color, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2, CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2 };

    internal static Color TireTemperatureColor(float temperature, float minimum, float maximum)
    {
        if (!float.IsFinite(temperature) || !float.IsFinite(minimum) || !float.IsFinite(maximum) || minimum >= maximum)
            return new Color(0.30f, 0.32f, 0.34f);
        Color blue = new(0.24f, 0.53f, 0.93f);
        Color green = new(0.30f, 0.90f, 0.46f);
        Color red = new(0.96f, 0.25f, 0.18f);
        float transition = MathF.Max((maximum - minimum) * 0.7f, 12f);
        if (temperature < minimum) return blue.Lerp(green, Math.Clamp((temperature - (minimum - transition)) / transition, 0f, 1f));
        if (temperature > maximum) return green.Lerp(red, Math.Clamp((temperature - maximum) / transition, 0f, 1f));
        return green;
    }

    /// <summary>Fuel line, in litres; hidden without a <c>fuelKg</c> signal, orange while the low-fuel signal is active.</summary>
    internal void PresentFuel(in DashboardSignals signals, float densityKgPerLiter)
    {
        if (_fuel is null) return;
        bool available = signals.TryGet(RacingGame.Physics.Dashboard.DashboardSignal.FuelKg, out float kg);
        _fuel.Visible = available;
        if (!available) return;
        _fuel.Text = $"ESSENCE  {MathF.Max(0f, kg) / MathF.Max(densityKgPerLiter, 0.1f):0} L";
        bool low = signals.TryGet(RacingGame.Physics.Dashboard.DashboardSignal.LowFuel, out float lowFlag) && lowFlag > 0.5f;
        _fuel.AddThemeColorOverride("font_color", low ? new Color(1f, 0.55f, 0.15f) : new Color(0.80f, 0.83f, 0.82f));
    }

    internal void Present(in VehicleState state, in StageStatus stage, bool simulationRunning,
        string transmission, string? diagnostic, Vector4? tireTemperaturesC = null, Vector4? tireWear01 = null,
        TireSpatialCells? tireCells = null, Vector4? optimalTemperatureC = null, ActiveAeroState activeAero = default,
        Vector4? tireFlatSpotDepthMm = null)
    {
        if (_speed is null || _rpm is null || _gear is null || _status is null || _stageLine is null) return;
        _speed.Text = $"{MathF.Round(state.LinearVelocityMps.Length() * 3.6f):000} km/h";
        _rpm.Text = $"RPM  {MathF.Round(state.EngineRpm):0000}";
        _gear.Text = $"GEAR  {FormatGear(state.Gear)}";
        _stageLine.Text = stage.IsFinished ? $"ARRIVÉE  {FormatTime(stage.ElapsedSeconds)}  •  meilleur {FormatTime(stage.BestSeconds ?? stage.ElapsedSeconds)}"
            : stage.IsRunning ? $"CHRONO  {FormatTime(stage.ElapsedSeconds)}  •  {stage.Progress * 100f:0}%  •  {stage.CheckpointsPassed}/{stage.CheckpointCount} CP"
            : "SPÉCIALE  Rejoindre le départ";
        _status.Text = !simulationRunning ? "Physique inactive" : diagnostic ?? transmission;
        if (_activeAero is not null)
        {
            _activeAero.Visible = activeAero.Count > 0;
            if (activeAero.Count > 0)
            {
                string text = $"AÉRO  {activeAero.Openings.X:P0}";
                for (int index = 1; index < activeAero.Count; index++)
                    text += $"  ·  {activeAero.Openings[index]:P0}";
                _activeAero.Text = text;
            }
        }
        Vector4 windowValues = optimalTemperatureC.GetValueOrDefault();
        bool frontWindowValid = optimalTemperatureC.HasValue && float.IsFinite(windowValues.X) &&
            float.IsFinite(windowValues.Y) && windowValues.X < windowValues.Y;
        bool rearWindowValid = optimalTemperatureC.HasValue && float.IsFinite(windowValues.Z) &&
            float.IsFinite(windowValues.W) && windowValues.Z < windowValues.W;
        bool hasMeans = tireTemperaturesC.HasValue;
        for (int i = 0; i < _tireDrawings.Length; i++)
        {
            bool front = i < 2;
            bool validWindow = front ? frontWindowValid : rearWindowValid;
            float min = validWindow ? (front ? windowValues.X : windowValues.Z) : float.NaN;
            float max = validWindow ? (front ? windowValues.Y : windowValues.W) : float.NaN;
            _tireDrawings[i].SetTireData(tireCells, i, min, max);
            float mean = hasMeans ? tireTemperaturesC!.Value[i] : float.NaN;
            bool validMean = float.IsFinite(mean);
            Color meanColor = validWindow && validMean ? TireTemperatureColor(mean, min, max) : new Color(0.67f, 0.69f, 0.70f);
            _tireTempLabels[i].Text = validMean ? $"{mean:0}°" : "—°";
            _tireTempLabels[i].AddThemeColorOverride("font_color", meanColor);
            float normalizedWear = tireWear01 is { } wear && float.IsFinite(wear[i]) ? Math.Clamp(wear[i], 0f, 1f) : float.NaN;
            // Plat au-delà de 0,1 mm : suffixe orange sur la ligne d'usure, rien sans donnée.
            float flatMm = tireFlatSpotDepthMm is { } flat && float.IsFinite(flat[i]) ? flat[i] : float.NaN;
            bool showFlat = flatMm > 0.1f;
            string wearText = float.IsFinite(normalizedWear) ? $"{MathF.Round(normalizedWear * 100f):0}%" : "—%";
            if (showFlat) wearText += string.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), $" · plat {flatMm:0.0}");
            _tireWearLabels[i].Text = wearText;
            _tireWearLabels[i].AddThemeColorOverride("font_color", showFlat ? new Color(1f, 0.55f, 0.15f) : new Color(0.93f, 0.70f, 0.36f));
        }
        if (_tireOptimalLabel is not null)
            _tireOptimalLabel.Text = $"AV {(frontWindowValid ? $"{windowValues.X:0}–{windowValues.Y:0}" : "—")} · " +
                $"AR {(rearWindowValid ? $"{windowValues.Z:0}–{windowValues.W:0}" : "—")} °C";
    }

    /// <summary>
    /// Gives the drawing of a tire the shape its 3D tire is drawn with (same <see cref="TireShapeParameters"/>, so the HUD and the car
    /// agree); <paramref name="shape"/> null draws the tire at rest with a generic geometry (deformation off or not available).
    /// </summary>
    internal void PresentTireShape(int wheel, TireShapeParameters? shape, in TireVisualGeometry geometry)
    {
        if ((uint)wheel < _tireDrawings.Length) _tireDrawings[wheel]?.SetShape(shape, geometry);
    }

    private static Label AddLine(Container parent, string text, int fontSize, Color color)
    {
        Label label = new() { Text = text, CustomMinimumSize = new Vector2(254f, fontSize + 5), AutowrapMode = TextServer.AutowrapMode.Word };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
        return label;
    }

    private static string FormatGear(int gear) => gear switch
    {
        -1 => "R",
        0 => "N",
        _ => gear.ToString()
    };

    private static string FormatTime(double seconds) => $"{(int)(seconds / 60):00}:{seconds % 60:00.00}";
}

/// <summary>
/// Tire of the HUD: the side outline (lower arc, with the tread map projected onto it) and, on the right, the rear section with the
/// ground line. Both come from <see cref="TireHudProfile"/>, i.e. from the shape the 3D tire is drawn with, magnified for legibility.
/// </summary>
internal partial class TireUDisplay : Control
{
    private const float SideShare = .68f, SectionStart = .72f;
    private readonly Color[] _cellColors = new Color[TireSpatialState.CellsPerWheel];
    private readonly NVector2[] _side = new NVector2[TireHudProfile.SidePointCount];
    private readonly NVector2[] _section = new NVector2[TireHudProfile.SectionPointCount];
    private readonly Vector2[] _sidePixels = new Vector2[TireHudProfile.SidePointCount];
    private readonly Vector2[] _sectionPixels = new Vector2[TireHudProfile.SectionPointCount];
    private TireShapeParameters _shape;
    private TireVisualGeometry _geometry = TireHudProfile.DefaultGeometry;

    public override void _Ready() => SetShape(null, TireHudProfile.DefaultGeometry);

    internal void SetTireData(TireSpatialCells? allCells, int wheel, float minimum, float maximum)
    {
        bool validWindow = float.IsFinite(minimum) && float.IsFinite(maximum) && minimum < maximum;
        bool hasCells = allCells.HasValue && (uint)wheel < 4;
        for (int lane = 0; lane < TireSpatialState.Lanes; lane++)
        {
            float maximumTemperature = hasCells
                ? TireSpatialState.MaximumBandTemperatureC(allCells!.Value, wheel, lane)
                : float.NaN;
            Color bandColor = validWindow && float.IsFinite(maximumTemperature)
                ? MinimalHud.TireTemperatureColor(maximumTemperature, minimum, maximum)
                : new Color(0.30f, 0.32f, 0.34f);
            for (int sector = 0; sector < TireSpatialState.Sectors; sector++)
                _cellColors[lane * TireSpatialState.Sectors + sector] = bandColor;
        }
        QueueRedraw();
    }

    /// <summary>Real shape and measured geometry of the tire; null shape draws the tire at rest.</summary>
    internal void SetShape(TireShapeParameters? shape, in TireVisualGeometry geometry)
    {
        _geometry = shape.HasValue ? geometry : TireHudProfile.DefaultGeometry;
        _shape = shape ?? default;
        TireHudProfile.Side(_shape, _geometry, _side);
        TireHudProfile.Section(_shape, _geometry, _section);
        QueueRedraw();
    }

    public override void _Draw()
    {
        const int segments = TireSpatialState.Sectors;
        float R = _geometry.OuterRadius, W = _geometry.HalfWidth;
        float halfWidth = MathF.Max(2.4f, Size.Y * .20f);
        float baseline = Size.Y - halfWidth - 1f;
        // One scale for both views (px per metre): the arc fits the height, the arc and the section their share of the width.
        float sideWidth = 2f * R * MathF.Sin(TireHudProfile.SideHalfAngleRad);
        float scale = MathF.Min(MathF.Min((Size.Y - 2f * halfWidth - 2f) / (R * (1f - MathF.Cos(TireHudProfile.SideHalfAngleRad))),
            SideShare * Size.X / sideWidth), (1f - SectionStart) * Size.X / (2.2f * W));
        float sideCenter = SideShare * Size.X * .5f, sectionCenter = (SectionStart + 1f) * Size.X * .5f;

        for (int i = 0; i <= segments; i++)
            _sidePixels[i] = new Vector2(sideCenter + _side[i].X * scale, baseline + (_side[i].Y - R) * scale);
        for (int sector = 0; sector < segments; sector++)
        {
            Vector2 direction = (_sidePixels[sector + 1] - _sidePixels[sector]).Normalized();
            Vector2 normal = new(direction.Y, -direction.X);
            for (int lane = 0; lane < TireSpatialState.Lanes; lane++)
            {
                float outer = halfWidth - lane * (2f * halfWidth / TireSpatialState.Lanes);
                float inner = halfWidth - (lane + 1) * (2f * halfWidth / TireSpatialState.Lanes);
                Vector2[] polygon =
                [_sidePixels[sector] + normal * outer, _sidePixels[sector + 1] + normal * outer,
                 _sidePixels[sector + 1] + normal * inner, _sidePixels[sector] + normal * inner];
                int contactAlignedSector = (sector + segments / 2) % segments;
                DrawColoredPolygon(polygon, _cellColors[lane * segments + contactAlignedSector]);
            }
        }
        DrawPolyline(_sidePixels, new Color(.88f, .91f, .92f, .95f), 1.25f, true);

        // Rear section: a points toward the left of the car, so it goes to the left of the screen.
        for (int i = 0; i < _section.Length; i++)
            _sectionPixels[i] = new Vector2(sectionCenter - _section[i].X * scale, baseline + (_section[i].Y - R) * scale);
        DrawPolyline(_sectionPixels, new Color(.88f, .91f, .92f, .95f), 1.25f, true);
        float reach = 1.1f * W;
        DrawLine(new Vector2(sectionCenter + reach * scale, baseline + (TireHudProfile.GroundDepth(_shape, _geometry, -reach) - R) * scale),
            new Vector2(sectionCenter - reach * scale, baseline + (TireHudProfile.GroundDepth(_shape, _geometry, reach) - R) * scale),
            new Color(.55f, .62f, .66f, .95f), 1f);
    }
}
