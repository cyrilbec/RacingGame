using RacingGame.Race.Server;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Harness;

/// <summary>
/// Peloton d'IA locales (plan 136, mesure 2) : le joueur et 8 adversaires pilotés par un <see cref="AiDriver"/> de même réglage, départs répartis
/// sur le tour, composés comme <c>GameHost.AiOpponentFactory</c>. Mesure la reproductibilité au bit des poses et le temps au tour de chaque voiture.
/// </summary>
public static class PelotonScenarios
{
    public const int OpponentCount = 8, DefaultHz = 1000;
    private const float OpponentPace = .8f;
    private const double MaxSeconds = 1800;

    /// <param name="Fingerprint">SHA-256 des poses (position et orientation) de toutes les voitures à chaque pas.</param>
    /// <param name="LapSeconds">Par voiture (0 : joueur, puis adversaires), le temps de chaque tour : durée pour couvrir la longueur du couloir.</param>
    public sealed record Result(string Fingerprint, double[][] LapSeconds, long CarContacts, long Steps, float LapMeters);

    public static Result Run(VehicleConfiguration configuration, string vehicleId, VehicleSpecs specs, StageSetup stage, int laps, int hz = DefaultHz)
    {
        DriverCapability capability = AiDriverScenarios.CapabilityOf(vehicleId, in specs);
        DrivableCorridor corridor = new(stage);
        RacingLine line = RacingLine.Constant(corridor, 0f);
        IDriverCommandSource NewDriver() => new AiDriver(in specs, line, capability, OpponentPace);
        VehicleSpawn player = stage.GetSpawn(in specs, out _);
        float lap = corridor.LengthMeters;
        float playerStation = stage.Course.Road.Project(new Vector2(player.PositionMeters.X, player.PositionMeters.Y)).Station;
        OpponentRequest[] opponents = new OpponentRequest[OpponentCount];
        for (int i = 0; i < OpponentCount; i++)
        {
            float relative = (playerStation - corridor.FirstStation + (i + 1) * lap / (OpponentCount + 1)) % lap;
            if (relative < 0f) relative += lap;
            opponents[i] = new OpponentRequest(configuration, specs, AdversairesScenarios.RoadPose(stage, player, corridor.FirstStation + relative, 0f), null);
        }
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: NewDriver(), Opponents: opponents, Race: LocalRaceComposer.Attach, OpponentDriverFactory: _ => NewDriver()));
        PhysicsSession session = composed.Session;
        session.Reset(composed.Spawn);

        int cars = OpponentCount + 1;
        double[] travelled = new double[cars];
        Vector2[] previous = new Vector2[cars];
        int[] completed = new int[cars];
        double[] lastCrossing = new double[cars];
        List<double>[] lapTimes = [.. Enumerable.Range(0, cars).Select(_ => new List<double>())];
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Span<Vector3> pose = stackalloc Vector3[2];
        long steps = 0;
        int remaining = cars;
        double seconds = 1d / hz;
        while (remaining > 0 && steps < MaxSeconds * hz)
        {
            PublishedStep step = session.Advance();
            steps++;
            for (int c = 0; c < cars; c++)
            {
                Vector3 position; Quaternion orientation;
                if (c == 0) { position = step.Vehicle.State.PositionMeters; orientation = step.Vehicle.State.Orientation; }
                else { OpponentState o = step.Opponents[c - 1]; position = o.PositionMeters; orientation = o.Orientation; }
                hash.AppendData(MemoryMarshal.AsBytes(new ReadOnlySpan<Vector3>(in position)));
                hash.AppendData(MemoryMarshal.AsBytes(new ReadOnlySpan<Quaternion>(in orientation)));
                Vector2 xy = new(position.X, position.Y);
                if (steps > 1) travelled[c] += Vector2.Distance(previous[c], xy);
                previous[c] = xy;
                if (completed[c] < laps && travelled[c] >= (completed[c] + 1) * (double)lap)
                {
                    double now = steps * seconds;
                    lapTimes[c].Add(now - lastCrossing[c]);
                    lastCrossing[c] = now;
                    if (++completed[c] == laps) remaining--;
                }
            }
        }
        long contacts = session.CarContactCount;
        session.Dispose();
        if (remaining > 0) throw new InvalidOperationException($"Peloton : {remaining} voiture(s) n'ont pas fini {laps} tour(s) en {MaxSeconds:F0} s.");
        return new Result(Convert.ToHexString(hash.GetHashAndReset()), [.. lapTimes.Select(l => l.ToArray())], contacts, steps, lap);
    }
}
