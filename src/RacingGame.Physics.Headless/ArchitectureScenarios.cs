using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

/// <summary>
/// Architecture rules of docs/ARCHITECTURE.md (section « Règles ») checked on the sources and the built assemblies:
/// project graph, SDK and packages, native calls, InternalsVisibleTo, solver ↔ presentation direction inside
/// RacingGame.Physics, file size. Changing a rule means changing the table here and the document together.
/// </summary>
internal static class ArchitectureScenarios
{
    // Références (ensemble exact) et paquets de chaque projet de src/ : src/ProjectGraph.props, aussi lu au build (RG0001).
    private static readonly Dictionary<string, (string[] References, string[] Packages)> Graph =
        XDocument.Load(Path.Combine(SourceRoot(), "ProjectGraph.props")).Descendants("RgProject").ToDictionary(
            p => (string)p.Attribute("Include")!, p => (Names(p, "References"), Names(p, "Packages")));

    private static string[] Names(XElement project, string attribute) =>
        ((string?)project.Attribute(attribute) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private const string Headless = "RacingGame.Physics.Headless";

    // Compiler plug-in (netstandard2.0): loaded by the compiler only, never referenced, loaded or published by the game.
    private const string Analyzers = "RacingGame.Analyzers";

    // Assemblies whose IL is analysed: production and the headless runner. Composition.Native is a NativeAOT root published on its own
    // (nothing references it, so it is not in the output folder; its module initializer would also install the native factory at load).
    private static List<Assembly> LoadAssemblies() =>
        Graph.Keys.Where(name => name is not "RacingGame.Client.Godot" and not "RacingGame.Audio.Fmod" and not "RacingGame.Launcher" and not "RacingGame.Composition.Native" and not Analyzers)
            .Select(name => Assembly.Load(new AssemblyName(name))).ToList();

    public static void Verify()
    {
        string src = SourceRoot();
        VerifyProjects(src);
        VerifyPhysicsDirection(Assembly.Load(new AssemblyName("RacingGame.Physics")));
        VerifyClientComposition(src);
        VerifyGodotResolverException(src);
    }

    // G2 : seule exception, NativeLibrary.SetDllImportResolver pour le projet Godot (RG2010 refuse son écriture à la main) : la liste Godot
    // interdit tous les autres membres de NativeLibrary.
    private const string ResolverException = "SetDllImportResolver";

    private static void VerifyGodotResolverException(string src)
    {
        const string Prefix = "M:System.Runtime.InteropServices.NativeLibrary.";
        string[] banned = File.ReadAllLines(Path.Combine(src, "BannedSymbols.Godot.txt")).Where(l => l.Length > 0)
            .Select(l => l.Split(';')[0]).ToArray();
        Require(banned.All(l => l.StartsWith(Prefix, StringComparison.Ordinal)), "BannedSymbols.Godot.txt ne liste que des membres de NativeLibrary");
        string[] listed = banned.Select(l => l[Prefix.Length..].Split('(')[0]).Order(StringComparer.Ordinal).ToArray();
        string[] expected = typeof(System.Runtime.InteropServices.NativeLibrary)
            .GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
            .Select(m => m.Name).Where(name => name != ResolverException).Order(StringComparer.Ordinal).ToArray();
        Require(listed.SequenceEqual(expected),
            $"BannedSymbols.Godot.txt interdit [{string.Join(", ", listed)}], attendu [{string.Join(", ", expected)}]");
        Require(File.ReadAllLines(Path.Combine(src, "BannedSymbols.NativeLibrary.txt"))
                .Any(l => l.StartsWith("T:System.Runtime.InteropServices.NativeLibrary;", StringComparison.Ordinal)),
            "BannedSymbols.NativeLibrary.txt n'interdit plus le type NativeLibrary aux autres clients");
    }

    private static void VerifyProjects(string src)
    {
        var found = Directory.GetFiles(src, "*.csproj", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path)).ToDictionary(path => Path.GetFileNameWithoutExtension(path));
        Require(found.Keys.Order().SequenceEqual(Graph.Keys.Order()),
            $"projets de src/ ({string.Join(", ", found.Keys.Order())}) différents de ceux de ProjectGraph.props");
        foreach ((string name, string path) in found)
        {
            XDocument project = XDocument.Load(path);
            string[] references = project.Descendants("ProjectReference")
                .Select(r => Path.GetFileNameWithoutExtension((string)r.Attribute("Include")!.Value.Replace('\\', '/'))).Order().ToArray();
            Require(references.SequenceEqual(Graph[name].References.Order()),
                $"{name} référence [{string.Join(", ", references)}], attendu [{string.Join(", ", Graph[name].References)}]");
            Require(project.Descendants("PackageReference").All(p => Graph[name].Packages.Contains((string?)p.Attribute("Include")))
                && !project.Descendants("Reference").Any(),
                $"{name} déclare une référence binaire ou un paquet absent de ProjectGraph.props");
        }
    }

    // The solver (root namespace, Contracts, Track, Threading) only uses presentation data (structs, enums), never a
    // presentation engine (class); Presentation and Dashboard never reach the solver or its internal components.
    // An internal solver component (*Model, Simulation/) never reaches its orchestrator VehicleSimulator.
    private static void VerifyPhysicsDirection(Assembly physics)
    {
        static bool IsPresentation(string? ns) => ns is "RacingGame.Physics.Presentation" or "RacingGame.Physics.Dashboard";
        static bool IsSolver(string? ns) => ns is "RacingGame.Physics" or "RacingGame.Physics.Contracts" or "RacingGame.Physics.Track" or "RacingGame.Physics.Threading";
        Type simulator = physics.GetType("RacingGame.Physics.VehicleSimulator", throwOnError: true)!;
        int components = 0;
        foreach (Type type in physics.GetTypes())
        {
            Type outer = type;
            while (outer.DeclaringType is { } parent) outer = parent;
            bool component = outer.Namespace == "RacingGame.Physics" && !outer.IsVisible && outer.Name.EndsWith("Model");
            if (component && outer == type) components++;
            foreach (MethodBase method in Bodies(type))
            foreach (Type used in ReferencedTypes(method))
            {
                if (component)
                    Require(used != simulator, $"le composant {outer.Name} ({method.Name}) référence VehicleSimulator");
                Check(type, method, used);
            }
        }
        Require(components >= 5, $"{components} composants internes *Model trouvés, au moins 5 attendus (contrôle inopérant)");

        void Check(Type type, MethodBase method, Type used)
        {
            if (IsSolver(type.Namespace) && IsPresentation(used.Namespace))
                Require(used.IsValueType, $"le solveur ({type.Name}.{method.Name}) appelle le moteur de présentation {used.Name}");
            if (IsPresentation(type.Namespace))
                Require(used != simulator && !(used.Namespace == "RacingGame.Physics" && !used.IsVisible),
                    $"la présentation ({type.Name}.{method.Name}) atteint le solveur ({used.Name})");
        }
    }

    // The client assembles nothing: session composition, the physics loop, stage and vehicle loading and the audio
    // runtime live in RacingGame.Host. Text search, comments included (as VerifyCoordinateConversions).
    private static readonly string[] CompositionTerms = ["SessionComposer", "RealtimePhysicsLoop", "StagePackage.Read", "VehicleConfigLoader", "new AudioRuntime"];

    private static void VerifyClientComposition(string src)
    {
        List<string> hits = [];
        foreach (string path in Directory.GetFiles(Path.Combine(src, "clients", "RacingGame.Client.Godot"), "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(path)) continue;
            string relative = Path.GetRelativePath(src, path).Replace('\\', '/');
            string[] lines = File.ReadAllLines(path);
            foreach (string term in CompositionTerms)
                if (lines.Any(line => line.Contains(term, StringComparison.Ordinal)))
                    hits.Add($"{relative} : composition hors de RacingGame.Host ({term})");
        }
        Require(hits.Count == 0, string.Join(" ; ", hits.Distinct()));
    }

    // ---- determinism ------------------------------------------------------------------------------------------

    // Assemblies (name) or types (full name; nested and compiler-generated types inherit from their enclosing type)
    // allowed to read the wall clock, wait, draw unseeded randomness or depend on the culture. Only real production
    // adapters, tools outside the suite and benches, each listed (no rule on names): the type of a blocking check is never
    // listed, its bench code goes in a bench type added here. Host and Controls are listed type by type, never as assemblies.
    private static readonly Dictionary<string, string> DeterminismAdapters = new()
    {
        ["RacingGame.Physics.Headless.SuiteRunner"] = "lanceur : durées affichées, ordre de lancement, délai de garde",
        ["RacingGame.Physics.Headless.HeadlessEnvironment"] = "banc : fixe la culture, attente avec délai de garde",
        ["RacingGame.Physics.Headless.VirtualClock"] = "banc : horloge virtuelle",
        ["RacingGame.Physics.Headless.SteppingClock"] = "banc : horloge à pas fixe",
        ["RacingGame.Physics.Headless.DrainageMapTool"] = "outil hors suite (--build-drainage-map)",
        ["RacingGame.Physics.Headless.CostBench"] = "banc : coût des pas",
        ["RacingGame.Physics.Headless.BirdBench"] = "banc : coût des oiseaux",
        ["RacingGame.Physics.Headless.FfbPhysicsBenchmark"] = "banc : coût du retour de force",
        ["RacingGame.Physics.Headless.FfbRateBench"] = "banc : cadences physique et FFB tenues",
        ["RacingGame.Physics.Headless.FfbRealtimeCadenceBenchmark"] = "banc : cadence FFB en temps réel",
        ["RacingGame.Physics.Headless.InfoTimingBench"] = "banc : durée affichée sur ligne ~ par un contrôle bloquant, jamais jugée",
        ["RacingGame.Physics.Headless.PilotAxisDelayBench"] = "banc : retard des axes",
        ["RacingGame.Physics.Headless.RealtimeBench"] = "banc : boucle temps réel",
        ["RacingGame.Physics.Headless.TracksideBench"] = "banc : cadence et coût du choc de l'étude bord de piste",
        ["RacingGame.Audio"] = "production : moteur audio temps réel",
        ["RacingGame.Audio.Fmod"] = "production : adaptateur FMOD",
        ["RacingGame.Launcher"] = "production : application de lancement",
        ["RacingGame.Controls.AtomicJsonFile"] = "production : nom du fichier temporaire d'une écriture atomique",
        ["RacingGame.Controls.ControlProfile"] = "production : identifiant aléatoire d'un nouveau profil",
        ["RacingGame.Controls.ForceFeedbackRuntime"] = "production : sortie FFB temps réel, horloge d'essai injectable",
        ["RacingGame.Controls.DirectInput.DirectInputDevices+Device"] = "production : périphérique DirectInput",
        ["RacingGame.Controls.DirectInput.DirectInputWheelService"] = "production : adaptateur DirectInput temps réel",
        ["RacingGame.Host.ControlsService"] = "production : commandes de l'hôte, horloge réelle par défaut, injectable",
        ["RacingGame.Host.EngineSession"] = "production : processus du jeu lancé par le launcher",
        ["RacingGame.Host.GameHost"] = "production : hôte, horloge réelle par défaut, injectable",
        ["RacingGame.Host.UserDataLock"] = "production : nouvel essai du verrou entre processus",
        ["RacingGame.Host.Native.NativeHost"] = "production : API native de l'hôte, horloge réelle par défaut, injectable",
        ["RacingGame.Session.MonotonicDeadlineWaiter"] = "production : attente d'échéance du système",
        ["RacingGame.Session.CadenceTimer"] = "production : minuterie précise du système",
        ["RacingGame.Session.RealtimePhysicsLoop"] = "production : boucle temps réel, horloge injectable",
        ["RacingGame.Session.PhysicsSession"] = "production : session temps réel et travailleurs des adversaires, horloge injectable",
        ["RacingGame.Session.Driving.ConfiguredDriver"] = "production : TimeProvider.System par défaut, injectable",
        ["RacingGame.AI.OptimalLapSearch"] = "production : budget en durée, horloge injectable",
    };

    private static readonly HashSet<string> RefusedMembers =
    [
        "System.Diagnostics.Stopwatch.GetTimestamp", "System.Diagnostics.Stopwatch.StartNew",
        "System.Diagnostics.Stopwatch.GetElapsedTime", "System.Diagnostics.Stopwatch..ctor",
        "System.DateTime.get_Now", "System.DateTime.get_UtcNow", "System.DateTimeOffset.get_Now", "System.DateTimeOffset.get_UtcNow",
        "System.Environment.get_TickCount", "System.Environment.get_TickCount64", "System.TimeProvider.get_System",
        "System.Threading.Thread.Sleep", "System.Threading.Tasks.Task.Delay", "System.Threading.SpinWait.SpinUntil",
        "System.Random.get_Shared", "System.Guid.NewGuid",
        "System.Globalization.CultureInfo.get_CurrentCulture", "System.Globalization.CultureInfo.get_CurrentUICulture",
    ];

    public static void VerifyDeterminism()
    {
        List<Assembly> assemblies = LoadAssemblies();
        SortedSet<string> violations = new(StringComparer.Ordinal);
        HashSet<string> declared = [];
        foreach (Assembly assembly in assemblies)
        {
            declared.Add(assembly.GetName().Name!);
            foreach (Type type in assembly.GetTypes())
            {
                declared.Add(type.FullName!);
                if (IsDeterminismExempt(type)) continue;
                foreach (MethodBase method in Bodies(type))
                {
                    List<MethodBase> called = Operands(method).OfType<MethodBase>().ToList();
                    // Guid.NewGuid included: a check names its temporary files with HeadlessEnvironment.UniqueName.
                    foreach (MethodBase member in called)
                        if (IsRefused(member))
                            violations.Add($"{Origin(type, method)} → {member.DeclaringType!.Name}.{member.Name}");
                }
            }
        }
        // Assemblies not loaded here (Audio.Fmod, Launcher) are checked against the project table.
        string[] missing = DeterminismAdapters.Keys.Where(name => !declared.Contains(name) && !Graph.ContainsKey(name)).ToArray();
        Require(missing.Length == 0, "DeterminismAdapters : entrées sans type ni assemblée : " + string.Join(", ", missing));
        Require(violations.Count == 0, $"{violations.Count} appel(s) non déterministe(s) hors bancs et adaptateurs déclarés : " + string.Join(" ; ", violations));
    }

    private static bool IsDeterminismExempt(Type type)
    {
        if (DeterminismAdapters.ContainsKey(type.Assembly.GetName().Name!)) return true;
        for (Type? t = type; t is not null; t = t.DeclaringType)
            if (DeterminismAdapters.ContainsKey(t.FullName!)) return true;
        return false;
    }

    private static bool IsRefused(MethodBase member)
    {
        Type? owner = member.DeclaringType;
        if (owner is null) return false;
        if (RefusedMembers.Contains($"{owner.FullName}.{member.Name}")) return true;
        ParameterInfo[] parameters = member.GetParameters();
        if (owner == typeof(Random)) return member is ConstructorInfo && parameters.Length == 0;
        if (owner == typeof(double) || owner == typeof(float) || owner == typeof(decimal))
            return member.Name is "Parse" or "TryParse" && parameters.All(p => p.ParameterType != typeof(IFormatProvider));
        if (owner == typeof(Convert))
            return member.Name is "ToDouble" or "ToSingle" && parameters.Length == 1 && parameters[0].ParameterType == typeof(string);
        return owner == typeof(string) && member.Name is "ToLower" or "ToUpper" && parameters.Length == 0;
    }

    // Source type and method of a body: lambdas, local functions and state machines carry them in their generated names.
    private static string Origin(Type type, MethodBase method)
    {
        Match generated = GeneratedName.Match(method.Name);
        string? name = generated.Success ? generated.Groups[1].Value : null;
        Type owner = type;
        while (owner.Name.StartsWith('<') && owner.DeclaringType is { } parent)
        {
            Match machine = GeneratedName.Match(owner.Name);
            if (machine.Success) name ??= machine.Groups[1].Value;
            owner = parent;
        }
        return $"{owner.Name}.{name ?? method.Name}";
    }

    private static readonly Regex GeneratedName = new(@"^<([^<>]+)>");

    // ---- helpers ----------------------------------------------------------------------------------------------

    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance |
        BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static IEnumerable<MethodBase> Bodies(Type type) =>
        type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared));

    private static readonly OpCode[] OneByte = new OpCode[0x100], TwoByte = new OpCode[0x100];

    static ArchitectureScenarios()
    {
        foreach (FieldInfo field in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            var code = (OpCode)field.GetValue(null)!;
            ushort value = (ushort)code.Value;
            if (value < 0x100) OneByte[value] = code;
            else if ((value & 0xff00) == 0xfe00) TwoByte[value & 0xff] = code;
        }
    }

    // Types whose members or tokens appear in the IL of a method (calls, field accesses, newobj, ldtoken, casts).
    private static IEnumerable<Type> ReferencedTypes(MethodBase method)
    {
        foreach (MemberInfo member in Operands(method))
        {
            Type? type = member as Type ?? member.DeclaringType;
            while (type is { HasElementType: true }) type = type.GetElementType();
            if (type is not null) yield return type;
        }
    }

    // Members and types named by the IL operands of a method.
    private static List<MemberInfo> Operands(MethodBase method)
    {
        List<MemberInfo> members = [];
        byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null) return members;
        Type[]? typeArguments = method.DeclaringType is { IsGenericType: true } owner ? owner.GetGenericArguments() : null;
        Type[]? methodArguments = method.IsGenericMethod ? method.GetGenericArguments() : null;
        for (int i = 0; i < il.Length;)
        {
            OpCode code = il[i] == 0xFE ? TwoByte[il[++i]] : OneByte[il[i]];
            i++;
            switch (code.OperandType)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar: i += 1; break;
                case OperandType.InlineVar: i += 2; break;
                case OperandType.InlineI8 or OperandType.InlineR: i += 8; break;
                case OperandType.InlineSwitch: i += 4 + 4 * BitConverter.ToInt32(il, i); break;
                case OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok:
                    if (Resolve(method.Module, BitConverter.ToInt32(il, i), typeArguments, methodArguments) is { } member) members.Add(member);
                    i += 4;
                    break;
                default: i += 4; break;
            }
        }
        return members;
    }

    private static MemberInfo? Resolve(Module module, int token, Type[]? typeArguments, Type[]? methodArguments)
    {
        try { return module.ResolveMember(token, typeArguments, methodArguments); }
        catch (ArgumentException) { return null; }
    }

    private static bool IsBuildOutput(string path)
    {
        string normalized = path.Replace('\\', '/');
        return normalized.Contains("/obj/") || normalized.Contains("/bin/") || normalized.Contains("/.godot/");
    }

    private static string SourceRoot([CallerFilePath] string source = "")
    {
        string beside = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source) ?? "", ".."));
        if (File.Exists(Path.Combine(beside, "RacingGame.Physics", "RacingGame.Physics.csproj"))) return beside;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "src", "RacingGame.Physics", "RacingGame.Physics.csproj")))
                return Path.Combine(dir.FullName, "src");
        throw new InvalidOperationException("sources introuvables : le contrôle d’architecture lit src/");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
