using System.Reflection;
using System.Text.RegularExpressions;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>Ce qu'un client fait du contrat d'hôte, établi sur ses sources (plan 84).</summary>
internal interface IClientReader
{
    /// <summary>Le champ feuille de <see cref="FrameView"/> (chemin depuis le bloc) est lu.</summary>
    bool ReadsViewField(string path);

    /// <summary>L'export de l'API C, ou son équivalent dans le contrat, est utilisé.</summary>
    bool UsesEntryPoint(string entryPoint);

    /// <summary>L'option de session (nom C#) est affectée à autre chose qu'une constante.</summary>
    bool SetsSessionOption(string option);

    /// <summary>Valeurs du vocabulaire de matériaux que le client ne traite pas.</summary>
    IReadOnlyList<string> VocabularyErrors(IReadOnlyList<(string Name, string[] Values)> vocabulary);
}

/// <summary>Fichiers d'un client du registre et lecteur de son langage.</summary>
internal abstract class ClientReader : IClientReader
{
    private static readonly Dictionary<string, FrontiereClientScenarios.Leaf> ViewLeaves =
        FrontiereClientScenarios.Leaves(typeof(FrameView)).DistinctBy(l => l.Path).ToDictionary(l => l.Path);

    // Valeur constante : un littéral seul jusqu'à la fin de l'affectation.
    protected const string Constant = @"(?:true|false|null|nullptr|default|-?\d[\w.]*|""[^""]*"")\s*(?:[,;}]|$)";

    internal static IClientReader For(ClientSource client) => client.Language switch
    {
        "cs" => new CsClientReader(client),
        "cpp" => new CppClientReader(client),
        _ => throw new InvalidOperationException($"{client.Name} : aucun lecteur pour le langage {client.Language}"),
    };

    /// <summary>Fichiers des racines du client, hors <c>obj</c>, <c>bin</c>, jonctions de contenu et fichiers exclus.</summary>
    protected static string[] Files(ClientSource client, params string[] extensions)
    {
        string repository = Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!;
        List<string> found = [];
        foreach (string root in client.Roots) Walk(new DirectoryInfo(Path.Combine(repository, root)));
        return [.. found];

        void Walk(DirectoryInfo directory)
        {
            if (!directory.Exists) throw new DirectoryNotFoundException($"{client.Name} : racine absente : {directory.FullName}");
            foreach (FileInfo file in directory.GetFiles())
                if (extensions.Contains(file.Extension) && !client.ExcludedFiles.Contains(file.Name)) found.Add(file.FullName);
            foreach (DirectoryInfo child in directory.GetDirectories())
                if (child.Name is not ("obj" or "bin") && !child.Attributes.HasFlag(FileAttributes.ReparsePoint)) Walk(child);
        }
    }

    public bool ReadsViewField(string path)
    {
        FrontiereClientScenarios.Leaf leaf = ViewLeaves[path];
        return leaf.Segments.Length == 1 || Reads(leaf);
    }

    protected abstract bool Reads(FrontiereClientScenarios.Leaf leaf);

    public abstract bool UsesEntryPoint(string entryPoint);

    public abstract bool SetsSessionOption(string option);

    public abstract IReadOnlyList<string> VocabularyErrors(IReadOnlyList<(string Name, string[] Values)> vocabulary);

    protected static bool Assigns(string code, string member) =>
        Regex.IsMatch(code, $@"\b{Regex.Escape(member)}\s*(?<![=!<>])=(?!=)(?!\s*{Constant})\s*\S");
}

/// <summary>Client .NET : lit le contrat <c>RacingGame.Host.Contract</c> en C#.</summary>
internal sealed class CsClientReader : ClientReader
{
    // Champs que le client lit par une propriété calculée de l'hôte (FrameView.Dashboard.cs, StageView) : le chemin lu à la place.
    private static readonly Dictionary<string, string[]> Accessors = new()
    {
        ["Stage.State"] = ["Stage.IsRunning", "Stage.IsFinished"], ["Stage.Flags"] = ["Stage.Delta", "Stage.Best"],
    };

    /// <summary>Export de l'API C qu'un client .NET obtient par des données : export, puis symbole du contrat lu à sa place.</summary>
    internal static readonly Dictionary<string, string> DataEquivalents = new()
    {
        ["rg_host_road_frame"] = "RoadFrameAt", ["rg_host_road_overlay"] = "OverlayMesh",
        ["rg_host_vehicle_visual"] = "VehicleVisualInfo", ["rg_host_set_wiper_geometry"] = "WiperGeometry",
        // Les contacts de peluche voyagent dans AnchorsCommand.KeychainContacts.
        ["rg_host_set_keychain_contacts"] = "KeychainContacts",
    };

    private readonly string[] _files;
    private readonly string _text;
    private readonly string[] _groups;

    internal CsClientReader(ClientSource client)
    {
        _files = Files(client, ".cs");
        _text = string.Join('\n', _files.Select(File.ReadAllText));
        // Une variable (alias) ne vaut que dans son groupe : fichiers d'une même classe partielle (même dossier, même nom avant le premier point),
        // jamais d'un nom de variable commun à deux types dans deux classes sans lien. Le chemin entier depuis le bloc se cherche partout.
        // Les champs protégés d'une classe de base sont visibles de ses classes dérivées, d'un autre fichier (un champ protégé d'une classe de base lu par une classe dérivée).
        string inherited = string.Join('\n', _files.SelectMany(File.ReadLines).Where(l => l.TrimStart().StartsWith("protected ", StringComparison.Ordinal) && l.TrimEnd().EndsWith(';')));
        _groups = [.. _files.GroupBy(f => Path.GetDirectoryName(f) + "/" + Path.GetFileName(f).Split('.')[0]).Select(g => string.Join('\n', g.Select(File.ReadAllText)) + "\n" + inherited)];
    }

    protected override bool Reads(FrontiereClientScenarios.Leaf leaf) =>
        FrontiereClientScenarios.IsReadScoped(_text, _groups, leaf) || (Accessors.TryGetValue(leaf.Path, out string[]? alternatives)
            && alternatives.Any(a => FrontiereClientScenarios.IsReadScoped(_text, _groups, leaf with { Segments = a.Split('.') })));

    public override bool UsesEntryPoint(string entryPoint)
    {
        if (DataEquivalents.TryGetValue(entryPoint, out string? symbol) && Regex.IsMatch(_text, $@"\b{Regex.Escape(symbol)}\b")) return true;
        const BindingFlags Members = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        return typeof(FrameView).Assembly.GetExportedTypes().SelectMany(t => t.GetMembers(Members))
            .Where(m => m.GetCustomAttributes<NativeExportAttribute>().Any(a => a.EntryPoint == entryPoint))
            .Any(m => Regex.IsMatch(_text, $@"\.\s*{Regex.Escape(m.Name)}" + (m is MethodInfo ? @"\s*(?:(?:<[^>()]*>)?\s*\(|\s*[,)])" : @"\b")));
    }

    /// <summary>Affectation ou argument non constant : <c>Option = x</c>, <c>Option: x</c>, ou la valeur d'une autre source (<c>request?.Option,</c>) passée à <c>SessionStart</c>.</summary>
    public override bool SetsSessionOption(string option) =>
        Assigns(_text, option) || Regex.IsMatch(_text, @"\w\??\.\s*" + option + @"\s*[,)]") || Regex.IsMatch(_text, @"\b" + option + @"\s*:(?!\s*" + Constant + ")");

    /// <summary>Un <c>case Enum.Valeur</c> par valeur.</summary>
    public override IReadOnlyList<string> VocabularyErrors(IReadOnlyList<(string Name, string[] Values)> vocabulary)
    {
        string code = string.Join('\n', _files.SelectMany(f => FrontiereMateriauxScenarios.CodeLines(f, "//")));
        string[] noCase =
        [
            .. vocabulary.SelectMany(e => e.Values.Where(v => !Regex.IsMatch(code, $@"\bcase\b[^:\n]*\b{e.Name}\.{v}\b")).Select(v => $"{e.Name}.{v}")),
        ];
        return noCase.Length == 0 ? [] : [$"sans case : {string.Join(", ", noCase)}"];
    }
}

/// <summary>Client natif : lit l'API C (<c>rg_host.h</c>) en C++, importe le contenu par des scripts Python.</summary>
internal sealed class CppClientReader : ClientReader
{
    private const string ApiFile = "RacingHostApi.cpp";

    // Chaîne de chemin en C : un `.items` éventuel (tableau en ligne), un indice, puis `.` ou `->`.
    private const string Separator = @"(?:\s*(?:\.|->)\s*items)?(?:\s*\[[^\]]*\])?\s*(?:\.|->)\s*";

    private readonly string[] _sources;
    private readonly string[] _scripts;
    private readonly string _code;
    private readonly string _requests;

    internal CppClientReader(ClientSource client)
    {
        _sources = Files(client, ".h", ".cpp");
        _scripts = Files(client, ".py");
        _requests = string.Join('\n', Files(client, ".ps1").Select(f => string.Join('\n', FrontiereMateriauxScenarios.CodeLines(f, "#"))));
        _code = string.Join('\n', _sources.Where(f => !f.Replace('\\', '/').Contains("/Tests/", StringComparison.Ordinal))
            .Select(f => StripComments(File.ReadAllText(f))));
    }

    private static string Chain(IEnumerable<string> segments) => @"\b" + string.Join(Separator, segments.Select(Regex.Escape)) + @"\b";

    /// <summary>
    /// Le chemin entier depuis le bloc (<c>View->wheels.items[i].hub</c>), ou, depuis un niveau du chemin, une variable déclarée avec le type C de ce niveau
    /// (<c>const rg_keychain_view&amp; K</c>) ou initialisée par le chemin du niveau (<c>const auto&amp; K = View->keychain</c>) suivie du reste du chemin.
    /// Jamais le nom seul.
    /// </summary>
    protected override bool Reads(FrontiereClientScenarios.Leaf leaf)
    {
        string[] segments = [.. leaf.Segments.Select(NativeHeaderWriter.Snake)];
        if (Regex.IsMatch(_code, Chain(segments))) return true;
        for (int level = 0; level < leaf.Types.Length; level++)
        {
            string[] prefix = segments[..(level + 1)], rest = segments[(level + 1)..];
            if (rest.Length == 0) continue;
            string cType = "rg_" + NativeHeaderWriter.Snake(leaf.Types[level].Name);
            HashSet<string> aliases = [];
            foreach (Match m in Regex.Matches(_code, $@"\b{Regex.Escape(cType)}\b\s*(?:const\s*)?[&*]?\s*(?:const\s*)?(\w+)")) aliases.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(_code, $@"\b(\w+)\s*=\s*(?:&\s*)?[\w.\[\]>\- ]*?{Chain(prefix)}(?:\s*\[[^\]]*\])?\s*[;,)]")) aliases.Add(m.Groups[1].Value);
            if (aliases.Count == 0) continue;
            string pattern = $@"\b(?:{string.Join('|', aliases.Select(Regex.Escape))}){Separator}{string.Join(Separator, rest.Select(Regex.Escape))}\b";
            if (Regex.IsMatch(_code, pattern)) return true;
        }
        return false;
    }

    /// <summary>
    /// L'export est résolu dans un champ de <c>RacingHostApi.cpp</c> et ce champ est appelé dans un autre fichier (tests compris), ou dans une
    /// fonction de <c>RacingHostApi.cpp</c> (enveloppe) elle-même appelée dans un autre fichier.
    /// </summary>
    public override bool UsesEntryPoint(string entryPoint)
    {
        // Script Python qui charge la DLL par ctypes (tools/unreal/rg_scene.py) et lie l'export par son nom.
        if (_scripts.Any(f => { string code = File.ReadAllText(f); return code.Contains("ctypes", StringComparison.Ordinal) && Regex.IsMatch(code, $@"""{Regex.Escape(entryPoint)}"""); })) return true;
        string api = _sources.Single(f => Path.GetFileName(f) == ApiFile);
        string apiCode = StripComments(File.ReadAllText(api));
        Match resolved = Regex.Match(apiCode, $@"\bResolve\s*\(\s*(\w+)\s*,\s*""{Regex.Escape(entryPoint)}""\s*\)");
        if (!resolved.Success) return false;
        string[] others = [.. _sources.Where(f => f != api).Select(f => StripComments(File.ReadAllText(f)))];
        if (others.Any(code => Regex.IsMatch(code, $@"(?:\.|->)\s*{resolved.Groups[1].Value}\s*\(") )) return true;
        // Enveloppes : fonctions de l'API qui appellent le champ (définition en colonne 0, « Classe::Nom( »).
        Match[] definitions = [.. Regex.Matches(apiCode, @"^[\w:<>&*\s]*?\b\w+::(\w+)\s*\([^;{}]*\)[^;{}]*\{", RegexOptions.Multiline).Cast<Match>()];
        HashSet<string> wrappers = [];
        foreach (Match call in Regex.Matches(apiCode, $@"\b{resolved.Groups[1].Value}\s*\("))
            if (definitions.LastOrDefault(d => d.Index < call.Index) is { } owner) wrappers.Add(owner.Groups[1].Value);
        return wrappers.Any(name => others.Any(code => Regex.IsMatch(code, $@"(?:\.|->)\s*{name}\s*\(")));
    }

    /// <summary>Champ de <c>rg_session_start</c> en C++, ou clé de la requête JSON que les scripts PowerShell du client composent (<c>replayPath</c>).</summary>
    public override bool SetsSessionOption(string option) =>
        Assigns(_code, NativeHeaderWriter.Snake(option)) || Assigns(_requests, char.ToLowerInvariant(option[0]) + option[1..]);

    /// <summary>
    /// Une clé <c>("Enum", "Valeur")</c> dans <c>HANDLERS</c> par valeur ; <c>rg_vocab.py</c> : une entrée <c>"Enum": ("Valeur", …)</c> par
    /// énumération, dans l'ordre de déclaration.
    /// </summary>
    public override IReadOnlyList<string> VocabularyErrors(IReadOnlyList<(string Name, string[] Values)> vocabulary)
    {
        const string VocabFile = "rg_vocab.py";
        string? vocabFile = _scripts.FirstOrDefault(f => Path.GetFileName(f) == VocabFile);
        string handlers = string.Join('\n', _scripts.Where(f => f != vocabFile)
            .Select(f => string.Join('\n', FrontiereMateriauxScenarios.CodeLines(f, "#")))
            .Where(code => code.Contains("HANDLERS", StringComparison.Ordinal)));
        Dictionary<string, string[]> listed = [];
        if (vocabFile is not null)
            foreach (Match entry in Regex.Matches(string.Join('\n', FrontiereMateriauxScenarios.CodeLines(vocabFile, "#")), @"[""'](\w+)[""']\s*:\s*[\(\[]([^\)\]]*)[\)\]]"))
                listed[entry.Groups[1].Value] = [.. Regex.Matches(entry.Groups[2].Value, @"\w+").Select(m => m.Value)];

        List<string> errors = [], noHandler = [];
        if (vocabFile is null) errors.Add($"{VocabFile} absent");
        foreach ((string name, string[] values) in vocabulary)
        {
            if (vocabFile is not null && (!listed.TryGetValue(name, out string[]? known) || !known.SequenceEqual(values)))
                errors.Add($"{VocabFile} périmé pour {name}");
            foreach (string value in values)
                if (!Regex.IsMatch(handlers, $@"\(\s*[""']{name}[""']\s*,\s*[""']{value}[""']\s*\)\s*(:|\]\s*=)")) noHandler.Add($"{name}.{value}");
        }
        string[] stale = [.. listed.Keys.Except(vocabulary.Select(e => e.Name))];
        if (stale.Length > 0) errors.Add($"{VocabFile} : énumération(s) hors vocabulaire : {string.Join(", ", stale)}");
        if (noHandler.Count > 0) errors.Add($"sans entrée HANDLERS dans l'import : {string.Join(", ", noHandler)}");
        return errors;
    }

    private static string StripComments(string text) =>
        Regex.Replace(Regex.Replace(text, @"/\*.*?\*/", " ", RegexOptions.Singleline), @"//[^\n]*", " ");
}
