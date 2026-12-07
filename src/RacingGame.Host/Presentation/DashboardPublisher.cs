using System.Globalization;
using RacingGame.Host.Presentation;

namespace RacingGame.Host;

/// <summary>Limites du véhicule dont les écrans de bord tirent leurs échelles et leurs alarmes.</summary>
internal sealed record DashboardLimits(float IdleRpm, float RedlineRpm, float WaterAlarmC, float OilAlarmC, float PitLimitKph,
    IReadOnlyList<string> EngineMapNames)
{
    public static DashboardLimits Default { get; } = new(1000f, 8000f, 105f, 140f, 80f, []);
}

/// <summary>
/// Plan 68 : écran de bord. Page courante (état de l'hôte), textes formatés, couleurs, écart et fractions de jauge des mises en page
/// <c>gt3</c>, <c>lapTimer</c>, <c>amg</c> et <c>generic</c>, transcrits de <c>Vehicle/*DashboardScreen.cs</c> du client Godot. Le texte et la
/// couleur d'un créneau dépendent de la mise en page et, pour <c>generic</c>, de la page. Aucune allocation : tampons de pile.
/// </summary>
internal sealed partial class DashboardPublisher : IFramePublisher
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly HudColor White = Rgb(0.95f, 0.97f, 1f), Dim = Rgb(0.45f, 0.52f, 0.6f), Green = Rgb(0.18f, 0.9f, 0.4f),
        Amber = Rgb(1f, 0.69f, 0.05f), Red = Rgb(1f, 0.2f, 0.12f), Blue = Rgb(0.25f, 0.6f, 1f);

    private const double MinimumFlowSampleSeconds = 0.5;

    private string _layout = DashboardLayoutId.Gt3;
    private string[] _pages = [DashboardPageId.Race1, DashboardPageId.Race2, DashboardPageId.Qual];
    private int _page;
    private int _pendingSteps;
    private DashboardLimits _limits = DashboardLimits.Default;

    // État de présentation suivi image par image (dernier tour, consommation, débit).
    private double _clock;
    private float _fuelReferenceKg = float.NaN;
    private bool _wasFinished;
    private double? _lastRunSeconds;
    private float? _lastRunFuelKg;
    private float _lastFuelKg = float.NaN;
    private double _lastFuelClock;
    private float _fuelFlowKgPerSecond;

    /// <summary>Densité du carburant (kg/L) des écrans ; défaut de l'hôte.</summary>
    internal float FuelDensityKgPerLiter { get; set; } = 0.745f;

    /// <summary>Mise en page, pages et première page du manifeste ; sans écran configuré, gt3 et ses trois pages.</summary>
    internal void Configure(DashboardDisplayInfo? display, DashboardLimits limits)
    {
        _limits = limits;
        if (display is null) return;
        _layout = display.Layout;
        _pages = [.. display.Pages];
        _page = display.FirstPage is null ? 0 : Math.Max(0, Array.IndexOf(_pages, display.FirstPage));
    }

    private DashboardLightsEngine? _lights;

    /// <summary>Voyants du véhicule, nuls sans <c>dashboardLights</c> ; clignotement sur le cumul des temps réels publiés.</summary>
    internal void ConfigureLights(DashboardLightsConfiguration? lights) => _lights = lights is null ? null : new DashboardLightsEngine(lights);

    /// <summary>Avance les voyants à <paramref name="timeSeconds"/> et les écrit dans <paramref name="screen"/> ; sans allocation.</summary>
    internal static void WriteLights(DashboardLightsEngine lights, in DashboardView signals, double timeSeconds, ref DashboardScreenView screen)
    {
        ReadOnlySpan<LedState> states = lights.Update(signals.Values, signals.AvailableMask, timeSeconds);
        int count = Math.Min(states.Length, DashLeds.MaxLights);
        for (int i = 0; i < count; i++)
            screen.Lights[i] = new DashLedView
            {
                R = states[i].R, G = states[i].G, B = states[i].B, Intensity = states[i].Intensity, Lit = (byte)(states[i].Lit ? 1 : 0),
            };
        screen.LightCount = (byte)count;
    }

    /// <summary>Demande de changement de page (commande du pilote), appliquée à l'image suivante ; sûre entre fils.</summary>
    internal void StepPage(int delta) => Interlocked.Add(ref _pendingSteps, delta);

    /// <summary>Fixe la page (outils de vérification) ; borné aux pages de la mise en page.</summary>
    internal void SetPage(int page) => _page = _pages.Length == 0 ? 0 : Math.Clamp(page, 0, _pages.Length - 1);

    public void Reset()
    {
        _wasFinished = false;
        _lights?.Reset();
    }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        int steps = Interlocked.Exchange(ref _pendingSteps, 0);
        if (steps != 0 && _pages.Length > 0) _page = (((_page + steps) % _pages.Length) + _pages.Length) % _pages.Length;
        _clock += context.DeltaSeconds;
        ref DashboardScreenView screen = ref view.DashScreen;
        screen = default;
        screen.Page = (byte)_page;
        screen.PageCount = (byte)_pages.Length;
        if (_lights is not null) WriteLights(_lights, in view.Dashboard, _clock, ref screen);
        string page = _pages.Length == 0 ? "" : _pages[_page];
        ref readonly DashboardView signals = ref view.Dashboard;
        ref readonly StageView stage = ref view.Stage;
        if (stage.Delta is { } delta)
        {
            screen.DeltaSeconds = (float)delta;
            screen.DeltaPresent = 1;
        }
        Track(in signals, in stage);
        PublishCommon(ref screen, in signals, in stage);
        PublishTimer(ref screen, in stage);
        PublishWheels(ref screen, in view.Tyres);
        switch (_layout)
        {
            case DashboardLayoutId.Amg: PublishAmg(ref screen, in signals, in stage); break;
            case DashboardLayoutId.Generic: PublishGeneric(ref screen, page, in signals, in stage); break;
            case DashboardLayoutId.LapTimer: break;
            default: PublishGt3(ref screen, in signals, in stage); break;
        }
    }

    // ---------------------------------------------------------------- état suivi

    private void Track(in DashboardView signals, in StageView stage)
    {
        if (signals.TryGet(DashboardSignalId.FuelKg, out float fuel))
        {
            // Carburant brûlé depuis la sortie des stands : le plus haut niveau vu, relevé par un ravitaillement ou une remise à zéro.
            if (float.IsNaN(_fuelReferenceKg) || fuel > _fuelReferenceKg + 0.05f) _fuelReferenceKg = fuel;
            // Débit lissé en kg/s, pour l'autonomie.
            if (!float.IsNaN(_lastFuelKg) && _clock > _lastFuelClock + MinimumFlowSampleSeconds)
            {
                float flow = MathF.Max(0f, (_lastFuelKg - fuel) / (float)(_clock - _lastFuelClock));
                _fuelFlowKgPerSecond += (flow - _fuelFlowKgPerSecond) * 0.2f;
                _lastFuelKg = fuel;
                _lastFuelClock = _clock;
            }
            else if (float.IsNaN(_lastFuelKg) || fuel > _lastFuelKg + 0.01f)
            {
                _lastFuelKg = fuel;
                _lastFuelClock = _clock;
                _fuelFlowKgPerSecond = 0f;
            }
        }
        if (stage.IsFinished && !_wasFinished)
        {
            _lastRunSeconds = stage.ElapsedSeconds;
            _lastRunFuelKg = FuelUsedKg(in signals);
        }
        _wasFinished = stage.IsFinished;
    }

    private float FuelUsedKg(in DashboardView signals) => signals.TryGet(DashboardSignalId.FuelKg, out float fuel) && !float.IsNaN(_fuelReferenceKg)
        ? MathF.Max(0f, _fuelReferenceKg - fuel) : 0f;

    // ---------------------------------------------------------------- créneaux communs

    private void PublishCommon(ref DashboardScreenView screen, in DashboardView signals, in StageView stage)
    {
        float speed = Signal(in signals, DashboardSignalId.SpeedKph);
        Number(ref Slot(ref screen, DashSlot.Speed), MathF.Round(speed), "0", default, default, White, speed, true);
        Gear(ref Slot(ref screen, DashSlot.Gear), (int)Signal(in signals, DashboardSignalId.Gear));
        float rpm = Signal(in signals, DashboardSignalId.Rpm);
        Number(ref Slot(ref screen, DashSlot.Rpm), MathF.Round(rpm), "0", default, " tr/min"u8, White, RevFraction(rpm), true);
        ref DashSlotView limiter = ref Slot(ref screen, DashSlot.Limiter);
        limiter.Value = UpshiftFraction(in signals);
        limiter.Present = (byte)(Active(in signals, DashboardSignalId.RevLimiter) ? 1 : 0);
        Number(ref Slot(ref screen, DashSlot.Pit), _limits.PitLimitKph, "0", default, default, White, _limits.PitLimitKph,
            Active(in signals, DashboardSignalId.PitLimiter));
        Number(ref Slot(ref screen, DashSlot.Redline), _limits.RedlineRpm, "0", default, default, White, _limits.RedlineRpm, true);
        bool engineOff = signals.TryGet(DashboardSignalId.EngineRunning, out float running) && running < 0.5f
            && signals.IsAvailable(DashboardSignalId.Rpm) && rpm < 50f;
        Slot(ref screen, DashSlot.EngineOff).Present = (byte)(engineOff ? 1 : 0);
        ref DashSlotView best = ref Slot(ref screen, DashSlot.BestLap);
        if (stage.Best is { } b) Time(ref best, b, White); else Dash(ref best, White);
        Predicted(ref Slot(ref screen, DashSlot.Predicted), in stage);
        CheckpointCount(ref Slot(ref screen, DashSlot.Checkpoints), in stage);
        ref DashSlotView throttle = ref Slot(ref screen, DashSlot.Throttle);
        Whole(ref throttle, in signals, DashboardSignalId.ThrottleShape);
        // Débit et autonomie de carburant.
        float litersPerMinute = _fuelFlowKgPerSecond * 60f / MathF.Max(0.3f, FuelDensityKgPerLiter);
        Number(ref Slot(ref screen, DashSlot.LitersPerMinute), litersPerMinute, "0.0", default, " L/min"u8, White, litersPerMinute, true);
        float fuelKg = Signal(in signals, DashboardSignalId.FuelKg);
        ref DashSlotView range = ref Slot(ref screen, DashSlot.FuelRange);
        if (_fuelFlowKgPerSecond > 1e-5f) Minutes(ref range, fuelKg / _fuelFlowKgPerSecond); else Dash(ref range, White);
        Number(ref Slot(ref screen, DashSlot.FuelMass), fuelKg, "0.0", default, " kg"u8, White, fuelKg, true);
        ref DashSlotView fuel = ref Slot(ref screen, DashSlot.FuelLiters);
        if (signals.TryGet(DashboardSignalId.FuelKg, out float kg) && FuelDensityKgPerLiter > 0f)
            Number(ref fuel, kg / FuelDensityKgPerLiter, "0.0", default, " L"u8, White, Signal(in signals, DashboardSignalId.FuelFraction), true);
        else Dash(ref fuel, White);
    }

    private static void PublishTimer(ref DashboardScreenView screen, in StageView stage)
    {
        double shown = stage.IsRunning || stage.IsFinished ? stage.ElapsedSeconds : 0d;
        Time(ref Slot(ref screen, DashSlot.TimerTime), shown, White);
        ref DashSlotView second = ref Slot(ref screen, DashSlot.TimerDelta);
        if (stage.Delta is { } delta) Signed(ref second, delta, "+0.00;-0.00;0.00", default, White);
        else if (!stage.IsRunning) Literal(ref second, stage.IsFinished ? "FIn"u8 : "PrEt"u8, White, true);
    }

    // ---------------------------------------------------------------- gt3

    private void PublishGt3(ref DashboardScreenView screen, in DashboardView signals, in StageView stage)
    {
        Whole(ref Slot(ref screen, DashSlot.EngineMap), in signals, DashboardSignalId.EngineMap);
        Whole(ref Slot(ref screen, DashSlot.TractionControl), in signals, DashboardSignalId.TcLevel);
        Whole(ref Slot(ref screen, DashSlot.Abs), in signals, DashboardSignalId.AbsLevel);
        Temperature(ref Slot(ref screen, DashSlot.OilTemperature), in signals, DashboardSignalId.OilTempC);
        Temperature(ref Slot(ref screen, DashSlot.WaterTemperature), in signals, DashboardSignalId.WaterTempC);
        Liters(ref Slot(ref screen, DashSlot.FuelUsed), FuelUsedKg(in signals));
        ref DashSlotView perLap = ref Slot(ref screen, DashSlot.FuelPerLap);
        if (_lastRunFuelKg is { } lap) Liters(ref perLap, lap); else Dash(ref perLap, White);
        ref DashSlotView lapTime = ref Slot(ref screen, DashSlot.LapTime);
        if (stage.IsRunning || stage.IsFinished) Time(ref lapTime, stage.ElapsedSeconds, White);
        else if (_lastRunSeconds is { } last) Time(ref lapTime, last, White);
        else Dash(ref lapTime, White);
        DeltaSlot(ref Slot(ref screen, DashSlot.Delta), in stage, "+0.00;-0.00;0.00");
        // Le manuel donne la répartition comme écart à 50 % ; la barre couvre 0 à 25 points.
        ref DashSlotView bias = ref Slot(ref screen, DashSlot.BrakeBias);
        if (signals.TryGet(DashboardSignalId.BrakeBiasFrontPercent, out float percent))
            Number(ref bias, percent - 50f, "0.00", default, default, White, Math.Clamp((percent - 50f) / 25f, 0f, 1f), true);
        else Dash(ref bias, White);
    }

    // ---------------------------------------------------------------- amg

    private void PublishAmg(ref DashboardScreenView screen, in DashboardView signals, in StageView stage)
    {
        Aid(ref Slot(ref screen, DashSlot.Abs), in signals, DashboardSignalId.AbsLevel);
        Aid(ref Slot(ref screen, DashSlot.TractionControl), in signals, DashboardSignalId.TcLevel);
        EngineMap(ref Slot(ref screen, DashSlot.EngineMap), in signals, shortText: false);
        Bias(ref Slot(ref screen, DashSlot.BrakeBias), in signals);
        Temperature(ref Slot(ref screen, DashSlot.WaterTemperature), in signals, DashboardSignalId.WaterTempC);
        Temperature(ref Slot(ref screen, DashSlot.OilTemperature), in signals, DashboardSignalId.OilTempC);
        ref DashSlotView lapTime = ref Slot(ref screen, DashSlot.LapTime);
        if (stage.IsRunning || stage.IsFinished) Time(ref lapTime, stage.ElapsedSeconds, White); else Dash(ref lapTime, White);
        DeltaSlot(ref Slot(ref screen, DashSlot.Delta), in stage, "+0.00;-0.00;0.00");
    }

    // ---------------------------------------------------------------- generic

    private void PublishGeneric(ref DashboardScreenView screen, string page, in DashboardView signals, in StageView stage)
    {
        ref DashSlotView lapTime = ref Slot(ref screen, DashSlot.LapTime);
        ref DashSlotView delta = ref Slot(ref screen, DashSlot.Delta);
        HudColor stateColor = stage.IsFinished ? Green : stage.IsRunning ? White : Amber;
        ref DashSlotView state = ref Slot(ref screen, DashSlot.StageState);
        // Texte vide : le libellé (terminé, en cours, en attente du départ) se lit sur Value (état de la spéciale), trop long pour 15 octets.
        Begin(ref state, stateColor, stage.State, true);
        switch (page)
        {
            case DashboardPageId.Tyres:
                break;
            case DashboardPageId.Engine:
                Gauge(ref Slot(ref screen, DashSlot.WaterTemperature), in signals, DashboardSignalId.WaterTempC, 40f, _limits.WaterAlarmC * 1.1f, _limits.WaterAlarmC);
                Gauge(ref Slot(ref screen, DashSlot.OilTemperature), in signals, DashboardSignalId.OilTempC, 40f, _limits.OilAlarmC * 1.1f, _limits.OilAlarmC);
                break;
            case DashboardPageId.Timing:
                Time(ref lapTime, stage.ElapsedSeconds, stateColor);
                if (stage.Delta is { } timingDelta) Signed(ref delta, timingDelta, "+0.00;-0.00", " s"u8, timingDelta <= 0d ? Green : Red);
                else Dash(ref delta, Dim);
                break;
            case DashboardPageId.Setup:
                Setup(ref screen, in signals);
                break;
            default:
                Aid(ref Slot(ref screen, DashSlot.Abs), in signals, DashboardSignalId.AbsLevel, DashboardSignalId.AbsActive);
                Aid(ref Slot(ref screen, DashSlot.TractionControl), in signals, DashboardSignalId.TcLevel, DashboardSignalId.TcActive);
                Bias(ref Slot(ref screen, DashSlot.BrakeBias), in signals);
                EngineMap(ref Slot(ref screen, DashSlot.EngineMap), in signals, shortText: true);
                if (Active(in signals, DashboardSignalId.PitSpeeding)) Literal(ref Slot(ref screen, DashSlot.Pit), "VITESSE !"u8, White, Active(in signals, DashboardSignalId.PitLimiter));
                RaceTemperature(ref Slot(ref screen, DashSlot.WaterTemperature), in signals, DashboardSignalId.WaterTempC, "EAU "u8);
                RaceTemperature(ref Slot(ref screen, DashSlot.OilTemperature), in signals, DashboardSignalId.OilTempC, "HUILE "u8);
                if (stage.IsFinished) Time(ref lapTime, stage.ElapsedSeconds, Green);
                else if (stage.IsRunning) Time(ref lapTime, stage.ElapsedSeconds, White);
                else Literal(ref lapTime, "Prêt"u8, Amber, true);
                if (stage.IsRunning && stage.Delta is { } d) Signed(ref delta, d, "+0.00;-0.00", default, d <= 0d ? Green : Red);
                break;
        }
    }

    private void Setup(ref DashboardScreenView screen, in DashboardView signals)
    {
        AidSetup(ref Slot(ref screen, DashSlot.Abs), in signals, DashboardSignalId.AbsLevel);
        AidSetup(ref Slot(ref screen, DashSlot.TractionControl), in signals, DashboardSignalId.TcLevel);
        ref DashSlotView bias = ref Slot(ref screen, DashSlot.BrakeBias);
        if (signals.TryGet(DashboardSignalId.BrakeBiasFrontPercent, out float percent))
            Number(ref bias, percent, "0.0", default, " % avant"u8, White, Math.Clamp((percent - 50f) / 20f, 0f, 1f), true);
        else Literal(ref bias, "fixe"u8, White, false, -1f);
        ref DashSlotView map = ref Slot(ref screen, DashSlot.EngineMap);
        EngineMap(ref map, in signals, shortText: false);
        map.Value = EngineMapFraction(in signals);
        ref DashSlotView pit = ref Slot(ref screen, DashSlot.Pit);
        Span<byte> buffer = stackalloc byte[16];
        HudPublisher.Utf8Line line = new(buffer);
        if (!signals.IsAvailable(DashboardSignalId.PitLimiter)) line.Add("absent"u8);
        else
        {
            line.Add(Active(in signals, DashboardSignalId.PitLimiter) ? "ACTIF "u8 : "prêt "u8);
            line.AddFloat(_limits.PitLimitKph, "0", Inv);
            line.Add(" km/h"u8);
        }
        pit.Text = default;
        line.CopyTo(pit.Text);
    }

    // ---------------------------------------------------------------- roues

    private void PublishWheels(ref DashboardScreenView screen, in TyresView tyres)
    {
        bool gt3 = _layout == DashboardLayoutId.Gt3;
        bool hasTemp = (tyres.Presence & 1) != 0, hasPressure = (tyres.Presence & (1 << 1)) != 0, hasWear = (tyres.Presence & (1 << 2)) != 0;
        bool hasBrake = (tyres.Presence & (1 << 3)) != 0, hasWindow = (tyres.Presence & (1 << 4)) != 0, hasFlat = (tyres.Presence & (1 << 5)) != 0;
        Span<byte> buffer = stackalloc byte[32];
        for (int wheel = 0; wheel < 4; wheel++)
        {
            ref DashWheelView view = ref screen.Wheels[wheel];
            bool front = wheel < 2;
            float temp = hasTemp ? tyres.TemperatureC[wheel] : float.NaN;
            float min = hasWindow ? (front ? tyres.OptimalTemperatureC.X : tyres.OptimalTemperatureC.Z) : float.NaN;
            float max = hasWindow ? (front ? tyres.OptimalTemperatureC.Y : tyres.OptimalTemperatureC.W) : float.NaN;
            view.TempColor = float.IsNaN(temp) || float.IsNaN(min) ? White : temp < min ? Blue : temp > max ? Red : Green;
            HudPublisher.Utf8Line line = new(buffer);
            if (float.IsNaN(temp)) line.Add("—"u8); else { line.AddFloat(temp, "0", Inv); line.Add("°"u8); }
            line.CopyTo(view.Temp);
            line.Clear();
            float pressure = hasPressure ? tyres.PressureBar[wheel] : float.NaN;
            if (float.IsNaN(pressure)) line.Add("—"u8);
            else if (gt3) line.AddFloat(pressure * 100f, "0", Inv);
            else { line.AddFloat(pressure, "0.00", Inv); line.Add(" bar"u8); }
            line.CopyTo(view.Pressure);
            line.Clear();
            float brake = hasBrake ? tyres.BrakeDiscTemperatureC[wheel] : float.NaN;
            if (float.IsNaN(brake)) line.Add("—"u8); else { line.Add("Frein "u8); line.AddFloat(brake, "0", Inv); line.Add("°"u8); }
            line.CopyTo(view.Brake);
            view.BrakeColor = brake > 750f ? Red : brake > 600f ? Amber : White;
            float wear = hasWear ? tyres.Wear01[wheel] : float.NaN;
            if (float.IsNaN(wear)) continue;
            view.WearPresent = 1;
            view.WearBar01 = 1f - wear;
            view.WearColor = wear > 0.7f ? Red : wear > 0.4f ? Amber : Green;
            // Plat au-delà de 0,3 mm.
            view.FlatSpot = (byte)((hasFlat ? tyres.FlatSpotDepthMm[wheel] : float.NaN) > 0.3f ? 1 : 0);
        }
    }
}
