using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Race.Protocol;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Race.Server;

/// <summary>Comment les états reçus sont comparés à ceux de la re-simulation (contrat-verification.md, section 2).</summary>
public enum VerificationMode : byte
{
    /// <summary>Les mêmes bits de position, d'orientation et de vitesse : le replay a été écrit par le même solveur, sur la même plateforme.</summary>
    Exact = 0,
    /// <summary>Position à 0,10 m près et passage de ligne à 10 ms près : un autre solveur ou une autre plateforme, non exact (seuils à confirmer par la mesure sous Linux).</summary>
    Tolerance = 1,
}

/// <summary>Ce que le serveur sait du contenu de la partie pour re-simuler un tour : le circuit, le dossier des véhicules et le niveau de gomme de départ.</summary>
/// <param name="OpenStage">
/// Ouvre un circuit <b>à la vérification</b> (chargement ou construction neufs, jamais l'instance des sessions vivantes) : la re-simulation tourne dans un thread de fond pendant que les sessions
/// du processus (serveur, IA, joueur de l'hôte) avancent sur le leur. Appelé une seule fois, au premier tour à vérifier, par le thread de vérification ; <see cref="Stage"/> garde le résultat.
/// </param>
/// <param name="StageSha256">Empreinte de <c>stage.json</c> en hexadécimal minuscule ; vide pour un circuit sans fichier (l'ovale synthétique).</param>
public sealed record LapVerificationContent(Func<StageSetup> OpenStage, string StageId, string StageSha256, string VehiclesDirectory, float RubberLevel = 0f)
{
    private readonly Lazy<StageSetup> _stage = new(() => OpenStage() ?? throw new InvalidOperationException("Le contenu de vérification n'a rendu aucun circuit."), LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// Le circuit propre à la vérification, ouvert au premier appel. Les vérifications en cours le partagent entre elles en lecture seule (terrain, route, gomme de départ : jamais écrits) ;
    /// aucune session vivante ne le voit.
    /// </summary>
    public StageSetup Stage => _stage.Value;
}

/// <summary>Premier écart entre un état reçu et celui de la re-simulation, pour le compte rendu d'un tour refusé.</summary>
public readonly record struct VerificationMismatch(long ServerStep, long ReplayStep, int Lap, VehicleState Received, VehicleState Resimulated);

/// <summary>
/// Résultat de la vérification des tours d'un participant. <see cref="UnverifiedReason"/> ≥ 0 : replay inutilisable, tours comptés mais non vérifiés
/// (<see cref="RaceEventKind.LapsUnverified"/> : 0 absent, 1 trop gros, 2 refusé ou illisible) ; sinon <see cref="Laps"/> dit, par tour, s'il est vérifié.
/// </summary>
public sealed record LapVerificationResult(ParticipantId Participant, int Generation, int UnverifiedReason, VerificationMode Mode, bool[] Laps, int StatesCompared,
    int SimulatedSteps, double ElapsedSeconds, VerificationMismatch? FirstMismatch, string Detail)
{
    public bool IsUnverified => UnverifiedReason >= 0;

    /// <summary>Durée de calcul par minute de course re-simulée, en secondes ; 0 sans pas simulé.</summary>
    public double SecondsPerRaceMinute(int hz) => SimulatedSteps <= 0 ? 0 : ElapsedSeconds * 60.0 * hz / SimulatedSteps;
}

/// <summary>
/// Vérification des tours d'un humain par re-simulation de son replay hybride (contrat-verification.md, section 2) : un thread de fond <c>rg-lap-verify</c> par vérification, sans
/// serveur ni IA, avec le véhicule et le circuit du contenu du serveur. Un tour est vérifié si tous ses états gardés concordent avec la re-simulation au même pas.
/// </summary>
public static class LapVerifier
{
    public const string ThreadName = "rg-lap-verify";

    /// <summary>Écart de position toléré en mode <see cref="VerificationMode.Tolerance"/>, en mètres.</summary>
    public const float ToleranceMeters = 0.10f;

    /// <summary>Écart de passage de ligne toléré en mode <see cref="VerificationMode.Tolerance"/>, en secondes.</summary>
    public const double ToleranceSeconds = 0.010;

    private static int _threads, _active;

    /// <summary>Vérifications en cours dans le processus.</summary>
    public static int Active => Volatile.Read(ref _active);

    /// <summary>Lance la vérification dans un thread de fond ; le résultat est mis dans <paramref name="results"/>. Rend le thread.</summary>
    public static Thread Start(ParticipantId participant, int generation, byte[] file, long doneStep, VerifiedTrace trace, LapVerificationContent content, int hz,
        ConcurrentQueue<LapVerificationResult> results, CancellationToken cancel)
    {
        Thread thread = new(() =>
        {
            try
            {
                LapVerificationResult result;
                try { result = Verify(participant, generation, file, doneStep, trace, content, hz, cancel); }
                catch (OperationCanceledException) { return; }
                // Le replay vient d'un client : un fichier forgé peut lever n'importe quelle exception du décodeur (dépassement, index, format, taille de tableau) ; sur ce thread elle arrêterait tout le processus.
                catch (Exception exception)
                {
                    result = Unverified(participant, generation, 2, "replay illisible ou re-simulation impossible : " + exception.Message);
                }
                results.Enqueue(result);
            }
            finally { Interlocked.Decrement(ref _active); }
        })
        // Sous la priorité du pas : la re-simulation prend le temps libre, jamais celui du serveur (contrat-verification.md).
        { Name = ThreadName, IsBackground = true, Priority = ThreadPriority.BelowNormal };
        Interlocked.Increment(ref _threads);
        Interlocked.Increment(ref _active);
        // Starting a thread waits for it to run: the step that launches the verification hands the start to the pool and goes on.
        ThreadPool.UnsafeQueueUserWorkItem(static started => started.Start(), thread, preferLocal: false);
        return thread;
    }

    /// <summary>Vérifications lancées depuis le démarrage du processus.</summary>
    public static int Started => Volatile.Read(ref _threads);

    private static LapVerificationResult Unverified(ParticipantId participant, int generation, int reason, string detail) =>
        new(participant, generation, reason, VerificationMode.Exact, [], 0, 0, 0, null, detail);

    /// <summary>La vérification elle-même, dans le thread courant.</summary>
    public static LapVerificationResult Verify(ParticipantId participant, int generation, byte[] fileBytes, long doneStep, VerifiedTrace trace, LapVerificationContent content,
        int hz, CancellationToken cancel = default)
    {
        ReplayFile file;
        using (MemoryStream stream = new(fileBytes, writable: false)) file = ReplayFile.Read(stream);
        ReplayHeader header = file.Header;
        if (!TryLoadVehicle(content, header.VehicleId, out VehicleConfiguration? configuration, out string vehicleSha))
            return Unverified(participant, generation, 2, $"véhicule « {header.VehicleId} » inconnu du serveur");
        VehicleSpecs specs = configuration!.ToVehicleSpecs();
        ReplayEnvironment environment = ReplayEnvironment.Current(header.VehicleId, content.StageId, vehicleSha, content.StageSha256, hz,
            NetworkReplay.ModelSignature(header.VehicleId, specs));
        ReplayVerdict verdict = ReplayCompatibility.Check(header, environment, file.Hybrid);
        if (!verdict.CanReplay) return Unverified(participant, generation, 2, verdict.Message);
        bool sameSolver = SolverFingerprint.Compute(environment.PhysicsModelSignature).AsSpan()
            .SequenceEqual(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(header.SolverVersion + "|" + header.PhysicsModelSignature)));
        VerificationMode mode = sameSolver && NetworkReplay.SamePlatform(header) ? VerificationMode.Exact : VerificationMode.Tolerance;

        // The stage of the verifications only (opened by the first one, in its thread): the live sessions of the process never see it.
        StageSetup stage = content.Stage;
        if (stage.RubberBaseline is { } baseline)
        {
            RubberGrid start = baseline.Clone();
            start.Scale(Math.Clamp(content.RubberLevel, 0f, 1f));
            file.UseRubberStart(start.QuantizedCopy());
        }
        long offset = doneStep - file.StepCount;
        return Compare(participant, generation, file, configuration, specs, trace, offset, mode, stage, cancel);
    }

    // Re-simulates the player from the commands and the recorded cars, and compares the kept states at the same step.
    private static LapVerificationResult Compare(ParticipantId participant, int generation, ReplayFile file, VehicleConfiguration configuration, VehicleSpecs specs,
        VerifiedTrace trace, long offset, VerificationMode mode, StageSetup stage, CancellationToken cancel)
    {
        int laps = trace.Laps;
        bool[] ok = new bool[laps];
        Array.Fill(ok, true);
        int lastNeeded = LastEntryOfLaps(trace, laps);
        long stopAt = lastNeeded < 0 ? 0 : Math.Min(file.StepCount, trace.At(lastNeeded).Step - offset);
        long started = Stopwatch.GetTimestamp();
        VerificationMismatch? first = null;
        int compared = 0, index = 0, lap = 0, steps = 0;
        if (lastNeeded >= 0)
        {
            ComposedSession replay = SessionComposer.Compose(new SessionCompositionRequest(configuration, specs, stage, new SimulationRate(file.Header.PhysicsHz), Replay: file));
            try
            {
                replay.Session.Reset(file.Spawn);
                for (long step = 1; step <= stopAt; step++)
                {
                    if ((step & 1023) == 0) cancel.ThrowIfCancellationRequested();
                    VehicleState state = replay.Session.Advance().Vehicle.State;
                    steps++;
                    while (index <= lastNeeded)
                    {
                        long local = trace.At(index).Step - offset;
                        if (local > step) break;
                        // An entry before the current step (a step the replay never reaches) cannot be matched: it fails its lap.
                        if (local < step) Fail(trace, ref index, ref lap, laps, ok, ref first, step);
                        else
                        {
                            while (lap < laps && index > trace.LapEnd(lap + 1)) lap++;
                            ref readonly TraceEntry entry = ref trace.At(index);
                            compared++;
                            if (!Matches(mode, entry.State, state))
                            {
                                if (lap < laps) ok[lap] = false;
                                first ??= new VerificationMismatch(entry.Step, step, lap + 1, entry.State, state);
                            }
                            index++;
                        }
                    }
                }
            }
            finally { replay.Session.Dispose(); }
            // Entries beyond the replay (the client claims a step it never simulated) fail too.
            while (index <= lastNeeded) Fail(trace, ref index, ref lap, laps, ok, ref first, stopAt);
        }
        double elapsed = Stopwatch.GetElapsedTime(started).TotalSeconds;
        string detail = first is { } mismatch ? $"tour {mismatch.Lap}, pas {mismatch.ServerStep} du serveur ({mismatch.ReplayStep} du replay)" : "";
        return new LapVerificationResult(participant, generation, -1, mode, ok, compared, steps, elapsed, first, detail);
    }

    private static void Fail(VerifiedTrace trace, ref int index, ref int lap, int laps, bool[] ok, ref VerificationMismatch? first, long step)
    {
        while (lap < laps && index > trace.LapEnd(lap + 1)) lap++;
        if (lap < laps) ok[lap] = false;
        first ??= new VerificationMismatch(trace.At(index).Step, step, lap + 1, trace.At(index).State, default);
        index++;
    }

    private static int LastEntryOfLaps(VerifiedTrace trace, int laps) => laps == 0 ? -1 : trace.LapEnd(laps);

    /// <summary>Les états concordent : mêmes bits en mode exact ; en mode tolérant, position à <see cref="ToleranceMeters"/> près et passage de ligne à <see cref="ToleranceSeconds"/> près.</summary>
    public static bool Matches(VerificationMode mode, VehicleState received, VehicleState resimulated)
    {
        if (mode == VerificationMode.Exact) return SameBits(received, resimulated);
        Vector3 delta = resimulated.PositionMeters - received.PositionMeters;
        if (!(delta.Length() <= ToleranceMeters)) return false;
        float speed = received.LinearVelocityMps.Length();
        // Time shift of the crossing: the offset along the direction of travel, over the speed.
        return speed < 1f || Math.Abs(Vector3.Dot(delta, received.LinearVelocityMps / speed)) / speed <= ToleranceSeconds;
    }

    private static bool SameBits(VehicleState a, VehicleState b) =>
        Same(a.PositionMeters, b.PositionMeters) && Same(a.Orientation, b.Orientation) && Same(a.LinearVelocityMps, b.LinearVelocityMps);

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);
    private static bool Same(Vector3 a, Vector3 b) => Bits(a.X) == Bits(b.X) && Bits(a.Y) == Bits(b.Y) && Bits(a.Z) == Bits(b.Z);
    private static bool Same(Quaternion a, Quaternion b) => Bits(a.X) == Bits(b.X) && Bits(a.Y) == Bits(b.Y) && Bits(a.Z) == Bits(b.Z) && Bits(a.W) == Bits(b.W);

    // The vehicle of the replay, from the content of the server: the identifier is a folder name, never a path.
    private static bool TryLoadVehicle(LapVerificationContent content, string id, out VehicleConfiguration? configuration, out string sha256)
    {
        configuration = null;
        sha256 = "";
        if (id.Length == 0 || id.AsSpan().IndexOfAny(['/', '\\', ':']) >= 0 || id is "." or "..") return false;
        string file = Path.Combine(content.VehiclesDirectory, id, "vehicle.json");
        if (!File.Exists(file)) return false;
        configuration = VehicleConfigLoader.LoadPackage(file).Physics;
        sha256 = ReplayHash.OfFile(file);
        return true;
    }
}
