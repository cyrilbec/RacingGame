namespace RacingGame.Physics.Headless;

/// <summary>Bloquant : verdict de la suite. Réglage : ECART en mode chantier. Banc : mesure du temps réel ou du coût, verdict propre à la machine (--bench).</summary>
internal enum CheckKind { Blocking, Tuned, Bench }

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
    private readonly List<Check> _checks = [];
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);

    /// <summary>Circuit attribué aux contrôles enregistrés ensuite (null : suite principale).</summary>
    public string? Stage { get; set; }

    public IReadOnlyList<Check> Checks => _checks;

    public void Run(string name, Action body) => Add(name, CheckKind.Blocking, body);

    public void RunTuned(string name, Action body) => Add(name, CheckKind.Tuned, body);

    public void Bench(string name, Action body) => Add(name, CheckKind.Bench, body);

    private void Add(string name, CheckKind kind, Action body)
    {
        if (!_names.Add(name)) throw new InvalidOperationException($"libellé de contrôle en double : {name}");
        _checks.Add(new Check(name, kind, body, Stage));
    }
}
