namespace RacingGame.Physics.Dashboard;

/// <summary>
/// Catalogue des sources nommées des écrans de bord (<c>dashboardDisplay</c>, <c>lapTimerDisplay</c>) : les signaux de
/// <see cref="DashboardSignal"/> (mêmes noms, mêmes indices), puis les valeurs dérivées calculées par l'hôte, puis les valeurs par roue
/// (nom de base suivi de <c>.fl</c>, <c>.fr</c>, <c>.rl</c> ou <c>.rr</c>). <see cref="EngineMapName"/> est la seule source de texte.
/// Jumelle des constantes : <c>DashboardSourceId</c> du contrat d'hôte.
/// </summary>
public static class DashboardSource
{
    // Limites du véhicule.
    public const string IdleRpm = "idleRpm";
    public const string RedlineRpm = "redlineRpm";
    public const string PitLimitKph = "pitLimitKph";
    public const string WaterAlarmC = "waterAlarmC";
    public const string OilAlarmC = "oilAlarmC";
    // Moteur et carburant.
    /// <summary>Régime ramené de 0 (ralenti) à 1 (zone rouge) ; 0 sans régime.</summary>
    public const string RpmFraction = "rpmFraction";
    /// <summary>Régime de passage ramené comme <see cref="RpmFraction"/> ; 0,9 sans signal.</summary>
    public const string UpshiftFraction = "upshiftFraction";
    public const string FuelLiters = "fuelLiters";
    /// <summary>Carburant brûlé depuis le plus haut niveau vu (sortie des stands, ravitaillement).</summary>
    public const string FuelUsedLiters = "fuelUsedLiters";
    /// <summary>Carburant brûlé pendant la dernière spéciale terminée.</summary>
    public const string FuelPerRunLiters = "fuelPerRunLiters";
    public const string FuelFlowLitersPerMinute = "fuelFlowLitersPerMinute";
    /// <summary>Autonomie au débit lissé ; absente sans débit ou au-delà de 10 h.</summary>
    public const string FuelRangeSeconds = "fuelRangeSeconds";
    /// <summary>1 quand le moteur est coupé (régime connu sous 50 tr/min).</summary>
    public const string EngineOff = "engineOff";
    public const string EngineMapCount = "engineMapCount";
    /// <summary>Cartographie ramenée de 0 (première) à 1 (dernière) ; absente sans cartographie réglable.</summary>
    public const string EngineMapFraction = "engineMapFraction";
    // Chrono.
    /// <summary>Temps de la spéciale en cours ou terminée ; absent avant le départ.</summary>
    public const string RunTimeSeconds = "runTimeSeconds";
    /// <summary><see cref="RunTimeSeconds"/>, sinon le temps de la dernière spéciale terminée.</summary>
    public const string LapTimeSeconds = "lapTimeSeconds";
    public const string LastRunSeconds = "lastRunSeconds";
    /// <summary>Temps écoulé publié par la spéciale, toujours présent.</summary>
    public const string StageElapsedSeconds = "stageElapsedSeconds";
    /// <summary>Temps de la spéciale en cours ou terminée, 0 avant le départ.</summary>
    public const string TimerSeconds = "timerSeconds";
    public const string BestSeconds = "bestSeconds";
    public const string DeltaSeconds = "deltaSeconds";
    /// <summary>Meilleur temps + écart, pendant la spéciale.</summary>
    public const string PredictedSeconds = "predictedSeconds";
    public const string StageWaiting = "stageWaiting";
    public const string StageRunning = "stageRunning";
    public const string StageFinished = "stageFinished";
    public const string StageProgress01 = "stageProgress01";
    public const string CheckpointsPassed = "checkpointsPassed";
    public const string CheckpointCount = "checkpointCount";
    // Écran.
    /// <summary>Horloge de l'écran (s), pour les séquences d'images et les animations.</summary>
    public const string ClockSeconds = "clockSeconds";
    public const string PageIndex = "pageIndex";
    public const string PageCount = "pageCount";
    // Par roue.
    public const string TireTempC = "tireTempC";
    public const string TirePressureBar = "tirePressureBar";
    public const string TireWear01 = "tireWear01";
    public const string BrakeTempC = "brakeTempC";
    public const string TireOptimalMinC = "tireOptimalMinC";
    public const string TireOptimalMaxC = "tireOptimalMaxC";
    public const string FlatSpotMm = "flatSpotMm";
    // Texte.
    /// <summary>Nom de la cartographie active ; absent sans nom.</summary>
    public const string EngineMapName = "engineMapName";

    private static readonly string[] Derived =
    [
        IdleRpm, RedlineRpm, PitLimitKph, WaterAlarmC, OilAlarmC, RpmFraction, UpshiftFraction, FuelLiters, FuelUsedLiters, FuelPerRunLiters,
        FuelFlowLitersPerMinute, FuelRangeSeconds, EngineOff, EngineMapCount, EngineMapFraction, RunTimeSeconds, LapTimeSeconds, LastRunSeconds,
        StageElapsedSeconds, TimerSeconds, BestSeconds, DeltaSeconds, PredictedSeconds, StageWaiting, StageRunning, StageFinished, StageProgress01,
        CheckpointsPassed, CheckpointCount, ClockSeconds, PageIndex, PageCount
    ];

    /// <summary>Sources par roue, dans l'ordre des indices.</summary>
    public static IReadOnlyList<string> WheelSources { get; } = [TireTempC, TirePressureBar, TireWear01, BrakeTempC, TireOptimalMinC, TireOptimalMaxC, FlatSpotMm];

    /// <summary>Suffixes des roues, dans l'ordre des vues de pneus (avant gauche, avant droite, arrière gauche, arrière droite).</summary>
    public static IReadOnlyList<string> Wheels { get; } = ["fl", "fr", "rl", "rr"];

    private static readonly string[] Names =
    [
        .. DashboardSignal.All, .. Derived,
        .. WheelSources.SelectMany(source => Wheels.Select(wheel => source + "." + wheel))
    ];

    /// <summary>Indice de la première source dérivée (après les signaux).</summary>
    public const int DerivedStart = DashboardSignal.Count;

    /// <summary>Toutes les sources numériques, par indice.</summary>
    public static IReadOnlyList<string> All => Names;

    public static int Count => Names.Length;

    /// <summary>Indice d'une source numérique ; −1 si inconnue.</summary>
    public static int IndexOf(string name) => Array.IndexOf(Names, name);

    /// <summary>Indice de la source <paramref name="source"/> (de <see cref="WheelSources"/>) pour la roue 0 à 3.</summary>
    public static int WheelIndex(string source, int wheel) => IndexOf(source + "." + Wheels[wheel]);

    public static bool IsText(string name) => name == EngineMapName;

    public static bool IsKnown(string name) => IsText(name) || IndexOf(name) >= 0;
}
