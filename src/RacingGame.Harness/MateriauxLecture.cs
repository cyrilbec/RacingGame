using System.Globalization;

namespace RacingGame.Harness;

/// <summary>Aides de lecture de sources et de forme canonique des nombres, partagées par les contrôles de frontière et de vocabulaire.</summary>
public static class MateriauxLecture
{
    public static string RepoRoot() => FrameViewLeaves.Repository();

    public static IEnumerable<string> CodeLines(string file, string commentPrefix) =>
        File.ReadLines(file).Where(l => !l.TrimStart().StartsWith(commentPrefix, StringComparison.Ordinal));

    public static string N(float v)
    {
        if (v == 0f) v = 0f;
        return v.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
