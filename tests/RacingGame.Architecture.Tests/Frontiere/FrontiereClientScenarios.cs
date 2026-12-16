using RacingGame.Harness;
using RacingGame.Host;

namespace RacingGame.Architecture.Tests;

/// <summary>Champs consommés : chaque champ feuille de <see cref="FrameView"/> est lu par chaque client du registre (plan 84).</summary>
internal static class FrontiereClientScenarios
{
    /// <summary>Champs consommés : chaque champ feuille de FrameView est lu par le client, hors table <see cref="ClientRegistry.NotRead"/>.</summary>
    public static void VerifyFields(ClientSource client)
    {
        IClientReader reader = ClientReader.For(client);
        IReadOnlyDictionary<string, string> notRead = ClientRegistry.NotRead[client.Name];
        // Les lectures hors client ne valent que pour un client .NET (propriétés et publieurs de l'hôte).
        IReadOnlyDictionary<string, string> elsewhere = client.Language == "cs" ? FrameViewLeaves.ReadElsewhere : new Dictionary<string, string>();
        List<string> unread = [], stale = [];
        HashSet<string> seen = [];
        foreach (FrameViewLeaves.Leaf leaf in FrameViewLeaves.Leaves(typeof(FrameView)))
        {
            if (!seen.Add(leaf.Path)) continue;
            bool read = reader.ReadsViewField(leaf.Path);
            if (!read && !notRead.ContainsKey(leaf.Path) && !elsewhere.ContainsKey(leaf.Path)) unread.Add(leaf.Path);
            if (read && notRead.TryGetValue(leaf.Path, out _)) stale.Add(leaf.Path);
        }
        foreach (string key in notRead.Keys)
            if (!seen.Contains(key)) stale.Add(key + " (champ inconnu)");
        Require(unread.Count == 0, $"{unread.Count} champ(s) de FrameView non lu(s) par {client.Name} : {string.Join(", ", unread)}");
        Require(stale.Count == 0, $"entrées périmées de NotRead[{client.Name}] : {string.Join(", ", stale)}");
        Console.WriteLine($"    champs consommés ({client.Name}) : {seen.Count - notRead.Count - elsewhere.Count} champs feuilles lus, {notRead.Count + elsewhere.Count} exceptions");
    }

    /// <summary>Tables d'exceptions, lues par « contrat d'hôte : aucune exception sans plan » (plan 77).</summary>
    internal static IEnumerable<(string Table, IReadOnlyDictionary<string, string> Entries)> ExceptionTables() =>
        [(nameof(FrameViewLeaves.ReadElsewhere), FrameViewLeaves.ReadElsewhere), .. ClientRegistry.NotRead.Select(t => ($"NotRead[{t.Key}]", (IReadOnlyDictionary<string, string>)t.Value)), .. FrontiereCouvertureScenarios.ExceptionTables(), ("UnrealConstantes", FrontiereConstantesScenarios.UnrealDerogation)];

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
