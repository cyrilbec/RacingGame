using System;
using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>Secousse de caméra : décalage habitacle (ISO), tangage habitacle (rad, positif = vers le bas), décalage poursuite (repère caisse).</summary>
public readonly record struct CameraShake(Vector3 CockpitOffsetIso, float CockpitPitchDownRad, Vector3 ChaseOffsetBody);

/// <summary>Mouvement de caméra piloté par la force spécifique (contrat-mouvement.md).</summary>
public sealed class CameraMotion
{
    private const float Gravity = 9.80665f;
    private const float MaxDeltaSeconds = 0.1f;
    private const float MaxSubstepSeconds = 1f / 480f;
    private const float MaxForceComponent = 50f;

    private const float CockpitHighPassHz = 4f;
    private const float CockpitOmega = 2f * MathF.PI * 9f;
    private const float CockpitZeta = 0.35f;
    private const float CockpitPitchGain = 0.6f;
    private const float CockpitPitchLimitRad = 0.01f;
    private static readonly Vector3 CockpitLimit = new(0.015f);

    private const float ChaseOmega = 2f * MathF.PI * 1.5f;
    private const float ChaseZeta = 0.8f;
    private static readonly Vector3 ChaseStiffness = new(3.0f, 1.5f, 1.5f);
    private static readonly Vector3 ChaseLimit = new(0.5f, 0.35f, 0.35f);

    private Vector3 _low;
    private Vector3 _cockpit;
    private Vector3 _cockpitVelocity;
    private Vector3 _chase;
    private Vector3 _chaseVelocity;

    public CameraShake Current { get; private set; }

    public void Reset()
    {
        _low = Vector3.Zero;
        _cockpit = Vector3.Zero;
        _cockpitVelocity = Vector3.Zero;
        _chase = Vector3.Zero;
        _chaseVelocity = Vector3.Zero;
        Current = default;
    }

    /// <param name="intensity">0 à 2.</param>
    public void Step(float deltaSeconds, Vector3 specificForceBody, float intensity)
    {
        if (!(deltaSeconds > 0f) || !float.IsFinite(deltaSeconds)) return;
        if (!IsFinite(specificForceBody))
        {
            Reset();
            return;
        }

        float dt = MathF.Min(deltaSeconds, MaxDeltaSeconds);
        Vector3 limit = new(MaxForceComponent);
        Vector3 d = Vector3.Clamp(specificForceBody - new Vector3(0f, 0f, Gravity), -limit, limit);

        int steps = Math.Max(1, (int)MathF.Ceiling(dt / MaxSubstepSeconds));
        float h = dt / steps;
        float lowAlpha = 1f - MathF.Exp(-h * 2f * MathF.PI * CockpitHighPassHz);
        float cockpitOmega2 = CockpitOmega * CockpitOmega;
        float cockpitDamping = 2f * CockpitZeta * CockpitOmega;
        float chaseOmega2 = ChaseOmega * ChaseOmega;
        float chaseDamping = 2f * ChaseZeta * ChaseOmega;

        for (int i = 0; i < steps; i++)
        {
            _low += (d - _low) * lowAlpha;
            Vector3 highPassed = d - _low;

            Vector3 cockpitAcceleration = -0.5f * highPassed - cockpitOmega2 * _cockpit - cockpitDamping * _cockpitVelocity;
            _cockpitVelocity += cockpitAcceleration * h;
            _cockpit += _cockpitVelocity * h;
            Bound(ref _cockpit, ref _cockpitVelocity, CockpitLimit);

            Vector3 chaseAcceleration = -(ChaseStiffness * d) - chaseOmega2 * _chase - chaseDamping * _chaseVelocity;
            _chaseVelocity += chaseAcceleration * h;
            _chase += _chaseVelocity * h;
            Bound(ref _chase, ref _chaseVelocity, ChaseLimit);
        }

        float pitch = Math.Clamp(-_cockpit.Z * CockpitPitchGain, -CockpitPitchLimitRad, CockpitPitchLimitRad);
        float scale = Math.Clamp(intensity, 0f, 2f);
        Current = new CameraShake(_cockpit * scale, pitch * scale, _chase * scale);
    }

    /// <summary>Butée symétrique : la composante de vitesse vers la butée est annulée.</summary>
    private static void Bound(ref Vector3 position, ref Vector3 velocity, Vector3 limit)
    {
        Vector3 clamped = Vector3.Clamp(position, -limit, limit);
        if (clamped.X != position.X) velocity.X = 0f;
        if (clamped.Y != position.Y) velocity.Y = 0f;
        if (clamped.Z != position.Z) velocity.Z = 0f;
        position = clamped;
    }

    private static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
