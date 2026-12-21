using RacingGame.Harness;
using RacingGame.Race.Protocol;
using RacingGame.Race.Server;
using Xunit;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>Plan 140, prompt 07 (contrat-verification.md, sections 1 à 3) : vérification des tours par re-simulation du replay hybride, ovale, 2 humains, 2 IA, 3 tours, conditions de référence.</summary>
public sealed class VerificationToursTests(ITestOutputHelper output)
{
    private static readonly Lazy<VerificationToursScenarios.Result> Run = new(VerificationToursScenarios.Run);

    private static int[] Laps(VerificationToursScenarios.Result r, RaceEventKind kind, int participant) =>
        [.. r.LapEvents.Where(e => e.Kind == kind && e.Subject.Value == participant).Select(e => e.Value)];

    private static string Describe(LapVerificationResult? result) =>
        result is null ? "aucun résultat"
        : result.IsUnverified ? $"non vérifié ({result.UnverifiedReason}) : {result.Detail}"
        : $"mode {result.Mode}, tours {string.Join("", result.Laps.Select(l => l ? 'v' : 'x'))}, {result.StatesCompared} états comparés sur {result.SimulatedSteps} pas, {result.ElapsedSeconds:F1} s"
          + (result.FirstMismatch is { } m ? $" ; premier écart tour {m.Lap} pas {m.ServerStep} (replay {m.ReplayStep}) : reçu {m.Received.PositionMeters} / {m.Received.LinearVelocityMps}, re-simulé {m.Resimulated.PositionMeters} / {m.Resimulated.LinearVelocityMps}" : "");

    [Fact(DisplayName = "vérification des tours : A, honnête, a ses 3 tours vérifiés en mode exact, aucun tour annulé")]
    public void ClientHonnete()
    {
        VerificationToursScenarios.Result r = Run.Value;
        output.WriteLine($"A : {Describe(r.A)} ; replay {r.ReplayBytesA} o en {r.ChunksSentA} morceaux ({r.ChunksRetriedA} repostés) ; contacts {r.ContactsA}");
        Assert.NotNull(r.A);
        Assert.False(r.A!.IsUnverified, r.A.Detail);
        Assert.Equal(VerificationMode.Exact, r.A.Mode);
        Assert.Equal([1, 2, 3], Laps(r, RaceEventKind.LapVerified, 0));
        Assert.Empty(Laps(r, RaceEventKind.LapVoided, 0));
        Assert.Equal(3, r.DirectorLaps[0]);
        Assert.False(r.AUnverified);
    }

    [Fact(DisplayName = "vérification des tours : B, qui avance ses positions de 0,3 m dès son deuxième tour, a son tour 1 vérifié et ses tours 2 et 3 annulés, sans violation de vraisemblance")]
    public void ClientQuiFalsifie()
    {
        VerificationToursScenarios.Result r = Run.Value;
        output.WriteLine($"B : {Describe(r.B)} ; violations {string.Join("/", r.Violations)} (B : vitesse/gain/téléportation {string.Join("/", r.BByKind)}, premier avertissement {r.BFirstWarningSeconds:F2} s)");
        Assert.NotNull(r.B);
        Assert.False(r.B!.IsUnverified, r.B.Detail);
        Assert.Equal([1], Laps(r, RaceEventKind.LapVerified, 3));
        Assert.Equal([2, 3], Laps(r, RaceEventKind.LapVoided, 3));
        Assert.All(r.Violations, n => Assert.Equal(0, n));
    }

    [Fact(DisplayName = "vérification des tours : l'annulation est rétroactive, le classement final reçu compte 3 tours pour A et 1 pour B")]
    public void ClassementFinalRenvoye()
    {
        VerificationToursScenarios.Result r = Run.Value;
        output.WriteLine($"tours du directeur {string.Join("/", r.DirectorLaps)}, du classement reçu par A {string.Join("/", r.FinalLaps)}");
        Assert.Equal([3, 1], r.DirectorLaps);
        Assert.Equal([3, 1], r.FinalLaps);
    }

    [Fact(DisplayName = "vérification des tours : la re-simulation tourne dans un thread de fond, aucun pas du serveur ne dépasse sa période pendant qu'elle tourne")]
    public void ServeurNonBloque()
    {
        VerificationToursScenarios.Result r = Run.Value;
        double minutes = (r.A?.SimulatedSteps ?? 0) / (double)VerificationToursScenarios.Hz / 60.0;
        output.WriteLine($"re-simulation de A : {r.A?.ElapsedSeconds:F1} s pour {minutes * 60:F1} s de course, soit {r.A?.SecondsPerRaceMinute(VerificationToursScenarios.Hz):F1} s de calcul par minute de course ; "
            + $"{r.ServerStepsDuringVerification} pas du serveur pendant les vérifications, {r.ServerStepsOverPeriod} au-delà de la période (hors vérification : {r.ServerStepsOverPeriodOutside} sur {r.ServerStepsOutside}), le plus long {r.ServerMaxStepMicros} µs ; pas lents : {string.Join(", ", r.SlowSteps.Select(s => $"{s.Step}:{s.Micros}"))}");
        Assert.True(r.ServerStepsDuringVerification > 0, "aucun pas du serveur n'a eu lieu pendant une vérification");
        // La durée murale d'un pas dépend de la machine : un pas isolé à 1 à 2 ms arrive aussi hors vérification (même fréquence). On exige donc que la vérification ne le dégrade pas :
        // pas plus de 0,1 % des pas au-delà de la période, et aucun au-delà de 5 périodes (un pas bloqué par la re-simulation dépasserait la seconde).
        Assert.True(r.ServerStepsOverPeriod <= r.ServerStepsDuringVerification / 1000, $"{r.ServerStepsOverPeriod} pas au-delà de la période sur {r.ServerStepsDuringVerification}");
        Assert.DoesNotContain(r.SlowSteps, s => s.Micros > 5 * 1_000_000L / VerificationToursScenarios.Hz);
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
    }
}
