using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Temps quasi-statique d'Imola avec une hauteur d'eau uniforme (contrat-banc.md). Mesure seulement.</summary>
internal static class CalibrationQss
{
    private static StageSetup? _stage;

    /// <summary>Spéciale d'Imola, lue au premier appel.</summary>
    public static StageSetup Stage => _stage ??= (LoadStage ?? throw new InvalidOperationException("spéciale d'Imola non configurée (CalibrationQss.LoadStage)"))();

    /// <summary>Chargeur de la spéciale d'Imola, posé par <c>Program.cs</c> ; la spéciale est lue une seule fois.</summary>
    public static Func<StageSetup>? LoadStage { get; set; }

    /// <summary>Enveloppe sur route plate ; sans eau (hauteur nulle), celle de <see cref="CalibrationScenarios.MeasureEnvelope"/> au bit.</summary>
    public static CalibrationScenarios.Envelope Envelope(VehicleSpecs specs, int compound, float depthMeters)
    {
        _ = compound; // les specs reçues portent déjà le composé (CalibrationBenchSetup.SpecsFor)
        if (depthMeters <= 0f) return CalibrationScenarios.MeasureEnvelope(specs);
        return CalibrationScenarios.MeasureEnvelope(specs, CalibrationBenchSetup.NewWater(WeatherTimeline.Dry), depthMeters);
    }

    /// <summary>Temps QSS d'Imola (s), chemin de <c>LAP_QSS_ONLY</c> de <see cref="LapDriver"/>.</summary>
    public static float ImolaSeconds(VehicleSpecs specs, int compound, float depthMeters)
    {
        return new LapDriver(Stage, specs, Envelope(specs, compound, depthMeters)).QuasiSteadySeconds;
    }
}
