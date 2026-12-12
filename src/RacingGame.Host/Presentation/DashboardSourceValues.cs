using RacingGame.Physics.Dashboard;

namespace RacingGame.Host.Presentation;

/// <summary>
/// Valeurs du catalogue <see cref="DashboardSource"/> pour une image : signaux, valeurs dérivées (carburant, chrono, limites), pneus.
/// Tient l'état suivi d'image en image (carburant brûlé, débit lissé, dernière spéciale). Aucune allocation par image.
/// </summary>
internal sealed class DashboardSourceValues
{
    private const double MinimumFlowSampleSeconds = 0.5;

    private static readonly int IdleRpm = DashboardSource.IndexOf(DashboardSource.IdleRpm), RedlineRpm = DashboardSource.IndexOf(DashboardSource.RedlineRpm),
        PitLimitKph = DashboardSource.IndexOf(DashboardSource.PitLimitKph), WaterAlarmC = DashboardSource.IndexOf(DashboardSource.WaterAlarmC),
        OilAlarmC = DashboardSource.IndexOf(DashboardSource.OilAlarmC), RpmFraction = DashboardSource.IndexOf(DashboardSource.RpmFraction),
        UpshiftFraction = DashboardSource.IndexOf(DashboardSource.UpshiftFraction), FuelLiters = DashboardSource.IndexOf(DashboardSource.FuelLiters),
        FuelUsedLiters = DashboardSource.IndexOf(DashboardSource.FuelUsedLiters), FuelPerRunLiters = DashboardSource.IndexOf(DashboardSource.FuelPerRunLiters),
        FuelFlow = DashboardSource.IndexOf(DashboardSource.FuelFlowLitersPerMinute), FuelRange = DashboardSource.IndexOf(DashboardSource.FuelRangeSeconds),
        EngineOff = DashboardSource.IndexOf(DashboardSource.EngineOff), EngineMapCount = DashboardSource.IndexOf(DashboardSource.EngineMapCount),
        EngineMapFraction = DashboardSource.IndexOf(DashboardSource.EngineMapFraction), RunTime = DashboardSource.IndexOf(DashboardSource.RunTimeSeconds),
        LapTime = DashboardSource.IndexOf(DashboardSource.LapTimeSeconds), LastRun = DashboardSource.IndexOf(DashboardSource.LastRunSeconds),
        Elapsed = DashboardSource.IndexOf(DashboardSource.StageElapsedSeconds), Timer = DashboardSource.IndexOf(DashboardSource.TimerSeconds),
        Best = DashboardSource.IndexOf(DashboardSource.BestSeconds), Delta = DashboardSource.IndexOf(DashboardSource.DeltaSeconds),
        Predicted = DashboardSource.IndexOf(DashboardSource.PredictedSeconds), Waiting = DashboardSource.IndexOf(DashboardSource.StageWaiting),
        Running = DashboardSource.IndexOf(DashboardSource.StageRunning), Finished = DashboardSource.IndexOf(DashboardSource.StageFinished),
        Progress = DashboardSource.IndexOf(DashboardSource.StageProgress01), Passed = DashboardSource.IndexOf(DashboardSource.CheckpointsPassed),
        Checkpoints = DashboardSource.IndexOf(DashboardSource.CheckpointCount), ClockSeconds = DashboardSource.IndexOf(DashboardSource.ClockSeconds),
        PageIndex = DashboardSource.IndexOf(DashboardSource.PageIndex),
        PageCount = DashboardSource.IndexOf(DashboardSource.PageCount),
        TireTemp = DashboardSource.WheelIndex(DashboardSource.TireTempC, 0), TirePressure = DashboardSource.WheelIndex(DashboardSource.TirePressureBar, 0),
        TireWear = DashboardSource.WheelIndex(DashboardSource.TireWear01, 0), BrakeTemp = DashboardSource.WheelIndex(DashboardSource.BrakeTempC, 0),
        OptimalMin = DashboardSource.WheelIndex(DashboardSource.TireOptimalMinC, 0), OptimalMax = DashboardSource.WheelIndex(DashboardSource.TireOptimalMaxC, 0),
        FlatSpot = DashboardSource.WheelIndex(DashboardSource.FlatSpotMm, 0);

    /// <summary>Sources locales (valeurs et interpolations) au plus par écran.</summary>
    internal const int LocalCapacity = DashboardDisplayConfiguration.MaxValues + DashboardDisplayConfiguration.MaxAnimations;

    /// <summary>Indice de la première source locale de l'écran <paramref name="screen"/> (0 principal, 1 second).</summary>
    internal static int LocalBase(int screen) => DashboardSource.Count + screen * LocalCapacity;

    /// <summary>Valeur de chaque source numérique, indexée comme <see cref="DashboardSource.All"/>, puis les sources locales des deux écrans.</summary>
    internal readonly float[] Values = new float[DashboardSource.Count + 2 * LocalCapacity];
    internal readonly bool[] Available = new bool[DashboardSource.Count + 2 * LocalCapacity];

    /// <summary>Nom de la cartographie active (source de texte) et sa présence.</summary>
    internal string EngineMapName { get; private set; } = "";
    internal bool EngineMapNameAvailable { get; private set; }

    /// <summary>Horloge de l'écran (s), pour les clignotants et les changements récents.</summary>
    internal double Clock { get; set; }

    /// <summary>Page de l'écran en cours d'évaluation.</summary>
    internal int Page { get; private set; }

    internal float FuelDensityKgPerLiter { get; set; } = 0.745f;
    internal DashboardLimits Limits { get; set; } = DashboardLimits.Default;

    /// <summary>Débit lissé (kg/s).</summary>
    internal float FuelFlowKgPerSecond { get; private set; }

    private float _fuelReferenceKg = float.NaN;
    private bool _wasFinished;
    private double? _lastRunSeconds;
    private float? _lastRunFuelKg;
    private float _lastFuelKg = float.NaN;
    private double _lastFuelClock;

    internal void Reset() => _wasFinished = false;

    /// <summary>Fixe la page évaluée et le nombre de pages de l'écran.</summary>
    internal void SetPage(int page, int count)
    {
        Page = page;
        Set(PageIndex, page);
        Set(PageCount, count);
    }

    /// <summary>Écrit une source (locale ou du catalogue) ; une valeur non finie la rend absente.</summary>
    internal void Set(int index, float value)
    {
        Values[index] = value;
        Available[index] = float.IsFinite(value);
    }

    private void Set(int index, bool value) => Set(index, value ? 1f : 0f);

    /// <summary>Calcule les sources de l'image à partir des signaux, du chrono et des pneus publiés.</summary>
    internal void Update(in DashboardView signals, in StageView stage, in TyresView tyres)
    {
        // Les sources locales gardent leur valeur d'une image à l'autre (interpolations) ; seul le catalogue est effacé.
        Array.Clear(Available, 0, DashboardSource.Count);
        for (int i = 0; i < DashboardSignal.Count; i++)
            if ((signals.AvailableMask & (1UL << i)) != 0) Set(i, signals.Values[i]);
        Track(in signals, in stage);

        Set(ClockSeconds, (float)Clock);
        DashboardLimits limits = Limits;
        Set(IdleRpm, limits.IdleRpm);
        Set(RedlineRpm, limits.RedlineRpm);
        Set(PitLimitKph, limits.PitLimitKph);
        Set(WaterAlarmC, limits.WaterAlarmC);
        Set(OilAlarmC, limits.OilAlarmC);
        float top = MathF.Max(limits.RedlineRpm, 1f), bottom = MathF.Min(limits.IdleRpm, top - 1f);
        float rpm = signals.TryGet(DashboardSignalId.Rpm, out float r) ? r : 0f;
        Set(RpmFraction, Math.Clamp((rpm - bottom) / (top - bottom), 0f, 1f));
        Set(UpshiftFraction, signals.TryGet(DashboardSignalId.UpshiftRpm, out float up) ? Math.Clamp((up - bottom) / (top - bottom), 0f, 1f) : 0.9f);
        Set(EngineOff, signals.TryGet(DashboardSignalId.EngineRunning, out float running) && running < 0.5f
            && signals.IsAvailable(DashboardSignalId.Rpm) && rpm < 50f);

        float density = FuelDensityKgPerLiter;
        bool hasFuel = signals.TryGet(DashboardSignalId.FuelKg, out float fuelKg);
        if (hasFuel && density > 0f) Set(FuelLiters, fuelKg / density);
        if (density > 0f) Set(FuelUsedLiters, FuelUsedKg(hasFuel, fuelKg) / density);
        if (_lastRunFuelKg is { } run && density > 0f) Set(FuelPerRunLiters, run / density);
        Set(FuelFlow, FuelFlowKgPerSecond * 60f / MathF.Max(0.3f, density));
        if (FuelFlowKgPerSecond > 1e-5f && fuelKg / FuelFlowKgPerSecond < 36000f) Set(FuelRange, fuelKg / FuelFlowKgPerSecond);

        int maps = limits.EngineMapNames.Count;
        Set(EngineMapCount, maps);
        bool hasMap = signals.TryGet(DashboardSignalId.EngineMap, out float map);
        if (hasMap && maps > 1) Set(EngineMapFraction, (map - 1f) / (maps - 1));
        int mapIndex = (int)map;
        EngineMapName = hasMap && mapIndex >= 1 && mapIndex <= maps ? limits.EngineMapNames[mapIndex - 1] : "";
        EngineMapNameAvailable = EngineMapName.Length > 0;

        bool isRunning = stage.IsRunning, isFinished = stage.IsFinished;
        float elapsed = (float)stage.ElapsedSeconds;
        Set(Elapsed, elapsed);
        Set(Timer, isRunning || isFinished ? elapsed : 0f);
        if (isRunning || isFinished)
        {
            Set(RunTime, elapsed);
            Set(LapTime, elapsed);
        }
        else if (_lastRunSeconds is { } last) Set(LapTime, (float)last);
        if (_lastRunSeconds is { } lastRun) Set(LastRun, (float)lastRun);
        if (stage.Best is { } best) Set(Best, (float)best);
        if (stage.Delta is { } delta) Set(Delta, (float)delta);
        if (stage.Best is { } b && stage.Delta is { } d && isRunning) Set(Predicted, (float)(b + d));
        Set(Waiting, !isRunning && !isFinished);
        Set(Running, isRunning);
        Set(Finished, isFinished);
        Set(Progress, stage.Progress01);
        Set(Passed, stage.CheckpointsPassed);
        Set(Checkpoints, stage.CheckpointCount);

        // Pneus : bits de présence de TyresView (0 températures, 1 pressions, 2 usure, 3 disques, 4 fenêtre optimale, 5 plats).
        int presence = tyres.Presence;
        for (int wheel = 0; wheel < 4; wheel++)
        {
            bool front = wheel < 2;
            if ((presence & 1) != 0) Set(TireTemp + wheel, tyres.TemperatureC[wheel]);
            if ((presence & (1 << 1)) != 0) Set(TirePressure + wheel, tyres.PressureBar[wheel]);
            if ((presence & (1 << 2)) != 0) Set(TireWear + wheel, tyres.Wear01[wheel]);
            if ((presence & (1 << 3)) != 0) Set(BrakeTemp + wheel, tyres.BrakeDiscTemperatureC[wheel]);
            if ((presence & (1 << 4)) != 0)
            {
                Set(OptimalMin + wheel, front ? tyres.OptimalTemperatureC.X : tyres.OptimalTemperatureC.Z);
                Set(OptimalMax + wheel, front ? tyres.OptimalTemperatureC.Y : tyres.OptimalTemperatureC.W);
            }
            if ((presence & (1 << 5)) != 0) Set(FlatSpot + wheel, tyres.FlatSpotDepthMm[wheel]);
        }
    }

    private void Track(in DashboardView signals, in StageView stage)
    {
        bool hasFuel = signals.TryGet(DashboardSignalId.FuelKg, out float fuel);
        if (hasFuel)
        {
            // Carburant brûlé depuis la sortie des stands : le plus haut niveau vu, relevé par un ravitaillement ou une remise à zéro.
            if (float.IsNaN(_fuelReferenceKg) || fuel > _fuelReferenceKg + 0.05f) _fuelReferenceKg = fuel;
            // Débit lissé en kg/s, pour l'autonomie.
            if (!float.IsNaN(_lastFuelKg) && Clock > _lastFuelClock + MinimumFlowSampleSeconds)
            {
                float flow = MathF.Max(0f, (_lastFuelKg - fuel) / (float)(Clock - _lastFuelClock));
                FuelFlowKgPerSecond += (flow - FuelFlowKgPerSecond) * 0.2f;
                _lastFuelKg = fuel;
                _lastFuelClock = Clock;
            }
            else if (float.IsNaN(_lastFuelKg) || fuel > _lastFuelKg + 0.01f)
            {
                _lastFuelKg = fuel;
                _lastFuelClock = Clock;
                FuelFlowKgPerSecond = 0f;
            }
        }
        if (stage.IsFinished && !_wasFinished)
        {
            _lastRunSeconds = stage.ElapsedSeconds;
            _lastRunFuelKg = FuelUsedKg(hasFuel, fuel);
        }
        _wasFinished = stage.IsFinished;
    }

    private float FuelUsedKg(bool hasFuel, float fuel) => hasFuel && !float.IsNaN(_fuelReferenceKg) ? MathF.Max(0f, _fuelReferenceKg - fuel) : 0f;
}
