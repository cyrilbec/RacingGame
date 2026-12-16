using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace RacingGame.Analyzers;

/// <summary>
/// Règles de symboles du plan 115 (contrat-analyseur.md), sur tous les projets sauf les exceptions de chaque règle :
/// RG2001 (InternalsVisibleTo), RG2002 (P/Invoke), RG2006 (appelant unique de RealtimePhysicsLoop.SetPaused).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SimpleRulesAnalyzer : DiagnosticAnalyzer
{
    private const string Headless = "RacingGame.Physics.Headless";
    private const string Harness = "RacingGame.Harness";
    private const string PauseOwner = "RacingGame.Host.PauseArbiter";
    private const string LoopType = "RacingGame.Session.RealtimePhysicsLoop";

    private static readonly string[] NativeCallers = { "RacingGame.Session", "RacingGame.Audio.Fmod", "RacingGame.Controls.DirectInput" };
    private static readonly string[] PauseExempt = { "RacingGame.Session", Headless, "RacingGame.Bench" };

    private static readonly DiagnosticDescriptor Friends = ProjectScope.Rule("RG2001", "InternalsVisibleTo");
    private static readonly DiagnosticDescriptor PInvoke = ProjectScope.Rule("RG2002", "Code natif");
    private static readonly DiagnosticDescriptor Pause = ProjectScope.Rule("RG2006", "Appelant de SetPaused");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Friends, PInvoke, Pause);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        string assembly = context.Compilation.AssemblyName ?? "";
        context.RegisterCompilationEndAction(Check);
        if (!NativeCallers.Contains(assembly))
            context.RegisterSyntaxNodeAction(NativeAttribute, SyntaxKind.Attribute);
        if (!PauseExempt.Contains(assembly))
        {
            context.RegisterOperationAction(PauseCall, OperationKind.Invocation);
            context.RegisterOperationAction(PauseReference, OperationKind.MethodReference);
        }
    }

    private static void Check(CompilationAnalysisContext context)
    {
        foreach (AttributeData attribute in context.Compilation.Assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != "System.Runtime.CompilerServices.InternalsVisibleToAttribute") continue;
            string full = attribute.ConstructorArguments.Length > 0 ? attribute.ConstructorArguments[0].Value as string ?? "" : "";
            string friend = full.Split(',')[0].Trim();
            if (friend == Headless || friend == Harness || friend == "RacingGame.Bench" || friend.StartsWith("RacingGame.", StringComparison.Ordinal) && friend.EndsWith(".Tests", StringComparison.Ordinal)) continue;
            Location location = attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? Location.None;
            context.ReportDiagnostic(Diagnostic.Create(Friends, location,
                $"{context.Compilation.AssemblyName} ouvre ses types internes à {friend} : seul {Headless}, {Harness}, RacingGame.Bench ou un projet RacingGame.*.Tests y a droit"));
        }
    }

    private static void NativeAttribute(SyntaxNodeAnalysisContext context)
    {
        if (context.SemanticModel.GetSymbolInfo(context.Node, context.CancellationToken).Symbol?.ContainingType?.ToDisplayString()
            is not ("System.Runtime.InteropServices.DllImportAttribute" or "System.Runtime.InteropServices.LibraryImportAttribute")) return;
        context.ReportDiagnostic(Diagnostic.Create(PInvoke, context.Node.GetLocation(),
            $"{context.Compilation.AssemblyName} appelle du code natif ({((AttributeSyntax)context.Node).Name}) : réservé à {string.Join(", ", NativeCallers)}"));
    }

    private static void PauseCall(OperationAnalysisContext context) =>
        Pausing(context, ((IInvocationOperation)context.Operation).TargetMethod);

    private static void PauseReference(OperationAnalysisContext context) =>
        Pausing(context, ((IMethodReferenceOperation)context.Operation).Method);

    private static void Pausing(OperationAnalysisContext context, IMethodSymbol method)
    {
        if (method.Name != "SetPaused" || method.ContainingType.ToDisplayString() != LoopType) return;
        INamedTypeSymbol? caller = context.ContainingSymbol.ContainingType;
        while (caller?.ContainingType is { } outer) caller = outer;
        if (caller?.ToDisplayString() == PauseOwner) return;
        context.ReportDiagnostic(Diagnostic.Create(Pause, context.Operation.Syntax.GetLocation(),
            $"RealtimePhysicsLoop.SetPaused doit avoir un seul appelant (PauseArbiter), trouvé : {caller?.Name}"));
    }
}
