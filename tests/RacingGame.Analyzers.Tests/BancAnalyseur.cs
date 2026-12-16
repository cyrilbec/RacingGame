using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Xunit;

namespace RacingGame.Analyzers.Tests;

/// <summary>
/// Outil commun des tests de règles : une source, ses fichiers additionnels, l'assemblage compilé et les options globales,
/// compilés sur les assemblages de l'exécution ; rend les diagnostics de l'analyseur seul.
/// </summary>
internal static class BancAnalyseur
{
    // Erreurs de compilation tolérées : méthode partielle sans générateur (LibraryImport).
    private static readonly string[] ErreursTolerees = ["CS8795"];

    private static readonly Lazy<ImmutableArray<MetadataReference>> References = new(() =>
        [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(p => Path.GetFileName(p).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(p) == "netstandard.dll")
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))]);

    public static ImmutableArray<Diagnostic> Analyser(DiagnosticAnalyzer analyseur, string assemblage, string[] sources,
        (string Nom, string Texte)[]? additionnels = null, string? dossierProjet = null, string? contrat = null) =>
        AnalyserFichiers(analyseur, assemblage, [.. sources.Select((s, i) => ($"Source{i}.cs", s))], additionnels, dossierProjet, contrat);

    /// <summary>Comme <see cref="Analyser"/> avec des fichiers nommés (chemin relatif au dossier du projet, « /projet »).</summary>
    public static ImmutableArray<Diagnostic> AnalyserFichiers(DiagnosticAnalyzer analyseur, string assemblage, (string Chemin, string Texte)[] fichiers,
        (string Nom, string Texte)[]? additionnels = null, string? dossierProjet = null, string? contrat = null)
    {
        CSharpParseOptions parse = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest);
        ImmutableArray<MetadataReference> references = References.Value;
        if (contrat is not null)
        {
            // Contrat d'hôte minimal compilé à part et référencé par l'assemblage analysé (NativeParityAnalyzer le cherche par son nom).
            CSharpCompilation compilationContrat = CSharpCompilation.Create("RacingGame.Host.Contract",
                [CSharpSyntaxTree.ParseText(contrat, parse, "/contrat/Contrat.cs")], References.Value,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));
            references = references.Add(compilationContrat.ToMetadataReference());
        }
        CSharpCompilation compilation = CSharpCompilation.Create(assemblage,
            fichiers.Select(f => CSharpSyntaxTree.ParseText(f.Texte, parse, "/projet/" + f.Chemin)),
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));

        Diagnostic[] erreurs = [.. compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error && !ErreursTolerees.Contains(d.Id))];
        Assert.True(erreurs.Length == 0, "la source du test ne compile pas : " + string.Join(" | ", erreurs.Select(e => e.ToString())));

        Dictionary<string, string> globales = [];
        if (dossierProjet is not null) globales["build_property.MSBuildProjectDirectory"] = dossierProjet;
        AnalyzerOptions options = new(
            [.. (additionnels ?? []).Select(f => (AdditionalText)new Texte("/projet/" + f.Nom, f.Texte))],
            new Options(globales));
        return compilation.WithAnalyzers([analyseur], options).GetAnalyzerDiagnosticsAsync().GetAwaiter().GetResult();
    }

    /// <summary>Chaque attendu (code, fragment du message) correspond à un diagnostic distinct, et il n'y en a pas d'autre.</summary>
    public static void Attendre(ImmutableArray<Diagnostic> trouves, params (string Code, string Fragment)[] attendus)
    {
        List<Diagnostic> restants = [.. trouves];
        foreach ((string code, string fragment) in attendus)
        {
            Diagnostic? trouve = restants.FirstOrDefault(d => d.Id == code && d.GetMessage().Contains(fragment, StringComparison.Ordinal));
            Assert.True(trouve is not null, $"{code} avec « {fragment} » absent ; trouvés : {Decrire(trouves)}");
            restants.Remove(trouve!);
        }
        Assert.True(restants.Count == 0, "diagnostics inattendus : " + Decrire([.. restants]));
    }

    private static string Decrire(ImmutableArray<Diagnostic> diagnostics) =>
        diagnostics.Length == 0 ? "aucun" : string.Join(" | ", diagnostics.Select(d => $"{d.Id} {d.GetMessage()}"));

    private sealed class Texte(string chemin, string texte) : AdditionalText
    {
        public override string Path => chemin;
        public override SourceText GetText(CancellationToken cancellationToken = default) => SourceText.From(texte);
    }

    private sealed class Options(Dictionary<string, string> globales) : AnalyzerConfigOptionsProvider
    {
        private sealed class Valeurs(Dictionary<string, string> valeurs) : AnalyzerConfigOptions
        {
            public override bool TryGetValue(string key, [NotNullWhen(true)] out string? value) => valeurs.TryGetValue(key, out value);
        }

        private readonly Valeurs _globales = new(globales);
        private readonly Valeurs _vide = new([]);

        public override AnalyzerConfigOptions GlobalOptions => _globales;
        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => _vide;
        public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => _vide;
    }
}
