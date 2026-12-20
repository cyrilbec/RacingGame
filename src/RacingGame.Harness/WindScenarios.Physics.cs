using RacingGame.Race.Server;
using RacingGame.Physics;
using System.Numerics;
using System.Runtime.CompilerServices;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Harness;

/// <summary>Vent dans la physique, la session et le replay : empreinte inchangée sans vent, traînée relative, dérive latérale, adversaires, rejeu au bit.</summary>
public static partial class WindScenarios
{
    private const int Hz = 400;
    /// <summary>Pas de la mesure latérale : le lacet par girouette inverse ensuite la dérive en position, la vitesse latérale initiale suit le signe du vent.</summary>
    private const int Lateral = 600;
    private static readonly FlatTrack Flat = new(SurfaceType.TarmacDry);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_velocity")]
    private static extern ref Vector3 Velocity(VehicleSimulator simulator);

    private static PhysicsSession Session(VehicleSpecs specs, WindSettings? wind, float y, int? opponents)
    {
        DriverInputs[] script = WeatherScript(3000 + 1400);
        PhysicsSession session = new(new VehicleSimulator(new SimulationSetup(specs, Flat)), new ScriptedDriver(script), rate: new SimulationRate(Hz));
        if (opponents is > 0)
            LocalRaceComposer.AddOpponent(session, new VehicleSimulator(new SimulationSetup(specs, Flat, AdvancesTrackState: false)), new ScriptedDriver(script),
                Pose(specs, 0f, 200f));
        session.ConfigureOpponentWorkers(0);
        if (wind is { ActsOnCar: true } w) session.ConfigureWind(new WindModel(WeatherTimeline.Dry, w));
        session.Reset(Pose(specs, 0f, y));
        return session;
    }

    private static DriverInputs[] WeatherScript(int steps) => WeatherReplayScenarios.Script(steps);

    private static VehicleSpawn Spawn(VehicleSpecs specs, float height) => Pose(specs, 0f, 0f) with { };

    private static VehicleSpawn Pose(VehicleSpecs specs, float x, float y) => AdversairesScenarios.Pose(specs, x, y);

    private static ulong Hash(PhysicsSession session, int steps, out PublishedStep last)
    {
        ulong hash = 14695981039346656037UL;
        last = default;
        for (int i = 0; i < steps; i++)
        {
            last = session.Advance();
            var state = last.Vehicle.State;
            foreach (float value in new[] { state.PositionMeters.X, state.PositionMeters.Y, state.PositionMeters.Z, state.Orientation.X, state.Orientation.Y, state.Orientation.Z, state.Orientation.W })
                hash = (hash ^ (uint)BitConverter.SingleToInt32Bits(value)) * 1099511628211UL;
        }
        return hash;
    }
}
