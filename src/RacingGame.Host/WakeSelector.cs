using System.Numerics;

namespace RacingGame.Host;

/// <summary>Voiture retenue pour le souffle de la végétation (contrat-souffle.md) : repère du moteur.</summary>
public struct WakeCar
{
    /// <summary>Position de la voiture.</summary>
    public Vector3 Position;
    /// <summary>Vitesse (m/s).</summary>
    public float Speed;
    /// <summary>Direction unitaire de la vitesse (le client l'aplatit sur le sol).</summary>
    public Vector3 Direction;
}

/// <summary>
/// Choix des voitures qui soufflent la végétation : les <see cref="MaxCars"/> plus proches de la caméra dont la vitesse dépasse
/// <see cref="MinSpeedMps"/>, lues dans <see cref="FrameView"/> seulement (<c>Body</c>, <c>Opponents</c>, <c>SprayCars</c>, <c>Camera</c>).
/// Aucune allocation. Un client écrit le résultat dans ses globales (Godot) ou ses paramètres de matériau (Unreal).
/// </summary>
public static class WakeSelector
{
    /// <summary>Nombre maximal de voitures retenues.</summary>
    public const int MaxCars = 8;

    /// <summary>Vitesse minimale d'une voiture retenue (m/s).</summary>
    public const float MinSpeedMps = 10f;

    /// <summary>
    /// Remplit <paramref name="output"/> (au moins <see cref="MaxCars"/> éléments) par distance croissante à la caméra ;
    /// retourne le nombre de voitures retenues (0 à l'arrêt ou sans image).
    /// </summary>
    public static int Select(in FrameView view, Span<WakeCar> output)
    {
        if (view.Version == 0) return 0;
        Vector3 camera = view.Camera.Pose.Position;
        int cars = Math.Min(1 + view.OpponentCount, FrameView.MaxSprayCars);
        int count = 0;
        Span<float> distance = stackalloc float[MaxCars];
        for (int c = 0; c < cars; c++)
        {
            Vector3 velocity = view.SprayCars[c].Velocity;
            float speed = velocity.Length();
            if (!(speed > MinSpeedMps)) continue;
            Vector3 position = c == 0 ? view.Body.Position : view.Opponents[c - 1].Body.Position;
            float d = Vector3.DistanceSquared(position, camera);
            int slot = count < MaxCars ? count : MaxCars - 1;
            if (count == MaxCars && d >= distance[slot]) continue;
            while (slot > 0 && distance[slot - 1] > d)
            {
                distance[slot] = distance[slot - 1];
                output[slot] = output[slot - 1];
                slot--;
            }
            distance[slot] = d;
            output[slot] = new WakeCar
            {
                Position = position, Speed = speed, Direction = velocity / speed,
            };
            if (count < MaxCars) count++;
        }
        return count;
    }
}
