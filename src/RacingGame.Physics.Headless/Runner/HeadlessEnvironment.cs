using System.Globalization;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Environnement fixé au démarrage de chaque processus du banc, pour qu'un verdict ne dépende pas de la machine : culture
/// invariante (nombres affichés et relus avec un point, quelle que soit la culture de Windows). RG_CULTURE=&lt;nom&gt; impose une
/// autre culture, pour prouver qu'aucun verdict ni aucune valeur n'en dépend (tools/compare-headless.ps1).
/// </summary>
internal static class HeadlessEnvironment
{
    /// <summary>Délai de garde commun des attentes de fil d'exécution : large, il n'arrête qu'un blocage et ne décide d'aucun verdict.</summary>
    public static readonly TimeSpan Guard = TimeSpan.FromSeconds(60);

    /// <summary>Attend qu'une condition devienne vraie, au plus le délai de garde ; au-delà, l'échec nomme la condition.</summary>
    public static void Until(Func<bool> condition, string message)
    {
        if (!Wait(condition))
            throw new TimeoutException($"{message} (délai de garde de {Guard.TotalSeconds:F0} s)");
    }

    /// <summary>Comme <see cref="Until"/>, sans lever : faux au délai de garde, l'appelant rédige alors son échec après l'attente.</summary>
    public static bool Wait(Func<bool> condition) => SpinWait.SpinUntil(condition, Guard);

    /// <summary>
    /// Nom unique d'un fichier ou d'un dossier temporaire : seul aléa non semé permis aux contrôles (garde « architecture :
    /// déterminisme »). Jamais affiché ni comparé.
    /// </summary>
    public static string UniqueName(string prefix = "") => prefix + Guid.NewGuid().ToString("N");

    public static void Apply()
    {
        RacingGame.Host.Native.NativeHostFactory.Install(new RacingGame.Host.HostFactory());
        string? name = Environment.GetEnvironmentVariable("RG_CULTURE");
        CultureInfo culture = string.IsNullOrWhiteSpace(name) ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(name);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
