using RacingGame.Host.Features;
using System.Globalization;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Configuration;

namespace RacingGame.Host;

/// <summary>Limites du véhicule dont les écrans de bord tirent leurs échelles et leurs alarmes.</summary>
internal sealed record DashboardLimits(float IdleRpm, float RedlineRpm, float WaterAlarmC, float OilAlarmC, float PitLimitKph,
    IReadOnlyList<string> EngineMapNames)
{
    public static DashboardLimits Default { get; } = new(1000f, 8000f, 105f, 140f, 80f, []);
}

/// <summary>
/// Plan 68 : écrans de bord. Page courante (état de l'hôte) et valeurs de chaque élément des écrans décrits en JSON
/// (<see cref="DashboardScreenProgram"/>, à partir des sources de <see cref="DashboardSourceValues"/>), plus les voyants. Les créneaux communs
/// (<see cref="DashSlot"/>) restent écrits pour le client Unreal jusqu'à son passage au JSON. Aucune allocation : tampons de pile.
/// </summary>
internal sealed partial class DashboardPublisher : IHostFeature, IResettableFeature
{
    public string Name => "dashboard";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly HudColor White = Rgb(0.95f, 0.97f, 1f), Dim = Rgb(0.45f, 0.52f, 0.6f), Green = Rgb(0.18f, 0.9f, 0.4f),
        Amber = Rgb(1f, 0.69f, 0.05f), Red = Rgb(1f, 0.2f, 0.12f), Blue = Rgb(0.25f, 0.6f, 1f);

    private DashboardScreenProgram? _main, _lapTimer;
    private int _page, _lapTimerPage;
    private int _pendingSteps;
    private DashboardLimits _limits = DashboardLimits.Default;
    private readonly DashboardSourceValues _sources = new();

    private double _clock;

    /// <summary>Densité du carburant (kg/L) des écrans ; défaut de l'hôte.</summary>
    internal float FuelDensityKgPerLiter
    {
        get => _sources.FuelDensityKgPerLiter;
        set => _sources.FuelDensityKgPerLiter = value;
    }

    /// <summary>Écrans du manifeste développés (<see cref="DashboardScreenLayout"/>) ; sans écran, seuls les créneaux communs sont écrits.</summary>
    internal void Configure(DashExpandedScreen? main, DashExpandedScreen? lapTimer, DashboardLimits limits)
    {
        _limits = limits;
        _sources.Limits = limits;
        _main = main is null ? null : new DashboardScreenProgram(main, 0);
        _lapTimer = lapTimer is null ? null : new DashboardScreenProgram(lapTimer, 1);
        _page = _main?.FirstPage ?? 0;
        _lapTimerPage = _lapTimer?.FirstPage ?? 0;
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

    /// <summary>Demande de changement de page de l'écran principal (commande du pilote), appliquée à l'image suivante ; sûre entre fils.</summary>
    internal void StepPage(int delta) => Interlocked.Add(ref _pendingSteps, delta);

    /// <summary>Fixe la page de l'écran principal (outils de vérification) ; bornée à ses pages.</summary>
    internal void SetPage(int page) => _page = Math.Clamp(page, 0, Math.Max(0, (_main?.PageCount ?? 1) - 1));

    /// <summary>Fixe l'horloge de l'écran (répétition), base des clignotants et des changements récents.</summary>
    internal void SetClock(double seconds) => _clock = seconds;

    private DashboardRehearsal? _rehearsal;
    private DashboardScreenView _rehearsed;
    private VehiclePackageDefinition? _definition;

    /// <summary>Véhicule dont la répétition (<see cref="Rehearse"/>) rejoue l'écran de bord.</summary>
    internal void ConfigureRehearsal(VehiclePackageDefinition definition) => _definition = definition;

    /// <summary>Répétition (outils de vérification) : tant qu'elle est active, <see cref="Publish"/> publie son écran à la place de celui du jeu.</summary>
    internal DashboardScreenView Rehearse(in DashboardRehearsalCommand command)
    {
        if (command.Active == 0)
        {
            _rehearsal = null;
            return default;
        }
        if (!double.IsFinite(command.TimeSeconds)) throw new ArgumentException("répétition du tableau de bord : temps non fini.");
        _rehearsal ??= new DashboardRehearsal(_definition ?? throw new InvalidOperationException("répétition du tableau de bord : véhicule non configuré."),
            _limits, FuelDensityKgPerLiter, DashboardLightsConversion.From(_definition.DashboardLights));
        _rehearsed = _rehearsal.Present(in command);
        return _rehearsed;
    }

    public void Reset()
    {
        _sources.Reset();
        _lights?.Reset();
    }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        int pages = _main?.PageCount ?? 0;
        int steps = Interlocked.Exchange(ref _pendingSteps, 0);
        if (steps != 0 && pages > 0) _page = (((_page + steps) % pages) + pages) % pages;
        _clock += context.DeltaSeconds;
        ref DashboardScreenView screen = ref view.DashScreen;
        screen = default;
        screen.Page = (byte)_page;
        screen.PageCount = (byte)pages;
        screen.LapTimerPage = (byte)_lapTimerPage;
        if (_lights is not null) WriteLights(_lights, in view.Dashboard, _clock, ref screen);
        ref readonly DashboardView signals = ref view.Dashboard;
        ref readonly StageView stage = ref view.Stage;
        if (stage.Delta is { } delta)
        {
            screen.DeltaSeconds = (float)delta;
            screen.DeltaPresent = 1;
        }
        _sources.Clock = _clock;
        _sources.Update(in signals, in stage, in view.Tyres);
        _main?.Evaluate(_sources, _page, ref screen.Elements);
        _lapTimer?.Evaluate(_sources, _lapTimerPage, ref screen.Elements);
        PublishCommon(ref screen, in signals, in stage);
        PublishWheels(ref screen, in view.Tyres);
        if (_rehearsal is not null) screen = _rehearsed;
    }

    // ---------------------------------------------------------------- créneaux communs (transitoires, client Unreal)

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
        float flow = _sources.FuelFlowKgPerSecond;
        float litersPerMinute = flow * 60f / MathF.Max(0.3f, FuelDensityKgPerLiter);
        Number(ref Slot(ref screen, DashSlot.LitersPerMinute), litersPerMinute, "0.0", default, " L/min"u8, White, litersPerMinute, true);
        float fuelKg = Signal(in signals, DashboardSignalId.FuelKg);
        ref DashSlotView range = ref Slot(ref screen, DashSlot.FuelRange);
        if (flow > 1e-5f) Minutes(ref range, fuelKg / flow); else Dash(ref range, White);
        Number(ref Slot(ref screen, DashSlot.FuelMass), fuelKg, "0.0", default, " kg"u8, White, fuelKg, true);
        ref DashSlotView fuel = ref Slot(ref screen, DashSlot.FuelLiters);
        if (signals.TryGet(DashboardSignalId.FuelKg, out float kg) && FuelDensityKgPerLiter > 0f)
            Number(ref fuel, kg / FuelDensityKgPerLiter, "0.0", default, " L"u8, White, Signal(in signals, DashboardSignalId.FuelFraction), true);
        else Dash(ref fuel, White);
    }

    // ---------------------------------------------------------------- roues

    private void PublishWheels(ref DashboardScreenView screen, in TyresView tyres)
    {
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
