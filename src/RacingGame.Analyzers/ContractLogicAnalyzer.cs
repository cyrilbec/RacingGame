using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace RacingGame.Analyzers;

/// <summary>
/// Garde-fou G5 (plan 78) : le contrat d'hôte ne porte pas de logique. Tout membre à corps est RG1005, sauf dans les types de
/// <c>contrat-utilitaires.txt</c>, les constructeurs qui n'affectent que des champs et les dettes listées.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ContractLogicAnalyzer : DiagnosticAnalyzer
{
    private const string ContractAssembly = "RacingGame.Host.Contract";
    private const string UtilityFile = "contrat-utilitaires.txt";

    private static readonly DiagnosticDescriptor Logic = new("RG1005", "Logique dans le contrat d'hôte",
        "logique dans le contrat d'hôte : {0} (à placer hors du contrat ; types utilitaires : src/contrat-utilitaires.txt)",
        "GardeFous", DiagnosticSeverity.Error, isEnabledByDefault: true, customTags: new[] { WellKnownDiagnosticTags.NotConfigurable });

    private static readonly DiagnosticDescriptor Utility = new("RG1005", "Liste des types utilitaires",
        "contrat-utilitaires.txt : {0}", "GardeFous", DiagnosticSeverity.Error, isEnabledByDefault: true,
        customTags: new[] { WellKnownDiagnosticTags.NotConfigurable, WellKnownDiagnosticTags.CompilationEnd });

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Logic, Utility);

    public override void Initialize(AnalysisContext context)
    {
        // Un en-tête « auto-generated » ne soustrait pas un fichier à la règle.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        if (context.Compilation.AssemblyName != ContractAssembly || !ProjectScope.Has(context.Options, UtilityFile)) return;
        Rule rule = new(context.Options, context.CancellationToken);
        context.RegisterSyntaxNodeAction(rule.Member,
            SyntaxKind.MethodDeclaration, SyntaxKind.OperatorDeclaration, SyntaxKind.ConversionOperatorDeclaration,
            SyntaxKind.ConstructorDeclaration, SyntaxKind.DestructorDeclaration, SyntaxKind.PropertyDeclaration,
            SyntaxKind.IndexerDeclaration, SyntaxKind.EventDeclaration);
        context.RegisterSyntaxNodeAction(rule.Lambda,
            SyntaxKind.SimpleLambdaExpression, SyntaxKind.ParenthesizedLambdaExpression, SyntaxKind.AnonymousMethodExpression);
        context.RegisterCompilationEndAction(rule.End);
    }

    private sealed class Rule
    {
        private readonly Dictionary<string, Location> _utilities = new(StringComparer.Ordinal);
        private readonly List<(string Line, Location Location)> _malformed = new();
        private readonly ConcurrentDictionary<string, bool> _used = new(StringComparer.Ordinal);

        public Rule(AnalyzerOptions options, CancellationToken cancellation)
        {
            foreach ((string line, Location location) in ListFile.Lines(options, UtilityFile, cancellation))
            {
                int space = line.IndexOf(' ');
                if (space < 0) _malformed.Add((line, location));
                else _utilities[line.Substring(0, space)] = location;
            }
        }

        public void Member(SyntaxNodeAnalysisContext context)
        {
            if (!HasLogic(context.Node, context.SemanticModel, context.CancellationToken)) return;
            Report(context, context.Node);
        }

        // Une fonction anonyme dans un corps est signalée avec ce corps ; reste celle d'un initialiseur.
        public void Lambda(SyntaxNodeAnalysisContext context)
        {
            MemberDeclarationSyntax? owner = context.Node.FirstAncestorOrSelf<MemberDeclarationSyntax>();
            bool initializer = owner is BaseFieldDeclarationSyntax or TypeDeclarationSyntax
                || owner is PropertyDeclarationSyntax { Initializer: { } value } && value.Span.Contains(context.Node.Span);
            if (!initializer) return;
            SyntaxNode declaration = owner is BaseFieldDeclarationSyntax field
                ? context.Node.FirstAncestorOrSelf<VariableDeclaratorSyntax>() ?? (SyntaxNode)field.Declaration.Variables[0]
                : owner!;
            Report(context, declaration);
        }

        private void Report(SyntaxNodeAnalysisContext context, SyntaxNode declaration)
        {
            ISymbol? symbol = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
            if (symbol is null) return;
            INamedTypeSymbol type = symbol as INamedTypeSymbol ?? symbol.ContainingType;
            // Les membres d'un bloc « extension » appartiennent à la classe qui le porte.
            while (type.ContainingType is { } parent && !type.CanBeReferencedByName) type = parent;
            string typeName = Compact(type.ToDisplayString());
            if (_utilities.ContainsKey(typeName))
            {
                _used[typeName] = true;
                return;
            }
            string key = ReferenceEquals(symbol, type) ? typeName : typeName + "." + symbol.Name
                + (symbol is IMethodSymbol method ? "(" + Compact(string.Join(",", method.Parameters.Select(p => p.Type.ToDisplayString()))) + ")" : "");
            context.ReportDiagnostic(Diagnostic.Create(Logic, context.Node.GetLocation(), key));
        }

        public void End(CompilationAnalysisContext context)
        {
            foreach ((string line, Location location) in _malformed)
                context.ReportDiagnostic(Diagnostic.Create(Utility, location, "ligne sans raison : " + line));
            foreach (KeyValuePair<string, Location> entry in _utilities)
                if (!_used.ContainsKey(entry.Key))
                    context.ReportDiagnostic(Diagnostic.Create(Utility, entry.Value, "type sans logique, à retirer : " + entry.Key));
        }

        // Les noms des listes ne portent pas d'espace.
        private static string Compact(string name) => name.Replace(" ", "");
    }

    private static bool HasLogic(SyntaxNode node, SemanticModel model, CancellationToken cancellation) => node switch
    {
        ConstructorDeclarationSyntax constructor => !OnlyAssignsFields(constructor, model, cancellation),
        // « extern » : le corps est natif.
        BaseMethodDeclarationSyntax method => method.Body is not null || method.ExpressionBody is not null
            || method.Modifiers.Any(SyntaxKind.ExternKeyword),
        PropertyDeclarationSyntax property => property.ExpressionBody is not null || HasAccessorBody(property),
        IndexerDeclarationSyntax indexer => indexer.ExpressionBody is not null || HasAccessorBody(indexer),
        BasePropertyDeclarationSyntax other => HasAccessorBody(other),
        _ => false,
    };

    private static bool HasAccessorBody(BasePropertyDeclarationSyntax property) => property.AccessorList is { } list
        && list.Accessors.Any(a => a.Body is not null || a.ExpressionBody is not null);

    private static bool OnlyAssignsFields(ConstructorDeclarationSyntax constructor, SemanticModel model, CancellationToken cancellation)
    {
        if (constructor.Modifiers.Any(SyntaxKind.ExternKeyword)) return false;
        if (constructor.Initializer is { } initializer && !initializer.ArgumentList.Arguments.All(a => IsValue(a.Expression, model, cancellation)))
            return false;
        if (constructor.ExpressionBody is { } arrow) return IsAssignment(arrow.Expression, model, cancellation);
        return constructor.Body is null || constructor.Body.Statements.All(s =>
            s is ExpressionStatementSyntax statement && IsAssignment(statement.Expression, model, cancellation));
    }

    private static bool IsAssignment(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation) =>
        expression is AssignmentExpressionSyntax assignment && assignment.IsKind(SyntaxKind.SimpleAssignmentExpression)
        && IsTarget(assignment.Left, model, cancellation) && IsValue(assignment.Right, model, cancellation);

    private static bool IsTarget(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation) =>
        expression is TupleExpressionSyntax tuple
            ? tuple.Arguments.All(a => IsTarget(a.Expression, model, cancellation))
            : model.GetSymbolInfo(expression, cancellation).Symbol switch
            {
                IFieldSymbol => true,
                IPropertySymbol property => IsAutomatic(property, cancellation),
                _ => false,
            };

    private static bool IsAutomatic(IPropertySymbol property, CancellationToken cancellation) =>
        property.DeclaringSyntaxReferences.Length > 0 && property.DeclaringSyntaxReferences.All(reference =>
            reference.GetSyntax(cancellation) switch
            {
                PropertyDeclarationSyntax declaration => declaration.ExpressionBody is null && !HasAccessorBody(declaration),
                ParameterSyntax => true,
                _ => false,
            });

    // Valeur reprise telle quelle : paramètre, champ, constante, littéral ou construction à partir de telles valeurs.
    private static bool IsValue(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellation) => expression switch
    {
        LiteralExpressionSyntax or DefaultExpressionSyntax or ThisExpressionSyntax => true,
        IdentifierNameSyntax or MemberAccessExpressionSyntax =>
            model.GetSymbolInfo(expression, cancellation).Symbol is IParameterSymbol or IFieldSymbol,
        TupleExpressionSyntax tuple => tuple.Arguments.All(a => IsValue(a.Expression, model, cancellation)),
        BaseObjectCreationExpressionSyntax creation => creation.Initializer is null
            && (creation.ArgumentList?.Arguments.All(a => IsValue(a.Expression, model, cancellation)) ?? true),
        ArrayCreationExpressionSyntax array => array.Initializer is null,
        CollectionExpressionSyntax collection => collection.Elements.All(e =>
            e is ExpressionElementSyntax element && IsValue(element.Expression, model, cancellation)),
        _ => false,
    };
}

/// <summary>Lignes utiles d'une liste passée en <c>AdditionalFiles</c> : ni vides ni commentaires (#).</summary>
internal static class ListFile
{
    public static IEnumerable<(string Text, Location Location)> Lines(AnalyzerOptions options, string name, CancellationToken cancellation)
    {
        foreach (AdditionalText file in options.AdditionalFiles)
        {
            if (!string.Equals(Path.GetFileName(file.Path), name, StringComparison.OrdinalIgnoreCase)) continue;
            SourceText? source = file.GetText(cancellation);
            if (source is null) continue;
            foreach (TextLine line in source.Lines)
            {
                string text = line.ToString().Trim();
                if (text.Length == 0 || text[0] == '#') continue;
                yield return (text, Location.Create(file.Path, line.Span, source.Lines.GetLinePositionSpan(line.Span)));
            }
        }
    }
}
