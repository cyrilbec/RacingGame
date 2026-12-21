using RacingGame.Race.Protocol;

namespace RacingGame.Harness;

/// <summary>
/// Deux humains et des IA contre un serveur autonome, réseau quasi parfait (contrat-transport.md, section 4) : ovale, 4 IA, 2 humains
/// pilotés par l'IA, 1 ms de latence, dérives nulles, 30 s vraies.
/// </summary>
public static class DeuxClientsScenarios
{
    public const int AiCount = 4, HumanCount = 2, Hz = 1000;
    public const double Seconds = 30;

    /// <param name="RemoteCars">Voitures distantes de chaque client au dernier pas.</param>
    /// <param name="Compared">États d'un humain reçus par l'autre et comparés à ceux publiés à la source (par client récepteur).</param>
    /// <param name="Mismatches">Parmi eux, ceux qui diffèrent d'un bit (par client récepteur).</param>
    /// <param name="Unmatched">États reçus dont la source n'est plus en mémoire (par client récepteur).</param>
    /// <param name="Dropped">Messages ignorés faute de place : serveur, puis chaque client.</param>
    /// <param name="AllocatedBytes">Octets alloués par les pas après 5 s : serveur, puis chaque client.</param>
    public sealed record Result(int[] RemoteCars, long[] Compared, long[] Mismatches, long[] Unmatched, long[] Dropped, long[] AllocatedBytes,
        long[] Steps, long ServerSteps);

    public static Result SansDefaut()
    {
        NetworkRigSetup setup = new("oval", HarnessLoader.ReferenceVehicle, Hz, AiCount, HumanCount, new NetworkConditions(1, 0, 0, 0, 1), new double[HumanCount]);
        using NetworkRig rig = new(setup);
        rig.RunFor(Seconds);
        return new Result(
            [.. rig.Clients.Select(c => c.RemoteCars)],
            [.. rig.Clients.Select(c => c.Link.Compared)],
            [.. rig.Clients.Select(c => c.Link.Mismatches)],
            [.. rig.Clients.Select(c => c.Link.Unmatched)],
            [rig.Server.Dropped, .. rig.Clients.Select(c => c.Dropped)],
            [rig.Server.AllocatedBytes, .. rig.Clients.Select(c => c.AllocatedBytes)],
            [.. rig.Clients.Select(c => c.Steps)], rig.Server.Steps);
    }
}
