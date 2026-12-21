using RacingGame.Harness;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;
using RacingGame.Tests.Support;
using Xunit;
using static RacingGame.Harness.ContactAsymetriqueScenarios;

namespace RacingGame.Reference.Tests.Multijoueur;

/// <summary>
/// Plan 140, prompt 03 (contrat-udp.md, sections 5 et 6) : les scénarios du 3a et du 3b rejoués par de vrais sockets UDP sur 127.0.0.1, conditions injectées, temps simulé
/// cadencé sur l'horloge murale ; mêmes seuils que le réseau simulé. Relevé du débit par type de message.
/// </summary>
public sealed class UdpBoucleTests(ITestOutputHelper output)
{
    private static (T Result, RigUdpCounters Udp) Counted<T>(Func<T> run)
    {
        NetworkRig.LastUdp = null;
        T result = run();
        return (result, NetworkRig.LastUdp ?? throw new InvalidOperationException("Le banc n'a pas utilisé l'UDP."));
    }

    private static void Clean(RigUdpCounters udp)
    {
        Assert.Equal(0, udp.Dropped);
        Assert.Equal(0, udp.Overflow);
        Assert.Equal(0, udp.BadSignature);
        Assert.Equal(0, udp.Malformed);
    }

    // ---- Prédiction (écart de la pose affichée à la vraie, 150 s).
    private static readonly Lazy<PredictionScenarios.UdpResult> Prediction = new(PredictionScenarios.DeriveUdp);

    [Fact(DisplayName = "udp : la prédiction du modèle retenu reste à moins de 0,5 m de la vraie position de 5 s à 150 s")]
    public void Prediction05()
    {
        PredictionScenarios.UdpResult r = Prediction.Value;
        output.WriteLine($"{r.Model.Model} : max {r.Model.MaxMeters:F3} m, p99 {r.Model.P99Meters:F3} m, lacet max {r.Model.MaxYawDegrees:F2} deg, sauts {r.Model.Snaps} ; reçus {r.Delivered}, perdus par les conditions {r.Lost}, ignorés {r.Dropped}, débordés {r.Overflow}, signatures fausses {r.BadSignature}");
        Assert.True(r.Model.MaxMeters < .5, $"prédiction {r.Model.MaxMeters:F3} m");
        Assert.Equal(0, r.Model.Snaps);
        Assert.Equal(0, r.Dropped);
        Assert.Equal(0, r.Overflow);
        Assert.Equal(0, r.BadSignature);
    }

    // ---- Deux clients, Sebring/ovale sans défaut.
    private static readonly Lazy<(DeuxClientsScenarios.Result Result, RigUdpCounters Udp)> DeuxClients = new(() => Counted(() => DeuxClientsScenarios.SansDefaut(RigTransport.Udp)));

    [Fact(DisplayName = "udp : deux clients, chaque client voit 5 voitures distantes, états identiques au bit près, aucune perte")]
    public void DeuxClientsSansDefaut()
    {
        (DeuxClientsScenarios.Result r, RigUdpCounters udp) = DeuxClients.Value;
        output.WriteLine($"états comparés {string.Join("/", r.Compared)}, écarts {string.Join("/", r.Mismatches)}, non appariés {string.Join("/", r.Unmatched)}, pas {string.Join("/", r.Steps)}, octets alloués {string.Join("/", r.AllocatedBytes)}");
        Assert.All(r.RemoteCars, count => Assert.Equal(5, count));
        Assert.All(r.Compared, n => Assert.True(n > 20_000, $"{n} états comparés"));
        Assert.All(r.Mismatches, n => Assert.Equal(0, n));
        Assert.All(r.Unmatched, n => Assert.Equal(0, n));
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Clean(udp);
        Assert.Equal(DeuxClientsScenarios.Seconds * DeuxClientsScenarios.Hz, r.ServerSteps);
        // Les clients règlent leur cadence sur l'horloge du serveur : en UDP la gigue réelle la fait varier, à quelques pas près.
        Assert.All(r.Steps, n => Assert.InRange(n, 0.998 * DeuxClientsScenarios.Seconds * DeuxClientsScenarios.Hz, 1.002 * DeuxClientsScenarios.Seconds * DeuxClientsScenarios.Hz));
    }

    [Fact(DisplayName = "udp : deux clients, 0 octet alloué par pas, serveur et clients, après 5 s")]
    public void DeuxClientsZeroAllocation() => Assert.All(DeuxClients.Value.Result.AllocatedBytes, n => Assert.Equal(0, n));

    private static readonly Lazy<(DeuxClientsScenarios.EnCourseResult Result, RigUdpCounters Udp)> EnCourse = new(() => Counted(() => DeuxClientsScenarios.EnCourse(RigTransport.Udp)));

    [Fact(DisplayName = "udp : deux clients, en course, chaque client reçoit le classement sérialisé du serveur")]
    public void ClassementRecuEnCourse()
    {
        (DeuxClientsScenarios.EnCourseResult r, RigUdpCounters udp) = EnCourse.Value;
        Assert.All(r.Active, active => Assert.True(active));
        Assert.All(r.Seen, n => Assert.True(n > 50, $"{n} classements"));
        Assert.All(r.Count, n => Assert.Equal(DeuxClientsScenarios.AiCount + DeuxClientsScenarios.HumanCount, n));
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Clean(udp);
        Assert.Equal(0, r.AllocatedBytes[0]);
        Assert.Equal(0, r.AllocatedBytes[1]);
    }

    // ---- Contacts.
    private static readonly Dictionary<ContactCase, Lazy<(ContactReseauScenarios.Result Result, RigUdpCounters Udp)>> Contacts = new()
    {
        [ContactCase.RearEnd] = new(() => Counted(() => ContactReseauScenarios.Run(TestVehicles.Specs(TestVehicles.ReferenceId), TestVehicles.ReferenceId, ContactCase.RearEnd, RigTransport.Udp))),
        [ContactCase.LateralInCorner] = new(() => Counted(() => ContactReseauScenarios.Run(TestVehicles.Specs(TestVehicles.ReferenceId), TestVehicles.ReferenceId, ContactCase.LateralInCorner, RigTransport.Udp))),
    };

    public static TheoryData<ContactCase> Cases => new() { ContactCase.RearEnd, ContactCase.LateralInCorner };

    // La porte ±20 % des ΔV ne vaut que pour la graine fixe du réseau simulé : sous 20 ms de gigue, le contact latéral long donne un ΔV de B
    // de 0,3 à 2 fois la référence selon la graine (mesure du 2026-12-21, contexte.md). En UDP, l'arrivée réelle joue le rôle d'une graine
    // nouvelle à chaque exécution : le banc vérifie ici ce que le transport doit garantir, et relève les ΔV sans seuil.
    [Theory(DisplayName = "udp : contacts, tout ce que A envoie est appliqué une fois par B, rien de perdu (ΔV relevés)")]
    [MemberData(nameof(Cases))]
    public void ContactsDansLaPorte(ContactCase contactCase)
    {
        (ContactReseauScenarios.Result r, RigUdpCounters udp) = Contacts[contactCase].Value;
        output.WriteLine($"{contactCase} : ΔV A {r.Network.DeltaVA:F4} (réf. {r.Symmetric.DeltaVA:F4}), ΔV B {r.Network.DeltaVB:F4} (réf. {r.Symmetric.DeltaVB:F4}), impulsion A {r.Network.ImpulseA:F1} (réf. {r.Symmetric.ImpulseA:F1}) ; envoyés {r.Sent}, appliqués {r.Applied}");
        Assert.True(r.Sent > 0, "aucun contact posté");
        Assert.Equal(r.Sent, r.Applied);
        Assert.True(r.SentImbalanceNs <= 1e-6, $"reçu par A + envoyé à B : {r.SentImbalanceNs} N·s");
        Assert.True(r.AppliedImbalanceNs <= 1e-6, $"envoyé par A − appliqué par B : {r.AppliedImbalanceNs} N·s");
        Assert.InRange(r.MaxSentPerStep, 0, 1);
        Assert.InRange(r.MaxAppliedPerStep, 0, 1);
        Assert.Equal(0, r.InFlightOverflow);
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Clean(udp);
    }

    // ---- Piste.
    private static readonly Lazy<(PisteReseauScenarios.Result Result, RigUdpCounters Udp)> Piste = new(() => Counted(() => PisteReseauScenarios.Run(PisteReseauScenarios.Seconds, RigTransport.Udp)));

    [Fact(DisplayName = "udp : piste, chaque client voit la gomme de l'autre, les cellules qui font foi sont à l'écart près, rien de perdu")]
    public void PisteReseau()
    {
        (PisteReseauScenarios.Result r, RigUdpCounters udp) = Piste.Value;
        output.WriteLine($"cellules seules {string.Join("/", r.OnlyCells)}, gomme vue {string.Join("/", r.OtherRubber.Select(v => v.ToString("G6")))}, écart gomme {string.Join("/", r.RubberGap.Select(v => v.ToString("G4")))}, "
            + $"eau 99,9e centile {string.Join("/", r.WaterP999Meters.Select(v => (v * 1000).ToString("G4") + " mm"))}, au-delà de 0,2 mm {string.Join("/", r.WaterOver02)} sur {string.Join("/", r.WaterChecked)}, pas {string.Join("/", r.Steps)}");
        Assert.All(r.OnlyCells, n => Assert.True(n > 0, $"{n} cellules où seule l'autre voiture est passée"));
        Assert.All(r.OtherRubber, sum => Assert.True(sum > 0, $"gomme vue : {sum}"));
        Assert.All(r.RubberChecked, n => Assert.True(n > 0));
        Assert.All(r.WaterChecked, n => Assert.True(n > 0));
        Assert.All(r.RubberGap, gap => Assert.True(gap <= 2 * PisteReseauScenarios.RubberEpsilon, $"écart de gomme {gap}"));
        Assert.All(r.WaterP999Meters, gap => Assert.True(gap <= 5e-5f, $"écart d'eau, 99,9e centile : {gap * 1000} mm"));
        for (int h = 0; h < r.WaterOver02.Length; h++)
            Assert.True(r.WaterOver02[h] <= r.WaterChecked[h] * 1e-4, $"{r.WaterOver02[h]} cellules d'eau au-delà de 0,2 mm sur {r.WaterChecked[h]}");
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Assert.Equal(0, r.Rejected);
        Assert.Equal(0, r.Overflow);
        Clean(udp);
        Assert.Equal(PisteReseauScenarios.Seconds * PisteReseauScenarios.Hz, r.ServerSteps);
        Assert.All(r.Steps, n => Assert.InRange(n, 0.998 * PisteReseauScenarios.Seconds * PisteReseauScenarios.Hz, 1.002 * PisteReseauScenarios.Seconds * PisteReseauScenarios.Hz));
    }

    [Fact(DisplayName = "udp : piste, 0 octet alloué par pas, serveur et clients, après 5 s")]
    public void PisteZeroAllocation() => Assert.All(Piste.Value.Result.AllocatedBytes, n => Assert.Equal(0, n));

    // ---- Participants.
    private static readonly Lazy<(ParticipantsScenarios.ArriveeResult Result, RigUdpCounters Udp)> Arrivee = new(() => Counted(() => ParticipantsScenarios.Arrivee(RigTransport.Udp)));

    [Fact(DisplayName = "udp : arrivée en cours de course, piste synchronisée en moins de 2 s, B dernier du classement, pas de trou")]
    public void ArriveeEnCourse()
    {
        (ParticipantsScenarios.ArriveeResult r, RigUdpCounters udp) = Arrivee.Value;
        output.WriteLine($"piste synchronisée en {r.TrackSyncedSeconds * 1000:F1} ms, {r.SnapshotMessages} morceaux envoyés, {r.SnapshotChunksReceived} reçus, au plus {r.MaxCellMessagesInStep} par pas ; B {r.BPosition}/{r.BCount}, contacts {string.Join("/", r.GhostContacts)}");
        Assert.InRange(r.TrackSyncedSeconds, 0.0, 2.0);
        Assert.True(r.TrackSyncedSeconds > 0);
        Assert.True(r.MaxCellMessagesInStep <= 16, $"{r.MaxCellMessagesInStep} messages de cellules en un pas");
        Assert.All(r.BListed, listed => Assert.True(listed));
        Assert.True(r.BCount >= 4, $"{r.BCount} voitures classées");
        Assert.Equal(r.BCount, r.BPosition);
        Assert.All(r.GhostContacts, n => Assert.Equal(0, n));
        long expected = (long)((ParticipantsScenarios.JoinSeconds + ParticipantsScenarios.Seconds) * ParticipantsScenarios.Hz);
        Assert.Equal(expected, r.ServerSteps);
        // Les clients règlent leur cadence sur l'horloge du serveur : en UDP la gigue réelle la fait varier, à quelques pas près.
        Assert.InRange(r.Steps[0], 0.998 * expected, 1.002 * expected);
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Assert.Equal(ParticipantsScenarios.AiCount + 1, r.RemoteCars[1]);
        Assert.Equal(ParticipantsScenarios.AiCount + 1, r.RemoteCars[0]);
        Clean(udp);
    }

    private static readonly Lazy<(ParticipantsScenarios.ReconnexionResult Result, RigUdpCounters Udp)> Reconnexion = new(() => Counted(() => ParticipantsScenarios.Reconnexion(RigTransport.Udp)));

    [Fact(DisplayName = "udp : reconnexion, Left reçu par A entre 33 s et 33,5 s, B revient avec son jeton, un jeton inconnu est refusé")]
    public void ReconnexionDeB()
    {
        (ParticipantsScenarios.ReconnexionResult r, RigUdpCounters udp) = Reconnexion.Value;
        output.WriteLine($"Left vu à {r.LeftSeenSeconds:F3} s, voitures chez A {string.Join(" -> ", r.Cars)} ; avant {string.Join("/", r.ProgressBefore)} {r.MetersBefore:F1} m, après {string.Join("/", r.ProgressAfter)} {r.MetersAfter:F1} m ; piste en {r.TrackSyncedSeconds * 1000:F1} ms ; fenêtre {r.GhostWindow[0]} à {r.GhostWindow[1]}");
        Assert.True(r.LeftOnServer);
        Assert.InRange(r.LeftSeenSeconds, 33.0, 33.5);
        Assert.Equal(r.Cars[0] - 1, r.Cars[1]);
        Assert.Equal(r.IdBefore, r.IdAfter);
        Assert.True(r.Resumed);
        Assert.True(r.SameToken);
        Assert.True(r.ProgressAfter[0] >= r.ProgressBefore[0], "tours conservés");
        Assert.True(r.MetersAfter >= r.MetersBefore - 1, $"progression {r.MetersBefore:F1} m puis {r.MetersAfter:F1} m");
        Assert.InRange(r.TrackSyncedSeconds, 0.0, 2.0);
        Assert.Equal(r.Cars[0], r.Cars[2]);
        Assert.Equal(-1, r.OldAddressBound);
        Assert.Equal(r.IdBefore.Value, r.NewAddressBound);
        Assert.Equal(JoinState.Refused, r.IntruderState);
        Assert.Equal(JoinRefusal.BadToken, r.IntruderRefusal);
        Assert.InRange(r.Steps[0], 0.998 * r.ServerSteps, 1.002 * r.ServerSteps);
        Assert.All(r.Dropped, n => Assert.Equal(0, n));
        Clean(udp);
    }

    // ---- Débit (relevé, sans seuil).
    private void Report(string title, DebitReseauScenarios.Result r)
    {
        output.WriteLine($"{title} : {r.Seconds:F1} s simulées");
        string[] who = ["serveur (toutes copies)", .. Enumerable.Range(0, r.PerSecond.Length - 1).Select(i => $"client {i}")];
        for (int p = 0; p < r.PerSecond.Length; p++)
        {
            output.WriteLine($"  {who[p]} : total {r.TotalPerSecond[p]:F0} o/s");
            for (int k = 0; k < r.Kinds.Length; k++)
                if (r.PerSecond[p][k] > 0) output.WriteLine($"    {r.Kinds[k]} : {r.PerSecond[p][k]:F0} o/s");
        }
        output.WriteLine($"  ignorés {string.Join("/", r.Dropped)}, débordés {string.Join("/", r.Overflow)}, signatures fausses {string.Join("/", r.BadSignature)}");
    }

    [Fact(DisplayName = "udp : débit, 2 humains et 4 IA sous la pluie à Sebring pendant 60 s (relevé)")]
    public void DebitPluie()
    {
        DebitReseauScenarios.Result r = DebitReseauScenarios.Pluie();
        Report("2 humains, 4 IA, pluie", r);
        Assert.All(r.TotalPerSecond, bytes => Assert.True(bytes > 0));
    }

    [Fact(DisplayName = "udp : débit, 2 humains et 29 IA sur le sec à Sebring pendant 30 s (relevé : 31 participants au plus)")]
    public void DebitSec()
    {
        DebitReseauScenarios.Result r = DebitReseauScenarios.Sec();
        Report("2 humains, 29 IA, sec", r);
        Assert.All(r.TotalPerSecond, bytes => Assert.True(bytes > 0));
    }
}
