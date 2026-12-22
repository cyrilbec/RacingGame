using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using RacingGame.Harness;
using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Server;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Bench;

/// <summary>
/// Micro-banc de la vue de course (plan 142, contrat-scenarios.md, B2) : 32 voitures posées sur Sebring ; par cycle, construction de la vue (<c>Begin</c>, 31 <c>AddAi</c>, <c>End</c>), puis
/// <see cref="TacticalPlanner.Decide(RaceView, int, float, float, float)"/> et <see cref="RacecraftPlanner.Decide"/> pour les 31 IA. 100 000 cycles : 0 octet. Hors des contrôles bloquants : il lit l'horloge.
/// AVERT si un octet est alloué ou si le 99e centile d'un cycle dépasse la période de construction retenue (10 ms).
/// </summary>
internal static class RaceViewBench
{
    private const int Cycles = 100_000, Ais = 31;
    private const double BuildPeriodMicros = 10_000;

    public static void Run(StageSetup stage)
    {
        RoadAlignment road = stage.Course.Road;
        RaceView view = new(road.Length, road.IsLoop);
        RaceViewBuilder builder = new(view, road, 10, 1f / 1000);
        RacingLine line = RacingLine.Constant(new DrivableCorridor(stage), 0);
        float[] lineSpeeds = new float[line.Corridor.Count];
        Array.Fill(lineSpeeds, 50f);
        TacticalPlanner[] tactics = new TacticalPlanner[Ais];
        RacecraftPlanner[] racecraft = new RacecraftPlanner[Ais];
        VehicleState[] states = new VehicleState[Ais];
        for (int i = 0; i < Ais; i++)
        {
            tactics[i] = new TacticalPlanner(road, line, .5f);
            racecraft[i] = new RacecraftPlanner(road, line, lineSpeeds, .5f, new TacticalPlanner(road, line, .5f));
            racecraft[i].Reset();
            RoadFrame frame = road.At(100f + 8f * (i / 2));
            states[i] = new VehicleState(frame.AtOffset(i % 2 == 0 ? -1.5f : 1.5f), Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.Atan2(frame.Forward.Y, frame.Forward.X)),
                new Vector3(frame.Forward.X, frame.Forward.Y, 0f) * 40f, Vector3.Zero, 6000f, 4);
        }
        double[] micros = new double[Cycles];
        for (int i = 0; i < 2000; i++) Cycle(0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < Cycles; i++)
        {
            long start = Stopwatch.GetTimestamp();
            Cycle(i);
            micros[i] = Stopwatch.GetElapsedTime(start).TotalMicroseconds;
        }
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        double mean = micros.Average();
        Array.Sort(micros);
        double p99 = micros[(int)(Cycles * .99)];
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  ~ VUE cycle : {mean:F2} µs (p99 {p99:F2}), {100 * mean / BuildPeriodMicros:F2} % d'un cœur à une construction toutes les 10 ms, {Ais} IA"));
        Console.WriteLine($"    VUE cycle : {bytes} octet(s) sur {Cycles} cycles");
        if (bytes != 0) throw new BenchThresholdException($"AVERT : {bytes} octet(s) alloués sur {Cycles} cycles de la vue");
        if (p99 > BuildPeriodMicros) throw new BenchThresholdException(string.Create(CultureInfo.InvariantCulture, $"AVERT : cycle de la vue, 99e centile {p99:F1} µs au-delà de {BuildPeriodMicros:F0} µs"));

        void Cycle(long step)
        {
            builder.Begin(step);
            for (int i = 0; i < Ais; i++) builder.AddAi(i + 1, in states[i]);
            builder.End();
            for (int i = 0; i < Ais; i++)
            {
                float node = (100f + 8f * (i / 2)) / 5f;
                tactics[i].Decide(view, i + 1, node, 40f, 8f);
                racecraft[i].Decide(view, i + 1, new RacecraftSelf(node, 40f, 50f, 8f, 0f, false), 1f / 550);
            }
        }
    }
}
