using RacingGame.Physics.Headless;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

/// <summary>
/// Plan 77 : le contrat d'hôte (RacingGame.Host.Contract) est le seul assemblage vu des clients et de l'adaptateur natif.
/// Plan 79 : le contrat du launcher (données et interfaces des menus) n'est vu que du launcher, de la composition et de l'hôte.
/// Analyse de fichiers et de réflexion seulement : aucune horloge, aucune durée.
/// </summary>
internal static class ContratHoteScenarios
{
    private const string ContractName = "RacingGame.Host.Contract";
    private const string LoaderName = "RacingGame.Host.Loader";
    private const string LauncherContractName = "RacingGame.Host.Contract.Launcher";

    // Références de projet attendues (fermeture comprise exclue : voir Closure) par projet, d'après contrat-regles.md.
    private static readonly (string Project, string Path, string[] Closure)[] Table =
    [
        (ContractName, "RacingGame.Host.Contract/RacingGame.Host.Contract.csproj", []),
        (LauncherContractName, "RacingGame.Host.Contract.Launcher/RacingGame.Host.Contract.Launcher.csproj", [ContractName]),
        (LoaderName, "RacingGame.Host.Loader/RacingGame.Host.Loader.csproj", [ContractName]),
        ("RacingGame.Client.Godot", "clients/RacingGame.Client.Godot/RacingGame.Client.Godot.csproj", [ContractName, LoaderName]),
        ("RacingGame.Client.Probe", "clients/RacingGame.Client.Probe/RacingGame.Client.Probe.csproj", [ContractName]),
        ("RacingGame.Host.Native", "RacingGame.Host.Native/RacingGame.Host.Native.csproj", [ContractName]),
        ("RacingGame.Launcher", "RacingGame.Launcher/RacingGame.Launcher.csproj", [ContractName, LauncherContractName, LoaderName]),
        ("RacingGame.Composition", "RacingGame.Composition/RacingGame.Composition.csproj", [ContractName, LauncherContractName, "RacingGame.Host"]),
        ("RacingGame.Composition.Native", "RacingGame.Composition.Native/RacingGame.Composition.Native.csproj", [ContractName, "RacingGame.Host", "RacingGame.Host.Native"]),
    ];

    private static readonly string[] ClientProjects =
    [
        "RacingGame.Client.Godot", "RacingGame.Client.Probe", "RacingGame.Host.Native", "RacingGame.Launcher", LoaderName,
    ];

    // Conversions de représentation sans règle tolérées dans les types de données du contrat (contrat-inventaire.md).
    private static readonly HashSet<string> TolerableMethods = new(StringComparer.Ordinal)
    {
        "Utf8Text64.From", "Utf8Text64.Text", "Utf8Text128.From", "Utf8Text128.Text", "Utf8Text.Write", "Utf8Text.Read", "Utf8Text16.From", "Utf8Text16.Text", "Utf8Text32Extensions.Text",
        "OptionValue.Of",
    };

    // Interfaces implémentées aussi par un client (décision du prompt 04).
    private static readonly HashSet<string> ClientImplemented = ["IContentSource"];

    private static readonly Regex ForbiddenToken = new(@"RacingGame\.(Physics|Session|Frontend|Controls|ForceFeedback|Audio|AI)\b");
    private static readonly Regex PlanTag = new(@"^(?:\[plan (\d+-[a-z0-9-]+)\]|plan (\d+), prompt \d+ : )");

    public static void VerifyAssembly()
    {
        string src = SourceRoot();
        string csproj = Path.Combine(src, Table[0].Path);
        Require(File.Exists(csproj), "projet absent : " + Table[0].Path);
        XDocument project = XDocument.Load(csproj);
        string[] banned = ["ProjectReference", "PackageReference", "Reference", "Import"];
        foreach (string name in banned)
            Require(!project.Descendants(name).Any(), $"le csproj du contrat contient un élément {name}");

        Assembly contract = LoadContract();
        Assembly launcher = LoadLauncherContract();
        foreach ((Assembly assembly, string? allowed) in new[] { (contract, (string?)null), (launcher, ContractName) })
            foreach (AssemblyName referenced in assembly.GetReferencedAssemblies())
            {
                string n = referenced.Name ?? "";
                Require(n == allowed || n.StartsWith("System.", StringComparison.Ordinal) || n is "System" or "netstandard" or "mscorlib",
                    $"{assembly.GetName().Name} : référence compilée hors BCL : {n}");
            }
        List<string> violations = [];
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (Type type in contract.GetTypes().Concat(launcher.GetTypes()))
        {
            if (type.IsDefined(typeof(CompilerGeneratedAttribute), false) || type.Name.StartsWith('<')) continue;
            bool data = type.IsValueType || type.IsEnum || type.IsInterface || typeof(Delegate).IsAssignableFrom(type) || IsRecordClass(type);
            bool constants = type.IsAbstract && type.IsSealed
                && type.GetFields(all).All(f => f.IsLiteral || (f.IsInitOnly && f.IsStatic && f.FieldType.IsValueType))
                && type.GetMethods(all).All(m => m.IsSpecialName || m.IsDefined(typeof(CompilerGeneratedAttribute), false) || TolerableMethods.Contains($"{type.Name}.{m.Name}"));
            // Attribut de donnée (contrat-gardes.md, G5) : scellé, champs en lecture seule ; ses méthodes restent jugées ci-dessous.
            data |= typeof(Attribute).IsAssignableFrom(type) && type.IsSealed && type.GetFields(all).All(f => f.IsInitOnly);
            if (!data && !constants) { violations.Add($"{type.FullName} : classe avec état ou logique"); continue; }
            if (type.IsInterface || type.IsEnum || typeof(Delegate).IsAssignableFrom(type)) continue;
            foreach (MethodInfo m in type.GetMethods(all))
            {
                if (m.IsSpecialName || m.IsDefined(typeof(CompilerGeneratedAttribute), false) || (type.IsAbstract && type.IsSealed)) continue;
                if (IsRecordSynthesised(m.Name)) continue;
                if (!TolerableMethods.Contains($"{type.Name}.{m.Name}")) violations.Add($"{type.FullName}.{m.Name} : méthode hors liste tolérée");
            }
        }
        Require(violations.Count == 0, $"{violations.Count} violation(s) : {string.Join(" ; ", violations.Take(20))}");
    }

    public static void VerifyReferences()
    {
        string src = SourceRoot();
        Dictionary<string, string> paths = Table.ToDictionary(t => t.Project, t => Path.Combine(src, t.Path));
        paths["RacingGame.Host"] = Path.Combine(src, "RacingGame.Host", "RacingGame.Host.csproj");
        paths["RacingGame.Host.Native"] = Path.Combine(src, "RacingGame.Host.Native", "RacingGame.Host.Native.csproj");
        List<string> failures = [];
        foreach ((string project, string path, string[] expected) in Table)
        {
            string full = paths[project];
            if (!File.Exists(full)) { failures.Add($"{project} : projet absent"); continue; }
            string[] closure = Closure(project, paths).Where(p => p != project).Order(StringComparer.Ordinal).ToArray();
            string[] want = expected.Order(StringComparer.Ordinal).ToArray();
            // Les références directes de l'adaptateur et des racines sont comparées à la ligne du tableau : elles ne
            // doivent pas amener un autre projet que ceux de la ligne (la fermeture est celle de leurs dépendances directes).
            string[] direct = DirectReferences(full).Order(StringComparer.Ordinal).ToArray();
            if (!direct.All(d => want.Contains(d))) failures.Add($"{project} : références {string.Join(",", direct)}, attendu dans {string.Join(",", want)}");
            if (project is ContractName && closure.Length > 0) failures.Add($"{project} : références inattendues {string.Join(",", closure)}");
            if (ClientProjects.Contains(project) && closure.Any(c => !IsAllowedClosure(project, c, want)))
                failures.Add($"{project} : fermeture {string.Join(",", closure)}");
            XDocument doc = XDocument.Load(full);
            foreach (XElement e in doc.Descendants())
            {
                string name = e.Name.LocalName;
                string include = ((string?)e.Attribute("Include") ?? (string?)e.Attribute("Update") ?? "").Replace('\\', '/');
                if (name == "Reference" || name == "HintPath") failures.Add($"{project} : élément {name}");
                if (name == "Import" && !include.EndsWith("Directory.Build.props", StringComparison.Ordinal) && e.Attribute("Project") is { } imp
                    && !imp.Value.EndsWith("Directory.Build.props", StringComparison.Ordinal)) failures.Add($"{project} : Import {imp.Value}");
                if (name is "Compile" or "Link" && include.StartsWith("..", StringComparison.Ordinal)) failures.Add($"{project} : {name} hors du dossier ({include})");
            }
        }
        foreach (string project in new[] { "RacingGame.Host", ContractName })
            if (File.Exists(paths[project]))
                foreach (XElement e in XDocument.Load(paths[project]).Descendants("InternalsVisibleTo"))
                    if (((string?)e.Attribute("Include") ?? "") is { } to && (to.Contains("Client") || to.Contains("Native") || to.Contains("Composition")))
                        failures.Add($"{project} : InternalsVisibleTo {to}");
        Require(failures.Count == 0, string.Join(" ; ", failures));
    }

    public static void VerifyTokens()
    {
        string src = SourceRoot();
        string[] folders =
        [
            "RacingGame.Host.Contract", LauncherContractName, Path.Combine("clients", "RacingGame.Client.Godot"),
            Path.Combine("clients", "RacingGame.Client.Probe"), "RacingGame.Host.Native", "RacingGame.Launcher", LoaderName,
        ];
        List<string> hits = [];
        foreach (string folder in folders)
        {
            string dir = Path.Combine(src, folder);
            if (!Directory.Exists(dir)) { hits.Add($"{folder} : dossier absent"); continue; }
            foreach (string path in Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories))
            {
                string n = path.Replace('\\', '/');
                if (n.Contains("/obj/") || n.Contains("/bin/") || n.Contains("/.godot/") || n.Contains("/vehicles/") || n.Contains("/stages/")) continue;
                foreach (Match m in ForbiddenToken.Matches(File.ReadAllText(path)))
                    hits.Add($"{Path.GetRelativePath(src, path).Replace('\\', '/')}|{m.Value}");
            }
        }
        string[] distinct = hits.Distinct().ToArray();
        Require(distinct.Length == 0, $"{distinct.Length} jeton(s) interdit(s) : {string.Join(", ", distinct.Take(25))}");
    }

    public static void VerifyInterfaces()
    {
        Assembly contract = LoadContract();
        Assembly host = typeof(RacingGame.Host.GameHost).Assembly;
        Type[] interfaces = contract.GetTypes().Concat(LoadLauncherContract().GetTypes()).Where(t => t.IsInterface && t.IsPublic).ToArray();
        Require(interfaces.Length > 0, "aucune interface publique dans le contrat");
        List<string> failures = [];
        foreach (Type i in interfaces)
        {
            Type[] impls = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic)
                .SelectMany(SafeTypes).Where(t => t.IsClass && !t.IsAbstract && i.IsAssignableFrom(t)
                    && !(t.Assembly.GetName().Name ?? "").StartsWith("RacingGame.Composition", StringComparison.Ordinal)).ToArray();
            Type[] inHost = impls.Where(t => t.Assembly == host).ToArray();
            if (ClientImplemented.Contains(i.Name))
            {
                // Fournisseur de contenu : le client en possède la source ; l'hôte en garde la lecture disque (sealed).
                if (!inHost.Any(h => h.IsSealed)) failures.Add($"{i.Name} : aucune implémentation sealed dans l'hôte");
                continue;
            }
            if (impls.Length != 1 || inHost.Length != 1) failures.Add($"{i.Name} : {impls.Length} implémentation(s) ({string.Join(",", impls.Select(t => t.Assembly.GetName().Name + ":" + t.Name))})");
            else if (!inHost[0].IsSealed) failures.Add($"{i.Name} : {inHost[0].Name} non sealed");
        }
        Require(failures.Count == 0, string.Join(" ; ", failures));
    }

    public static void VerifyNoException()
    {
        string src = SourceRoot();
        string plans = Path.Combine(Path.GetDirectoryName(src)!, "docs", "plans");
        HashSet<string> existing = Directory.GetDirectories(plans).Select(Path.GetFileName).Where(n => n is not null && n != "archives").ToHashSet()!;
        List<string> failures = [];
        foreach ((string table, IReadOnlyDictionary<string, string> entries) in FrontiereClientScenarios.ExceptionTables())
            foreach ((string key, string reason) in entries)
            {
                Match m = PlanTag.Match(reason);
                bool planned = m.Success && (m.Groups[1].Success ? existing.Contains(m.Groups[1].Value) : existing.Any(p => p.StartsWith(m.Groups[2].Value + "-", StringComparison.Ordinal)));
                if (!planned) failures.Add($"{table}[{key}]");
            }
        Require(failures.Count == 0, $"{failures.Count} exception(s) sans plan : {string.Join(", ", failures.Take(20))}");
    }

    /// <summary>Adaptateur natif : ne référence que le contrat (et la BCL), garde ses 60 exports rg_*, et la racine native seule le relie à l'hôte.</summary>
    public static void VerifyNative()
    {
        Assembly native = typeof(RacingGame.Host.Native.NativeHostFactory).Assembly;
        string[] referenced = native.GetReferencedAssemblies().Select(a => a.Name ?? "").Where(n => n.StartsWith("RacingGame.", StringComparison.Ordinal)).ToArray();
        Require(referenced.All(n => n == ContractName), $"l'adaptateur référence {string.Join(",", referenced)} au lieu du seul contrat");
        string[] exports = SafeTypes(native).SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
            .Select(m => m.GetCustomAttribute<System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute>()?.EntryPoint)
            .Where(e => e is not null).Select(e => e!).Order(StringComparer.Ordinal).ToArray();
        Require(exports.Length == 60 && exports.All(e => e.StartsWith("rg_", StringComparison.Ordinal)) && exports.Distinct().Count() == exports.Length,
            $"{exports.Length} export(s) rg_* (60 attendus)");
        string root = File.ReadAllText(Path.Combine(SourceRoot(), "RacingGame.Composition.Native", "RacingGame.Composition.Native.csproj"));
        Require(root.Contains("TrimmerRootAssembly Include=\"RacingGame.Host.Native\"", StringComparison.Ordinal) && root.Contains("<PublishAot>true</PublishAot>", StringComparison.Ordinal),
            "la racine native doit publier en NativeAOT et garder les exports de l'adaptateur");
    }

    public static void VerifyConstants()
    {
        // Les constantes du contrat sont des copies des valeurs du cœur : toute dérive échoue ici.
        List<string> diffs = [];
        void Same<T>(string name, T contract, T core) where T : IEquatable<T> { if (!contract.Equals(core)) diffs.Add($"{name} : contrat {contract}, cœur {core}"); }
        Same("MaxUnderpasses", RacingGame.Host.SceneConstants.MaxUnderpasses, RacingGame.Host.SceneRules.MaxUnderpasses);
        Same("RibbonCellMeters", RacingGame.Host.SceneConstants.RibbonCellMeters, RacingGame.Host.SceneRules.RibbonCellMeters);
        Same("RibbonLiftMeters", RacingGame.Host.SceneConstants.RibbonLiftMeters, RacingGame.Host.SceneRules.RibbonLiftMeters);
        Same("MinJointMeshMeters", RacingGame.Host.SceneConstants.MinJointMeshMeters, RacingGame.Host.SceneRules.MinJointMeshMeters);
        Same("TracksideCellMeters", RacingGame.Host.SceneConstants.TracksideCellMeters, RacingGame.Host.SceneRules.TracksideCellMeters);
        Same("TracksideNearLodMeters", RacingGame.Host.SceneConstants.TracksideNearLodMeters, RacingGame.Host.SceneRules.TracksideNearLodMeters);
        Same("TracksideFarLodMeters", RacingGame.Host.SceneConstants.TracksideFarLodMeters, RacingGame.Host.SceneRules.TracksideFarLodMeters);
        Same("VergeTexels", RacingGame.Host.SceneConstants.VergeTexels, RacingGame.Host.SceneRules.VergeTexels);
        Same("VergeTexelMeters", RacingGame.Host.SceneConstants.VergeTexelMeters, RacingGame.Host.SceneRules.VergeTexelMeters);
        Same("VergeMaxMeters", RacingGame.Host.SceneConstants.VergeMaxMeters, RacingGame.Host.SceneRules.VergeMaxMeters);
        Same("VergeWindowMeters", RacingGame.Host.SceneConstants.VergeWindowMeters, RacingGame.Host.SceneRules.VergeWindowMeters);
        Same("GrassTexelMeters", RacingGame.Host.SceneConstants.GrassTexelMeters, RacingGame.Host.GrassDamageGrid.TexelMeters);
        Same("RutTexelMeters", RacingGame.Host.SceneConstants.RutTexelMeters, RacingGame.Host.SoilRutGrid.TexelMeters);
        Same("WakeMaxCars", RacingGame.Host.SceneConstants.WakeMaxCars, RacingGame.Host.WakeSelector.MaxCars);
        Same("WakeMinSpeedMps", RacingGame.Host.SceneConstants.WakeMinSpeedMps, RacingGame.Host.WakeSelector.MinSpeedMps);
        Same("FfbTelemetryCapacity", RacingGame.Host.HostBufferLimits.FfbTelemetryCapacity, RacingGame.Host.HostBuffers.FfbTelemetryCapacity);
        Same("GroundFieldTexels", RacingGame.Host.HostBufferLimits.GroundFieldTexels, RacingGame.Host.HostBuffers.GroundFieldTexels);
        Same("SoilRutTexels", RacingGame.Host.HostBufferLimits.SoilRutTexels, RacingGame.Host.HostBuffers.SoilRutTexels);
        Require(diffs.Count == 0, string.Join(" ; ", diffs));
    }

    private static Assembly LoadContract()
    {
        Assembly? found = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == ContractName);
        if (found is not null) return found;
        foreach (AssemblyName n in typeof(RacingGame.Host.GameHost).Assembly.GetReferencedAssemblies())
            if (n.Name == ContractName) return Assembly.Load(n);
        throw new InvalidOperationException("projet absent : " + ContractName + " (assemblage non référencé par l'hôte)");
    }

    private static Assembly LoadLauncherContract() => typeof(RacingGame.Host.ILauncherFactory).Assembly;

    private static IEnumerable<Type> SafeTypes(Assembly a)
    {
        try { return a.GetTypes(); } catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t is not null)!; }
    }

    private static bool IsRecordClass(Type t) => t.IsClass && t.GetMethod("<Clone>$", BindingFlags.Public | BindingFlags.Instance) is not null;

    private static bool IsRecordSynthesised(string name) =>
        name is "Equals" or "GetHashCode" or "ToString" or "PrintMembers" or "Deconstruct" or "<Clone>$" or "GetEqualityContract";

    private static bool IsAllowedClosure(string project, string reference, string[] want) =>
        want.Contains(reference) || reference == ContractName;

    private static string[] DirectReferences(string csproj) =>
        XDocument.Load(csproj).Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(((string)r.Attribute("Include")!).Replace('\\', '/'))).ToArray();

    private static HashSet<string> Closure(string project, Dictionary<string, string> paths)
    {
        HashSet<string> seen = [];
        Stack<string> todo = new([project]);
        while (todo.Count > 0)
        {
            string p = todo.Pop();
            if (!seen.Add(p) || !paths.TryGetValue(p, out string? file) || !File.Exists(file)) continue;
            foreach (string d in DirectReferences(file)) todo.Push(d);
        }
        return seen;
    }

    private static string SourceRoot([CallerFilePath] string source = "")
    {
        string beside = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source) ?? "", ".."));
        if (File.Exists(Path.Combine(beside, "RacingGame.Physics", "RacingGame.Physics.csproj"))) return beside;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "src", "RacingGame.Physics", "RacingGame.Physics.csproj")))
                return Path.Combine(dir.FullName, "src");
        throw new InvalidOperationException("sources introuvables : le contrôle du contrat lit src/");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
