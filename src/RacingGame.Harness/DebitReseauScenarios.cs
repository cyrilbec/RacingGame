using RacingGame.Race.Protocol;
using RacingGame.Race.Udp;

namespace RacingGame.Harness;

/// <summary>
/// Débit du fil UDP sur la boucle locale (contrat-udp.md, section 6) : relevé, sans seuil, des octets envoyés par type de trame (<see cref="WireKind"/>, et
/// <see cref="PayloadKind"/> pour les charges utiles), par client et par seconde, et pour le serveur (toutes ses copies, une par client destinataire).
/// Sebring, deux humains pilotés par l'IA, conditions de référence, 1 000 Hz.
/// </summary>
public static class DebitReseauScenarios
{
    public const int Hz = 1000, HumanCount = 2;

    /// <param name="Kinds">Noms des lignes : types de trame, puis charges utiles.</param>
    /// <param name="PerSecond">Octets par seconde simulée : ligne 0 le serveur, puis chaque client ; une colonne par entrée de <paramref name="Kinds"/>.</param>
    /// <param name="TotalPerSecond">Total des types de trame (les charges utiles en font partie) par seconde : le serveur, puis chaque client.</param>
    public sealed record Result(string[] Kinds, double[][] PerSecond, double[] TotalPerSecond, double Seconds, long[] Dropped, long[] Overflow, long[] BadSignature);

    private static readonly WireKind[] Wire = [WireKind.CarDescription, WireKind.CarState, WireKind.Contact, WireKind.RaceEvent, WireKind.Clock, WireKind.Payload];
    private static readonly PayloadKind[] Payloads = [PayloadKind.TrackJournals, PayloadKind.TrackCells, PayloadKind.Standings, PayloadKind.JoinRequest, PayloadKind.JoinAccepted, PayloadKind.JoinRefused];

    /// <summary>2 humains et 4 IA sous la pluie, 60 s.</summary>
    public static Result Pluie() => Run(4, wet: true, 60);

    /// <summary>
    /// 2 humains et 29 IA sur le sec, 30 s : le serveur accepte au plus 31 participants (<c>ParticipantId.MaxParticipants</c> − 1, le joueur local exclu), donc 29 IA
    /// avec 2 humains et non 30.
    /// </summary>
    public static Result Sec() => Run(29, wet: false, 30);

    public static Result Run(int aiCount, bool wet, double seconds)
    {
        NetworkRigSetup setup = new("sebring", HarnessLoader.ReferenceVehicle, Hz, aiCount, HumanCount, NetworkConditions.Reference, new double[HumanCount],
            ComposeNetwork: true, Wet: wet, Rubber: wet, Transport: RigTransport.Udp);
        using NetworkRig rig = new(setup);
        rig.RunFor(seconds);
        double elapsed = rig.TrueSeconds;
        List<UdpRaceEndpoint> ends = [rig.Server.Udp!, .. rig.Clients.Select(c => c.Udp!)];
        double[][] perSecond = [.. ends.Select(e => (double[])[.. Wire.Select(k => e.SentBytes(k) / elapsed), .. Payloads.Select(k => e.SentBytes(k) / elapsed)])];
        double[] total = [.. ends.Select(e => Wire.Sum(k => e.SentBytes(k)) / elapsed)];
        return new Result([.. Wire.Select(k => k.ToString()), .. Payloads.Select(k => "Payload." + k)], perSecond, total, elapsed,
            [rig.Server.Dropped, .. rig.Clients.Select(c => c.Dropped)], [rig.Server.Overflow, .. rig.Clients.Select(c => c.Overflow)],
            [rig.Server.BadSignature, .. rig.Clients.Select(c => c.BadSignature)]);
    }
}
