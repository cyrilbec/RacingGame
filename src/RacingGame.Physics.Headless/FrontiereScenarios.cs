using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

/// <summary>
/// Client boundary ratchet (docs/plans/22-frameview-unique/contrat-frontiere.md): the client only reaches the host
/// through RacingGame.Host. Direct accesses to the forbidden projects are tolerated only when listed in
/// frontiere-acces.txt, a list that only shrinks; the client project references are compared to a constant set.
/// </summary>
internal static class FrontiereScenarios
{
    // Client project references (prompt 18): Physics, Session and Frontend are gone; Controls and ForceFeedback stay until plan 23.
    private static readonly string[] ExpectedReferences =
    [
        "RacingGame.Controls", "RacingGame.Controls.DirectInput",
        "RacingGame.ForceFeedback", "RacingGame.Host",
    ];

    // Forbidden project tokens (namespaces and qualified names, comments included). Sub-projects count under their parent.
    private static readonly Regex Token = new(@"RacingGame\.(Physics|Session|Frontend|Controls|ForceFeedback|Audio)\b");

    // Tokens refused even when listed (prompt 18): the strict projects.
    private static readonly string[] Strict = ["Physics", "Session", "Frontend"];

    private const string AccessFile = "frontiere-acces.txt";

    public static void VerifyAccess()
    {
        VerifyCompare();
        VerifyAccess(SourceRoot());
    }

    public static void VerifyReferences() => VerifyReferences(SourceRoot());

    /// <summary>Pure comparison of the measured accesses against the tolerated list: any difference is a failure.</summary>
    internal static string? Compare(IReadOnlySet<string> actual, IReadOnlySet<string> allowed)
    {
        string[] added = actual.Where(line => !allowed.Contains(line)).Order(StringComparer.Ordinal).ToArray();
        if (added.Length > 0) return $"nouvelle adhérence : {string.Join(", ", added)}";
        string[] stale = allowed.Where(line => !actual.Contains(line)).Order(StringComparer.Ordinal).ToArray();
        if (stale.Length > 0) return $"retirer la ligne de {AccessFile} : {string.Join(", ", stale)}";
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
        string client = Path.Combine(src, "RacingGame.Client");
        HashSet<string> actual = new(StringComparer.Ordinal);
        foreach (string path in Directory.GetFiles(client, "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(path)) continue;
            string relative = Path.GetRelativePath(client, path).Replace('\\', '/');
            foreach (Match match in Token.Matches(File.ReadAllText(path)))
                actual.Add($"{relative}|{match.Groups[1].Value}");
        }
        string listPath = Path.Combine(src, "RacingGame.Physics.Headless", AccessFile);
        Require(File.Exists(listPath), $"{AccessFile} absent ({listPath})");
        HashSet<string> allowed = File.ReadAllLines(listPath).Select(line => line.Trim()).Where(line => line.Length > 0).ToHashSet(StringComparer.Ordinal);
        string[] strict = actual.Concat(allowed).Where(line => Strict.Contains(line[(line.LastIndexOf('|') + 1)..])).Distinct().Order(StringComparer.Ordinal).ToArray();
        Require(strict.Length == 0, $"accès directs du client à Physics, Session ou Frontend (refusés même listés) : {string.Join(", ", strict)}");
        string? failure = Compare(actual, allowed);
        Require(failure is null, $"accès directs du client : {failure}");
    }

    private static void VerifyReferences(string src)
    {
        XDocument project = XDocument.Load(Path.Combine(src, "RacingGame.Client", "RacingGame.Client.csproj"));
        string[] references = project.Descendants("ProjectReference")
            .Select(r => Path.GetFileNameWithoutExtension(((string)r.Attribute("Include")!).Replace('\\', '/'))).Order(StringComparer.Ordinal).ToArray();
        Require(references.SequenceEqual(ExpectedReferences.Order(StringComparer.Ordinal)),
            $"références du client [{string.Join(", ", references)}], attendu [{string.Join(", ", ExpectedReferences)}]");
    }

    public static void VerifyLauncher() => VerifyLauncher(SourceRoot());

    // Launcher boundary (contrat-launcher.md): no project token, no native call, no process start; Host is the only reference.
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
        Require(references.SequenceEqual(["RacingGame.Host"]), $"références du launcher [{string.Join(", ", references)}], attendu [RacingGame.Host]");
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
