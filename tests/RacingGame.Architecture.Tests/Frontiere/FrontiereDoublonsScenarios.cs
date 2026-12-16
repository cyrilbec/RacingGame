using RacingGame.Harness;
using RacingGame.Tests.Support;
using System.Globalization;
using System.Text.RegularExpressions;
using RacingGame.Host;

namespace RacingGame.Architecture.Tests;

/// <summary>
/// Garde-fous contre une règle ou une formule de présentation recopiée d'un client à l'autre (loi de phase de la lune, température de couleur, courbe de
/// densité de l'herbe) : « aucun client ne cite l'autre » (un client qui nomme un fichier ou un type de l'autre le porte « à l'identique »),
/// « formules en double » (un littéral numérique caractéristique ne figure pas dans les deux clients) et la taille de la table de densité du shader.
/// Une formule utile aux deux clients se calcule dans le cœur et se publie (vue, description de scène ou constante du contrat).
/// </summary>
internal static class FrontiereDoublonsScenarios
{
    private static ClientSource Client(string name) => ClientRegistry.All.Single(c => c.Name == name);

    private static string Repository() => TestPaths.Repository;

    private static bool IsOutput(string file)
    {
        string path = file.Replace('\\', '/');
        return path.Contains("/.godot/", StringComparison.Ordinal) || path.Contains("/Tests/", StringComparison.Ordinal)
            || path.Contains("/Intermediate/", StringComparison.Ordinal) || path.Contains("/Binaries/", StringComparison.Ordinal);
    }

    /// <summary>Sources du client Godot : C# et shaders, hors jonctions de contenu.</summary>
    private static string[] GodotFiles() => [.. ClientReader.Files(Client("Godot"), ".cs", ".gdshader").Where(f => !IsOutput(f))];

    /// <summary>Sources d'Unreal : C++ du module et scripts d'import (<c>tools/unreal</c>).</summary>
    private static string[] UnrealFiles() => [.. ClientReader.Files(Client("Unreal"), ".h", ".cpp", ".py").Where(f => !IsOutput(f))];

    private static string Rel(string file) => Path.GetRelativePath(Repository(), file).Replace('\\', '/');

    // --- Commentaires -----------------------------------------------------------------------------------------------------------------------------

    /// <summary>Texte sans commentaires (<c>//</c>, <c>/* */</c>, et <c>#</c> d'un script Python), lignes conservées.</summary>
    internal static string StripComments(string file, string text)
    {
        string code = Regex.Replace(text, @"/\*.*?\*/", m => new string('\n', m.Value.Count(c => c == '\n')), RegexOptions.Singleline);
        code = Regex.Replace(code, @"//[^\n]*", "");
        if (file.EndsWith(".py", StringComparison.OrdinalIgnoreCase)) code = Regex.Replace(code, @"(?m)(^|\s)#[^\n]*", "$1");
        return code;
    }

    // --- Littéraux caractéristiques ---------------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Constantes mathématiques, physiques ou idiomatiques qui reviennent dans tout code sans être une formule de présentation : puissances de deux
    /// (tailles de texture, tampons), gardes d'epsilon (<c>1e-5</c> et moins, mantisse 1), 255 (octet), π, 2π, 1/π, g, nombre d'or et constante du
    /// hachage classique des shaders (<c>43758.5453</c>). Pas une liste de valeurs de réglage : celles-ci passent par le cœur.
    /// </summary>
    internal static bool IsGeneric(double value, string mantissa, bool exponent)
    {
        if (exponent && mantissa == "1" && value < 1e-4) return true;
        if (value >= 64 && value == Math.Floor(value) && (long)value > 0 && ((long)value & ((long)value - 1)) == 0) return true;
        if (value == 255) return true;
        if (value == 9.81 || value == 43758.5453) return true;
        return new[] { Math.PI, 2 * Math.PI, 1 / Math.PI, (1 + Math.Sqrt(5)) / 2, (Math.Sqrt(5) - 1) / 2 }.Any(c => Math.Abs(value - c) / c < 1e-3);
    }


    private static readonly Regex Hex = new(@"\b0[xX][0-9a-fA-F]+[uUlL]*\b", RegexOptions.Compiled);
    private static readonly Regex Number = new(@"(?<![\w.])(\d+\.?\d*|\.\d+)(?:[eE]([+-]?\d+))?[fFdDuUlL]*(?![\w.])", RegexOptions.Compiled);

    /// <summary>
    /// Un littéral est caractéristique d'une formule s'il a un exposant, au moins 3 chiffres significatifs ou au moins 3 décimales (<c>0.026</c>,
    /// <c>329.698727446</c>, <c>4e-9</c>, <c>1.08</c> non : 3 chiffres significatifs, oui). Retourne la valeur canonique et la ligne (1-based).
    /// </summary>
    internal static List<(string Key, int Line)> Literals(string file, string text)
    {
        string code = Hex.Replace(StripComments(file, text), " ");
        List<(string, int)> found = [];
        string[] lines = code.Split('\n');
        for (int i = 0; i < lines.Length; i++)
            foreach (Match m in Number.Matches(lines[i]))
            {
                string mantissa = m.Groups[1].Value;
                bool exponent = m.Groups[2].Success;
                int significant = mantissa.Replace(".", "").Trim('0').Length;
                int decimals = mantissa.Contains('.') ? mantissa.Split('.')[1].TrimEnd('0').Length : 0;
                if (!exponent && significant < 3 && decimals < 3) continue;
                if (!double.TryParse(m.Value.TrimEnd('f', 'F', 'd', 'D', 'u', 'U', 'l', 'L'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || value == 0) continue;
                string key = value.ToString("R", CultureInfo.InvariantCulture);
                if (!IsGeneric(value, mantissa, exponent)) found.Add((key, i + 1));
            }
        return found;
    }

    /// <summary>Littéraux caractéristiques présents dans les deux jeux de fichiers (nom, texte), avec leurs emplacements de chaque côté.</summary>
    internal static List<string> Duplicates(IEnumerable<(string Name, string Text)> first, IEnumerable<(string Name, string Text)> second)
    {
        Dictionary<string, List<string>> a = Index(first), b = Index(second);
        return [.. a.Keys.Where(b.ContainsKey).OrderBy(k => k, StringComparer.Ordinal)
            .Select(k => $"{k} : {string.Join(", ", a[k].Distinct().Take(3))} | {string.Join(", ", b[k].Distinct().Take(3))}")];

        static Dictionary<string, List<string>> Index(IEnumerable<(string Name, string Text)> files)
        {
            Dictionary<string, List<string>> index = [];
            foreach ((string name, string text) in files)
                foreach ((string key, int line) in Literals(name, text))
                    (index.TryGetValue(key, out List<string>? where) ? where : index[key] = []).Add($"{name}:{line}");
            return index;
        }
    }

    /// <summary>
    /// Reliquat fermé : littéraux déjà communs aux deux clients avant ce garde-fou (shaders et import d'Unreal portés de Godot, mises en page de HUD), un par
    /// ligne « valeur;raison ». Il ne grossit pas : un nouveau littéral commun échoue, une ligne devenue inutile échoue aussi.
    /// </summary>
    private const string BaselineFile = "doublons-formules.txt";

    /// <summary>Aucun nouveau littéral caractéristique n'est commun aux deux clients (une formule dupliquée se calcule dans le cœur) ; auto-test sur l'ancienne loi de la lune.</summary>
    public static void VerifyDuplicateFormulas()
    {
        const string GodotMoon = "float f = Mathf.Pow(10f, -0.4f * (0.026f * d + 4e-9f * d * d * d * d)); // 0.5";
        const string UnrealMoon = "const float F = FMath::Pow(10.f, -0.4f * (0.026f * D + 4e-9f * D * D * D * D));";
        List<string> probe = Duplicates([("Probe.cs", GodotMoon)], [("Probe.cpp", UnrealMoon)]);
        Require(probe.Any(p => p.StartsWith("0.026 ", StringComparison.Ordinal)) && probe.Any(p => p.StartsWith("4E-09 ", StringComparison.Ordinal) || p.StartsWith("4E-9 ", StringComparison.Ordinal)),
            $"auto-test : l'ancienne loi de la lune (0.026, 4e-9) n'est pas signalée : {string.Join(" ; ", probe)}");
        Require(Duplicates([("Probe.cs", "x = 0.5; // 0.026 4e-9")], [("Probe.cpp", "y = 0.5; /* 0.026 */")]).Count == 0, "auto-test : un commentaire ou une valeur courte est signalé");

        string path = Path.Combine(TestPaths.Repository, "tests", "RacingGame.Architecture.Tests", "Data", BaselineFile);
        Dictionary<string, string> baseline = [];
        foreach (string line in File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#'))
        {
            string[] parts = line.Split(';', 2);
            Require(parts.Length == 2 && parts[1].Trim().Length > 0 && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out _), $"{BaselineFile} : ligne « {line} » (attendu « valeur;raison »)");
            baseline[double.Parse(parts[0], CultureInfo.InvariantCulture).ToString("R", CultureInfo.InvariantCulture)] = parts[1].Trim();
        }

        List<string> found = Duplicates(GodotFiles().Select(f => (Rel(f), File.ReadAllText(f))), UnrealFiles().Select(f => (Rel(f), File.ReadAllText(f))));
        string[] added = [.. found.Where(f => !baseline.ContainsKey(f[..f.IndexOf(' ', StringComparison.Ordinal)]))];
        string[] stale = [.. baseline.Keys.Where(k => !found.Any(f => f.StartsWith(k + " ", StringComparison.Ordinal)))];
        Require(added.Length == 0, $"{added.Length} nouveau(x) littéral(aux) caractéristique(s) dans les deux clients : le calculer dans le cœur et le publier, ne pas le recopier : {string.Join(" ; ", added.Take(20))}");
        Require(stale.Length == 0, $"{BaselineFile} périmé : {string.Join(", ", stale)} n'est plus dans les deux clients (retirer la ligne)");
        Console.WriteLine($"    formules en double : {GodotFiles().Length} fichiers Godot, {UnrealFiles().Length} fichiers Unreal, {found.Count} littéral(aux) communs, tous dans le reliquat fermé {BaselineFile} ({baseline.Count} lignes, aucun nouveau)");
    }

    // --- Citations d'un client par l'autre ---------------------------------------------------------------------------------------------------------

    private static readonly Regex GodotFileName = new(@"\b\w+\.(?:cs|gdshader)\b", RegexOptions.Compiled);
    private static readonly Regex UnrealFileName = new(@"\b\w+\.(?:cpp|h|hpp|uasset|umap)\b", RegexOptions.Compiled);
    private static readonly Regex UnrealType = new(@"\b[AUF]Racing\w*", RegexOptions.Compiled);
    private static readonly Regex Declaration = new(@"\b(?:class|struct|enum|interface|record)\s+(\w+)", RegexOptions.Compiled);

    /// <summary>Fichiers natifs du contrat (en-têtes de l'hôte) : nommés par les deux clients, ils ne sont pas du code d'un client.</summary>
    private static string[] ContractHeaders() =>
        [.. Directory.GetFiles(Path.Combine(Repository(), "src", "RacingGame.Host.Native", "include"), "*.h").Select(Path.GetFileName).Cast<string>()];

    /// <summary>Types déclarés par le client Godot (au moins deux majuscules : un nom composé, pas un mot courant), non déclarés non plus par Unreal.</summary>
    private static HashSet<string> GodotTypes(IEnumerable<string> godotTexts, string unrealText)
    {
        HashSet<string> types = [.. godotTexts.SelectMany(t => Declaration.Matches(t).Select(m => m.Groups[1].Value))
            .Where(n => n.Count(char.IsUpper) >= 2 && n.Length >= 6)];
        types.RemoveWhere(n => Regex.IsMatch(unrealText, $@"\b{Regex.Escape(n)}\b"));
        return types;
    }

    /// <summary>Citations de fichiers ou de types du client Godot dans un texte d'Unreal (commentaires compris), par ligne.</summary>
    internal static List<string> UnrealCitesGodot(string name, string text, IReadOnlySet<string> godotTypes, IReadOnlySet<string> godotFiles)
    {
        List<string> hits = [];
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            foreach (Match m in GodotFileName.Matches(lines[i])) hits.Add($"{name}:{i + 1} : {m.Value}");
            foreach (string file in godotFiles)
                if (lines[i].Contains(file, StringComparison.Ordinal) && !GodotFileName.IsMatch(file)) hits.Add($"{name}:{i + 1} : {file}");
            foreach (string type in godotTypes)
                if (Regex.IsMatch(lines[i], $@"\b{Regex.Escape(type)}\b")) hits.Add($"{name}:{i + 1} : {type}");
        }
        return hits;
    }

    /// <summary>Citations de fichiers C++ ou de types d'Unreal dans un texte de Godot, par ligne.</summary>
    internal static List<string> GodotCitesUnreal(string name, string text, IReadOnlyCollection<string> contractHeaders)
    {
        List<string> hits = [];
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            foreach (Match m in UnrealFileName.Matches(lines[i]))
                if (!contractHeaders.Contains(m.Value)) hits.Add($"{name}:{i + 1} : {m.Value}");
            foreach (Match m in UnrealType.Matches(lines[i])) hits.Add($"{name}:{i + 1} : {m.Value}");
        }
        return hits;
    }

    /// <summary>Aucune source d'un client ne nomme un fichier ou un type de l'autre ; auto-test sur des citations fictives.</summary>
    public static void VerifyNoCrossCitation()
    {
        string[] godotFiles = GodotFiles(), unrealFiles = UnrealFiles();
        string[] godotTexts = [.. godotFiles.Select(File.ReadAllText)];
        string unrealText = string.Join('\n', unrealFiles.Select(File.ReadAllText));
        HashSet<string> types = GodotTypes(godotTexts, unrealText);
        HashSet<string> names = [.. godotFiles.Select(Path.GetFileName).Cast<string>()];
        string[] headers = ContractHeaders();

        Require(UnrealCitesGodot("Probe.cpp", "// Même loi que SkyDriver.cs de Godot", types, names).Count > 0, "auto-test : un fichier Godot cité par Unreal n'est pas signalé");
        Require(UnrealCitesGodot("Probe.py", $"# {types.First()}", types, names).Count > 0, "auto-test : un type Godot cité par Unreal n'est pas signalé");
        Require(GodotCitesUnreal("Probe.cs", "// voir RacingSky.cpp", headers).Count > 0, "auto-test : un fichier Unreal cité par Godot n'est pas signalé");
        Require(GodotCitesUnreal("Probe.cs", "// comme ARacingGrass", headers).Count > 0, "auto-test : un type Unreal cité par Godot n'est pas signalé");
        Require(GodotCitesUnreal("Probe.cs", "// rg_host.h", headers).Count == 0, "auto-test : l'en-tête du contrat est signalé");

        List<string> found = [];
        foreach (string file in unrealFiles) found.AddRange(UnrealCitesGodot(Rel(file), File.ReadAllText(file), types, names));
        foreach (string file in godotFiles) found.AddRange(GodotCitesUnreal(Rel(file), File.ReadAllText(file), headers));
        Require(found.Count == 0, $"{found.Count} citation(s) d'un client par l'autre (une règle se calcule dans le cœur, jamais « à l'identique » d'un client) : {string.Join(" ; ", found.Take(40))}");
        Console.WriteLine($"    aucun client ne cite l'autre : {unrealFiles.Length} fichiers Unreal, {godotFiles.Length} fichiers Godot, {types.Count} types et {names.Count} fichiers Godot, {headers.Length} en-têtes du contrat admis");
    }

    // --- Taille de la table de densité --------------------------------------------------------------------------------------------------------------

    /// <summary>Le shader de l'herbe (Godot) et le matériau d'Unreal (<c>rg_grass.py</c>) portent la taille de la table de densité de l'hôte.</summary>
    public static void VerifyGrassTableSize()
    {
        int samples = SceneConstants.GrassDensitySamples;
        string shader = Directory.GetFiles(Path.Combine(TestPaths.Source, "clients", "RacingGame.Client.Godot"), "GrassBlades.gdshader", SearchOption.AllDirectories).Single(f => !IsOutput(f));
        string code = StripComments(shader, File.ReadAllText(shader));
        Match size = Regex.Match(code, @"uniform\s+float\s+density_table\s*\[\s*(\d+)\s*\]");
        Require(size.Success && int.Parse(size.Groups[1].Value, CultureInfo.InvariantCulture) == samples, $"GrassBlades.gdshader : taille de density_table {(size.Success ? size.Groups[1].Value : "absente")} (SceneConstants.GrassDensitySamples = {samples})");
        int last = samples - 1;
        Require(Regex.IsMatch(code, @"(?<![\w.])" + last.ToString(CultureInfo.InvariantCulture) + @"(?:\.0)?(?![\w.])"), $"GrassBlades.gdshader : l'indice du dernier échantillon ({last}) est absent (SceneConstants.GrassDensitySamples = {samples})");
        string script = Path.Combine(Repository(), "tools", "unreal", "rg_grass.py");
        Match count = Regex.Match(StripComments(script, File.ReadAllText(script)), @"""DensityCount""\s*,\s*(\d+)(?:\.0)?\s*,");
        Require(count.Success && int.Parse(count.Groups[1].Value, CultureInfo.InvariantCulture) == samples, $"rg_grass.py : défaut de DensityCount {(count.Success ? count.Groups[1].Value : "absent")} (SceneConstants.GrassDensitySamples = {samples})");
        Console.WriteLine($"    table de densité de l'herbe : {samples} échantillons dans le shader Godot (indice {last}) et dans le matériau Unreal");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
