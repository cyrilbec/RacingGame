using System.Numerics;

namespace RacingGame.Frontend.Scene;

/// <summary>
/// Couleur d'un corps noir (K) : seule conversion température → couleur du jeu (règle de présentation tenue par le cœur).
/// Approximation de Tanner Helland, 1 000 à 40 000 K ; 6 500 K vaut à peu près le blanc.
/// </summary>
public static class ColorTemperature
{
    /// <summary>Couleur en sRGB, composantes 0 à 1.</summary>
    public static Vector3 ToSrgb(float kelvin)
    {
        float t = Math.Clamp(kelvin, 1000f, 40000f) / 100f;
        float r = t <= 66f ? 255f : 329.698727446f * MathF.Pow(t - 60f, -0.1332047592f);
        float g = t <= 66f ? 99.4708025861f * MathF.Log(t) - 161.1195681661f : 288.1221695283f * MathF.Pow(t - 60f, -0.0755148492f);
        float b = t >= 66f ? 255f : t <= 19f ? 0f : 138.5177312231f * MathF.Log(t - 10f) - 305.0447927307f;
        return new Vector3(Math.Clamp(r, 0f, 255f) / 255f, Math.Clamp(g, 0f, 255f) / 255f, Math.Clamp(b, 0f, 255f) / 255f);
    }

    /// <summary>Couleur publiée au contrat : RVB linéaire (sRGB décodé), composantes 0 à 1.</summary>
    public static Vector3 ToLinear(float kelvin)
    {
        Vector3 s = ToSrgb(kelvin);
        return new Vector3(Decode(s.X), Decode(s.Y), Decode(s.Z));
    }

    private static float Decode(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);
}
