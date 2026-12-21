using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Session.Rollback;

/// <summary>
/// Lissage de la présentation à la bascule du rollback (contrat-rollback.md, section 6). Le décalage de pose (<c>Δp</c>, <c>Δq</c>) ne s'applique qu'à la
/// pose publiée du joueur et décroît en <c>e^{−t/0,1 s}</c> ; le décalage du couple de volant <c>T_off</c> ramène le couple publié sur le couple physique
/// à au plus <see cref="TorqueRampPerSecond"/> N·m par seconde. Ni la physique, ni la télémétrie, ni le replay n'en voient rien. Sans allocation.
/// </summary>
internal sealed class PresentationSmoother
{
    /// <summary>Constante de temps du décalage de pose (s).</summary>
    public const float PoseTimeConstantSeconds = .1f;
    /// <summary>Au-delà de ce saut (m), la pose est publiée telle quelle.</summary>
    public const float MaxPoseJumpMeters = 2f;
    /// <summary>Couple de référence (N·m) quand la composition n'en transmet pas : défaut de <c>ForceFeedbackSettings.ReferenceTorqueNm</c>.</summary>
    public const float DefaultTorqueReferenceNm = 12f;

    private readonly float _poseDecay;
    private readonly float _rampPerStep;
    private Vector3 _shift;
    private Quaternion _rotation = Quaternion.Identity;
    private float _torqueOffset;

    public PresentationSmoother(float dt, float torqueReferenceNm = DefaultTorqueReferenceNm)
    {
        _poseDecay = MathF.Exp(-dt / PoseTimeConstantSeconds);
        TorqueRampPerSecond = 10f * torqueReferenceNm;
        _rampPerStep = TorqueRampPerSecond * dt;
    }

    /// <summary>Vitesse de retour du décalage du couple : <c>10 · TorqueReferenceNm</c> par seconde.</summary>
    public float TorqueRampPerSecond { get; }

    public Vector3 PoseShift => _shift;
    public Quaternion PoseRotation => _rotation;
    public float TorqueOffsetNm => _torqueOffset;
    /// <summary>Vrai tant qu'un décalage de pose est à rendre.</summary>
    public bool HasPoseShift => _shift != Vector3.Zero || _rotation != Quaternion.Identity;

    public void Reset()
    {
        _shift = Vector3.Zero;
        _rotation = Quaternion.Identity;
        _torqueOffset = 0f;
    }

    /// <summary>Début d'un pas : le décalage de pose décroît d'un facteur <c>λ</c>, celui du couple de <c>R·dt</c> vers zéro.</summary>
    public void Advance()
    {
        if (HasPoseShift)
        {
            _shift *= _poseDecay;
            _rotation = Quaternion.Slerp(Quaternion.Identity, _rotation, _poseDecay);
            if (_shift.LengthSquared() < 1e-10f && MathF.Abs(_rotation.W) > 1f - 1e-9f) { _shift = Vector3.Zero; _rotation = Quaternion.Identity; }
        }
        if (_torqueOffset > 0f) _torqueOffset = MathF.Max(0f, _torqueOffset - _rampPerStep);
        else if (_torqueOffset < 0f) _torqueOffset = MathF.Min(0f, _torqueOffset + _rampPerStep);
    }

    /// <summary>
    /// Bascule : <paramref name="publishedBefore"/> est la pose publiée au dernier pas, <paramref name="physicalAfter"/> celle de la nouvelle ligne au même instant.
    /// Le décalage rend la pose publiée continue ; un saut de plus de 2 m n'est pas lissé.
    /// </summary>
    public void OnPoseSwitch(Vector3 physicalBefore, Quaternion orientationBefore, Vector3 physicalAfter, Quaternion orientationAfter)
    {
        Vector3 publishedBefore = physicalBefore + _shift;
        Quaternion publishedOrientation = Quaternion.Normalize(_rotation * orientationBefore);
        Vector3 jump = publishedBefore - physicalAfter;
        if (!float.IsFinite(jump.X + jump.Y + jump.Z) || jump.Length() > MaxPoseJumpMeters)
        {
            _shift = Vector3.Zero;
            _rotation = Quaternion.Identity;
            return;
        }
        _shift = jump;
        _rotation = Quaternion.Normalize(publishedOrientation * Quaternion.Conjugate(orientationAfter));
    }

    /// <summary>Premier pas après la bascule : le couple publié reste continu, <c>T_off = T_publié(dernier) − T_phys(premier pas)</c>.</summary>
    public void OnTorqueSwitch(float lastPublishedNm, float firstPhysicalNm)
    {
        float offset = lastPublishedNm - firstPhysicalNm;
        _torqueOffset = float.IsFinite(offset) ? offset : 0f;
    }

    /// <summary>La pose publiée : la pose physique et le décalage.</summary>
    public VehicleFrame Apply(in VehicleFrame frame)
    {
        if (!HasPoseShift) return frame;
        VehicleState state = frame.State with
        {
            PositionMeters = frame.State.PositionMeters + _shift,
            Orientation = Quaternion.Normalize(_rotation * frame.State.Orientation)
        };
        return frame with { State = state };
    }
}
