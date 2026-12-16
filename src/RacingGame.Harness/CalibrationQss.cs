using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Temps quasi-statique de Sebring avec une hauteur d'eau uniforme. Mesure seulement.</summary>
public static class CalibrationQss
{
    private static StageSetup? _stage;

    /// <summary>Spéciale de Sebring, lue au premier appel.</summary>
    public static StageSetup Stage => _stage ??= (LoadStage ?? throw new InvalidOperationException("spéciale de Sebring non configurée (CalibrationQss.LoadStage)"))();

    /// <summary>Chargeur de la spéciale de Sebring, posé par <c>Program.cs</c> ; la spéciale est lue une seule fois.</summary>
    public static Func<StageSetup>? LoadStage { get; set; }

    /// <summary>Enveloppe sur route plate ; sans eau (hauteur nulle), celle de <see cref="CalibrationEnvelope.MeasureEnvelope"/> au bit.</summary>
    public static CalibrationEnvelope.Envelope Envelope(VehicleSpecs specs, int compound, float depthMeters)
    {
        _ = compound; // les specs reçues portent déjà le composé (CalibrationBenchSetup.SpecsFor)
        if (depthMeters <= 0f) return CalibrationEnvelope.MeasureEnvelope(specs);
        return CalibrationEnvelope.MeasureEnvelope(specs, CalibrationBenchSetup.NewWater(WeatherTimeline.Dry), depthMeters);
    }

    /// <summary>Temps QSS de Sebring (s), chemin de <c>LAP_QSS_ONLY</c> de <see cref="LapDriver"/>.</summary>
    public static float SebringSeconds(VehicleSpecs specs, int compound, float depthMeters)
    {
        return new LapDriver(Stage, specs, Envelope(specs, compound, depthMeters)).QuasiSteadySeconds;
    }
}
