using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Preuves des garde-fous de compilation (plan 78, contrat-gardes.md) : chaque cas copie les projets de src/ dans un dossier
/// temporaire, y viole une règle, et exige que le build échoue avec le diagnostic attendu ; les témoins, non modifiés, réussissent.
/// Les fichiers communs de src/ (Directory.Build.*, ProjectGraph.props, listes, dettes) et les projets sont recopiés à chaque
/// passage : un garde-fou doit donc vivre sous src/ (analyseur et générateur d'en-tête compris, dans un dossier RacingGame.*).
/// </summary>
internal static class GardeFousScenarios
{
    private const string Contract = "RacingGame.Host.Contract";
    private const string Native = "RacingGame.Host.Native";
    private const string Probe = "clients/RacingGame.Client.Probe";
    private const string Godot = "clients/RacingGame.Client.Godot";

    /// <param name="Code">Diagnostic attendu ; null : témoin, le build doit réussir.</param>
    /// <param name="Mutate">Reçoit le dossier src/ temporaire.</param>
    /// <param name="Fragments">Chacun doit figurer sur une ligne d'erreur portant le code (élément fautif nommé).</param>
    private sealed record Case(string Name, string? Code, string Project, Action<string>? Mutate = null, params string[] Fragments);

    // Une entrée par symbole interdit de G2 (contrat) : chacun dans son fichier, qui doit être signalé.
    private static readonly (string File, string Member)[] Banned =
    [
        ("InterditAssembly", "public static object M() => System.Reflection.Assembly.LoadFrom(\"x\");"),
        ("InterditGetType", "public static object? M() => System.Type.GetType(\"x\");"),
        ("InterditActivator", "public static object? M() => System.Activator.CreateInstance(typeof(object));"),
        ("InterditLoadContext", "public static object M() => System.Runtime.Loader.AssemblyLoadContext.Default;"),
        ("InterditNativeLibrary", "public static nint M() => System.Runtime.InteropServices.NativeLibrary.Load(\"x\");"),
        ("InterditDllImport", "[System.Runtime.InteropServices.DllImport(\"x\")] public static extern void M();"),
        ("InterditLibraryImport", "[System.Runtime.InteropServices.LibraryImport(\"x\")] public static partial void M();"),
        ("InterditFile", "public static bool M() => System.IO.File.Exists(\"x\");"),
        ("InterditDirectory", "public static bool M() => System.IO.Directory.Exists(\"x\");"),
        ("InterditFileStream", "public static object M() => new System.IO.FileStream(\"x\", System.IO.FileMode.Open);"),
        // Exception du seul projet Godot : les autres clients gardent le type entier interdit.
        ("InterditResolver", "public static void M() => System.Runtime.InteropServices.NativeLibrary.SetDllImportResolver(typeof(object).Assembly, null!);"),
    ];

    private const string Library = "System.Runtime.InteropServices.NativeLibrary.";

    // Tout NativeLibrary sauf SetDllImportResolver (appelé par le code généré du SDK Godot) reste interdit au client Godot.
    private static readonly (string File, string Member)[] BannedGodot =
    [
        ("InterditFile", "public static bool M() => System.IO.File.Exists(\"x\");"),
        ("InterditLoad", $"public static nint M() => {Library}Load(\"x\");"),
        ("InterditLoadAssembly", $"public static nint M() => {Library}Load(\"x\", typeof(object).Assembly, null);"),
        ("InterditTryLoad", $"public static bool M() => {Library}TryLoad(\"x\", out _);"),
        ("InterditTryLoadAssembly", $"public static bool M() => {Library}TryLoad(\"x\", typeof(object).Assembly, null, out _);"),
        ("InterditFree", $"public static void M() => {Library}Free(0);"),
        ("InterditGetExport", $"public static nint M() => {Library}GetExport(0, \"x\");"),
        ("InterditTryGetExport", $"public static bool M() => {Library}TryGetExport(0, \"x\", out _);"),
        ("InterditMainProgram", $"public static nint M() => {Library}GetMainProgramHandle();"),
    ];

    private static IEnumerable<Case> Cases()
    {
        yield return new("témoin client", null, Probe);
        yield return new("témoin natif (contrat, API C, en-têtes)", null, Native);
        yield return new("témoin Godot", null, Godot);

        yield return new("G1 référence interdite", "RG0001", Probe,
            src => AddItem(src, Probe, new XElement("ProjectReference", new XAttribute("Include", @"..\..\RacingGame.Physics\RacingGame.Physics.csproj"))), "RacingGame.Physics");
        yield return new("G1 Reference/HintPath", "RG0001", Probe,
            src => AddItem(src, Probe, new XElement("Reference", new XAttribute("Include", "RgIntrus"), new XElement("HintPath", "RgIntrus.dll"))), "RgIntrus");
        yield return new("G1 Compile hors du projet", "RG0001", Probe, src =>
        {
            Write(src, "Dehors/RgDehors.cs", "public static class RgDehors { }\n");
            AddItem(src, Probe, new XElement("Compile", new XAttribute("Include", @"..\..\Dehors\RgDehors.cs")));
        }, "RgDehors");
        yield return new("G1 paquet non listé", "RG0001", Probe,
            src => AddItem(src, Probe, new XElement("PackageReference", new XAttribute("Include", "GodotSharp"), new XAttribute("Version", "4.7.2"))), "GodotSharp");
        yield return new("G1 Godot référence interdite", "RG0001", Godot,
            src => AddItem(src, Godot, new XElement("ProjectReference", new XAttribute("Include", @"..\..\RacingGame.Physics\RacingGame.Physics.csproj"))), "RacingGame.Physics");

        yield return new("G2 API interdites (client)", "RS0030", Probe, src =>
        {
            foreach ((string file, string member) in Banned)
                Write(src, $"{Probe}/{file}.cs", $"public static partial class {file} {{ {member} }}\n");
            AddProperty(src, Probe, "AllowUnsafeBlocks", "true");
            // Sans les analyseurs d'élagage du client factice (IL2026, IL2057) : seul G2 doit refuser ces fichiers.
            AddProperty(src, Probe, "IsAotCompatible", "false");
        }, Banned.Select(b => b.File + ".cs").ToArray());
        yield return new("G2 API interdite (Godot)", "RS0030", Godot, src =>
        {
            foreach ((string file, string member) in BannedGodot)
                Write(src, $"{Godot}/{file}.cs", $"public static class {file} {{ {member} }}\n");
        }, BannedGodot.Select(b => b.File + ".cs").ToArray());

        yield return new("G3 membre de contrat sans export", "RG1003", Native,
            src => Write(src, $"{Contract}/RgPreuve.cs", "namespace RacingGame.Host;\n\npublic interface IRgPreuve { void RgSansExport(); }\n"), "RgSansExport");
        // L'export et sa déclaration changent ensemble (G4 reste satisfait) : seul le nom porté par le contrat ne correspond plus.
        yield return new("G3 export renommé", "RG1003", Native, src =>
        {
            foreach (string path in Directory.GetFiles(Path.Combine(src, Native), "Exports*.cs"))
                File.WriteAllText(path, File.ReadAllText(path).Replace("\"rg_host_tick\"", "\"rg_host_tick_renomme\""));
            string header = Path.Combine(src, Native, "include", "rg_host.h");
            File.WriteAllText(header, Regex.Replace(File.ReadAllText(header), @"\brg_host_tick\(", "rg_host_tick_renomme("));
        }, "rg_host_tick");

        yield return new("G4 déclaration sans export", "RG1004", Native, src =>
        {
            string header = Path.Combine(src, Native, "include", "rg_host.h");
            string text = File.ReadAllText(header);
            int at = text.IndexOf("RG_API int32_t rg_last_error", StringComparison.Ordinal);
            Require(at >= 0, "rg_last_error absent de rg_host.h : cas G4 à adapter");
            File.WriteAllText(header, text.Insert(at, "RG_API int32_t rg_declare_sans_export(void);\n"));
        }, "rg_declare_sans_export");
        yield return new("G4 export non déclaré", "RG1004", Native, src => Write(src, $"{Native}/RgPreuve.cs",
            "using System.Runtime.CompilerServices;\nusing System.Runtime.InteropServices;\n\ninternal static class RgPreuve\n{\n"
            + "    [UnmanagedCallersOnly(EntryPoint = \"rg_export_non_declare\", CallConvs = [typeof(CallConvCdecl)])]\n"
            + "    public static int Export() => 0;\n}\n"), "rg_export_non_declare");
        yield return new("G4 rg_frame_view.h différent du généré", "RG0004", Native,
            src => File.AppendAllText(Path.Combine(src, Native, "include", "rg_frame_view.h"), "/* preuve */\n"), "rg_frame_view.h");

        yield return new("G5 logique dans le contrat", "RG1005", Contract,
            src => Write(src, $"{Contract}/RgPreuve.cs", "namespace RacingGame.Host;\n\npublic static class RgLogique { public static int Double(int x) => x * 2; }\n"), "RgLogique");
    }

    public static void Verify()
    {
        string repo = RepositoryRoot();
        using Temporary temp = new();
        List<Case> cases = [.. Cases()];
        string?[] failures = new string?[cases.Count + 3];
        ParallelOptions options = new() { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 2, 8) };
        Parallel.ForEach(Enumerable.Range(0, cases.Count), options, i => failures[i] = Guard(() => Build(repo, Path.Combine(temp.Root, $"c{i}"), cases[i])));
        failures[cases.Count] = Guard(() => UnrealBoundary(repo, Path.Combine(temp.Root, "g6")));
        failures[cases.Count + 1] = Guard(() => ActiveEverywhere(repo, Path.Combine(temp.Root, "g7")));
        failures[cases.Count + 2] = Guard(() => UnrealVocabulary(repo, Path.Combine(temp.Root, "g6v")));

        string[] names = [.. cases.Select(c => c.Code is null ? c.Name : $"{c.Code} {c.Name}"), "G6 frontière Unreal", "G7 garde-fous actifs partout",
            "garde-fous : vocabulaire Unreal"];
        for (int i = 0; i < names.Length; i++)
            Console.WriteLine(failures[i] is null ? $"    OK  {names[i]}" : $"    KO  {names[i]} : {failures[i]}");
        int failed = failures.Count(f => f is not null);
        Require(failed == 0, $"garde-fous : {failed} cas sur {names.Length} en échec : "
            + string.Join(" ; ", names.Where((_, i) => failures[i] is not null)));
    }

    // Une erreur du scénario lui-même (copie, mutation, processus) se lit comme telle, sans masquer les autres cas.
    private static string? Guard(Func<string?> body)
    {
        try { return body(); }
        catch (Exception e) { return $"erreur du scénario : {e.GetType().Name} : {e.Message}"; }
    }

    private static string? Build(string repo, string root, Case c)
    {
        string src = CopyTree(repo, root);
        if (c.Project == Godot) WriteGodotProject(repo, src);
        c.Mutate?.Invoke(src);
        string project = Directory.GetFiles(Path.Combine(src, c.Project), "*.csproj").Single();
        (int exit, string output) = Execute("dotnet", root,
            ["build", project, "-nologo", "-tl:off", "-nodeReuse:false", "--disable-build-servers", "-p:UseSharedCompilation=false"]);
        string[] errors = output.Split('\n').Select(l => l.Trim()).Where(l => Regex.IsMatch(l, @"\berror\b")).Distinct().ToArray();
        string First() => errors.Length == 0 ? output[Math.Max(0, output.Length - 600)..] : string.Join(" | ", errors.Take(3));

        if (c.Code is null) return exit == 0 ? null : $"le témoin doit réussir : {First()}";
        if (exit == 0) return $"diagnostic {c.Code} absent (build réussi)";
        string[] coded = errors.Where(l => Regex.IsMatch(l, $@"\berror {c.Code}\b")).ToArray();
        if (coded.Length == 0) return $"build en échec sans {c.Code} (mauvaise raison) : {First()}";
        string[] unnamed = c.Fragments.Where(f => !coded.Any(l => l.Contains(f, StringComparison.Ordinal))).ToArray();
        return unnamed.Length == 0 ? null : $"{c.Code} ne désigne pas : {string.Join(", ", unnamed)}";
    }

    /// <summary>
    /// G6 : tools/unreal/check-boundary.ps1 -Path &lt;fichier .cpp&gt; contrôle ce fichier à la place des sources du module ;
    /// code 0 s'il est conforme, sinon code différent de 0 et sortie nommant le fichier.
    /// </summary>
    /// <summary>
    /// G6, vocabulaire : tools/unreal/check-boundary.ps1 -DossierUnreal &lt;dossier&gt; compare rg_vocab.py au générateur et à HANDLERS de
    /// rg_look_import.py. Le dossier intact réussit ; une énumération ajoutée sans gestionnaire doit faire échouer le contrôle.
    /// </summary>
    private static string? UnrealVocabulary(string repo, string root)
    {
        string script = Path.Combine(repo, "tools", "unreal", "check-boundary.ps1");
        if (!File.Exists(script)) return "diagnostic absent (tools/unreal/check-boundary.ps1 n'existe pas)";
        string unreal = Path.Combine(repo, "tools", "unreal");
        string intact = Path.Combine(root, "intact"), casse = Path.Combine(root, "sans-gestionnaire");
        Directory.CreateDirectory(intact);
        Directory.CreateDirectory(casse);
        foreach (string name in new[] { "rg_vocab.py", "rg_look_import.py" })
        {
            File.Copy(Path.Combine(unreal, name), Path.Combine(intact, name));
            File.Copy(Path.Combine(unreal, name), Path.Combine(casse, name));
        }
        string vocab = Path.Combine(casse, "rg_vocab.py");
        File.WriteAllText(vocab, File.ReadAllText(vocab).Replace("VOCABULARY = {", "VOCABULARY = {\n    \"Fantome\": (\"Sans\",),", StringComparison.Ordinal));
        List<string> errors = [];
        (int exit, string output) = Execute("powershell", repo, ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-DossierUnreal", intact]);
        if (exit != 0) errors.Add($"dossier intact refusé : {output.Trim()}");
        (exit, output) = Execute("powershell", repo, ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-DossierUnreal", casse]);
        if (exit == 0 || !output.Contains("Fantome.Sans", StringComparison.Ordinal))
            errors.Add("énumération sans gestionnaire non refusée (Fantome.Sans absent de la sortie)");
        return errors.Count == 0 ? null : string.Join(" ; ", errors);
    }

    private static string? UnrealBoundary(string repo, string root)
    {
        string script = Path.Combine(repo, "tools", "unreal", "check-boundary.ps1");
        if (!File.Exists(script)) return "diagnostic absent (tools/unreal/check-boundary.ps1 n'existe pas)";
        const string Strict = "#include \"RacingGameStrict.h\"\n#include \"CoreMinimal.h\"\n";
        (string File, string Text, bool Accepted)[] files =
        [
            ("RgConforme.cpp", Strict + "#include \"rg_host.h\"\n", true),
            ("RgEnteteInterdit.cpp", Strict + "#include \"../../../../RacingGame.Host/Interne.h\"\n", false),
            ("RgLectureContenu.cpp", Strict + "static const TCHAR* Chemin = TEXT(\"content/vehicles/x/vehicle.json\");\n", false),
            ("RgSansStrict.cpp", "#include \"CoreMinimal.h\"\n", false),
        ];
        List<string> errors = [];
        foreach ((string file, string text, bool accepted) in files)
        {
            Write(root, file, text);
            (int exit, string output) = Execute("powershell", repo,
                ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", script, "-Path", Path.Combine(root, file)]);
            if (accepted && exit != 0) errors.Add($"{file} conforme refusé : {output.Trim()}");
            if (!accepted && (exit == 0 || !output.Contains(file, StringComparison.Ordinal))) errors.Add($"{file} non refusé");
        }
        return errors.Count == 0 ? null : string.Join(" ; ", errors);
    }

    /// <summary>
    /// G7 : violations d'un dépôt (src/) : suppression de RG*/RS0030, ImportDirectoryBuild*, fichier de dettes présent
    /// (aucune dette admise). Chaque ligne nomme le fichier fautif.
    /// </summary>
    private static IReadOnlyList<string> Violations(string repositoryRoot)
    {
        List<string> found = [];
        string src = Path.Combine(repositoryRoot, "src");
        if (!Directory.Exists(src)) return found;
        foreach (string file in ProjectFiles(src))
        {
            string relative = Path.GetRelativePath(repositoryRoot, file).Replace('\\', '/');
            string text = File.ReadAllText(file);
            if (Path.GetExtension(file).ToLowerInvariant() == ".cs")
            {
                foreach (Match pragma in Regex.Matches(text, @"#pragma\s+warning\s+disable\b([^\r\n]*)"))
                {
                    string codes = pragma.Groups[1].Value.Split("//")[0];
                    if (codes.Trim().Length == 0 || Regex.IsMatch(codes, @"\b(RG\d{4}|RS0030)\b")) found.Add($"{relative} : {pragma.Value.Trim()}");
                }
                if (Regex.IsMatch(text, @"SuppressMessage\s*\([^\]]*?\b(RG\d{4}|RS0030)\b")) found.Add($"{relative} : SuppressMessage sur RG*/RS0030");
            }
            else
            {
                if (text.Contains("ImportDirectoryBuild", StringComparison.Ordinal)) found.Add($"{relative} : ImportDirectoryBuild*");
                foreach (Match element in Regex.Matches(text, @"<(NoWarn|WarningsNotAsErrors)>([^<]*)</\1>"))
                    if (Regex.IsMatch(element.Groups[2].Value, @"\b(RG\d{4}|RS0030)\b")) found.Add($"{relative} : {element.Groups[1].Value} {element.Groups[2].Value.Trim()}");
            }
        }

        // Plus aucune dette admise : le fichier de dettes n'existe pas.
        if (File.Exists(Path.Combine(src, "garde-fous-dettes.txt")))
            found.Add("src/garde-fous-dettes.txt : fichier de dettes présent (aucune dette admise)");
        return found;
    }

    // Fichiers lus par G7 : projets, Directory.Build.*, sources C#. Hors bin/obj et hors liens (jonctions vers content/).
    private static IEnumerable<string> ProjectFiles(string directory)
    {
        foreach (string file in Directory.GetFiles(directory))
            if (Path.GetExtension(file).ToLowerInvariant() is ".csproj" or ".props" or ".targets" or ".cs") yield return file;
        foreach (DirectoryInfo child in new DirectoryInfo(directory).GetDirectories())
            if (child.Name is not ("bin" or "obj") && !child.Attributes.HasFlag(FileAttributes.ReparsePoint))
                foreach (string file in ProjectFiles(child.FullName)) yield return file;
    }

    private static string? ActiveEverywhere(string repo, string root)
    {
        // Chaînes coupées : G7 lit aussi les sources de ce projet.
        const string Disable = "#pragma warning " + "disable";
        const string Suppress = "Suppress" + "Message";
        const string Plan = "79-hote-calcule-client-applique";
        (string Name, string Path, string Text, string Expected)[] violations =
        [
            ("NoWarn", "src/A/A.csproj", "<Project><PropertyGroup><No" + "Warn>RS0030</No" + "Warn></PropertyGroup></Project>\n", "A.csproj"),
            ("WarningsNotAsErrors", "src/B/B.csproj", "<Project><PropertyGroup><WarningsNot" + "AsErrors>RG0001</WarningsNot" + "AsErrors></PropertyGroup></Project>\n", "B.csproj"),
            ("pragma", "src/C/C.cs", $"{Disable} RG1005\n", "C.cs"),
            (Suppress, "src/D/D.cs", $"[assembly: System.Diagnostics.CodeAnalysis.{Suppress}(\"x\", \"RS0030\")]\n", "D.cs"),
            ("ImportDirectoryBuild", "src/E/E.csproj", "<Project><PropertyGroup><ImportDirectory" + "BuildTargets>false</ImportDirectory" + "BuildTargets></PropertyGroup></Project>\n", "E.csproj"),
            ("fichier de dettes", "src/garde-fous-dettes.txt", $"RG1005 X [plan {Plan}] preuve\n", "garde-fous-dettes.txt"),
        ];
        List<string> errors = [.. Violations(repo).Select(v => $"dépôt : {v}")];
        List<string> missed = [];
        for (int i = 0; i < violations.Length; i++)
        {
            (string name, string path, string text, string expected) = violations[i];
            string tree = Path.Combine(root, $"v{i}");
            Write(tree, $"docs/plans/{Plan}/index.md", "# plan\n");
            Write(tree, path, text);
            if (!Violations(tree).Any(v => v.Contains(expected, StringComparison.Ordinal))) missed.Add(name);
        }
        if (missed.Count > 0) errors.Add($"diagnostic absent pour : {string.Join(", ", missed)}");
        return errors.Count == 0 ? null : string.Join(" ; ", errors);
    }

    // ---- arbre temporaire -------------------------------------------------------------------------------------------

    private static string CopyTree(string repo, string root)
    {
        string from = Path.Combine(repo, "src"), src = Path.Combine(root, "src");
        Directory.CreateDirectory(src);
        File.Copy(Path.Combine(repo, ".editorconfig"), Path.Combine(root, ".editorconfig"));
        foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(src, Path.GetFileName(file)));
        foreach (string project in Directory.GetDirectories(from, "RacingGame.*").Where(d => Path.GetFileName(d) != "RacingGame.Physics.Headless"))
            CopyDirectory(project, Path.Combine(src, Path.GetFileName(project)));
        CopyDirectory(Path.Combine(from, Probe), Path.Combine(src, Probe));
        return src;
    }

    private static void CopyDirectory(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (DirectoryInfo child in new DirectoryInfo(from).GetDirectories())
            if (child.Name is not ("bin" or "obj") && !child.Attributes.HasFlag(FileAttributes.ReparsePoint))
                CopyDirectory(child.FullName, Path.Combine(to, child.Name));
    }

    // Projet Godot minimal : même nom (catégorie client) et même SDK que le vrai ; ni ses sources ni sa copie de la composition.
    private static void WriteGodotProject(string repo, string src)
    {
        string real = Path.Combine(repo, "src", Godot, "RacingGame.Client.Godot.csproj");
        string sdk = (string)XDocument.Load(real).Root!.Attribute("Sdk")!;
        Write(src, $"{Godot}/RacingGame.Client.Godot.csproj",
            $"<Project Sdk=\"{sdk}\">\n  <PropertyGroup><TargetFramework>net10.0</TargetFramework><EnableDynamicLoading>true</EnableDynamicLoading></PropertyGroup>\n"
            + @"  <ItemGroup><ProjectReference Include=""..\..\RacingGame.Host.Contract\RacingGame.Host.Contract.csproj"" /></ItemGroup>" + "\n</Project>\n");
        Write(src, $"{Godot}/Temoin.cs", "public static class Temoin { public static string Nom => nameof(RacingGame.Host.IHostFactory); }\n");
    }

    private static void Write(string root, string relative, string text)
    {
        string path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static void AddItem(string src, string project, XElement item) => EditProject(src, project, new XElement("ItemGroup", item));

    private static void AddProperty(string src, string project, string name, string value) =>
        EditProject(src, project, new XElement("PropertyGroup", new XElement(name, value)));

    private static void EditProject(string src, string project, XElement group)
    {
        string path = Directory.GetFiles(Path.Combine(src, project), "*.csproj").Single();
        XDocument document = XDocument.Load(path);
        document.Root!.Add(group);
        document.Save(path);
    }

    private static (int Exit, string Output) Execute(string program, string directory, string[] arguments)
    {
        ProcessStartInfo start = new(program)
        {
            WorkingDirectory = directory, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
        };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        // Variables du « dotnet run » parent qui détourneraient le MSBuild enfant.
        foreach (string variable in start.Environment.Keys.Where(k => k.StartsWith("MSBuild", StringComparison.OrdinalIgnoreCase)).ToList())
            start.Environment.Remove(variable);
        start.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en";
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        using Process process = Process.Start(start) ?? throw new InvalidOperationException($"{program} non lancé");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, output.Result + "\n" + error.Result);
    }

    private sealed class Temporary : IDisposable
    {
        public Temporary()
        {
            Root = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-gardes-"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public void Dispose()
        {
            try { Directory.Delete(Root, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string RepositoryRoot([CallerFilePath] string source = "")
    {
        string root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", ".."));
        Require(File.Exists(Path.Combine(root, "src", "Directory.Build.props")), "sources introuvables : le scénario copie src/");
        return root;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
