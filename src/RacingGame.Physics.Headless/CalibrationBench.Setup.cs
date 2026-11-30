using RacingGame.Physics.Configuration;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Headless;

/// <summary>Route plate, eau imposée et simulateur communs aux bancs de calibrage réel (contrat-banc.md, « Commun »). Cadence 1000 Hz.</summary>
internal static class CalibrationBenchSetup
{
    public const int Hz = RacingGame.Session.SimulationRate.DefaultFrequencyHz;
    public const float Dt = 1f / Hz, Gravity = 9.80665f, RoadLength = 4000f, RoadStart = -500f;

    /// <summary>Remplace <see cref="TrackWaterSettings.WetnessReferenceMeters"/> pour l'eau du banc ; nul = réglage par défaut. Posé seulement par <c>--wetness-ref-mm</c>.</summary>
    public static float? WetnessReferenceMeters { get; set; }

    public static RoadAlignment Road() => new(
        [new RoadFrame(0, new Vector3(RoadStart, 0, 0), Vector2.UnitX, 0, 0), new RoadFrame(RoadLength, new Vector3(RoadStart + RoadLength, 0, 0), Vector2.UnitX, 0, 0)], []);

    /// <summary>Réglages d'une hauteur imposée : rien ne sèche l'eau et aucun pneu ne l'essuie.</summary>
    public static TrackWaterSettings Frozen
    {
        get
        {
            TrackWaterSettings settings = new() { WheelClearFraction = 0f, EvaporationMmPerHourAt20C = 0f, PublishIntervalSeconds = 10f };
            return WetnessReferenceMeters is { } reference ? settings with { WetnessReferenceMeters = reference } : settings;
        }
    }

    /// <summary>État d'eau vide ; l'appelant le remplit (<see cref="TrackWaterState.Fill"/>) après la mise en vitesse.</summary>
    public static TrackWaterState NewWater(WeatherTimeline weather)
        => new(Road(), TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(RoadLength, 12f), 0f), Frozen, weather);

    /// <summary>Simulateur posé sur la route plate (asphalte sec, eau éventuelle), 1 s de mise en place.</summary>
    public static VehicleSimulator NewSim(VehicleSpecs specs, TrackWaterState? water)
    {
        VehicleSimulator sim = new(new SimulationSetup(specs, new FlatAsphalt(SurfaceType.TarmacDry), Water: water));
        sim.Reset(new VehicleSpawn(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .05f), Quaternion.Identity));
        for (int i = 0; i < Hz; i++) sim.Step(Dt);
        return sim;
    }

    /// <summary>Composé 0 = slick (défaut), sinon l'entrée de même index de la liste du manifeste (« wet »).</summary>
    public static VehicleSpecs SpecsFor(VehicleConfiguration configuration, int compound)
        => configuration.ToVehicleSpecs(tireCompound: compound == 0 ? "slick" : configuration.TireCompoundOptions[compound].Name);

    /// <summary>Asphalte plat : la route n'est atteinte que par l'état d'eau.</summary>
    private sealed class FlatAsphalt(SurfaceType surface) : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample { Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Asphalt, Surface = surface, GripScale = 1 };
            return true;
        }
    }
}
