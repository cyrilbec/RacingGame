using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

/// <summary>
/// Client boundary ratchet: the client only reaches the host
/// through RacingGame.Host. No direct access to the forbidden projects is tolerated (the tolerated list is gone);
/// the client project references are compared to a constant set.
/// </summary>
internal static class FrontiereScenarios
{
    // Client project references: the host contract and the common loader only (plans 77 and 78).
    private static readonly string[] ExpectedReferences = ["RacingGame.Host.Contract", "RacingGame.Host.Loader"];

    private static readonly string[] ExpectedLauncherReferences = ["RacingGame.Host.Contract", "RacingGame.Host.Contract.Launcher", "RacingGame.Host.Loader"];

    // Forbidden project tokens (namespaces and qualified names, comments included). Sub-projects count under their parent.
    private static readonly Regex Token = new(@"RacingGame\.(Physics|Session|Frontend|Controls|ForceFeedback|Audio)\b");

    private static readonly IReadOnlySet<string> NoAccess = new HashSet<string>(StringComparer.Ordinal);

    public static void VerifyAccess()
    {
        VerifyCompare();
        VerifyAccess(SourceRoot());
    }

    public static void VerifyReferences() => VerifyReferences(SourceRoot());

    /// <summary>Pure comparison of the measured accesses against the tolerated set: any difference is a failure.</summary>
    internal static string? Compare(IReadOnlySet<string> actual, IReadOnlySet<string> allowed)
    {
        string[] added = actual.Where(line => !allowed.Contains(line)).Order(StringComparer.Ordinal).ToArray();
        if (added.Length > 0) return $"nouvelle adhérence : {string.Join(", ", added)}";
        string[] stale = allowed.Where(line => !actual.Contains(line)).Order(StringComparer.Ordinal).ToArray();
        if (stale.Length > 0) return $"retirer la ligne de la liste tolérée : {string.Join(", ", stale)}";
        return null;
    }

    private static void VerifyCompare()
    {
        HashSet<string> a = ["A.cs|Physics", "B.cs|Audio"];
        Require(Compare(a, new HashSet<string>(a)) is null, "ensembles égaux : succès attendu");
        Require(Compare(new HashSet<string>(), new HashSet<string>()) is null, "ensembles vides : succès attendu");
        string? added = Compare(new HashSet<string>(a) { "C.cs|Session" }, a);
        Require(added is not null && added.Contains("nouvelle adhérence") && added.Contains("C.cs|Session"), "ligne nouvelle : échec « nouvelle adhérence » attendu");
        string? stale = Compare(new HashSet<string> { "A.cs|Physics" }, a);
        Require(stale is not null && stale.Contains("retirer la ligne") && stale.Contains("B.cs|Audio"), "ligne en trop : échec « retirer la ligne » attendu");
    }

    private static void VerifyAccess(string src)
    {
        string client = Path.Combine(src, "clients", "RacingGame.Client.Godot");
        HashSet<string> actual = new(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(client, "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(path)) continue;
            string relative = Path.GetRelativePath(client, path).Replace('\\', '/');
            foreach (Match match in Token.Matches(File.ReadAllText(path)))
                actual.Add($"{relative}|{match.Groups[1].Value}");
        }
        string? failure = Compare(actual, NoAccess);
        Require(failure is null, $"accès directs du client : {failure}");
    }

    private static void VerifyReferences(string src)
    {
        XDocument project = XDocument.Load(Path.Combine(src, "clients", "RacingGame.Client.Godot", "RacingGame.Client.Godot.csproj"));
        string[] references = project.Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(((string)r.Attribute("Include")!).Replace('\\', '/'))).Order(StringComparer.Ordinal).ToArray();
        Require(references.SequenceEqual(ExpectedReferences.Order(StringComparer.Ordinal)),
            $"références du client [{string.Join(", ", references)}], attendu [{string.Join(", ", ExpectedReferences)}]");
    }

    public static void VerifyLauncher() => VerifyLauncher(SourceRoot());

    // Launcher boundary: no project token, no native call, no process start; the client contract, the launcher contract and the loader are the only references.
    private static readonly Regex LauncherToken = new(@"RacingGame\.(Physics|Session|Frontend|Controls|ForceFeedback|Audio)|Host\.Native|DllImport|LibraryImport|Process\.Start");

    private static void VerifyLauncher(string src)
    {
        string launcher = Path.Combine(src, "RacingGame.Launcher");
        Require(Directory.Exists(launcher), "src/RacingGame.Launcher absent");
        List<string> hits = [];
        foreach (string path in Directory.GetFiles(launcher, "*.*", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(path) || Path.GetExtension(path) is not (".cs" or ".axaml")) continue;
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
                foreach (Match match in LauncherToken.Matches(lines[i]))
                    hits.Add($"{Path.GetRelativePath(launcher, path).Replace('\\', '/')}:{i + 1} {match.Value}");
        }
        Require(hits.Count == 0, "jetons interdits dans le launcher : " + string.Join(", ", hits));
        XDocument project = XDocument.Load(Path.Combine(launcher, "RacingGame.Launcher.csproj"));
        string[] references = project.Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(((string)r.Attribute("Include")!).Replace('\\', '/'))).ToArray();
        Require(references.Order(StringComparer.Ordinal).SequenceEqual(ExpectedLauncherReferences), $"références du launcher [{string.Join(", ", references)}], attendu [{string.Join(", ", ExpectedLauncherReferences)}]");
    }

    // Client image only: keys and mouse are read only by Controls/ControlsHost.cs; settings,
    // FMOD and the option catalog are never touched by the client.
    private const string KeyOwner = "Controls/ControlsHost.cs";
    private static readonly Regex InputToken = new(@"\b(InputEventKey|InputEventMouse\w*|PhysicalKeycode|Input\.IsPhysicalKeyPressed|Input\.IsKeyPressed)\b");
    private static readonly Regex WriterToken = new(@"\b(AtomicJsonFile|SettingsFile|FmodCoreAudioBackend)\b");
    private static readonly Regex CatalogToken = new(@"\bOptionCatalog\b");

    public static void VerifyImageOnly() => VerifyImageOnly(SourceRoot());

    /// <summary>Forbidden tokens of one client file (relative path with forward slashes), as « token » strings.</summary>
    internal static IEnumerable<string> ImageOnlyHits(string relative, string text)
    {
        if (relative != KeyOwner)
            foreach (Match match in InputToken.Matches(text)) yield return match.Value;
        foreach (Match match in WriterToken.Matches(text)) yield return match.Value;
        foreach (Match match in CatalogToken.Matches(text)) yield return match.Value;
    }

    private static void VerifyImageOnly(string src)
    {
        Require(ImageOnlyHits("Other.cs", "Input.IsKeyPressed(Key.A)").Any(), "jeton de touche hors ControlsHost : échec attendu");
        Require(!ImageOnlyHits(KeyOwner, "Input.IsKeyPressed(Key.A)").Any(), "jeton de touche dans ControlsHost : succès attendu");
        string client = Path.Combine(src, "clients", "RacingGame.Client.Godot");
        List<string> hits = [];
        foreach (string path in Directory.GetFiles(client, "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(path)) continue;
            string relative = Path.GetRelativePath(client, path).Replace('\\', '/');
            foreach (string token in ImageOnlyHits(relative, File.ReadAllText(path))) hits.Add($"{relative} {token}");
        }
        Require(hits.Count == 0, "le client ne fait pas qu'afficher et transmettre : " + string.Join(", ", hits.Distinct()));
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
        throw new InvalidOperationException("sources introuvables : le contrôle de frontière lit src/");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
