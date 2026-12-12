using System.Xml.Linq;

namespace RacingGame.Physics.Headless;

/// <summary>Preuves de RG0002 (contournement des garde-fous, src/GardeFous.targets, contrat-msbuild.md).</summary>
internal static partial class GardeFousScenarios
{
    // Chaînes coupées : le scénario est une source compilée, que RG0002 lit lui aussi.
    private const string Disable = "#pragma warning " + "disable";
    private const string Suppress = "Suppress" + "Message";

    private const string ProbeProject = "RacingGame.Client.Probe.csproj";
    private const string ContractProject = "RacingGame.Host.Contract.csproj";

    private static IEnumerable<Case> ContournementCases()
    {
        yield return new("sévérités abaissées (.editorconfig, .globalconfig)", "RG0002", Probe, src =>
        {
            Write(src, $"{Probe}/.editorconfig", "[*.cs]\ndotnet_diagnostic.RG1005.severity = warning\ndotnet_analyzer_diagnostic.category-Style.severity = none\n");
            Write(src, $"{Probe}/.globalconfig", "is_global = true\ndotnet_diagnostic.RS0030.severity = suggestion\ndotnet_analyzer_diagnostic.severity = silent\n");
        }, ".editorconfig", ".globalconfig");

        yield return new("CodeAnalysisRuleSet", "RG0002", Probe, src =>
        {
            Write(src, $"{Probe}/Preuve.ruleset", "<RuleSet Name=\"Preuve\" ToolsVersion=\"17.0\"><Rules AnalyzerId=\"x\" RuleNamespace=\"x\" /></RuleSet>\n");
            AddProperty(src, Probe, "CodeAnalysisRuleSet", "Preuve.ruleset");
        }, ProbeProject);

        yield return new("RunAnalyzers désactivé", "RG0002", Probe, src =>
        {
            AddProperty(src, Probe, "RunAnalyzers", "false");
            AddProperty(src, Probe, "RunAnalyzersDuringBuild", "false");
        }, "RunAnalyzers=false", "RunAnalyzersDuringBuild=false");

        yield return new("NoWarn et WarningsNotAsErrors", "RG0002", Probe, src =>
        {
            AddProperty(src, Probe, "NoWarn", "RG1005;RS0030");
            AddProperty(src, Probe, "WarningsNotAsErrors", "RG1003");
        }, "NoWarn contient", "WarningsNotAsErrors contient");

        yield return new("RacingGame.Analyzers retiré", "RG0002", Contract,
            src => RemoveAnalyzers(src, Contract), "RacingGame.Analyzers absent", ContractProject);
        yield return new("BannedApi retiré (client)", "RG0002", Probe,
            src => RemoveAnalyzers(src, Probe), "BannedApiAnalyzers absent", ProbeProject);

        yield return new("suppressions dans les sources", "RG0002", Probe, src =>
        {
            Write(src, $"{Probe}/PragmaSansCode.cs", $"{Disable}\npublic static class PragmaSansCode {{ }}\n");
            Write(src, $"{Probe}/PragmaRg.cs", $"{Disable} RS0030\npublic static class PragmaRg {{ }}\n");
            Write(src, $"{Probe}/SuppressionRg.cs", $"[assembly: System.Diagnostics.CodeAnalysis.{Suppress}(\"x\", \"RG1005\")]\n");
        }, "PragmaSansCode.cs", "PragmaRg.cs", "SuppressionRg.cs");

        yield return new("import de Directory.Build désactivé", "RG0002", Probe, src =>
        {
            AddProperty(src, Probe, "ImportDirectory" + "BuildProps", "false");
            AddProperty(src, Probe, "TargetFramework", "net10.0");
        }, ProbeProject);
    }

    // Retire tous les analyseurs juste avant le compilateur : la cible du projet précède celle de GardeFous.targets.
    private static void RemoveAnalyzers(string src, string project) =>
        EditProject(src, project, new XElement("Target", new XAttribute("Name", "RgPreuveRetrait"), new XAttribute("BeforeTargets", "CoreCompile"),
            new XElement("ItemGroup", new XElement("Analyzer", new XAttribute("Remove", "@(Analyzer)")))));
}
