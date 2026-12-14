using System.Text.RegularExpressions;

namespace RacingGame.Physics.Headless;

/// <summary>Preuves de RG2003 à RG2005 : sens solveur / présentation dans RacingGame.Physics (plan 115, contrat-analyseur.md).</summary>
internal static partial class GardeFousScenarios
{
    private const string Presentation = "RacingGame.Physics.Presentation";

    private static IEnumerable<Case> PhysiqueCases()
    {
        // Le solveur (espace racine) appelle une classe de présentation, directement puis dans une fermeture.
        yield return new("solveur appelle une classe de présentation", "RG2003", PhysicsProject, src =>
        {
            Write(src, $"{PhysicsProject}/RgSolveurDirect.cs",
                $"namespace RacingGame.Physics;\n\ninternal static class RgSolveurDirect {{ public static object M() => new {Presentation}.WiperDynamics(); }}\n");
            Write(src, $"{PhysicsProject}/RgSolveurFermeture.cs",
                $"namespace RacingGame.Physics;\n\ninternal static class RgSolveurFermeture {{ public static System.Func<object> M() => () => new {Presentation}.WiperDynamics(); }}\n");
        }, "RgSolveurDirect.cs", "RgSolveurFermeture.cs");

        // La présentation lit VehicleSimulator, puis un composant interne, la seconde fois dans une fermeture.
        yield return new("présentation atteint le solveur", "RG2004", PhysicsProject, src =>
        {
            Write(src, $"{PhysicsProject}/Presentation/RgLitSimulateur.cs",
                $"namespace {Presentation};\n\npublic static class RgLitSimulateur {{ public static System.Type M() => typeof(RacingGame.Physics.VehicleSimulator); }}\n");
            Write(src, $"{PhysicsProject}/Presentation/RgLitComposant.cs",
                $"namespace {Presentation};\n\npublic static class RgLitComposant {{ public static System.Func<System.Type> M() => () => typeof(RacingGame.Physics.DriverAidsModel); }}\n");
        }, "RgLitSimulateur.cs", "RgLitComposant.cs");

        // Un composant *Model référence VehicleSimulator, directement puis dans une fermeture d'un type imbriqué.
        yield return new("composant référence VehicleSimulator", "RG2005", PhysicsProject, src =>
        {
            Write(src, $"{PhysicsProject}/RgDirectModel.cs",
                "namespace RacingGame.Physics;\n\ninternal sealed class RgDirectModel { public System.Type M() => typeof(VehicleSimulator); }\n");
            Write(src, $"{PhysicsProject}/RgImbriqueModel.cs",
                "namespace RacingGame.Physics;\n\ninternal sealed class RgImbriqueModel { private sealed class Interne { public System.Func<System.Type> M() => () => typeof(VehicleSimulator); } }\n");
        }, "RgDirectModel.cs", "RgImbriqueModel.cs");

        // Composants par domaine (plan 121, contrat-composants.md) : fichiers fautifs créés sous Components/ de l'arbre temporaire.
        const string Components = "RacingGame.Physics.Components";
        yield return new("composants : un composant référence VehicleSimulator", "RG2005", PhysicsProject, src =>
            Write(src, $"{PhysicsProject}/Components/Tires/RgLitSimulateurModel.cs",
                $"namespace {Components}.Tires;\n\ninternal sealed class RgLitSimulateurModel {{ public System.Type M() => typeof(RacingGame.Physics.VehicleSimulator); }}\n"),
            "RgLitSimulateurModel.cs");

        yield return new("composants : un composant lit un autre domaine", "RG2005", PhysicsProject, src =>
        {
            Write(src, $"{PhysicsProject}/Components/Brakes/RgFreinModel.cs", $"namespace {Components}.Brakes;\n\ninternal sealed class RgFreinModel {{ }}\n");
            Write(src, $"{PhysicsProject}/Components/Tires/RgPneuModel.cs",
                $"namespace {Components}.Tires;\n\ninternal sealed class RgPneuModel {{ public object M() => new {Components}.Brakes.RgFreinModel(); }}\n");
        }, "RgPneuModel.cs");

        yield return new("composants : la présentation atteint un type interne", "RG2004", PhysicsProject, src =>
        {
            Write(src, $"{PhysicsProject}/Components/Tires/RgCoeur.cs", $"namespace {Components}.Tires;\n\ninternal sealed class RgCoeur {{ }}\n");
            Write(src, $"{PhysicsProject}/Presentation/RgLitCoeur.cs",
                $"namespace {Presentation};\n\npublic static class RgLitCoeur {{ public static System.Type M() => typeof({Components}.Tires.RgCoeur); }}\n");
        }, "RgLitCoeur.cs");

        yield return new("composants : le solveur d'un composant appelle la présentation", "RG2003", PhysicsProject, src =>
            Write(src, $"{PhysicsProject}/Components/Tires/RgAppelPresentation.cs",
                $"namespace {Components}.Tires;\n\ninternal static class RgAppelPresentation {{ public static object M() => new {Presentation}.WiperDynamics(); }}\n"),
            "RgAppelPresentation.cs");

        // Moins de 8 composants *Model internes : le contrôle serait inopérant (renommage du suffixe de tous les composants de l'arbre temporaire, sources du dépôt intactes).
        yield return new("moins de 8 composants *Model", "RG2005", PhysicsProject, src =>
        {
            string[] files = Directory.GetFiles(Path.Combine(src, PhysicsProject), "*.cs", SearchOption.AllDirectories);
            Regex declaration = new(@"^\s*internal\s+(?:(?:sealed|static|abstract|partial|readonly)\s+)*(?:class|struct|record)\s+(\w+Model)\b", RegexOptions.Multiline);
            string[] names = [.. files.SelectMany(f => declaration.Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value)).Distinct()];
            Require(names.Length >= 8, $"composants *Model introuvables dans les sources ({names.Length}) : le cas ne prouverait rien");
            Regex usage = new(@"\b(" + string.Join("|", names) + @")\b");
            foreach (string file in files) File.WriteAllText(file, usage.Replace(File.ReadAllText(file), "$1Mdl"));
        }, "composants internes");
    }
}
