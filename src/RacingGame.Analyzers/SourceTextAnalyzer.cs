using System;
using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace RacingGame.Analyzers;

/// <summary>
/// Règles textuelles du plan 115 (contrat-analyseur.md), mêmes expressions que les anciens scénarios, commentaires compris :
/// RG2007 (GearboxKind), RG2008 (conversion de repère à la main), RG2010 (SetDllImportResolver), RG2011 (jetons de saisie).
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SourceTextAnalyzer : DiagnosticAnalyzer
{
    private const string Physics = "RacingGame.Physics";
    private const string Godot = "RacingGame.Client.Godot";
    private const string Frontend = "RacingGame.Frontend";

    // Permutation d'axes ISO → Godot écrite à la main, par exemple (-a.Z, -a.X, a.Y) ou (-a.Y, a.Z, -a.X), même identifiant a.
    private static readonly Regex HandSwap = new(
        @"\(\s*-\s*(\w+)\s*\.\s*Z\s*,\s*-\s*\1\s*\.\s*X\s*,\s*\1\s*\.\s*Y\s*\)|\(\s*-\s*(\w+)\s*\.\s*Y\s*,\s*\2\s*\.\s*Z\s*,\s*-\s*\2\s*\.\s*X\s*\)");
    private static readonly Regex InputToken = new(@"\b(InputEventKey|InputEventMouse\w*|PhysicalKeycode|Input\.IsPhysicalKeyPressed|Input\.IsKeyPressed)\b");

    private static readonly DiagnosticDescriptor Gearbox = ProjectScope.Rule("RG2007", "GearboxKind");
    private static readonly DiagnosticDescriptor Swap = ProjectScope.Rule("RG2008", "Conversion de repère");
    private static readonly DiagnosticDescriptor Resolver = ProjectScope.Rule("RG2010", "SetDllImportResolver");
    private static readonly DiagnosticDescriptor Input = ProjectScope.Rule("RG2011", "Saisie");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Gearbox, Swap, Resolver, Input);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        string assembly = context.Compilation.AssemblyName ?? "";
        string? directory = ProjectScope.Directory(context.Options);
        if (assembly == Physics) context.RegisterSyntaxTreeAction(c => Lines(c, directory, GearboxLine));
        if (assembly is Godot or Frontend) context.RegisterSyntaxTreeAction(c => Lines(c, directory, SwapLine));
        if (assembly == Godot)
        {
            context.RegisterSyntaxTreeAction(c => Lines(c, directory, ResolverLine));
            context.RegisterSyntaxTreeAction(c => Lines(c, directory, InputLine));
        }
    }

    private delegate void LineRule(SyntaxTreeAnalysisContext context, string relative, SourceText text, TextLine line, string content);

    private static void Lines(SyntaxTreeAnalysisContext context, string? directory, LineRule rule)
    {
        string relative = ProjectScope.Relative(directory, context.Tree.FilePath);
        SourceText text = context.Tree.GetText(context.CancellationToken);
        foreach (TextLine line in text.Lines) rule(context, relative, text, line, line.ToString());
    }

    private static void Report(SyntaxTreeAnalysisContext context, DiagnosticDescriptor rule, SourceText text, TextLine line, string message) =>
        context.ReportDiagnostic(Diagnostic.Create(rule, Location.Create(context.Tree, line.Span), message));

    // boîte : GearboxKind seulement dans GearboxBehavior. Le pas (Simulation/, VehicleSimulator*.cs) lit des champs nommés.
    private static void GearboxLine(SyntaxTreeAnalysisContext context, string relative, SourceText text, TextLine line, string content)
    {
        bool step = relative.StartsWith("Simulation/", StringComparison.Ordinal) || relative.StartsWith("Components/", StringComparison.Ordinal) || relative.StartsWith("VehicleSimulator", StringComparison.Ordinal);
        if (step && relative != "Simulation/GearboxBehavior.cs" && relative != "Components/Drivetrain/GearboxBehavior.cs" && content.Contains("GearboxKind."))
            Report(context, Gearbox, text, line, "GearboxKind hors de Simulation/GearboxBehavior.cs : " + relative);
    }

    private static void SwapLine(SyntaxTreeAnalysisContext context, string relative, SourceText text, TextLine line, string content)
    {
        if (relative is "CoordinateConverter.cs" or "EngineCoordinates.cs" || !HandSwap.IsMatch(content)) return;
        Report(context, Swap, text, line, "conversion de repère écrite à la main hors CoordinateConverter.cs et EngineCoordinates.cs : " + relative);
    }

    // Seul le code que le SDK Godot génère appelle NativeLibrary.SetDllImportResolver.
    private static void ResolverLine(SyntaxTreeAnalysisContext context, string relative, SourceText text, TextLine line, string content)
    {
        if (relative.EndsWith("GodotPlugins.Game.generated.cs", StringComparison.Ordinal)
            || !content.Contains("SetDllImportResolver")) return;
        Report(context, Resolver, text, line, "SetDllImportResolver hors de GodotPlugins.Game.generated.cs (réservé au code généré par le SDK) : " + relative);
    }

    // Touches et souris ne sont lues que par Controls/ControlsHost.cs.
    private static void InputLine(SyntaxTreeAnalysisContext context, string relative, SourceText text, TextLine line, string content)
    {
        if (relative == "Controls/ControlsHost.cs") return;
        Match match = InputToken.Match(content);
        if (match.Success) Report(context, Input, text, line, $"jeton de saisie {match.Value} hors de Controls/ControlsHost.cs : {relative}");
    }
}
