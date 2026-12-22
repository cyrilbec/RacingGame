using RacingGame.Physics.Threading;

namespace RacingGame.Physics.Components.Tires;

/// <summary>
/// États dynamiques de la ceinture du pneu (anneau rigide, Pacejka chap. 9) : un tableau plat de <see cref="Stride"/> flottants par roue,
/// remis à zéro par <see cref="Reset"/> et sauvegardé à la fin du bloc de <see cref="PhysicsModelState"/>. Une voiture sans clé
/// <c>belt</c> le porte à zéro et n'y lit rien.
/// </summary>
internal sealed class TireBeltState
{
    /// <summary>Flottants par roue.</summary>
    internal const int Stride = 12;
    /// <summary>Enroulement <c>φ = θ_jante − θ_ceinture</c> (rad).</summary>
    internal const int Windup = 0;
    /// <summary>Vitesse de rotation de la ceinture (rad/s, absolue).</summary>
    internal const int BeltSpeed = 1;
    /// <summary>Premier des modes de translation et de lacet : déplacement (m ou rad) puis vitesse (m/s ou rad/s), deux flottants par mode.</summary>
    internal const int FirstMode = 2;
    /// <summary>1 si les modes de translation suivent l'effort de contact (amorcés), 0 sinon : le premier pas de contact les pose à l'équilibre statique.</summary>
    internal const int Primed = 10;
    /// <summary>1 si la ceinture a pris la vitesse de la jante au premier pas (roue lancée avant le premier pas : jeu d'essai, reprise), 0 sinon.</summary>
    internal const int RotationPrimed = 11;

    /// <summary>Octets écrits par <see cref="Save"/>.</summary>
    internal const int SizeBytes = 4 * Stride * sizeof(float);

    internal readonly float[] Data = new float[4 * Stride];

    internal void Reset() => Array.Clear(Data);

    internal void Save(ref StateWriter w) => w.WriteArray(Data);

    internal void Load(ref StateReader r) => r.ReadArray(Data);
}
