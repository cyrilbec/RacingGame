using System.Numerics;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;

namespace RacingGame.Harness;

/// <summary>
/// Vérification des tours par re-simulation (plan 140, prompt 07, contrat-verification.md, section 3) : ovale, 2 humains pilotés par l'<c>AiDriver</c>, 2 IA, 3 tours, conditions de référence,
/// réseau simulé en mémoire. A est honnête ; B envoie, à partir de son deuxième tour, ses positions avancées de 0,3 m le long de sa vitesse (sous le seuil de téléportation). Chacun envoie son replay
/// après son arrivée ; le serveur le re-simule dans un thread de fond et diffuse un verdict par tour.
/// </summary>
public static class VerificationToursScenarios
{
    public const int AiCount = 2, Hz = 1000, RaceLaps = 3;
    public const float CheatMeters = 0.3f;
    /// <summary>Allure des deux humains (part de la vitesse limite) : A au plus vite, B un peu moins, pour qu'ils se rencontrent.</summary>
    public const float PaceA = 1f, PaceB = .95f;
    /// <summary>Temps simulé au plus avant d'abandonner (la course dure moins de 3 minutes).</summary>
    public const double MaxSeconds = 600;

    /// <param name="LapEvents">Verdicts reçus par A, dans l'ordre : genre, participant, valeur.</param>
    /// <param name="Violations">Violations de vraisemblance comptées par le serveur pour A, puis pour B, à l'arrivée des deux humains.</param>
    /// <param name="BByKind">Pour B : vitesse, gain de vitesse, téléportation ; <paramref name="BFirstWarningSeconds"/> : temps de course du premier avertissement, -1 sans.</param>
    /// <param name="FinalLaps">Tours de A et de B dans le dernier classement reçu par A (voiture, tours) ; -1 si absente.</param>
    public sealed record Result(LapVerificationResult? A, LapVerificationResult? B, (RaceEventKind Kind, ParticipantId Subject, int Value)[] LapEvents, int[] Violations, int[] BByKind, double BFirstWarningSeconds,
        int[] DirectorLaps, int[] FinalLaps, bool AUnverified, bool BUnverified, long ContactsA, int ReplayBytesA, long ChunksSentA, long ChunksRetriedA, long ServerSteps,
        long ServerStepsDuringVerification, long ServerStepsOverPeriod, long ServerMaxStepMicros, long[] Dropped, double RaceSeconds, (long Step, long Micros)[] SlowSteps, long ServerStepsOutside, long ServerStepsOverPeriodOutside);

    public static Result Run() => Run(NetworkConditions.Reference);

    public static Result Run(NetworkConditions conditions)
    {
        NetworkRigSetup setup = new("oval", HarnessLoader.ReferenceVehicle, Hz, AiCount, 2, conditions, [0, 0], RaceLaps: RaceLaps, ComposeNetwork: true,
            HumanPace: h => h == 0 ? PaceA : PaceB, VerifyLaps: true);
        using NetworkRig rig = new(setup);
        RigClient a = rig.Clients[0], b = rig.Clients[1];
        RaceDirector director = rig.RaceServer.Director;
        // B falsifie ses états dès que le serveur lui a compté un tour.
        b.Tamper = message =>
        {
            Vector3 velocity = message.State.LinearVelocityMps;
            float speed = velocity.Length();
            if (director.LapsOf(b.Id.Value) < 1 || speed < 1f) return message;
            return message with { State = message.State with { PositionMeters = message.State.PositionMeters + CheatMeters * velocity / speed } };
        };
        // Les violations se comptent jusqu'à l'arrivée des deux humains : la falsification n'agit que pendant la course, et la voiture arrêtée après l'arrivée peut encore être heurtée par une IA.
        RacingGame.Race.Server.Plausibility p = rig.RaceServer.Plausibility!;
        int[] violations = [-1, -1], byKind = [-1, -1, -1];
        double firstWarning = -1;
        while (rig.TrueSeconds < MaxSeconds && (rig.RaceServer.LapVerification(a.Id) is null || rig.RaceServer.LapVerification(b.Id) is null))
        {
            rig.RunFor(.25);
            if (violations[0] < 0 && director.IsFinished(a.Id.Value) && director.IsFinished(b.Id.Value))
            {
                violations = [p.Violations(a.Id.Value), p.Violations(b.Id.Value)];
                byKind = [p.Violations(b.Id.Value, PlausibilityViolation.Speed), p.Violations(b.Id.Value, PlausibilityViolation.Gain), p.Violations(b.Id.Value, PlausibilityViolation.Teleport)];
                firstWarning = p.FirstWarningStep(b.Id.Value) < 0 ? -1 : (double)p.FirstWarningStep(b.Id.Value) / Hz;
            }
        }
        // Le classement final repart après la vérification : quelques pas pour le recevoir.
        rig.RunFor(.5);

        int[] finalLaps = [-1, -1];
        RacingGame.Session.Race.RaceStatus status = a.Race;
        System.ReadOnlySpan<StandingsEntry> entries = status.Entries;
        for (int i = 0; i < status.Count && i < entries.Length; i++)
        {
            if (entries[i].Participant == a.Id.Value) finalLaps[0] = entries[i].LapsCompleted;
            if (entries[i].Participant == b.Id.Value) finalLaps[1] = entries[i].LapsCompleted;
        }
        return new Result(rig.RaceServer.LapVerification(a.Id), rig.RaceServer.LapVerification(b.Id), [.. a.Link.LapEvents], violations, byKind, firstWarning,
            [director.LapsOf(a.Id.Value), director.LapsOf(b.Id.Value)], finalLaps, director.Unverified(a.Id.Value), director.Unverified(b.Id.Value), a.Session.CarContactCount,
            a.Session.ReplayUpload?.Bytes ?? 0, a.Session.ReplayUpload?.ChunksSent ?? 0, a.Session.ReplayUpload?.ChunksRetried ?? 0, rig.Server.Steps,
            rig.Server.StepsDuringVerification, rig.Server.StepsOverPeriodDuringVerification, rig.Server.MaxStepMicros, [rig.Server.Dropped, a.Dropped, b.Dropped], rig.TrueSeconds, [.. rig.Server.SlowSteps], rig.Server.StepsOutsideVerification, rig.Server.StepsOverPeriodOutsideVerification);
    }
}
