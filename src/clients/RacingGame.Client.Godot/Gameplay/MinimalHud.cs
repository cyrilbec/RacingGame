using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>Small in-game speed, RPM, gear and controls display.</summary>
public partial class MinimalHud : CanvasLayer
{
    private Label? _speed;
    private Label? _rpm;
    private Label? _gear;
    private Label? _status;
    private Label? _activeAero;
    private Label? _powertrain;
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
    private Label? _notice;
    private double _noticeRemaining;
    private SuspensionHubView? _suspensionHub;
    private Utf8TextCache _weatherText, _speedText, _rpmText, _gearText, _stageText, _fuelText, _steeringText, _roadWheelsText;
    private string? _weatherShown, _speedShown, _rpmShown, _gearShown, _fuelShown, _stageSource, _steeringSource, _roadWheelsSource;
    private int _stageClockMinutes = -1;

    /// <summary>Suspension hub drawing: shown only on request, and then fed with the pose published by the solver. Hidden, nothing is read.</summary>
    internal void PresentSuspensionHub(bool visible, in RacingGame.Host.FrameView view, double delta)
    {
        if (_suspensionHub is null) return;
        _suspensionHub.SetShown(visible);
        if (visible && view.Dynamics.Hub.Present != 0) _suspensionHub.Present(in view, delta);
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
        BuildFaultBanner();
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
        _powertrain = AddLine(rows, "", 11, new Color(0.96f, 0.80f, 0.45f));
        _powertrain.Name = "Powertrain";
        _powertrain.Hide();
        _fuel = AddLine(rows, "ESSENCE", 12, new Color(0.80f, 0.83f, 0.82f));
        _fuel.Name = "Fuel";
        _fuel.Hide();
        _weather = AddLine(rows, "", 12, new Color(0.62f, 0.84f, 0.94f));
        _weather.Name = "Weather";
        _weather.Hide();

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

    /// <summary>Weather line published by the host (<see cref="HudView.Weather"/>); hidden when <see cref="HudView.WeatherVisible"/> is 0.</summary>
    internal void PresentWeather(in HudView hud)
    {
        if (_weather is null) return;
        _weather.Visible = hud.WeatherVisible != 0;
        if (hud.WeatherVisible == 0) return;
        string weather = _weatherText.Read(in hud.Weather);
        if (Utf8TextCache.Changed(ref _weatherShown, weather)) _weather.Text = weather;
    }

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

    /// <summary>Steering bars and angle text published by the host (<see cref="HudView.SteeringFraction"/>, <see cref="HudView.Steering"/>, <see cref="HudView.RoadWheels"/>).</summary>
    internal void PresentSteering(in HudView hud)
    {
        float fraction = hud.SteeringFraction * 100f;
        if (_steeringLeft is not null) _steeringLeft.Value = Math.Max(0f, fraction);
        if (_steeringRight is not null) _steeringRight.Value = Math.Max(0f, -fraction);
        string steering = _steeringText.Read(in hud.Steering), roadWheels = _roadWheelsText.Read(in hud.RoadWheels);
        if (_steeringAngle is null || (ReferenceEquals(steering, _steeringSource) && ReferenceEquals(roadWheels, _roadWheelsSource))) return;
        _steeringSource = steering;
        _roadWheelsSource = roadWheels;
        _steeringAngle.Text = $"{steering} · {roadWheels}";
    }

    private static StyleBoxFlat Flat(Color color) => new() { BgColor = color, CornerRadiusTopLeft = 2, CornerRadiusTopRight = 2, CornerRadiusBottomLeft = 2, CornerRadiusBottomRight = 2 };

    internal static Color ToColor(HudColor c) => Color.Color8(c.R, c.G, c.B, c.A);

    /// <summary>Heure locale du circuit au format HH:mm (24 h), arrondie à la minute ; affichée en mode Date seulement.</summary>
    internal static string LocalClock(in SkyView sky)
    {
        int minutes = (int)MathF.Round(sky.LocalMinutes) % 1440;
        return $"{minutes / 60:00}:{minutes % 60:00}";
    }

    /// <summary>Fuel line published by the host; hidden when empty, orange while the low-fuel signal is active.</summary>
    internal void PresentFuel(in HudView hud)
    {
        if (_fuel is null) return;
        string text = _fuelText.Read(in hud.Fuel);
        _fuel.Visible = text.Length > 0;
        if (text.Length == 0) return;
        if (Utf8TextCache.Changed(ref _fuelShown, text)) _fuel.Text = text;
        _fuel.AddThemeColorOverride("font_color", ToColor(hud.FuelColor));
    }

    internal void Present(in FrameView view, string transmission, string? diagnostic)
    {
        ref readonly TyresView tyres = ref view.Tyres;
        ref readonly StageView stage = ref view.Stage;
        // Absent data (presence bit at 0) reads as unavailable, like the null of the solver publication.
        bool hasMeans = (tyres.Presence & 1) != 0, hasWear = (tyres.Presence & (1 << 2)) != 0;
        bool hasCells = (tyres.Presence & (1 << 4)) != 0, hasFlatSpot = (tyres.Presence & (1 << 5)) != 0;
        System.Numerics.Vector4 tireTemperaturesC = tyres.TemperatureC, tireWear01 = tyres.Wear01, optimalTemperatureC = tyres.OptimalTemperatureC,
            tireFlatSpotDepthMm = tyres.FlatSpotDepthMm;

        if (_speed is null || _rpm is null || _gear is null || _status is null || _stageLine is null) return;
        ref readonly HudView hud = ref view.Hud;
        string speed = _speedText.Read(in hud.Speed), rpm = _rpmText.Read(in hud.Rpm), gear = _gearText.Read(in hud.Gear);
        if (Utf8TextCache.Changed(ref _speedShown, speed)) _speed.Text = speed;
        if (Utf8TextCache.Changed(ref _rpmShown, rpm)) _rpm.Text = rpm;
        if (Utf8TextCache.Changed(ref _gearShown, gear)) _gear.Text = gear;
        string stageName = _stageText.Read(in hud.Stage);
        int clockMinutes = view.Sky.Mode == 1 ? (int)MathF.Round(view.Sky.LocalMinutes) % 1440 : -1;
        if (!ReferenceEquals(stageName, _stageSource) || clockMinutes != _stageClockMinutes)
        {
            _stageSource = stageName;
            _stageClockMinutes = clockMinutes;
            _stageLine.Text = clockMinutes < 0 ? stageName : $"{stageName}  {LocalClock(in view.Sky)}";
        }
        _status.Text = (stage.Flags & 4) == 0 ? "Physique inactive" : diagnostic ?? transmission;
        if (_activeAero is not null)
        {
            _activeAero.Visible = tyres.AeroCount > 0;
            if (tyres.AeroCount > 0)
            {
                string text = $"AÉRO  {tyres.AeroOpenings.X:P0}";
                for (int index = 1; index < tyres.AeroCount; index++)
                    text += $"  ·  {tyres.AeroOpenings[index]:P0}";
                _activeAero.Text = text;
            }
        }
        PresentPowertrain(in view.Powertrain);
        System.Numerics.Vector4 windowValues = optimalTemperatureC;
        bool frontWindowValid = hasCells && float.IsFinite(windowValues.X) &&
            float.IsFinite(windowValues.Y) && windowValues.X < windowValues.Y;
        bool rearWindowValid = hasCells && float.IsFinite(windowValues.Z) &&
            float.IsFinite(windowValues.W) && windowValues.Z < windowValues.W;
        for (int i = 0; i < _tireDrawings.Length; i++)
        {
            _tireDrawings[i].SetTireBands(in hud, i);
            float mean = hasMeans ? tireTemperaturesC[i] : float.NaN;
            bool validMean = float.IsFinite(mean);
            Color meanColor = ToColor(hud.TireTiles[i]);
            _tireTempLabels[i].Text = validMean ? $"{mean:0}°" : "—°";
            _tireTempLabels[i].AddThemeColorOverride("font_color", meanColor);
            float normalizedWear = hasWear && float.IsFinite(tireWear01[i]) ? Math.Clamp(tireWear01[i], 0f, 1f) : float.NaN;
            // Plat au-delà de 0,1 mm : suffixe orange sur la ligne d'usure, rien sans donnée.
            float flatMm = hasFlatSpot && float.IsFinite(tireFlatSpotDepthMm[i]) ? tireFlatSpotDepthMm[i] : float.NaN;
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

    /// <summary>Push-to-pass quota and hybrid charge published by the host (<see cref="PowertrainView"/>); hidden without either block.</summary>
    private void PresentPowertrain(in PowertrainView powertrain)
    {
        if (_powertrain is null) return;
        bool p2p = powertrain.PushToPassPresent != 0, hybrid = powertrain.HybridPresent != 0;
        _powertrain.Visible = p2p || hybrid;
        if (!_powertrain.Visible) return;
        System.Globalization.CultureInfo fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        string text = "";
        if (p2p)
        {
            string state = powertrain.PushToPassActive != 0 ? "ACTIF" : powertrain.PushToPassCooldownSeconds > 0f
                ? string.Create(fr, $"attente {powertrain.PushToPassCooldownSeconds:0.0} s") : "prêt";
            text = string.Create(fr, $"P2P  {powertrain.PushToPassRemainingSeconds:0.0} s · {state}");
        }
        if (hybrid)
            text += (text.Length > 0 ? "   " : "") + string.Create(fr, $"CHARGE  {powertrain.HybridEnergy01 * 100f:0} % ({powertrain.HybridEnergyKj:0} kJ) · {powertrain.HybridPowerKw:+0;-0;0} kW");
        _powertrain.Text = text;
    }

    /// <summary>
    /// Gives the drawing of a tire the outlines the host computed from the very shape its 3D tire is drawn with (so the HUD and the car
    /// agree); a tire at rest comes with a generic geometry (deformation off or not available).
    /// </summary>
    internal void PresentTireShape(int wheel, in TireShapeView shape)
    {
        if ((uint)wheel < _tireDrawings.Length) _tireDrawings[wheel]?.SetShape(in shape);
    }

    private static Label AddLine(Container parent, string text, int fontSize, Color color)
    {
        Label label = new() { Text = text, CustomMinimumSize = new Vector2(254f, fontSize + 5), AutowrapMode = TextServer.AutowrapMode.Word };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        label.AddThemeColorOverride("font_color", color);
        parent.AddChild(label);
        return label;
    }
}

/// <summary>
/// Tire of the HUD: the side outline (lower arc, with the tread map projected onto it) and, on the right, the rear section with the
/// ground line. Both come from the host (<see cref="TireShapeView"/>), i.e. from the shape the 3D tire is drawn with, magnified for legibility.
/// </summary>
internal partial class TireUDisplay : Control
{
    private const float SideShare = .68f, SectionStart = .72f;
    // Layout of the tread map published by the host: 3 lateral lanes x 8 circumferential sectors per wheel.
    private const int Lanes = 3, Sectors = 8, CellsPerWheel = Lanes * Sectors, SidePointCount = 9, SectionPointCount = 9;
    private const float SideHalfAngleRad = 80f * MathF.PI / 180f;
    // Forme retenue tant qu'aucune valeur ne bouge de plus de 0,1 mm (environ 0,01 px à l'échelle du HUD) : pas de redessin inutile.
    private const float ShapeToleranceMeters = 1e-4f;
    // Les 24 cellules en un seul appel au serveur de rendu : 4 sommets et 2 triangles par cellule.
    private static readonly int[] CellIndices = BuildCellIndices();
    private readonly Vector2[] _cellPoints = new Vector2[CellsPerWheel * 4];
    private readonly Color[] _cellVertexColors = new Color[CellsPerWheel * 4];
    private readonly Color[] _cellColors = new Color[CellsPerWheel];
    private readonly Vector2[] _side = new Vector2[SidePointCount];
    private readonly Vector2[] _section = new Vector2[SectionPointCount];
    private readonly Vector2[] _sidePixels = new Vector2[SidePointCount];
    private readonly Vector2[] _sectionPixels = new Vector2[SectionPointCount];
    private float _outerRadius, _halfWidth, _groundDepthNegative, _groundDepthPositive;
    private bool _hasShape;

    /// <summary>Colors of the three lateral bands of a wheel, computed by the host (<see cref="HudView.TireBands"/>).</summary>
    internal void SetTireBands(in HudView hud, int wheel)
    {
        if ((uint)wheel >= 4) return;
        bool changed = false;
        for (int lane = 0; lane < Lanes; lane++)
        {
            Color bandColor = MinimalHud.ToColor(hud.TireBands[wheel * HudView.BandsPerTire + lane]);
            if (_cellColors[lane * Sectors] == bandColor) continue;
            changed = true;
            for (int sector = 0; sector < Sectors; sector++)
                _cellColors[lane * Sectors + sector] = bandColor;
        }
        if (changed) QueueRedraw();
    }

    /// <summary>Outlines, geometry and ground line of the tire, as computed by the host; redrawn only when they move.</summary>
    internal void SetShape(in TireShapeView shape)
    {
        bool changed = !Near(_outerRadius, shape.OuterRadiusMeters) || !Near(_halfWidth, shape.HalfWidthMeters)
            || !Near(_groundDepthNegative, shape.GroundDepthNegativeMeters) || !Near(_groundDepthPositive, shape.GroundDepthPositiveMeters);
        for (int i = 0; i < SidePointCount && !changed; i++)
            changed = !Near(_side[i].X, shape.Side[i].X) || !Near(_side[i].Y, shape.Side[i].Y);
        for (int i = 0; i < SectionPointCount && !changed; i++)
            changed = !Near(_section[i].X, shape.Section[i].X) || !Near(_section[i].Y, shape.Section[i].Y);
        if (!changed) return;
        for (int i = 0; i < SidePointCount; i++) _side[i] = new Vector2(shape.Side[i].X, shape.Side[i].Y);
        for (int i = 0; i < SectionPointCount; i++) _section[i] = new Vector2(shape.Section[i].X, shape.Section[i].Y);
        _outerRadius = shape.OuterRadiusMeters;
        _halfWidth = shape.HalfWidthMeters;
        _groundDepthNegative = shape.GroundDepthNegativeMeters;
        _groundDepthPositive = shape.GroundDepthPositiveMeters;
        _hasShape = _outerRadius > 0f && _halfWidth > 0f;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (!_hasShape) return;
        const int segments = Sectors;
        float R = _outerRadius, W = _halfWidth;
        float halfWidth = MathF.Max(2.4f, Size.Y * .20f);
        float baseline = Size.Y - halfWidth - 1f;
        // One scale for both views (px per metre): the arc fits the height, the arc and the section their share of the width.
        float sideWidth = 2f * R * MathF.Sin(SideHalfAngleRad);
        float scale = MathF.Min(MathF.Min((Size.Y - 2f * halfWidth - 2f) / (R * (1f - MathF.Cos(SideHalfAngleRad))),
            SideShare * Size.X / sideWidth), (1f - SectionStart) * Size.X / (2.2f * W));
        float sideCenter = SideShare * Size.X * .5f, sectionCenter = (SectionStart + 1f) * Size.X * .5f;

        for (int i = 0; i <= segments; i++)
            _sidePixels[i] = new Vector2(sideCenter + _side[i].X * scale, baseline + (_side[i].Y - R) * scale);
        for (int sector = 0; sector < segments; sector++)
        {
            Vector2 direction = (_sidePixels[sector + 1] - _sidePixels[sector]).Normalized();
            Vector2 normal = new(direction.Y, -direction.X);
            for (int lane = 0; lane < Lanes; lane++)
            {
                float outer = halfWidth - lane * (2f * halfWidth / Lanes);
                float inner = halfWidth - (lane + 1) * (2f * halfWidth / Lanes);
                int first = (sector * Lanes + lane) * 4;
                _cellPoints[first] = _sidePixels[sector] + normal * outer;
                _cellPoints[first + 1] = _sidePixels[sector + 1] + normal * outer;
                _cellPoints[first + 2] = _sidePixels[sector + 1] + normal * inner;
                _cellPoints[first + 3] = _sidePixels[sector] + normal * inner;
                int contactAlignedSector = (sector + segments / 2) % segments;
                Color color = _cellColors[lane * segments + contactAlignedSector];
                for (int corner = 0; corner < 4; corner++) _cellVertexColors[first + corner] = color;
            }
        }
        RenderingServer.CanvasItemAddTriangleArray(GetCanvasItem(), CellIndices, _cellPoints, _cellVertexColors);
        DrawPolyline(_sidePixels, new Color(.88f, .91f, .92f, .95f), 1.25f, true);

        // Rear section: a points toward the left of the car, so it goes to the left of the screen.
        for (int i = 0; i < _section.Length; i++)
            _sectionPixels[i] = new Vector2(sectionCenter - _section[i].X * scale, baseline + (_section[i].Y - R) * scale);
        DrawPolyline(_sectionPixels, new Color(.88f, .91f, .92f, .95f), 1.25f, true);
        float reach = 1.1f * W;
        DrawLine(new Vector2(sectionCenter + reach * scale, baseline + (_groundDepthNegative - R) * scale),
            new Vector2(sectionCenter - reach * scale, baseline + (_groundDepthPositive - R) * scale),
            new Color(.55f, .62f, .66f, .95f), 1f);
    }

    private static bool Near(float a, float b) => MathF.Abs(a - b) <= ShapeToleranceMeters;

    private static int[] BuildCellIndices()
    {
        int[] indices = new int[CellsPerWheel * 6];
        for (int cell = 0; cell < CellsPerWheel; cell++)
        {
            int first = cell * 4, at = cell * 6;
            indices[at] = first;
            indices[at + 1] = first + 1;
            indices[at + 2] = first + 2;
            indices[at + 3] = first;
            indices[at + 4] = first + 2;
            indices[at + 5] = first + 3;
        }
        return indices;
    }
}
