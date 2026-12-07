using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text.RegularExpressions;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 74 : rôles et valeurs de <c>materials_look.json</c> publiés par la description de scène (A : Godot ne relit plus le fichier ;
/// B et B2 : rôles et valeurs égaux au classement qu'appliquait Godot ; C : Unreal ne relit pas le fichier). Les valeurs attendues sont dans
/// <see cref="FrontiereMateriauxAttendus"/> (relevées avec les anciennes expressions de Godot, jamais calculées par le code testé).
/// Table <see cref="RenduGodotPur"/> : seule modifiable ensuite.
/// </summary>
internal static class FrontiereMateriauxScenarios
{
    private static readonly string[] Stages = ["imola_2024", "sebring", "road_atlanta", "daytona", "long_beach"];

    /// <summary>Lectures de <c>materials_look.json</c> qui restent dans Godot : fichier relatif aux sources de Godot, jeton, raison. Vide : Godot ne lit plus le fichier.</summary>
    private static readonly (string File, string Token, string Reason)[] RenduGodotPur = [];

    // Clés hors vocabulaire : les autres rôles et valeurs sont exigés sur Look (VocabulaireScenarios).
    private static readonly string[] RoleKeys = ["road", "soilLook", "hiddenNodes"];

    private static readonly string[] ValueKeys = ["multilayer"];

    private static readonly string[] Tokens =
        ["materials_look", "SurfaceFamilies.FileName", "ReadLookObject", "materials.json", "road_materials.json", "species.json", "assets.json"];

    private static IContentStore Store() => new DirectoryContentStore(GameHostScenarios.FindClientRoot());

    internal static string RepoRoot() => Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!;

    internal static IEnumerable<string> CodeLines(string file, string commentPrefix) =>
        File.ReadLines(file).Where(l => !l.TrimStart().StartsWith(commentPrefix, StringComparison.Ordinal));

    // ---- A ----

    /// <summary>Godot ne lit <c>materials_look.json</c>, <c>materials.json</c>, <c>road_materials.json</c>, <c>species.json</c> ni <c>assets.json</c> que dans les fichiers de la table (vide) ; chaque propriété de Roles, de Values et du vocabulaire (<c>Look</c>) est lue par Godot.</summary>
    public static void VerifyGodotDoesNotRead()
    {
        string sources = GameHostScenarios.FindClientSources();
        string[] files = [.. Directory.GetFiles(sources, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Replace('\\', '/').Contains("/obj/") && !f.Replace('\\', '/').Contains("/bin/"))];
        List<string> reads = [];
        HashSet<(string, string)> found = [];
        foreach (string file in files)
        {
            string relative = Path.GetRelativePath(sources, file).Replace('\\', '/');
            foreach (string token in Tokens)
                if (CodeLines(file, "//").Any(l => l.Contains(token, StringComparison.Ordinal)))
                {
                    found.Add((relative, token));
                    if (!RenduGodotPur.Any(e => e.File == relative && e.Token == token)) reads.Add($"{relative} ({token})");
                }
        }
        Require(reads.Count == 0, $"{reads.Count} lecture(s) de fichiers de contenu (materials_look, materials, road_materials, species, assets) par Godot hors liste justifiée : {string.Join(", ", reads)}");
        string[] stale = [.. RenduGodotPur.Where(e => !found.Contains((e.File, e.Token))).Select(e => $"{e.File} ({e.Token})")];
        Require(stale.Length == 0, $"entrée(s) périmée(s) de RenduGodotPur : {string.Join(", ", stale)}");

        string text = string.Join('\n', files.SelectMany(f => CodeLines(f, "//")));
        Type[] vocabulary = [typeof(StageLook), typeof(MaterialOverride), typeof(SurfaceLayer), typeof(GroundLook), typeof(VegetationLook),
            typeof(WaterSurface), typeof(NodeBehavior), typeof(Emitter), typeof(PunctualLight)];
        string[] unread = [.. typeof(StageRolesInfo).GetProperties().Select(p => "Roles." + p.Name)
            .Concat(typeof(StageValuesInfo).GetProperties().Select(p => "Values." + p.Name))
            .Concat(vocabulary.SelectMany(t => t.GetProperties().Select(p => t.Name + "." + p.Name)))
            .Where(path => !Regex.IsMatch(text, @"\." + Regex.Escape(path[(path.IndexOf('.') + 1)..]) + @"\b"))];
        Require(unread.Length == 0, $"{unread.Length} propriété(s) de la description jamais lue(s) par Godot : {string.Join(", ", unread)}");
    }

    // ---- B ----

    /// <summary>Rôles de la description égaux, dans l'ordre, aux listes en dur de chaque circuit.</summary>
    public static void VerifyRoles()
    {
        IContentStore store = Store();
        List<string> errors = [];
        foreach (string id in Stages)
        {
            StageRoles roles = StageSceneDescription.Describe(store, id).Roles;
            Dictionary<string, string[]> expected = FrontiereMateriauxAttendus.Roles[id];
            foreach (string key in RoleKeys)
            {
                string[] actual = RoleList(roles, key);
                if (!actual.SequenceEqual(expected[key])) errors.Add($"{id} : liste {key} ({actual.Length} noms au lieu de {expected[key].Length}) : [{string.Join(", ", actual)}] au lieu de [{string.Join(", ", expected[key])}]");
            }
        }
        Require(errors.Count == 0, string.Join(" ; ", errors));
        Console.WriteLine($"    rôles : {Stages.Length} circuits, {RoleKeys.Length} listes chacun, écart zéro");
    }

    internal static string[] RoleList(StageRoles r, string key) => key switch
    {
        "road" => [.. r.Road], "soilLook" => [.. r.SoilLook], "hiddenNodes" => [.. r.HiddenNodes],
        _ => throw new ArgumentException(key),
    };

    // ---- B2 ----

    /// <summary>Valeurs de la description égales aux valeurs en dur de chaque circuit (bornes et défauts de Godot).</summary>
    public static void VerifyValues()
    {
        IContentStore store = Store();
        List<string> errors = [];
        foreach (string id in Stages)
        {
            StageValues v = StageSceneDescription.Describe(store, id).Values;
            Dictionary<string, string> expected = FrontiereMateriauxAttendus.Values[id];
            Dictionary<string, string> actual = Canon(v);
            foreach (string key in ValueKeys)
                if (actual[key] != expected[key]) errors.Add($"{id} : champ {key} « {actual[key]} » au lieu de « {expected[key]} »");
        }
        Require(errors.Count == 0, string.Join(" ; ", errors));
        Console.WriteLine($"    valeurs : {Stages.Length} circuits, {ValueKeys.Length} champs chacun, écart zéro");
    }

    internal static string N(float v)
    {
        if (v == 0f) v = 0f;
        return v.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static string Floats(IEnumerable<float> v) => string.Join(",", v.Select(N));

    private static string Tunings(IEnumerable<(string Material, IEnumerable<KeyValuePair<string, float[]>> Values)> entries) =>
        string.Join(" ", entries.Select(e => e.Material + "{" + string.Join(";", e.Values.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => p.Key + "=" + Floats(p.Value))) + "}"));

    /// <summary>Forme canonique des valeurs hors vocabulaire (même texte que le script de relevé).</summary>
    internal static Dictionary<string, string> Canon(StageValues v) => new()
    {
        ["multilayer"] = Tunings(v.Multilayer.Select(t => (t.Material, (IEnumerable<KeyValuePair<string, float[]>>)t.Values))),
    };

    // ---- C ----

    /// <summary>Aucun script Unreal ne lit materials_look ; le traitement du vocabulaire est vérifié par <see cref="VocabulaireScenarios"/>.</summary>
    public static void VerifyUnrealReads()
    {
        string[] files = Directory.GetFiles(Path.Combine(RepoRoot(), "tools", "unreal"), "*.py");
        string[] code = [.. files.SelectMany(f => CodeLines(f, "#"))];
        string[] reading = [.. code.Where(l => l.Contains("materials_look", StringComparison.Ordinal))];
        Require(reading.Length == 0, $"{reading.Length} ligne(s) de tools/unreal/*.py contiennent materials_look");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
