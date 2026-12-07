using RacingGame.Frontend;

namespace RacingGame.Host;

/// <summary>
/// Placement des particules de pneus et de gerbes (plan 81, <c>contrat-placement.md</c>) : calcul en ISO 8855, sortie dans le repère du moteur.
/// Squelette du prompt 03 : les méthodes sont vides, le prompt 04 les remplit.
/// </summary>
internal sealed class ParticlePublisher
{
    private readonly float[] _frontRadius = new float[FrameView.MaxSprayCars], _rearRadius = new float[FrameView.MaxSprayCars];

    /// <summary>Rayons des roues 0-1 et 2-3 de la voiture <paramref name="car"/> (0 = joueur) ; non configurée : 0,33 m.</summary>
    public void Configure(int car, float frontRadiusMeters, float rearRadiusMeters)
    {
        if ((uint)car >= (uint)_frontRadius.Length) return;
        _frontRadius[car] = frontRadiusMeters;
        _rearRadius[car] = rearRadiusMeters;
    }

    /// <summary>Générateur remis à 1847, tampon vidé.</summary>
    public void Reset()
    {
    }

    /// <summary>Remplace le contenu de <c>buffers.ParticleSpawns</c> et <c>ParticleSpawnsDropped</c>, après <see cref="EffectsPublisher"/> sur la même vue.</summary>
    public void Publish(in FrameView view, EngineCoordinates coordinates, HostBuffers buffers) => buffers.CommitParticles(0, 0);
}
