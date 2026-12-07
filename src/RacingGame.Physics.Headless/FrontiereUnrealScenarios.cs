using System.Text.RegularExpressions;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 72 : ce qui empêche une règle de présentation de revenir dans un client autre que Godot. « client Unreal sans règle » parcourt les sources
/// d'Unreal, les scripts d'import (<c>tools/unreal</c>) et le client de référence (<c>tools/reference_client</c>) à la recherche de noms de symboles
/// supprimés et de fichiers de contenu que seul l'hôte lit ; « champs consommés (Unreal) » exige que chaque champ feuille de <see cref="RacingGame.Host.FrameView"/>
/// soit lu par le code d'Unreal par son chemin, jamais par son seul nom.
/// </summary>
internal static class FrontiereUnrealScenarios
{
    /// <summary>
    /// Noms de symboles supprimés du client (plans 69, 70, 71 et 72), commentaires compris. Les constantes numériques ne figurent pas ici (trop de faux positifs) :
    /// seuls les trois multiplicateurs du hachage de l'herbe et trois libellés du retour de force, que l'hôte publie désormais.
    /// </summary>
    private static readonly string[] ForbiddenTokens =
    [
        "RacingTscn", "RacingWeather::Step", "FormatSplit", "TireTemperatureColor", "StyleOf", "DebrisKgOf", "Budgets[", "StepChase", "ChasePose", "model.tscn",
        "374761393", "668265263", "1274126177",
        "Actionneur FFB indisponible", "Acquisition perdue", "Couple physique indisponible",
        // Plan 83 : la grille d'altitude des murs est calculée par le cœur (WallGroundGrid) ; ni l'import Unreal ni un client ne la recalculent.
        "road_cells", "WallGroundCellMeters",
    ];

    /// <summary>Fichiers de contenu que seul l'hôte lit (jeu complet des noms de <c>content/</c>) : leur nom ne paraît dans aucun script ni source C++ (les données viennent de <c>rg_scene.py</c>).</summary>
    internal static readonly string[] ForbiddenFiles =
        ["vegetation.json", "species.json", "materials.json", "materials_look.json", "road_materials.json", "ribbons.json", "trackside.json",
         "vehicle.json", "stage.json", "assets.json", "model.tscn", "route.json", "obstacles.json", "kerbs.json", "dressing.json", "horizon.json",
         "slabs.json", "surfaces.json", "attribution.json"];

    /// <summary>Fichiers C++ qui ouvrent un fichier ou lisent du JSON, avec la raison (tâches d'outil, manifestes écrits par l'import d'Unreal, texte publié par l'hôte).</summary>
    private static readonly Dictionary<string, string> JsonReaders = new()
    {
        ["RacingReplayRenderer.cpp"] = "tâche d'outil : rendu hors ligne d'un rejeu",
        ["RacingCapture.cpp"] = "tâche d'outil : planches de capture",
        ["RacingCarModel.cpp"] = "manifeste nodes.json écrit par l'import d'Unreal (noms de nœuds importés), aucune donnée de jeu",
        ["RacingCarSoftParts.cpp"] = "manifeste keychain.json écrit par l'import d'Unreal (maillages importés), aucune donnée de jeu",
        ["RacingVehicleScene.cpp"] = "analyse du texte de rg_content_describe_vehicle publié par l'hôte, aucun fichier",
        ["RacingHostSubsystem.cpp"] = "requête de session recopiée dans le journal, telle que l'hôte la lit",
    };

    /// <summary>Champs de FrameView que le code d'Unreal ne lit pas : chemin depuis le bloc, raison. Vide : chaque champ est lu (plan 72).</summary>
    internal static readonly Dictionary<string, string> UnrealNotRead = new();

    private static string RepoRoot() => Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!;

    private static string UnrealSources() => Path.Combine(RepoRoot(), "src", "clients", "RacingGame.Client.Unreal", "Source");

    private static bool IsTest(string file) => file.Replace('\\', '/').Contains("/Tests/", StringComparison.Ordinal);

    /// <summary>Sources C++ d'Unreal (en-têtes compris) hors <c>Tests/</c>.</summary>
    private static string[] UnrealCode() =>
        [.. Directory.GetFiles(UnrealSources(), "*.*", SearchOption.AllDirectories).Where(f => (f.EndsWith(".h") || f.EndsWith(".cpp")) && !IsTest(f))];

    private static string[] Scripts() =>
    [
        .. Directory.GetFiles(Path.Combine(RepoRoot(), "tools", "unreal"), "*.py"),
        .. Directory.GetFiles(Path.Combine(RepoRoot(), "tools", "reference_client"), "*.py"),
    ];

    /// <summary>Aucun jeton interdit dans Unreal, ses scripts d'import et le client de référence ; fichiers de contenu lus par l'hôte seulement.</summary>
    public static void VerifyNoRule()
    {
        List<string> found = [];
        string root = RepoRoot();
        foreach (string file in UnrealCode())
        {
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                foreach (string token in ForbiddenTokens)
                    if (lines[i].Contains(token, StringComparison.Ordinal)) found.Add($"{Path.GetRelativePath(root, file)}:{i + 1} : {token}");
                if ((lines[i].Contains("FJsonSerializer", StringComparison.Ordinal) || lines[i].Contains("LoadFileToString", StringComparison.Ordinal))
                    && !JsonReaders.ContainsKey(Path.GetFileName(file)))
                    found.Add($"{Path.GetRelativePath(root, file)}:{i + 1} : lecture de fichier ou de JSON hors de la liste admise");
                foreach (string name in ForbiddenFiles)
                    if (lines[i].Contains(name, StringComparison.Ordinal)) found.Add($"{Path.GetRelativePath(root, file)}:{i + 1} : {name}");
            }
        }
        foreach (string file in Scripts())
        {
            string[] lines = File.ReadAllLines(file);
            for (int i = 0; i < lines.Length; i++)
            {
                foreach (string token in ForbiddenTokens)
                    if (lines[i].Contains(token, StringComparison.Ordinal)) found.Add($"{Path.GetRelativePath(root, file)}:{i + 1} : {token}");
                foreach (string name in ForbiddenFiles)
                    if (lines[i].Contains(name, StringComparison.Ordinal)) found.Add($"{Path.GetRelativePath(root, file)}:{i + 1} : {name}");
            }
        }
        foreach (string reader in JsonReaders.Keys)
            Require(File.Exists(Path.Combine(UnrealSources(), "RacingGame", reader)), $"fichier admis absent du client : {reader} (liste périmée)");
        Require(found.Count == 0, $"{found.Count} règle(s) ou lecture(s) interdite(s) côté Unreal et import : {string.Join(" ; ", found.Take(25))}");
        Console.WriteLine($"    client Unreal sans règle : {UnrealCode().Length} fichiers C++, {Scripts().Length} scripts, {ForbiddenTokens.Length} jetons, {ForbiddenFiles.Length} fichiers de contenu, {JsonReaders.Count} lecteurs de JSON admis");
    }

    // Chaîne de chemin en C : un `.items` éventuel (tableau en ligne), un indice, puis `.` ou `->`.
    private const string Separator = @"(?:\s*(?:\.|->)\s*items)?(?:\s*\[[^\]]*\])?\s*(?:\.|->)\s*";

    private static string Chain(IEnumerable<string> segments) => @"\b" + string.Join(Separator, segments.Select(Regex.Escape)) + @"\b";

    /// <summary>Chaque champ feuille de FrameView est lu par un chemin complet ou par une variable du type du niveau (jamais par le nom seul).</summary>
    public static void VerifyFields()
    {
        string code = string.Join('\n', UnrealCode().Select(f => StripComments(File.ReadAllText(f))));
        List<string> unread = [], stale = [];
        HashSet<string> seen = [];
        foreach (FrontiereClientScenarios.Leaf leaf in FrontiereClientScenarios.Leaves(typeof(RacingGame.Host.FrameView)))
        {
            if (!seen.Add(leaf.Path)) continue;
            string[] segments = [.. leaf.Segments.Select(NativeHeaderWriter.Snake)];
            bool read = segments.Length == 1 || IsRead(code, segments, leaf.Types);
            if (!read && !UnrealNotRead.ContainsKey(leaf.Path)) unread.Add(leaf.Path);
            if (read && UnrealNotRead.ContainsKey(leaf.Path)) stale.Add(leaf.Path);
        }
        foreach (string key in UnrealNotRead.Keys)
            if (!seen.Contains(key)) stale.Add(key + " (champ inconnu)");
        Require(unread.Count == 0, $"{unread.Count} champ(s) de FrameView non lu(s) par Unreal : {string.Join(", ", unread)}");
        Require(stale.Count == 0, $"entrées périmées de UnrealNotRead : {string.Join(", ", stale)}");
        Console.WriteLine($"    champs consommés (Unreal) : {seen.Count} champs feuilles lus, {UnrealNotRead.Count} exceptions");
    }

    /// <summary>
    /// Le chemin entier depuis le bloc (<c>View->wheels.items[i].hub</c>), ou, depuis un niveau du chemin, une variable déclarée avec le type C de ce niveau
    /// (<c>const rg_keychain_view&amp; K</c>) ou initialisée par le chemin du niveau (<c>const auto&amp; K = View->keychain</c>) suivie du reste du chemin.
    /// </summary>
    private static bool IsRead(string code, string[] segments, Type[] types)
    {
        if (Regex.IsMatch(code, Chain(segments))) return true;
        for (int level = 0; level < types.Length; level++)
        {
            string[] prefix = segments[..(level + 1)], rest = segments[(level + 1)..];
            if (rest.Length == 0) continue;
            string cType = "rg_" + NativeHeaderWriter.Snake(types[level].Name);
            HashSet<string> aliases = [];
            foreach (Match m in Regex.Matches(code, $@"\b{Regex.Escape(cType)}\b\s*(?:const\s*)?[&*]?\s*(?:const\s*)?(\w+)")) aliases.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(code, $@"\b(\w+)\s*=\s*(?:&\s*)?[\w.\[\]>\- ]*?{Chain(prefix)}(?:\s*\[[^\]]*\])?\s*[;,)]")) aliases.Add(m.Groups[1].Value);
            if (aliases.Count == 0) continue;
            string pattern = $@"\b(?:{string.Join('|', aliases.Select(Regex.Escape))}){Separator}{string.Join(Separator, rest.Select(Regex.Escape))}\b";
            if (Regex.IsMatch(code, pattern)) return true;
        }
        return false;
    }

    private static string StripComments(string text) =>
        Regex.Replace(Regex.Replace(text, @"/\*.*?\*/", " ", RegexOptions.Singleline), @"//[^\n]*", " ");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
