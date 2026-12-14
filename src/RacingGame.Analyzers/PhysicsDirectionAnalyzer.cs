using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace RacingGame.Analyzers;

/// <summary>
/// Sens solveur / présentation dans RacingGame.Physics (plan 115, contrat-analyseur.md) : RG2003 (le solveur n'utilise de la
/// présentation que des types valeur), RG2004 (la présentation n'atteint ni VehicleSimulator ni un type interne du solveur),
/// RG2005 (un composant *Model ne référence pas VehicleSimulator ; au moins 5 composants). Lit les opérations, fermetures comprises.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PhysicsDirectionAnalyzer : DiagnosticAnalyzer
{
    private const string Assembly = "RacingGame.Physics";
    private const string Root = "RacingGame.Physics";
    private const int MinimumComponents = 10;

    private static readonly DiagnosticDescriptor Solver = ProjectScope.Rule("RG2003", "Solveur et moteur de présentation");
    private static readonly DiagnosticDescriptor Presentation = ProjectScope.Rule("RG2004", "Présentation et solveur");
    private static readonly DiagnosticDescriptor Component = ProjectScope.Rule("RG2005", "Composant et VehicleSimulator");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Solver, Presentation, Component);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        if (context.Compilation.AssemblyName != Assembly) return;
        INamedTypeSymbol? simulator = context.Compilation.GetTypeByMetadataName(Root + ".VehicleSimulator");
        int components = 0;
        context.RegisterSymbolAction(symbol =>
        {
            if (symbol.Symbol is INamedTypeSymbol { ContainingType: null } type && IsComponent(type)) Interlocked.Increment(ref components);
        }, SymbolKind.NamedType);
        context.RegisterOperationAction(operation => Visit(operation, simulator), OperationKind.Invocation, OperationKind.ObjectCreation,
            OperationKind.FieldReference, OperationKind.PropertyReference, OperationKind.EventReference, OperationKind.MethodReference,
            OperationKind.TypeOf, OperationKind.Conversion, OperationKind.IsType);
        context.RegisterCompilationEndAction(end =>
        {
            if (components < MinimumComponents)
                end.ReportDiagnostic(Diagnostic.Create(Component, Location.None,
                    $"{components} composants internes *Model trouvés, au moins {MinimumComponents} attendus (contrôle inopérant)"));
        });
    }

    private static void Visit(OperationAnalysisContext context, INamedTypeSymbol? simulator)
    {
        INamedTypeSymbol? type = context.ContainingSymbol.ContainingType;
        if (type is null) return;
        INamedTypeSymbol outer = Outermost(type);
        string ns = Namespace(type);
        bool solver = IsSolver(ns), presentation = IsPresentation(ns), component = IsComponent(outer);
        if (!solver && !presentation && !component) return;

        foreach (ITypeSymbol used in Used(context.Operation))
        {
            ITypeSymbol element = used;
            while (element is IArrayTypeSymbol array) element = array.ElementType;
            if (element is not INamedTypeSymbol named) continue;
            named = named.OriginalDefinition;
            bool isSimulator = simulator is not null && SymbolEqualityComparer.Default.Equals(named, simulator);
            string where = context.ContainingSymbol.Name;
            Location location = context.Operation.Syntax.GetLocation();
            if (component && isSimulator)
                context.ReportDiagnostic(Diagnostic.Create(Component, location, $"le composant {outer.Name} ({where}) référence VehicleSimulator"));
            if (component && Domain(Namespace(type)) is { } domain && IsComponent(Outermost(named)) && Domain(Namespace(named)) is { } other && other != domain)
                context.ReportDiagnostic(Diagnostic.Create(Component, location, $"le composant {outer.Name} ({where}) référence le composant {named.Name} d'un autre domaine ({other})"));
            if (solver && IsPresentation(Namespace(named)) && !named.IsValueType)
                context.ReportDiagnostic(Diagnostic.Create(Solver, location, $"le solveur ({type.Name}.{where}) appelle le moteur de présentation {named.Name}"));
            if (presentation && (isSimulator || IsInternalNamespace(Namespace(named)) && !IsVisible(named)))
                context.ReportDiagnostic(Diagnostic.Create(Presentation, location, $"la présentation ({type.Name}.{where}) atteint le solveur ({named.Name})"));
        }
    }

    // Types nommés par une opération (une constante est inscrite dans l'IL, sans référence) : membre appelé ou lu, type créé, type testé ou converti (équivalent des opérandes IL).
    private static IEnumerable<ITypeSymbol> Used(IOperation operation)
    {
        switch (operation)
        {
            case IInvocationOperation invocation: yield return invocation.TargetMethod.ContainingType; break;
            case IObjectCreationOperation creation: if (creation.Type is not null) yield return creation.Type; break;
            case IFieldReferenceOperation field: if (!field.Field.IsConst) yield return field.Field.ContainingType; break;
            case IPropertyReferenceOperation property: yield return property.Property.ContainingType; break;
            case IEventReferenceOperation @event: yield return @event.Event.ContainingType; break;
            case IMethodReferenceOperation method: yield return method.Method.ContainingType; break;
            case ITypeOfOperation typeOf: yield return typeOf.TypeOperand; break;
            case IIsTypeOperation isType: yield return isType.TypeOperand; break;
            case IConversionOperation { IsImplicit: false } conversion: if (conversion.Type is not null) yield return conversion.Type; break;
        }
    }

    private static bool IsSolver(string ns) => ns is Root or Root + ".Contracts" or Root + ".Track" or Root + ".Threading" || IsComponentNamespace(ns);

    private static bool IsComponentNamespace(string ns) => ns == Root + ".Components" || ns.StartsWith(Root + ".Components.", StringComparison.Ordinal);

    private static bool IsInternalNamespace(string ns) => ns == Root || IsComponentNamespace(ns);

    // Domaine d'un composant : premier segment après Components. ; null pour la racine ou hors Components.
    private static string? Domain(string ns)
    {
        const string prefix = Root + ".Components.";
        if (!ns.StartsWith(prefix, StringComparison.Ordinal)) return null;
        string rest = ns.Substring(prefix.Length);
        int dot = rest.IndexOf('.');
        return dot < 0 ? rest : rest.Substring(0, dot);
    }

    private static bool IsPresentation(string ns) => ns is Root + ".Presentation" or Root + ".Dashboard";

    private static string Namespace(ISymbol symbol) => symbol.ContainingNamespace?.ToDisplayString() ?? "";

    private static INamedTypeSymbol Outermost(INamedTypeSymbol type)
    {
        while (type.ContainingType is { } parent) type = parent;
        return type;
    }

    // Type externe non public du solveur, nom en « Model » (ses types imbriqués en font partie).
    private static bool IsComponent(INamedTypeSymbol outer) =>
        outer.ContainingType is null && IsInternalNamespace(Namespace(outer)) && outer.DeclaredAccessibility != Accessibility.Public && outer.Name.EndsWith("Model");

    // Équivalent de Type.IsVisible : public, et tous ses types englobants publics.
    private static bool IsVisible(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? t = type; t is not null; t = t.ContainingType)
            if (t.DeclaredAccessibility != Accessibility.Public) return false;
        return true;
    }
}
