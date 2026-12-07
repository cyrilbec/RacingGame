using System.Numerics;
using RacingGame.Frontend.Wildlife;
using RacingGame.Session;

namespace RacingGame.Host.Wildlife;

/// <summary>État d'un groupe d'oiseaux.</summary>
internal enum BirdGroupState : byte { Calm, Alert, Airborne, Landing }

/// <summary>Pose d'un oiseau, repère ISO 8855 ; <c>Mesh</c> : 0 posé, 1 en vol ; <c>Species</c> : indice de <see cref="BirdWorldDefinition.Species"/>.</summary>
internal readonly record struct BirdPose(Vector3 PositionMeters, float YawRad, float PitchRad, float RollRad, float Scale,
    float FlapPhase01, float FlapAmplitude01, float Head01, byte Species, byte Mesh);

/// <summary>
/// Comportement des oiseaux (plan 64, <c>contrat-comportement.md</c>) : fonction des seuls échantillons de trafic et du temps, sans horloge ni
/// <c>System.Random</c>. Coquille : l'API est complète, aucun oiseau n'est encore produit.
/// </summary>
internal sealed partial class BirdWorld
{
    private readonly BirdWorldDefinition _definition;
    private readonly HostBirdDensity _density;

    public BirdWorld(BirdWorldDefinition definition, HostBirdDensity density)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _definition = definition;
        _density = density;
    }

    /// <summary>Nouvel essai ; la densité d'abri de pluie est fixée ici.</summary>
    public void Reset(float rainPercent)
    {
    }

    /// <summary>Un échantillon de trafic (20 Hz de temps simulé), pluie et vent (ISO, m/s) à ce temps.</summary>
    public void Step(in WildlifeTrafficSample sample, float rainPercent, Vector3 windMps)
    {
    }

    /// <summary>Poses au temps donné, groupes les plus proches d'abord ; ne modifie rien. Rend le nombre écrit.</summary>
    public int Evaluate(double timeSeconds, Vector3 viewerMeters, Span<BirdPose> destination) => 0;

    public BirdGroupState State(int group) => BirdGroupState.Calm;

    public int FlushCount(int group) => 0;

    public float Habituation(int group) => 0f;
}
