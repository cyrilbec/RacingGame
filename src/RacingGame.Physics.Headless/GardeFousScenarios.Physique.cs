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
    }
}
