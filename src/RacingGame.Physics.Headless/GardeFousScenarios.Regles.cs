using System.Xml.Linq;

namespace RacingGame.Physics.Headless;

/// <summary>Preuves de RG0005 à RG0009 (règles de projet, src/GardeFous.targets, contrat-msbuild.md).</summary>
internal static partial class GardeFousScenarios
{
    private static IEnumerable<Case> ReglesCases()
    {
        yield return new("SDK", "RG0005", Probe,
            src => SetSdk(src, Probe, "Microsoft.NET.Sdk.Web"), ProbeProject);

        yield return new("tâche MSBuild", "RG0006", Probe, src =>
        {
            // Cible jamais exécutée : seule sa lecture dans le .csproj est contrôlée.
            EditProject(src, Probe, new XElement("Target", new XAttribute("Name", "RgPreuveTache"), new XAttribute("Condition", "false"),
                new XElement("MSBuild", new XAttribute("Projects", @"..\..\RacingGame.Composition\RacingGame.Composition.csproj"))));
        }, ProbeProject);

        yield return new("AOT", "RG0007", Probe, src =>
        {
            AddProperty(src, Probe, "IsAotCompatible", "false");
            AddProperty(src, Probe, "WarningsAsErrors", "RS0030");
        }, ProbeProject);

        yield return new("taille des fichiers", "RG0008", Probe, src =>
        {
            Write(src, $"{Probe}/TropLong.cs", "public static class TropLong { }\n" + string.Concat(Enumerable.Repeat("// ligne\n", 500)));
            // Entrée de code tiers sans fichier.
            File.AppendAllText(Path.Combine(src, "code-tiers.txt"), "RacingGame.Client.Probe/Absent.cs\n");
        }, "TropLong.cs", "code-tiers.txt");

        yield return new("données de jeu sous src", "RG0009", Probe, src =>
        {
            Write(src, $"{Probe}/vehicle.json", "{}\n");
            Write(src, $"{Probe}/Donnees/stage.json", "{}\n");
        }, "vehicle.json", "stage.json");
    }

    private static void SetSdk(string src, string project, string sdk)
    {
        string path = Directory.GetFiles(Path.Combine(src, project), "*.csproj").Single();
        XDocument document = XDocument.Load(path);
        document.Root!.SetAttributeValue("Sdk", sdk);
        document.Save(path);
    }
}
