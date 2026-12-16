using RacingGame.HeaderGenerator;
using Xunit;

namespace RacingGame.Physics.Tests;

/// <summary>Contrôle porté de Registres/MateriauxNativeChecks.cs (plan 126).</summary>
public sealed class MateriauxNativeTests
{
    [Fact(DisplayName = "natif : en-tête à jour (rg_frame_view.h régénéré en mémoire et comparé au fichier versionné)")]
    public void NativeHost_VerifyHeader()
    {
        string path = NativeHeaderWriter.HeaderPath();
        Require(File.Exists(path), $"{path} absent : lancer RacingGame.HeaderGenerator -- --write");
        string actual = File.ReadAllText(path).Replace("\r\n", "\n");
        string expected = NativeHeaderWriter.Generate();
        Require(actual == expected, "rg_frame_view.h différent du texte généré : relancer RacingGame.HeaderGenerator -- --write");
        Console.WriteLine($"    en-tête natif : {expected.Length} caractères, à jour");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
