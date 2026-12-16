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

    /// <summary>Message d'échec si le filtre n'a retenu aucun contrôle ; null sinon.</summary>
    public static string? NoMatchMessage(string[] fragments, int executed) =>
        fragments.Length > 0 && executed == 0
            ? $"RG_ONLY=\"{string.Join('|', fragments)}\" : aucun contrôle ne correspond (fragment mal orthographié ou contrôle renommé)"
            : null;
}
