using RacingGame.Harness;
using RacingGame.Tests.Support;
namespace RacingGame.Architecture.Tests;

/// <summary>
/// Plan 72 : ce qui empêche une règle de présentation de revenir dans un client autre que Godot. « client Unreal sans règle » parcourt les sources
/// d'Unreal, les scripts d'import (<c>tools/unreal</c>) et le client de référence (<c>tools/reference_client</c>) à la recherche de noms de symboles
/// supprimés et de fichiers de contenu que seul l'hôte lit ;
/// la lecture des champs de la vue est contrôlée par client (<see cref="ClientRegistry"/>).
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

    /// <summary>
    /// Anciennes formules de présentation que le cœur calcule désormais, communes aux deux clients (Unreal : <see cref="VerifyNoRule"/>, Godot : <see cref="FrontiereGodotScenarios.VerifyNoContentFile"/>) :
    /// température de couleur (<c>SceneInfo</c> publie <c>Color</c>), loi de phase de la lune (<c>SkyView.MoonSurfaceRel</c>), courbe de densité de l'herbe
    /// (<c>GrassInfo.DensityByDistance</c>, <c>PresentationConstants.GrassDensityBoost</c>). Commentaires compris.
    /// </summary>
    internal static readonly string[] RemovedFormulaTokens =
    [
        "ColorTemperature", "MakeFromColorTemperature", "ColorK", "colorK", "329.698727446", "99.4708025861", "288.1221695283", "138.5177312231",
        "FullDensity", "SparseDensityMeters", "sparseDensityMeters", "ThinDensity", "FarDensity", "farDensity", "EdgeStartMeters", "EdgeEndMeters", "EdgeDensity",
        "edge_thinning", "thinning", "4e-9", "4E-9", "PhaseFactor", "phaseFactor",
    ];

    /// <summary>Fichiers de contenu que seul l'hôte lit (jeu complet des noms de <c>content/</c>) : leur nom ne paraît dans aucun script ni source C++ (les données viennent de <c>rg_scene.py</c>).</summary>
    internal static readonly string[] ForbiddenFiles =
        ["vegetation.json", "species.json", "materials.json", "materials_look.json", "road_materials.json", "ribbons.json", "trackside.json",
         "vehicle.json", "stage.json", "assets.json", "model.tscn", "route.json", "obstacles.json", "kerbs.json", "dressing.json", "horizon.json",
         "wallfoot.json", "slabs.json", "road_profile.json", "surfaces.json", "attribution.json"];

    /// <summary>Fichiers C++ qui ouvrent un fichier ou lisent du JSON, avec la raison (tâches d'outil, manifestes écrits par l'import d'Unreal, texte publié par l'hôte).</summary>
    private static readonly Dictionary<string, string> JsonReaders = new()
    {
        ["RacingReplayRenderer.cpp"] = "tâche d'outil : rendu hors ligne d'un rejeu",
        ["RacingCapture.cpp"] = "tâche d'outil : planches de capture",
        ["RacingCarModel.cpp"] = "manifeste nodes.json écrit par l'import d'Unreal (noms de nœuds importés), aucune donnée de jeu",
        ["RacingTracksideMotion.cpp"] = "manifeste trackside_visuals.json écrit par l'import d'Unreal (rangs d'instances importées), aucune donnée de jeu",
        ["RacingCarSoftParts.cpp"] = "manifeste keychain.json écrit par l'import d'Unreal (maillages importés), aucune donnée de jeu",
        ["RacingVehicleScene.cpp"] = "analyse du texte de rg_content_describe_vehicle publié par l'hôte, aucun fichier",
        ["RacingHostSubsystem.cpp"] = "requête de session recopiée dans le journal, telle que l'hôte la lit",
    };

    private static string RepoRoot() => TestPaths.Repository;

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
                foreach (string token in ForbiddenTokens.Concat(RemovedFormulaTokens))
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
                foreach (string token in ForbiddenTokens.Concat(RemovedFormulaTokens))
                    if (lines[i].Contains(token, StringComparison.Ordinal)) found.Add($"{Path.GetRelativePath(root, file)}:{i + 1} : {token}");
                foreach (string name in ForbiddenFiles)
                    if (lines[i].Contains(name, StringComparison.Ordinal)) found.Add($"{Path.GetRelativePath(root, file)}:{i + 1} : {name}");
            }
        }
        foreach (string reader in JsonReaders.Keys)
            Require(File.Exists(Path.Combine(UnrealSources(), "RacingGame", reader)), $"fichier admis absent du client : {reader} (liste périmée)");
        Require(found.Count == 0, $"{found.Count} règle(s) ou lecture(s) interdite(s) côté Unreal et import : {string.Join(" ; ", found.Take(25))}");
        Console.WriteLine($"    client Unreal sans règle : {UnrealCode().Length} fichiers C++, {Scripts().Length} scripts, {ForbiddenTokens.Length + RemovedFormulaTokens.Length} jetons, {ForbiddenFiles.Length} fichiers de contenu, {JsonReaders.Count} lecteurs de JSON admis");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
