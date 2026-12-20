using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Rollback;

namespace RacingGame.Harness;

/// <summary>
/// Rollback du joueur (contrat-rollback.md, section 9) : l'ovale synthétique, <c>2024_porsche_992_gt3_r</c>, sec, sans gomme, sans adversaire, conditions
/// <see cref="NetworkConditions.Reference"/> pour composer l'historique, pilote scripté en boucle ouverte (ses commandes ne dépendent pas de l'état).
/// Course A : une correction reçue à l'heure ; course B : la même, reçue D pas plus tard.
/// </summary>
public static class RollbackScenarios
{
    public const int CorrectionSeconds = 5;
    public const int AfterSteps = 2000;
    public const string VehicleId = "2024_porsche_992_gt3_r";

    /// <summary>Commandes fonction du seul numéro de pas : accélération, rapports montants, volant sinusoïdal.</summary>
    private sealed class OpenLoopDriver(int hz) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => false;
        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            float t = (step.StepNumber - 1) / (float)hz;
            return new DriverInputs { RequestedGear = Math.Min(5, 1 + (int)(t / 2.5f)), Throttle = .8f, SteeringWheelAngleRad = .35f * MathF.Sin(.9f * t) };
        }
    }

    private static readonly Lazy<(VehicleConfiguration Configuration, VehicleSpecs Specs, StageSetup Stage)> Assets = new(() =>
    {
        string root = RepositoryRoot();
        VehicleConfiguration configuration = HarnessLoader.LoadConfiguration(HarnessLoader.VehicleManifest(Path.Combine(root, "content", "vehicles"), VehicleId));
        return (configuration, configuration.ToVehicleSpecs(), SyntheticStage.Oval());
    });

    private static string RepositoryRoot()
    {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "RacingGame.sln"))) return directory.FullName;
        throw new DirectoryNotFoundException("RacingGame.sln introuvable au-dessus de " + AppContext.BaseDirectory);
    }

    /// <summary>Session du joueur seul, remise à zéro ; le rollback est composé (conditions de référence).</summary>
    internal static (PhysicsSession Session, VehicleSimulator Player) Compose(int hz, bool withRollback = true)
    {
        var (configuration, specs, stage) = Assets.Value;
        ComposedSession composed = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(hz),
            DriverOverride: new OpenLoopDriver(hz), Network: withRollback ? NetworkConditions.Reference : NetworkConditions.None));
        if (withRollback && !composed.Session.HasRollback) throw new InvalidOperationException("Rollback : le rollback n'est pas composé.");
        composed.Session.Reset(composed.Spawn);
        return (composed.Session, (VehicleSimulator)composed.Solver);
    }

    /// <summary>La correction du contrat : ΔV (0 ; 1,5 ; 0) m/s, Δω (0 ; 0 ; 0,3) rad/s, décalage nul, pour un contact résolu au pas 5 s.</summary>
    public static ContactCorrection Correction(int hz) =>
        new(CorrectionSeconds * hz, new Vector3(0f, 1.5f, 0f), new Vector3(0f, 0f, .3f), Vector3.Zero);

    /// <param name="SwitchStep">Pas de bascule de B (la correction y est reçue) : <c>5 s · Hz + 1 + D</c>.</param>
    /// <param name="EqualAtSwitch">États du solveur de A et de B identiques au bit près après le pas de bascule.</param>
    /// <param name="EqualLater">Idem 2 000 pas plus tard.</param>
    /// <param name="FirstDifferentStep">Premier pas (jusque-là) où les états diffèrent ; 0 si aucun.</param>
    /// <param name="FirstDifferentByte">Décalage du premier octet différent dans l'état du solveur à ce pas ; −1 si aucun.</param>
    public sealed record EqualityResult(int Hz, int Depth, long SwitchStep, bool EqualAtSwitch, bool EqualLater, long FirstDifferentStep,
        int FirstDifferentByte, long Immediate, long AtPresent, long Switches);

    public static EqualityResult Equality(int hz, int depth)
    {
        ContactCorrection correction = Correction(hz);
        long first = correction.FirstStep, switchStep = first + depth, last = switchStep + AfterSteps;
        var (a, playerA) = Compose(hz);
        var (b, playerB) = Compose(hz);
        byte[] bytesA = new byte[playerA.StateSizeBytes], bytesB = new byte[playerB.StateSizeBytes];
        bool atSwitch = false, later = false;
        long differentStep = 0;
        int differentByte = -1;
        for (long n = 1; n <= last; n++)
        {
            if (n == first) a.InjectLateCorrection(in correction);
            if (n == switchStep) b.InjectLateCorrection(in correction);
            a.Advance();
            b.Advance();
            if (n < switchStep) continue;
            playerA.SaveState(bytesA);
            playerB.SaveState(bytesB);
            bool equal = bytesA.AsSpan().SequenceEqual(bytesB);
            if (n == switchStep) atSwitch = equal;
            if (n == last) later = equal;
            if (!equal && differentStep == 0)
            {
                differentStep = n;
                differentByte = bytesA.AsSpan().CommonPrefixLength(bytesB);
            }
        }
        return new EqualityResult(hz, depth, switchStep, atSwitch, later, differentStep, differentByte,
            b.RollbackImmediate, b.RollbackAtPresent, b.RollbackSwitches);
    }

    /// <param name="AtPresent">Corrections au présent de B.</param>
    /// <param name="Switches">Bascules de B (attendu : 0 au présent).</param>
    public sealed record PresentResult(int Depth, long AtPresent, long Switches, long Immediate);

    /// <summary>Une correction trop profonde pour le budget : au présent, sans bascule ni exception.</summary>
    public static PresentResult AtPresent(int hz, int depth)
    {
        ContactCorrection correction = Correction(hz);
        var (b, _) = Compose(hz);
        long switchStep = correction.FirstStep + depth;
        for (long n = 1; n <= switchStep + 100; n++)
        {
            if (n == switchStep) b.InjectLateCorrection(in correction);
            b.Advance();
        }
        return new PresentResult(depth, b.RollbackAtPresent, b.RollbackSwitches, b.RollbackImmediate);
    }

    /// <param name="Bytes">Octets alloués par le thread pendant les pas de la fenêtre mesurée.</param>
    /// <param name="Steps">Pas de la fenêtre mesurée.</param>
    public sealed record AllocationResult(long Bytes, long Steps, long Rollbacks);

    /// <summary>Vingt rollbacks immédiats (D = 3), un tous les 100 pas, après 2 s d'échauffement : octets alloués par les pas.</summary>
    public static AllocationResult Allocations(int hz, int rollbacks = 20, int depth = 3)
    {
        var (session, _) = Compose(hz);
        long warm = 2L * hz;
        for (long n = 1; n <= warm; n++) session.Advance();
        long allocated = 0, steps = 0;
        for (int k = 0; k < rollbacks; k++)
        {
            for (int i = 0; i < 100; i++)
            {
                long tick = warm + steps + 1;
                // Reçue au début du pas `tick` avec la profondeur voulue : contact résolu au pas tick − 1 − depth.
                if (i == 50) session.InjectLateCorrection(new ContactCorrection(tick - 1 - depth, new Vector3(0f, .5f, 0f), new Vector3(0f, 0f, .1f), Vector3.Zero));
                long before = GC.GetAllocatedBytesForCurrentThread();
                session.Advance();
                allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                steps++;
            }
        }
        return new AllocationResult(allocated, steps, session.RollbackSwitches);
    }
}
