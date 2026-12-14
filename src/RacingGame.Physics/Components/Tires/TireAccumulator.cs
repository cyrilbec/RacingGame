using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>
/// Grandeurs d'une roue accumulées à chaque pas du mode nouveau puis consommées par la sous-cadence (étape 11 du contrat C2) : rien n'est
/// perdu entre deux intégrations, la somme intégrée égale la somme des pas. Un tableau plat de <see cref="Stride"/> flottants par roue.
/// </summary>
internal static class TireAccumulator
{
    /// <summary>Énergie de glissement dissipée (J).</summary>
    internal const int SlipJoules = 0;
    /// <summary>Énergie d'hystérésis de la carcasse (J).</summary>
    internal const int HysteresisJoules = 1;
    /// <summary>Angle de roulement parcouru (rad).</summary>
    internal const int RotationRadians = 2;
    /// <summary>Vitesse du véhicule pondérée par le temps (m).</summary>
    internal const int SpeedTime = 3;
    /// <summary>Hauteur d'eau pondérée par le temps (m·s).</summary>
    internal const int WaterTime = 4;
    /// <summary>Entraînement d'usure <c>(|κ| + 0,7 |α|) · charge/4000 · adhérence</c> intégré dans le temps (s).</summary>
    internal const int WearDrive = 5;
    /// <summary>Carrossage intérieur pondéré par le temps (rad·s).</summary>
    internal const int CamberTime = 6;
    /// <summary>Énergie de glissement destinée aux plats (J).</summary>
    internal const int FlatSpotJoules = 7;
    /// <summary>Angle matière de fin du dernier pas de plat (rad).</summary>
    internal const int FlatSpotAngle = 8;
    /// <summary>Angle matière balayé depuis le dernier vidage (rad, signé).</summary>
    internal const int FlatSpotSweep = 9;
    /// <summary>Temps couvert par l'accumulation (s).</summary>
    internal const int Time = 10;
    internal const int Stride = 11;

    /// <summary>Ajoute l'énergie d'un pas de glissement et l'intervalle d'angle matière balayé (<c>spinFrom</c> à <c>spinTo</c>, du pas).</summary>
    internal static void AddFlatSpot(Span<float> acc, float spinFrom, float spinTo, float slipJoules)
    {
        acc[FlatSpotJoules] += slipJoules;
        acc[FlatSpotAngle] = spinTo;
        acc[FlatSpotSweep] += spinFrom - spinTo;
    }

    /// <summary>Dépose sur le plat l'énergie accumulée sur l'intervalle balayé depuis le dernier vidage, puis remet l'énergie et l'intervalle à 0.</summary>
    internal static void DrainFlatSpot(Span<float> acc, TireFlatSpotState flatSpots, int wheel, float halfPatchRad,
        in TireModelSettings settings, float referencePatchAreaM2)
    {
        if (acc[FlatSpotJoules] > 0f)
            flatSpots.Deposit(wheel, acc[FlatSpotAngle] + acc[FlatSpotSweep], acc[FlatSpotAngle], halfPatchRad, acc[FlatSpotJoules],
                in settings, referencePatchAreaM2);
        acc[FlatSpotJoules] = 0f;
        acc[FlatSpotSweep] = 0f;
    }

    internal static Span<float> Of(float[] all, int wheel) => all.AsSpan(wheel * Stride, Stride);
}
