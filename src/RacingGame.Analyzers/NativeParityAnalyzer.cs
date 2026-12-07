using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace RacingGame.Analyzers;

/// <summary>
/// Garde-fous G3 et G4 (plan 78), exécutés sur l'API native. RG1003 : tout membre d'une interface publique du contrat porte
/// <c>[NativeExport("rg_…")]</c> et ce nom est un <c>EntryPoint</c> compilé ici. RG1004 : <c>rg_host.h</c> (AdditionalFiles) déclare
/// chaque <c>EntryPoint</c> et rien d'autre.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NativeParityAnalyzer : DiagnosticAnalyzer
{
    private const string NativeAssembly = "RacingGame.Host.Native";
    private const string ContractAssembly = "RacingGame.Host.Contract";
    private const string ExportAttribute = "RacingGame.Host.NativeExportAttribute";
    private const string CallersOnly = "System.Runtime.InteropServices.UnmanagedCallersOnlyAttribute";
    private const string HeaderFile = "rg_host.h";

    private static readonly DiagnosticDescriptor Parity = new("RG1003", "Parité contrat et API C", "{0}", "GardeFous",
        DiagnosticSeverity.Error, isEnabledByDefault: true,
        customTags: new[] { WellKnownDiagnosticTags.NotConfigurable, WellKnownDiagnosticTags.CompilationEnd });

    private static readonly DiagnosticDescriptor Header = new("RG1004", "Parité API C et rg_host.h", "{0}", "GardeFous",
        DiagnosticSeverity.Error, isEnabledByDefault: true,
        customTags: new[] { WellKnownDiagnosticTags.NotConfigurable, WellKnownDiagnosticTags.CompilationEnd });

    // Commentaires remplacés par des blancs : les numéros de ligne restent ceux du fichier.
    private static readonly Regex Comment = new(@"/\*.*?\*/|//[^\r\n]*", RegexOptions.Singleline);
    private static readonly Regex Prototype = new(@"\b(rg_\w+)\s*\(");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Parity, Header, Debts.Stale);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(Check);
    }

    private static void Check(CompilationAnalysisContext context)
    {
        if (context.Compilation.AssemblyName != NativeAssembly) return;
        Dictionary<string, Location> exports = new(StringComparer.Ordinal);
        foreach (INamedTypeSymbol type in Types(context.Compilation.Assembly.GlobalNamespace))
            foreach (IMethodSymbol method in type.GetMembers().OfType<IMethodSymbol>())
                foreach (AttributeData attribute in method.GetAttributes())
                    if (attribute.AttributeClass?.ToDisplayString() == CallersOnly
                        && attribute.NamedArguments.FirstOrDefault(a => a.Key == "EntryPoint").Value.Value is string name)
                        exports[name] = method.Locations.FirstOrDefault() ?? Location.None;
        Contract(context, exports);
        Declarations(context, exports);
    }

    private static void Contract(CompilationAnalysisContext context, Dictionary<string, Location> exports)
    {
        Debts debts = Debts.Read(context.Options, Parity.Id, context.CancellationToken);
        void Report(string message) => context.ReportDiagnostic(Diagnostic.Create(Parity, Location.None, message));
        IAssemblySymbol? contract = context.Compilation.SourceModule.ReferencedAssemblySymbols.FirstOrDefault(a => a.Name == ContractAssembly);
        if (contract is null)
        {
            Report("contrat d'hôte introuvable : " + ContractAssembly);
            return;
        }
        foreach (INamedTypeSymbol type in Types(contract.GlobalNamespace))
        {
            if (type.TypeKind != TypeKind.Interface || !IsPublic(type)) continue;
            foreach (ISymbol member in type.GetMembers())
            {
                // Les accesseurs sont jugés avec leur propriété ou leur événement.
                if (member is INamedTypeSymbol || member is IMethodSymbol { AssociatedSymbol: not null }) continue;
                string key = Compact(type.ToDisplayString()) + "." + member.Name + (member is IMethodSymbol method
                    ? "(" + Compact(string.Join(",", method.Parameters.Select(p => p.Type.ToDisplayString()))) + ")" : "");
                AttributeData? export = member.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == ExportAttribute);
                if (export is null)
                {
                    if (!debts.Tolerates(key)) Report("membre du contrat sans export natif : " + key + " (poser [NativeExport] sur un export de l'API C)");
                    continue;
                }
                string name = export.ConstructorArguments.Length == 1 ? export.ConstructorArguments[0].Value as string ?? "" : "";
                if (!exports.ContainsKey(name))
                    Report(key + " : [NativeExport(\"" + name + "\")] ne désigne aucun EntryPoint de " + NativeAssembly);
            }
        }
        debts.ReportStale(context.ReportDiagnostic);
    }

    private static void Declarations(CompilationAnalysisContext context, Dictionary<string, Location> exports)
    {
        Debts debts = Debts.Read(context.Options, Header.Id, context.CancellationToken);
        void Report(Location location, string message) => context.ReportDiagnostic(Diagnostic.Create(Header, location, message));
        AdditionalText? file = context.Options.AdditionalFiles.FirstOrDefault(f =>
            string.Equals(Path.GetFileName(f.Path), HeaderFile, StringComparison.OrdinalIgnoreCase));
        if (file?.GetText(context.CancellationToken) is not { } source)
        {
            Report(Location.None, HeaderFile + " non fourni à l'analyseur");
            return;
        }
        string text = Comment.Replace(source.ToString(), m => Regex.Replace(m.Value, @"[^\r\n]", " "));
        HashSet<string> declared = new(StringComparer.Ordinal);
        foreach (Match match in Prototype.Matches(text))
        {
            string name = match.Groups[1].Value;
            if (!declared.Add(name) || exports.ContainsKey(name) || debts.Tolerates(name)) continue;
            TextSpan span = new(match.Groups[1].Index, name.Length);
            Report(Location.Create(file.Path, span, source.Lines.GetLinePositionSpan(span)),
                HeaderFile + " déclare " + name + ", qui n'est l'EntryPoint d'aucun export");
        }
        foreach (KeyValuePair<string, Location> export in exports)
            if (!declared.Contains(export.Key) && !debts.Tolerates(export.Key))
                Report(export.Value, "export " + export.Key + " non déclaré dans " + HeaderFile);
        debts.ReportStale(context.ReportDiagnostic);
    }

    private static IEnumerable<INamedTypeSymbol> Types(INamespaceOrTypeSymbol container)
    {
        foreach (ISymbol member in container.GetMembers())
        {
            if (member is INamespaceOrTypeSymbol child)
            {
                if (child is INamedTypeSymbol type) yield return type;
                foreach (INamedTypeSymbol nested in Types(child)) yield return nested;
            }
        }
    }

    private static bool IsPublic(INamedTypeSymbol type) =>
        type.DeclaredAccessibility == Accessibility.Public && (type.ContainingType is null || IsPublic(type.ContainingType));

    // Les noms des listes ne portent pas d'espace.
    private static string Compact(string name) => name.Replace(" ", "");
}
