using System.Reflection;
using RacingGame.Host;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 75 : chaque champ du bloc <c>Damage</c> de la vue est lu par tous les clients du registre ou figure dans une liste
/// de décisions utilisateur nommée ; l'absence de dégâts d'adversaires est documentée et gardée.
/// </summary>
internal static class FrontiereDegatsClientsScenarios
{
    /// <summary>Champs <c>Damage.X</c> qu'aucun client ne peut lire sans fonction nouvelle ou changement d'API : décision de l'utilisateur, jamais exécutée par le plan.</summary>
    internal static readonly Dictionary<string, string> DecisionUtilisateur = new();

    private const string Prefix = "décision utilisateur U";

    /// <summary>D : chaque feuille de <c>DamageView</c> est lue par tous les clients du registre, ou en décision ou lecture en attente.</summary>
    public static void VerifyRead()
    {
        (string Name, IClientReader Reader)[] clients = [.. ClientRegistry.All.Select(c => (c.Name, ClientReader.For(c)))];
        List<string> missing = [], stale = [];
        HashSet<string> seen = [];
        foreach (FrontiereClientScenarios.Leaf leaf in FrontiereClientScenarios.Leaves(typeof(FrameView)))
        {
            if (leaf.Segments[0] != nameof(FrameView.Damage) || !seen.Add(leaf.Path)) continue;
            string[] unread = [.. clients.Where(c => !c.Reader.ReadsViewField(leaf.Path)).Select(c => c.Name)];
            if (DecisionUtilisateur.TryGetValue(leaf.Path, out string? decision))
            {
                if (!decision.StartsWith(Prefix, StringComparison.Ordinal)) stale.Add($"{leaf.Path} (sans le préfixe « {Prefix}<n> : »)");
                if (unread.Length == 0) stale.Add($"{leaf.Path} (lu par tous les clients : retirer la décision)");
                continue;
            }
            if (FrontiereClientScenarios.ReadElsewhere.ContainsKey(leaf.Path)) missing.Add($"{leaf.Path} (exception ReadElsewhere à retirer)");
            missing.AddRange(unread.Where(name => !ClientRegistry.NotRead[name].ContainsKey(leaf.Path)).Select(name => $"{leaf.Path} ({name})"));
        }
        if (missing.Count > 0) throw new InvalidOperationException($"{missing.Count} lecture(s) manquante(s) du bloc Damage : {string.Join(", ", missing)}");
        if (stale.Count > 0) throw new InvalidOperationException($"décisions périmées : {string.Join(", ", stale)}");
        Console.WriteLine($"    {seen.Count} champs Damage lus par tous les clients ou décidés ; décisions en attente : {DecisionUtilisateur.Count}");
    }

    /// <summary>E : la session ne calcule aucun dégât d'adversaire (ou la vue le publie) et <c>docs/degats.md</c> le dit.</summary>
    public static void VerifyOpponents()
    {
        List<string> broken = [];
        string[] published = typeof(OpponentExtraView).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name).ToArray();
        foreach (MemberInfo member in typeof(OpponentState).GetMembers(BindingFlags.Public | BindingFlags.Instance)
                     .Where(m => m.MemberType is MemberTypes.Property or MemberTypes.Field))
        {
            Type type = member is PropertyInfo p ? p.PropertyType : ((FieldInfo)member).FieldType;
            if ((type == typeof(DamageState) || member.Name.Contains("Damage", StringComparison.Ordinal)) && !published.Contains(member.Name))
                broken.Add($"OpponentState.{member.Name} calculé mais non publié par OpponentExtraView (src/RacingGame.Session/OpponentState.cs)");
        }
        string path = Path.Combine(Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!, "docs", "degats.md");
        string[] lines = File.Exists(path) ? File.ReadAllLines(path) : [];
        int start = Array.FindIndex(lines, l => l.TrimEnd() == "## Adversaires");
        string section = "";
        if (start >= 0)
        {
            int end = Array.FindIndex(lines, start + 1, l => l.StartsWith("## ", StringComparison.Ordinal));
            section = string.Join('\n', lines[(start + 1)..(end < 0 ? lines.Length : end)]);
        }
        if (start < 0) broken.Add("titre « ## Adversaires » absent (docs/degats.md)");
        else
        {
            if (!section.Contains("dégâts non calculés par la session", StringComparison.Ordinal)) broken.Add("« dégâts non calculés par la session » absent de la section Adversaires (docs/degats.md)");
            if (!section.Contains("décision U2", StringComparison.Ordinal)) broken.Add("« décision U2 » absent de la section Adversaires (docs/degats.md)");
        }
        if (broken.Count > 0) throw new InvalidOperationException(string.Join(" ; ", broken));
    }

}
