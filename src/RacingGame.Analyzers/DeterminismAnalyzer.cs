using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace RacingGame.Analyzers;

/// <summary>
/// RG2009 (plan 115, contrat-analyseur.md) : ni horloge murale, ni attente, ni aléa non semé, ni culture implicite, hors des types
/// listés dans <c>determinisme-adaptateurs.txt</c> (une ligne <c>Assemblage;Type;raison</c>, <c>*</c> pour tout l'assemblage). Un type exempte
/// ses types imbriqués et ses fermetures. Une entrée de l'assemblage dont le type n'existe pas est elle-même une erreur. Lit les opérations :
/// appels, méthodes de groupe, créations, propriétés ; les fermetures sont comprises.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeterminismAnalyzer : DiagnosticAnalyzer
{
    private const string ListName = "determinisme-adaptateurs.txt";
    private const string Everything = "*";

    // Le client Godot (code du SDK compris) et la racine native ne sont pas contrôlés.
    private static readonly string[] OutOfScope = { "RacingGame.Client.Godot", "RacingGame.Composition.Native" };

    private static readonly DiagnosticDescriptor Rule = ProjectScope.Rule("RG2009", "Non-déterminisme");

    // Erreurs de la liste elle-même, rapportées en fin de compilation.
    private static readonly DiagnosticDescriptor ListRule = new("RG2009", "Liste des adaptateurs", "{0}", "GardeFous", DiagnosticSeverity.Error, true,
        customTags: new[] { WellKnownDiagnosticTags.NotConfigurable, WellKnownDiagnosticTags.CompilationEnd });

    // Membres refusés quels que soient leurs arguments : méthodes, puis propriétés (lecture), puis types dont toute création est refusée.
    private static readonly HashSet<string> Methods = new(StringComparer.Ordinal)
    {
        "System.Diagnostics.Stopwatch.GetTimestamp", "System.Diagnostics.Stopwatch.StartNew", "System.Diagnostics.Stopwatch.GetElapsedTime",
        "System.Threading.Thread.Sleep", "System.Threading.Tasks.Task.Delay", "System.Threading.SpinWait.SpinUntil", "System.Guid.NewGuid",
    };

    private static readonly HashSet<string> Properties = new(StringComparer.Ordinal)
    {
        "System.DateTime.Now", "System.DateTime.UtcNow", "System.DateTimeOffset.Now", "System.DateTimeOffset.UtcNow",
        "System.Environment.TickCount", "System.Environment.TickCount64", "System.TimeProvider.System", "System.Random.Shared",
        "System.Globalization.CultureInfo.CurrentCulture", "System.Globalization.CultureInfo.CurrentUICulture",
    };

    private static readonly HashSet<string> Numbers = new(StringComparer.Ordinal) { "System.Double", "System.Single", "System.Decimal" };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule, ListRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        string assembly = context.Compilation.AssemblyName ?? "";
        if (OutOfScope.Contains(assembly)) return;
        Exemptions exemptions = new(context.Options, assembly, context.CancellationToken);
        context.RegisterOperationAction(c => Check(c, exemptions, ((IInvocationOperation)c.Operation).TargetMethod), OperationKind.Invocation);
        context.RegisterOperationAction(c => Check(c, exemptions, ((IMethodReferenceOperation)c.Operation).Method), OperationKind.MethodReference);
        context.RegisterOperationAction(c => Check(c, exemptions, ((IObjectCreationOperation)c.Operation).Constructor), OperationKind.ObjectCreation);
        context.RegisterOperationAction(c => Check(c, exemptions, ((IPropertyReferenceOperation)c.Operation).Property), OperationKind.PropertyReference);
        context.RegisterCompilationEndAction(end => exemptions.Report(end));
    }

    private static void Check(OperationAnalysisContext context, Exemptions exemptions, ISymbol? member)
    {
        if (member is null || !IsRefused(member)) return;
        INamedTypeSymbol? type = context.ContainingSymbol.ContainingType;
        if (type is not null && exemptions.Covers(type)) return;
        context.ReportDiagnostic(Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(),
            $"{member.ContainingType.Name}.{member.Name} dans {(type is null ? "?" : FullName(type))}.{context.ContainingSymbol.Name} : horloge, attente, aléa ou culture hors bancs et adaptateurs déclarés (src/{ListName})"));
    }

    private static bool IsRefused(ISymbol member)
    {
        INamedTypeSymbol? owner = member.ContainingType;
        if (owner is null) return false;
        string type = Qualified(owner);
        ImmutableArray<IParameterSymbol> parameters = member is IMethodSymbol method ? method.Parameters : ImmutableArray<IParameterSymbol>.Empty;
        switch (member)
        {
            case IPropertySymbol: return Properties.Contains(type + "." + member.Name);
            case IMethodSymbol { MethodKind: MethodKind.Constructor }:
                return type == "System.Diagnostics.Stopwatch" || type == "System.Random" && parameters.Length == 0;
            case IMethodSymbol:
                if (Methods.Contains(type + "." + member.Name)) return true;
                if (Numbers.Contains(type)) return member.Name is "Parse" or "TryParse" && parameters.All(p => Qualified(p.Type) != "System.IFormatProvider");
                if (type == "System.Convert")
                    return member.Name is "ToDouble" or "ToSingle" && parameters.Length == 1 && parameters[0].Type.SpecialType == SpecialType.System_String;
                return type == "System.String" && member.Name is "ToLower" or "ToUpper" && parameters.Length == 0;
            default: return false;
        }
    }

    private static string Qualified(ITypeSymbol type)
    {
        string ns = type.ContainingNamespace?.ToDisplayString() ?? "";
        return ns.Length == 0 ? type.Name : ns + "." + type.Name;
    }

    /// <summary>Nom complet de métadonnées d'un type : espace de noms, « + » entre un type et son imbriqué.</summary>
    private static string FullName(INamedTypeSymbol type)
    {
        if (type.ContainingType is { } parent) return FullName(parent) + "+" + type.MetadataName;
        string ns = type.ContainingNamespace?.ToDisplayString() ?? "";
        return ns.Length == 0 || type.ContainingNamespace!.IsGlobalNamespace ? type.MetadataName : ns + "." + type.MetadataName;
    }

    private sealed class Exemptions
    {
        private readonly string _assembly;
        private readonly HashSet<string> _types = new(StringComparer.Ordinal);
        private readonly List<(string Type, Location Location)> _entries = new();
        private readonly List<(string Line, Location Location)> _malformed = new();
        private readonly bool _all;

        public Exemptions(AnalyzerOptions options, string assembly, System.Threading.CancellationToken cancellation)
        {
            _assembly = assembly;
            foreach ((string line, Location location) in ListFile.Lines(options, ListName, cancellation))
            {
                string[] fields = line.Split(';');
                if (fields.Length < 3 || fields.Any(f => f.Trim().Length == 0)) { _malformed.Add((line, location)); continue; }
                if (fields[0].Trim() != assembly) continue;
                string type = fields[1].Trim();
                if (type == Everything) _all = true;
                else { _types.Add(type); _entries.Add((type, location)); }
            }
        }

        public bool Covers(INamedTypeSymbol type)
        {
            if (_all) return true;
            for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
                if (_types.Contains(FullName(t))) return true;
            return false;
        }

        public void Report(CompilationAnalysisContext context)
        {
            foreach ((string line, Location location) in _malformed)
                context.ReportDiagnostic(Diagnostic.Create(ListRule, location, $"{ListName} : ligne « Assemblage;Type;raison » incomplète : {line}"));
            foreach ((string type, Location location) in _entries)
                if (context.Compilation.GetTypeByMetadataName(type) is null)
                    context.ReportDiagnostic(Diagnostic.Create(ListRule, location, $"{ListName} : {_assembly};{type} : type absent de l'assemblage (entrée à corriger ou retirer)"));
        }
    }
}
