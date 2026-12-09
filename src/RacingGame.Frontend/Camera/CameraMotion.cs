using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>Secousse de caméra : décalage habitacle (ISO), tangage habitacle (rad, positif = vers le bas), décalage poursuite (repère caisse).</summary>
public readonly record struct CameraShake(Vector3 CockpitOffsetIso, float CockpitPitchDownRad, Vector3 ChaseOffsetBody);

/// <summary>Mouvement de caméra piloté par la force spécifique. Squelette : le calcul est à écrire (prompt 02).</summary>
public sealed class CameraMotion
{
    public CameraShake Current { get; private set; }

    public void Reset() => Current = default;

    /// <param name="intensity">0 à 2.</param>
    public void Step(float deltaSeconds, Vector3 specificForceBody, float intensity)
    {
    }
}
