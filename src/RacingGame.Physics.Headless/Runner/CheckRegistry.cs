using System.Runtime.CompilerServices;

namespace RacingGame.Physics.Headless;

/// <summary>Bloquant : verdict de la suite. Banc : mesure du temps réel ou du coût, verdict propre à la machine (--bench).</summary>
internal enum CheckKind { Blocking, Bench }

/// <summary>Contrôle du banc hors seuil : verdict AVERT, sans échec de la passe (il dépend de la charge de la machine). Toute autre exception reste un FAIL.</summary>
internal sealed class BenchThresholdException(string message) : Exception(message);

/// <param name="Stage">Circuit dont le contrôle relève (--stage), null pour la suite principale.</param>
internal sealed record Check(string Name, CheckKind Kind, Action Body, string? Stage);

/// <summary>
/// Registre déclaratif des contrôles : l'enregistrement ne calcule rien (circuits et véhicules se chargent dans le corps du
/// contrôle), si bien que chaque processus de la suite reconstruit le même registre à coût nul et n'exécute que son contrôle.
/// </summary>
internal sealed class CheckRegistry
{
    /// <summary>Libellés figés (gel.txt), lus une fois par processus ; null si le fichier est absent (aucune vérification).</summary>
    internal static readonly HashSet<string>? GelLabels = LoadGel();

    private readonly List<Check> _checks = [];
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);

    /// <summary>Circuit attribué aux contrôles enregistrés ensuite (null : suite principale).</summary>
    public string? Stage { get; set; }

    public IReadOnlyList<Check> Checks => _checks;

    public void Run(string name, Action body) => Add(name, CheckKind.Blocking, body);

    public void Bench(string name, Action body) => Add(name, CheckKind.Bench, body);

    private void Add(string name, CheckKind kind, Action body)
    {
        if (!_names.Add(name)) throw new InvalidOperationException($"libellé de contrôle en double : {name}");
        if (GelLabels is not null && !GelLabels.Contains(name))
            throw new InvalidOperationException($"contrôle hors gel (gel.txt) : {name}");
        _checks.Add(new Check(name, kind, body, Stage));
    }

    /// <summary>gel.txt à côté de ce fichier source (Runner/ → racine du projet), sinon à côté du binaire.</summary>
    private static HashSet<string>? LoadGel([CallerFilePath] string source = "")
    {
        string[] candidates =
        [
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source) ?? "", "..", "gel.txt")),
            Path.Combine(AppContext.BaseDirectory, "gel.txt"),
        ];
        string? path = candidates.FirstOrDefault(File.Exists);
        if (path is null) return null;
        return File.ReadAllLines(path)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0 && !line.StartsWith('#'))
            .ToHashSet(StringComparer.Ordinal);
    }
}
