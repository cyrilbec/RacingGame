namespace RacingGame.Physics.Headless;

/// <summary>Preuves de RG2009 (non-déterminisme, src/determinisme-adaptateurs.txt, plan 115, contrat-analyseur.md).</summary>
internal static partial class GardeFousScenarios
{
    private const string AdapterList = "determinisme-adaptateurs.txt";

    private static IEnumerable<Case> DeterminismeCases()
    {
        // Horloge, attente (appel direct, méthode de groupe, fermeture), aléa et culture, plus une entrée de la liste dont le type n'existe pas.
        yield return new("non-déterminisme", "RG2009", Probe, src =>
        {
            Write(src, $"{Probe}/RgHorloge.cs", "public static class RgHorloge { public static System.DateTime M() => System.DateTime.Now; }\n");
            Write(src, $"{Probe}/RgAttente.cs",
                "public static class RgAttente\n{\n    public static System.Action<int> Groupe() => System.Threading.Thread.Sleep;\n"
                + "    public static System.Func<long> Fermeture() => () => System.Diagnostics.Stopwatch.GetTimestamp();\n}\n");
            Write(src, $"{Probe}/RgAlea.cs",
                "public static class RgAlea { public static object M() => new System.Random(); public static System.Guid G() => System.Guid.NewGuid(); }\n");
            Write(src, $"{Probe}/RgCulture.cs",
                "public static class RgCulture\n{\n    public static double P() => double.Parse(\"1\");\n    public static double C() => System.Convert.ToDouble(\"1\");\n"
                + "    public static string L() => \"A\".ToLower();\n}\n");
            File.AppendAllText(Path.Combine(src, AdapterList), "RacingGame.Client.Probe;RacingGame.Client.Probe.RgAbsent;type sans existence\n");
        }, "RgHorloge.cs", "RgAttente.cs", "RgAlea.cs", "RgCulture.cs", "RgAbsent");

        // Type exempté par une entrée : lui, son type imbriqué et ses fermetures passent.
        yield return new("témoin déterminisme (type exempté)", null, Probe, src =>
        {
            Write(src, $"{Probe}/RgExempte.cs",
                "public static class RgExempte\n{\n    public static System.DateTime M() => System.DateTime.Now;\n"
                + "    public static System.Func<long> F() => () => System.Diagnostics.Stopwatch.GetTimestamp();\n"
                + "    public sealed class Interne { public System.Action<int> G() => System.Threading.Thread.Sleep; }\n}\n");
            File.AppendAllText(Path.Combine(src, AdapterList), "RacingGame.Client.Probe;RgExempte;preuve : type exempté\n");
        });
    }
}
