namespace RacingGame.Physics.Headless;

/// <summary>
/// Filtre d'itération RG_ONLY : fragments de libellé séparés par « | », insensibles à la casse.
/// Un filtre qui ne retient aucun contrôle est un échec, sinon une faute de frappe passe pour une validation réussie.
/// </summary>
internal static class CheckFilter
{
    public static string[] Parse(string? value) =>
        value?.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    public static bool Matches(string name, string[] fragments) =>
        fragments.Length == 0 || fragments.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    /// <summary>Exclusion RG_SKIP (même syntaxe) : vrai si un fragment figure dans le libellé ; sans fragment, rien n'est exclu.</summary>
    public static bool Excluded(string name, string[] fragments) =>
        fragments.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    /// <summary>Message d'échec si le filtre n'a retenu aucun contrôle ; null sinon. Un lot RG_SHARD peut légitimement être vide.</summary>
    public static string? NoMatchMessage(string[] fragments, int executed, int shardCount) =>
        fragments.Length > 0 && executed == 0 && shardCount == 1
            ? $"RG_ONLY=\"{string.Join('|', fragments)}\" : aucun contrôle ne correspond (fragment mal orthographié ou contrôle renommé)"
            : null;
}

internal static class CheckFilterScenarios
{
    public static void Verify()
    {
        string[] fragments = CheckFilter.Parse(" pluie | Architecture |");
        Expect(fragments is ["pluie", "Architecture"], $"découpage attendu [pluie, Architecture], obtenu [{string.Join(", ", fragments)}]");
        Expect(CheckFilter.Parse(null).Length == 0 && CheckFilter.Parse("").Length == 0, "un filtre absent ou vide ne retient aucun fragment");
        Expect(CheckFilter.Matches("architecture : dépendances", fragments), "un fragment doit suffire, sans tenir compte de la casse");
        Expect(!CheckFilter.Matches("gomme : dépôt et rejeu", fragments), "un libellé sans fragment ne doit pas être retenu");
        Expect(CheckFilter.Matches("gomme : dépôt et rejeu", []), "sans filtre, tous les contrôles sont retenus");
        Expect(CheckFilter.NoMatchMessage(fragments, 0, 1) is { } message && message.Contains("pluie|Architecture"),
            "un filtre qui ne retient aucun contrôle doit échouer en nommant ses fragments");
        Expect(CheckFilter.NoMatchMessage(fragments, 1, 1) is null, "un filtre qui retient un contrôle ne doit pas échouer");
        Expect(CheckFilter.NoMatchMessage(fragments, 0, 3) is null, "un lot RG_SHARD vide ne doit pas échouer");
        Expect(CheckFilter.NoMatchMessage([], 0, 1) is null, "sans filtre, aucun échec de correspondance");
        Expect(CheckFilter.Excluded("IA : chrono optimal d’Imola", CheckFilter.Parse("IMOLA|ovale")), "RG_SKIP : un fragment exclut, sans tenir compte de la casse");
        Expect(!CheckFilter.Excluded("gomme : dépôt et rejeu", fragments) && !CheckFilter.Excluded("gomme", []), "RG_SKIP : rien n'est exclu sans fragment correspondant");
    }

    static void Expect(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
