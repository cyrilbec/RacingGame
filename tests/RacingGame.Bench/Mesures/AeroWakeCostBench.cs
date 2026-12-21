using RacingGame.Race.Server;
using System.Diagnostics;
using System.Globalization;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Bench;

/// <summary>Banc du coût de ComputeWakes (plan 110) : hors des contrôles bloquants car il lit l'horloge.</summary>
internal static class AeroWakeCostBench
{
    /// <summary>ComputeWakes seul, 32 voitures à 15 m ; AVERT si le coût moyen par pas (appel / intervalle de sous-cadence) dépasse 10 µs.</summary>
    public static void ComputeCost(VehicleSpecs specs)
    {
        DriverInputs command = new() { RequestedGear = 1, Throttle = 1f };
        PhysicsSession session = new(AdversairesScenarios.Solver(specs, opponent: false), new AdversairesScenarios.ConstantDriver(command), rate: new SimulationRate(1000));
        for (int i = 1; i < 32; i++)
            LocalRaceComposer.AddOpponent(session, AdversairesScenarios.Solver(specs, opponent: true), new AdversairesScenarios.ConstantDriver(command),
                AdversairesScenarios.Pose(specs, -15f * i, 0f));
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        for (int i = 0; i < 2000; i++) session.AdvanceBatch(out _);
        for (int i = 0; i < 200; i++) session.ComputeWakes();
        if (!(session.WakeOf(31).CenterDeficit > 0f) || session.WakeOf(0).CenterDeficit != 0f)
            throw new InvalidOperationException("sillage inactif : la dernière voiture doit être dans le sillage, le meneur en air libre");
        const int calls = 2000;
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < calls; i++) session.ComputeWakes();
        double microseconds = Stopwatch.GetElapsedTime(start).TotalMicroseconds / calls;
        int interval = 1000 / PhysicsSession.WakeFrequencyHz;
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  ~ ComputeWakes 32 voitures : {microseconds:F1} µs par appel, {microseconds / interval:F1} µs par pas à 1 000 Hz (1 appel sur {interval})"));
        if (microseconds / interval > 10) throw new BenchThresholdException($"coût {microseconds / interval:F1} µs par pas au-delà de 10 µs");
    }
}
