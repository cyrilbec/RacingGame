using System.Diagnostics;
using System.Runtime.InteropServices;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Gameplay;

/// <summary>
/// HUD de télémétrie du retour de force : graphes, statut, cadence, pics et saturation. Lit l'image et les tampons de l'hôte ;
/// aucun réglage (ils sont dans le launcher).
/// </summary>
internal partial class FfbTelemetryHud : CanvasLayer
{
    private readonly HostFfbPoint[] _points = new HostFfbPoint[HostBufferLimits.FfbTelemetryCapacity];
    private PanelContainer _hub = null!;
    private Label _status = null!;
    private Label _statistics = null!;
    private Label _command = null!;
    private Label _measuredTorque = null!;
    private Label _damage = null!;
    private Label _crush = null!;
    private Label _readout = null!;
    private int _readoutFrame;
    private DamageView _damageShown;
    private bool _damageComposed;
    private ForceFeedbackGraph _torqueGraph = null!;
    private ForceFeedbackGraph _outputGraph = null!;

    public override void _Ready()
    {
        Layer = 11;
        _hub = new PanelContainer { Name = "FfbHub", Visible = false };
        AddChild(_hub);
        _hub.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
        _hub.OffsetRight = -16;
        _hub.OffsetLeft = -620;
        _hub.OffsetTop = 16;
        _hub.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.045f, 0.065f, 0.085f, 0.96f),
            ContentMarginLeft = 16, ContentMarginRight = 16, ContentMarginTop = 12, ContentMarginBottom = 12,
            CornerRadiusTopLeft = 8, CornerRadiusTopRight = 8, CornerRadiusBottomLeft = 8, CornerRadiusBottomRight = 8
        });
        VBoxContainer hub = new();
        hub.AddThemeConstantOverride("separation", 7);
        _hub.AddChild(hub);
        HBoxContainer heading = new();
        hub.AddChild(heading);
        Label title = new() { Text = "Télémétrie FFB", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 21);
        heading.AddChild(title);
        _status = new Label { Name = "OutputStatus" };
        _statistics = new Label { Name = "TorqueStatistics" };
        _command = new Label { Name = "SentCommand" };
        hub.AddChild(_status);
        hub.AddChild(_statistics);
        hub.AddChild(new Label { Text = "Couple (N·m)   ·   brut en bleu, traité en vert, saturation en orange   ·   efforts latéraux en jaune, charge et route en vert clair, freinage et motricité en rose" });
        _torqueGraph = new ForceFeedbackGraph { Name = "TorqueGraph", ShowComponents = true, CustomMinimumSize = new(0, 145) };
        hub.AddChild(_torqueGraph);
        hub.AddChild(_command);
        _outputGraph = new ForceFeedbackGraph { Name = "CommandGraph", IsCommand = true, CustomMinimumSize = new(0, 92), CommandScale = 100f };
        hub.AddChild(_outputGraph);
        _measuredTorque = new Label { Text = "Couple réel à la base indisponible avec cette sortie." };
        hub.AddChild(_measuredTorque);
        _damage = new Label { Name = "DamageStatus" };
        _crush = new Label { Name = "DamageCrush" };
        hub.AddChild(_damage);
        hub.AddChild(_crush);
        _readout = new Label { Name = "ViewReadout" };
        hub.AddChild(_readout);
    }

    public bool HasOpenPanel => _hub.Visible;

    /// <summary>Montre le panneau si et seulement si l'hôte le publie ouvert (<c>FrameView.TelemetryPanelVisible</c>).</summary>
    public void ShowPanel(bool visible) => _hub.Visible = visible;

    /// <summary>Lit l'image et les tampons de l'hôte, jamais le service de commandes.</summary>
    public void PresentTelemetry(in FrameView view, IHostBuffers buffers)
    {
        if (!_hub.Visible) return;
        PresentDamage(in view.Damage);
        if (++_readoutFrame % 15 == 0 || _readout.Text.Length == 0) PresentReadout(in view);
        PresentHistory(in view, buffers);
    }

    /// <summary>Relevé des dégâts publiés (<c>FrameView.Damage</c>), valeurs brutes ; le texte n'est recomposé que si le bloc a changé.</summary>
    private void PresentDamage(in DamageView damage)
    {
        if (_damageComposed && MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in damage, 1)).SequenceEqual(MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in _damageShown, 1)))) return;
        _damageShown = damage;
        _damageComposed = true;
        _damage.Text = $"Dégâts  moteur {damage.EngineDamage01 * 100f:0} %   ·   liquide {damage.CoolantFraction01 * 100f:0} %   ·   crémaillère {damage.RackOffsetRad * (180f / MathF.PI):0.0}°   ·   roues cassées {damage.BrokenWheelMask}   ·   moteur serré {(damage.EngineSeized != 0 ? "oui" : "non")}   ·   voyant {(damage.DamageWarning != 0 ? "oui" : "non")}";
        System.Text.StringBuilder crush = new("Écrasement (m) ");
        for (int zone = 0; zone < 10; zone++) crush.Append(' ').Append(' ').Append(damage.CrushMeters[zone].ToString("0.000"));
        _crush.Text = crush.ToString();
    }

    /// <summary>
    /// Relevé des grandeurs brutes de la vue que les autres panneaux n'affichent qu'après calcul de l'hôte (textes, nombres de particules) :
    /// rapport, pressions et disques, masses émises par roue, débits de gerbe, style de sol, chrono de spéciale, météo. Texte recomposé toutes les 15 images.
    /// </summary>
    private void PresentReadout(in FrameView view)
    {
        System.Text.StringBuilder text = new();
        text.Append($"Vue  rapport {view.Dynamics.Gear}   ·   spéciale {view.Stage.State} (drapeaux {view.Stage.Flags}, écart {view.Stage.HasDelta}, meilleur {view.Stage.HasBest})  {view.Stage.ElapsedSeconds:0.00} s");
        text.Append($"   écart {view.Stage.DeltaSeconds:0.00}   meilleur {view.Stage.BestSeconds:0.00}   avancement {view.Stage.Progress01 * 100f:0} %   contrôles {view.Stage.CheckpointsPassed}/{view.Stage.CheckpointCount}\n");
        text.Append($"Météo  air {view.Weather.AirTemperatureC:0.0} °C   pluie {view.Weather.RainRateMmPerHour:0.0} mm/h   composé {view.Weather.TireCompound}   HUD {view.Weather.HudVisible}  tendance {view.Weather.HudTrend}  eau {view.Weather.HudWaterLevel}\n");
        text.Append($"Pneus  pression {view.Tyres.PressureBar.X:0.00} {view.Tyres.PressureBar.Y:0.00} {view.Tyres.PressureBar.Z:0.00} {view.Tyres.PressureBar.W:0.00} bar   ");
        text.Append($"disques {view.Tyres.BrakeDiscTemperatureC.X:0} {view.Tyres.BrakeDiscTemperatureC.Y:0} {view.Tyres.BrakeDiscTemperatureC.Z:0} {view.Tyres.BrakeDiscTemperatureC.W:0} °C   cellule {view.Tyres.Cells[0].X:0.0}\n");
        for (int wheel = 0; wheel < 4; wheel++)
        {
            text.Append($"Roue {wheel}  gomme {view.Tyres.Emissions[wheel].RubberSmokeKg:0.0000} kg  vapeur {view.Tyres.Emissions[wheel].SteamKg:0.0000}  eau {view.Tyres.Emissions[wheel].WaterSprayKg:0.0000}");
            text.Append($"  poussière {view.Tyres.Emissions[wheel].SoilDustKg:0.0000}  débris {view.Tyres.Emissions[wheel].SoilDebrisKg:0.0000}");
            text.Append($"   gerbe étrave {view.SprayCars[0].Wheels[wheel].BowKgPerS:0.000} jet {view.SprayCars[0].Wheels[wheel].JetKgPerS:0.000} kg/s   grain {view.Effects.Styles[wheel].GrainKg:0.0000} kg\n");
            ref readonly EmissionSpawnView spawned = ref view.Effects.Spawns[wheel];
            ref readonly SoilStyleView style = ref view.Effects.Styles[wheel];
            ref readonly TireEmissionView emitted = ref view.Tyres.Emissions[wheel];
            text.Append($"        nombres  fumée {spawned.Smoke} vapeur {spawned.Steam} poussière {spawned.Dust} débris {spawned.Debris} herbe {spawned.Grass} nappes {spawned.Sheets} mottes {spawned.Clods} proue {view.Effects.SprayBowSpawns[wheel]} jet {view.Effects.SprayJetSpawns[wheel]} brume {view.Effects.SprayPuffSpawn} flux {view.SprayCars[0].Velocity.X:0.0} {view.SprayCars[0].Velocity.Y:0.0} {view.SprayCars[0].Velocity.Z:0.0}");
            text.Append($"   style  motte {style.SizeMeters:0.000} brin {style.GrassGrainKg:0.0000} kg   éjection {emitted.EjectionVelocity.X:0.0} {emitted.EjectionVelocity.Y:0.0} {emitted.EjectionVelocity.Z:0.0} m/s  sol {emitted.Surface}\n");
        }
        System.Numerics.Vector3 force = view.Dynamics.Motion.SpecificForce, velocity = view.Dynamics.Motion.Velocity;
        text.Append($"Caisse  force spécifique {force.X:0.00} {force.Y:0.00} {force.Z:0.00} m/s² (valide {view.Dynamics.Motion.IsValid})   vitesse {velocity.X:0.0} {velocity.Y:0.0} {velocity.Z:0.0} m/s");
        text.Append($"   ·   gerbe reçue par le pare-brise {view.WindscreenSprayKgPerM2PerS:0.0000} kg/m²/s\n");
        System.Numerics.Vector3 hood = view.BodyAnchors.Hood;
        text.Append($"Ancre capot  {hood.X:0.00} {hood.Y:0.00} {hood.Z:0.00} (valide {view.BodyAnchors.Valid})\n");
        text.Append($"Brume  {view.SprayPuffCount} bouffée(s), voiture émettrice de la première {(view.SprayPuffCount > 0 ? view.SprayPuffs[0].Car : -1)}");
        AppendDashboard(text, in view.DashScreen);
        _readout.Text = text.ToString();
    }

    /// <summary>Créneaux et roues publiés pour l'écran de bord ; les écrans eux-mêmes sont dessinés depuis <c>DashboardScreenView.Elements</c>.</summary>
    private static void AppendDashboard(System.Text.StringBuilder text, in DashboardScreenView screen)
    {
        text.Append($"\nTableau de bord  {screen.PageCount} page(s), écart {screen.DeltaSeconds:0.00} s (présent {screen.DeltaPresent}) :");
        for (int slot = 0, shown = 0; slot < 32 && shown < 8; slot++)
        {
            DashSlotView item = screen.Slots[slot];
            if (item.Present == 0) continue;
            text.Append($"  {item.Text.Text()}={item.Value:0.0}");
            shown++;
        }
        for (int wheel = 0; wheel < 4; wheel++)
        {
            DashWheelView tyre = screen.Wheels[wheel];
            text.Append($"\n        roue {wheel}  {tyre.Temp.Text()} / {tyre.Pressure.Text()} / {tyre.Brake.Text()}  usure {tyre.WearBar01:0.00} (présente {tyre.WearPresent}) plat {tyre.FlatSpot}");
        }
    }

    private void PresentHistory(in FrameView view, IHostBuffers buffers)
    {
        long now = Stopwatch.GetTimestamp();
        int count = buffers.FfbTelemetryCount;
        buffers.FfbTelemetry.CopyTo(_points);
        if (count == 0)
        {
            _status.Text = "En attente du premier échantillon";
            return;
        }

        HostFfbPoint last = _points[count - 1];
        double silence = (now - last.Timestamp) / (double)Stopwatch.Frequency;
        bool outdated = silence > PresentationConstants.FfbMaxSampleAgeSeconds;
        float rawPeak = 0f;
        float processedPeak = 0f;
        int valid = 0;
        int clipping = 0;
        int sends = 0;
        long firstSend = 0;
        long lastSend = 0;
        for (int i = 0; i < count; i++)
        {
            HostFfbPoint point = _points[i];
            double age = (now - point.Timestamp) / (double)Stopwatch.Frequency;
            if (point.Attempt != last.Attempt || age > PresentationConstants.FfbGraphWindowSeconds) continue;
            if (!float.IsNaN(point.RawTorqueNm))
            {
                rawPeak = MathF.Max(rawPeak, MathF.Abs(point.RawTorqueNm));
                processedPeak = MathF.Max(processedPeak, float.IsNaN(point.ProcessedTorqueNm) ? 0f : MathF.Abs(point.ProcessedTorqueNm));
                valid++;
                if (point.Saturated) clipping++;
            }
            if (age <= 1d && !float.IsNaN(point.SentNormalized))
            {
                if (sends == 0) firstSend = point.Timestamp;
                lastSend = point.Timestamp;
                sends++;
            }
        }

        float hz = !outdated && !float.IsNaN(last.SentNormalized) && lastSend > firstSend
            ? (float)((sends - 1) * (double)Stopwatch.Frequency / (lastSend - firstSend)) : 0f;
        FfbView m = view.Ffb;
        string cadence = m.LoopState switch
        {
            2 => $"Physique {m.AchievedHz:0}/{m.RequestedHz} Hz · lots {m.AchievedBatchHz:0} Hz · calcul {m.AverageCalculationMs:0.00} ms (max {m.MaxCalculationMs:0.00}, hors budget {m.OverBudgetBatches}) · retard de réveil moy. {m.AverageLatenessMs:0.000} / max {m.MaxLatenessMs:0.00} ms · rattrapages {m.CatchUpBatches} · lots abandonnés {m.DroppedBatches} · publication→envoi {m.PublishToSendAverageMs:0.000} / max {m.PublishToSendMaxMs:0.00} ms",
            1 => $"Physique {m.RequestedHz} Hz · mesure en cours",
            _ => $"Sim arrêtée ({m.SimulationHz} Hz, FFB {m.FeedbackHz} Hz)"
        };
        string latency = m.LoopState == 2
            ? $"   ·   Latence logicielle moy./p99/max (ms) : volant→physique {m.WheelToPhysicsAverageMs:0.00}/{m.WheelToPhysicsP99Ms:0.0}/{m.WheelToPhysicsMaxMs:0.0}"
                + $" · →couple envoyé {m.WheelToTorqueAverageMs:0.00}/{m.WheelToTorqueP99Ms:0.0}/{m.WheelToTorqueMaxMs:0.0}"
                + $" · →image construite {m.WheelToImageAverageMs:0.00}/{m.WheelToImageP99Ms:0.0}/{m.WheelToImageMaxMs:0.0} (écran et actionneur non compris)"
            : "";
        _status.Text = $"{(outdated ? "Diagnostic périmé" : buffers.DescribeFfbStatus(last.Status))}   ·   FFB envoyé {hz:0} Hz (cible {m.EffectiveFeedbackHz})   ·   {cadence}{latency}   ·   Pas FFB sautés {last.MissedSamples}   ·   Peluche {view.Keychain.VelocityMps.Length():0.00} m/s";
        _statistics.Text = valid > 0
            ? $"Pics  {rawPeak:0.00} brut / {processedPeak:0.00} traité N·m   ·   Saturation  {clipping / (float)valid:P1}"
            : "Pics et saturation en attente d’un couple valide";
        const string commandLabel = "Consigne envoyée";
        _command.Text = !outdated && !float.IsNaN(last.SentNormalized)
            ? $"{commandLabel}  {last.SentNormalized * 100f:+0.0;-0.0;0.0} %"
            : $"{commandLabel}  —  (indisponible ou périmée)";
        _measuredTorque.Text = !outdated && !float.IsNaN(last.MeasuredTorqueNm)
            ? $"Couple mesuré à la base  {last.MeasuredTorqueNm:+0.00;-0.00;0.00} N·m"
            : "Couple réel à la base indisponible avec cette sortie.";
        _torqueGraph.Present(_points, count, now, last.Attempt, MathF.Max(1f, MathF.Ceiling(MathF.Max(rawPeak, processedPeak))));
        _outputGraph.Present(_points, count, now, last.Attempt, _outputGraph.CommandScale);
    }
}
