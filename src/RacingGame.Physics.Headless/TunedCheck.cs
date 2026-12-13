using System.Runtime.CompilerServices;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Mode chantier : décision de <c>RunTuned</c>, séparée du lanceur pour être testable sans le marqueur réel.
/// Marqueur présent : une exception d'un contrôle de réglage est un ECART rapporté, pas un échec. Marqueur absent : un échec.
/// </summary>
internal static class TunedCheck
{
    public enum Outcome { Pass, Gap, Fail }

    /// <summary>Exécute le contrôle ; l'exception éventuelle sort dans <paramref name="message"/>.</summary>
    public static Outcome Decide(Action test, bool markerPresent, out string? message)
    {
        message = null;
        try { test(); return Outcome.Pass; }
        catch (Exception exception)
        {
            message = exception.Message;
            return markerPresent ? Outcome.Gap : Outcome.Fail;
        }
    }

    public static bool MarkerPresent(string path) => File.Exists(path);

    /// <summary>Chemin du marqueur, résolu comme fingerprints/solver-m1.json.</summary>
    public static string MarkerPath([CallerFilePath] string source = "")
    {
        string relative = Path.Combine("fingerprints", "chantier-calibrage.marker");
        string beside = Path.Combine(Path.GetDirectoryName(source) ?? "", relative);
        if (File.Exists(beside) || Directory.Exists(Path.GetDirectoryName(beside))) return beside;
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "src", "RacingGame.Physics.Headless", relative);
            if (Directory.Exists(Path.GetDirectoryName(candidate))) return candidate;
        }
        return beside;
    }

    public static void Verify()
    {
        static void Ok() { }
        static void Boom() => throw new InvalidOperationException("écart");
        Expect(Decide(Ok, true, out _) == Outcome.Pass && Decide(Ok, false, out _) == Outcome.Pass, "un contrôle qui réussit passe, marqueur ou non");
        Expect(Decide(Boom, true, out string? withMarker) == Outcome.Gap && withMarker == "écart", "marqueur présent : l'exception est un ECART avec son message");
        Expect(Decide(Boom, false, out _) == Outcome.Fail, "marqueur absent : l'exception est un échec");
        string temporary = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-marker-") + ".marker");
        Expect(!MarkerPresent(temporary), "un chemin sans fichier n'est pas un marqueur");
        File.WriteAllText(temporary, "x");
        try { Expect(MarkerPresent(temporary), "un fichier présent est un marqueur"); }
        finally { File.Delete(temporary); }
    }

    static void Expect(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
