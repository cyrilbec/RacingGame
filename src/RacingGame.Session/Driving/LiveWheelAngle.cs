namespace RacingGame.Session.Driving;

/// <summary>
/// Angle du volant affiché (et des mains) d'après la dernière lecture du volant physique, au moment de construire l'image, au lieu de
/// l'angle appliqué au dernier pas physique (vieux de un à deux pas, plus l'intervalle d'image). La physique n'est pas touchée : seul
/// l'affichage change. Le poids du volant lu monte et descend avec un lissage : une donnée périmée (plus de
/// <see cref="MaxAgeSeconds"/>), d'une autre génération de liaisons ou sans axe analogique ramène en douceur l'angle publié par la physique.
/// </summary>
public sealed class LiveWheelAngle
{
    /// <summary>Âge au-delà duquel la lecture du volant est périmée, en secondes.</summary>
    public const double MaxAgeSeconds = 0.05;
    private const float RiseSeconds = 0.05f, FallSeconds = 0.15f, MaxStepSeconds = 0.1f;

    private FastAxes _fast;
    private float _weight;

    /// <summary>Part du volant lu dans le dernier angle rendu, de 0 (angle de la physique) à 1.</summary>
    public float Weight => _weight;

    public void Reset()
    {
        _fast = default;
        _weight = 0f;
    }

    /// <param name="channel">Canal des axes rapides ; lu par le fil principal seulement.</param>
    /// <param name="generation">Génération des liaisons courantes ; une lecture d'une autre génération est ignorée.</param>
    /// <param name="analog">Volant analogique actif (ni clavier, ni touches de direction, commandes actives).</param>
    /// <param name="physicsAngleRad">Angle du volant publié par la physique (repli).</param>
    /// <param name="wheelRangeDegrees">Rotation butée à butée du volant du profil.</param>
    /// <param name="lockRad">Angle de volant atteignant le braquage maximal de la voiture.</param>
    /// <param name="now">Instant courant, sur l'horloge des horodatages des axes ; <paramref name="frequency"/> ticks par seconde.</param>
    public float Resolve(FastAxisChannel channel, long generation, bool analog, float physicsAngleRad, float wheelRangeDegrees,
        float lockRad, long now, long frequency, float deltaSeconds)
    {
        if (channel.TryReadForDisplay(out FastAxes read)) _fast = read;
        long maxAge = (long)(MaxAgeSeconds * frequency);
        bool fresh = analog && (_fast.Valid & FastAxisMask.Steering) != 0 && _fast.Generation == generation
            && _fast.Timestamp > 0 && now - _fast.Timestamp <= maxAge
            && float.IsFinite(physicsAngleRad) && float.IsFinite(lockRad) && lockRad > 0f;
        float dt = Math.Clamp(float.IsFinite(deltaSeconds) ? deltaSeconds : 0f, 0f, MaxStepSeconds);
        float target = fresh ? 1f : 0f;
        float tau = fresh ? RiseSeconds : FallSeconds;
        _weight += (target - _weight) * (1f - MathF.Exp(-dt / tau));
        if (_weight < 1e-3f)
        {
            _weight = 0f;
            return physicsAngleRad;
        }
        if (!float.IsFinite(lockRad) || lockRad <= 0f) return physicsAngleRad;
        float live = Math.Clamp(DriverControlRamps.PhysicalWheelAngle(_fast.Steering, wheelRangeDegrees), -lockRad, lockRad);
        return physicsAngleRad + (live - physicsAngleRad) * _weight;
    }
}
