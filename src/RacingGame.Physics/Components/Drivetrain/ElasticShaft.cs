using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>
/// Arbres élastiques entre la boîte et les roues motrices, vus du côté des roues : ressort et amortisseur au-delà d'un jeu.
/// Fonctions pures ; le solveur les évalue avec la vitesse de torsion de fin de pas, donc stables à la cadence de la physique.
/// </summary>
internal static class ElasticShaft
{
    /// <summary>Torsion au-delà du jeu sur laquelle l'amortissement s'établit (rad) : le choc de reprise reste continu.</summary>
    private const float ContactRadians = 0.002f;

    /// <summary>
    /// Couple transmis aux roues (N·m) pour une torsion et une vitesse de torsion. Croissant avec chacune d'elles ; nul dans le jeu,
    /// et jamais de signe contraire à la torsion : des dents en contact poussent, elles ne tirent pas.
    /// </summary>
    public static float Torque(DriveshaftSpecs shaft, float twist, float twistSpeed)
    {
        float half = HalfLash(shaft), stretch = MathF.Max(0f, MathF.Abs(twist) - half);
        if (stretch <= 0f) return 0f;
        float side = MathF.CopySign(1f, twist), contact = MathF.Min(1f, stretch / ContactRadians);
        return side * MathF.Max(0f, shaft.StiffnessNmPerRad * stretch + shaft.DampingNmsPerRad * contact * side * twistSpeed);
    }

    /// <summary>Vrai tant que les dents ne se touchent pas.</summary>
    public static bool InLash(DriveshaftSpecs shaft, float twist) => MathF.Abs(twist) <= HalfLash(shaft);

    /// <summary>Torsion après un point mort : l'arbre se détend et s'arrête au bord de son jeu.</summary>
    public static float Released(DriveshaftSpecs shaft, float twist)
    {
        float half = HalfLash(shaft);
        return Math.Clamp(twist, -half, half);
    }

    private static float HalfLash(DriveshaftSpecs shaft) => shaft.LashDeg * (MathF.PI / 360f);
}
