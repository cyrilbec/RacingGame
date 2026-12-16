using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RacingGame.AI;
using RacingGame.Physics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Headless;
using RacingGame.Physics.Track;
using RacingGame.Controls.DirectInput;
using RacingGame.Session;
using RacingGame.Audio;

namespace RacingGame.Physics.Headless.Registres;

/// <summary>Contrôles d'options, de pause, de lien et de frontière des commandes.</summary>
internal static class OptionsAndLinkChecks
{
    public static void Register(SuiteContext c)
    {
        c.Run("gel : gel.txt égal au registre", () => VerifierGel(c.Registered()));
    }

    /// <summary>Lignes de gel.txt sans contrôle enregistré : un contrôle retiré sort aussi du gel.</summary>
    private static void VerifierGel(IReadOnlyList<Check> enregistres)
    {
        if (CheckRegistry.GelLabels is null) throw new InvalidOperationException("gel.txt introuvable : rien à comparer au registre");
        HashSet<string> noms = enregistres.Select(check => check.Name).ToHashSet(StringComparer.Ordinal);
        string[] absents = CheckRegistry.GelLabels.Where(label => !noms.Contains(label)).Order(StringComparer.Ordinal).ToArray();
        if (absents.Length > 0) throw new InvalidOperationException($"gel.txt : {absents.Length} ligne(s) non enregistrée(s) : " + string.Join(" | ", absents));
    }
}
