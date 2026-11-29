using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private static readonly float Diagonal = MathF.Sqrt(.5f);

    // Full mode only: mutable copy of the collision spheres, whose centers recede with the crush of their zone.
    private ChassisCollisionSphere[]? _crushedSpheres;

    /// <summary>Direction of the recoil of a zone in vehicle coordinates: the inward side of its outward normal (front: -X).</summary>
    private static Vector3 CrushDirection(DamageZone zone) => zone switch
    {
        DamageZone.Front => -Vector3.UnitX,
        DamageZone.FrontLeft => new(-Diagonal, -Diagonal, 0f),
        DamageZone.FrontRight => new(-Diagonal, Diagonal, 0f),
        DamageZone.Left => -Vector3.UnitY,
        DamageZone.Right => Vector3.UnitY,
        DamageZone.RearLeft => new(Diagonal, -Diagonal, 0f),
        DamageZone.RearRight => new(Diagonal, Diagonal, 0f),
        DamageZone.Rear => Vector3.UnitX,
        DamageZone.Floor => Vector3.UnitZ,
        _ => -Vector3.UnitZ
    };

    private void ResetDamage()
    {
        _damage?.Reset();
        UpdateCrushedSpheres(true);
    }

    /// <summary>Full mode: the preallocated copy is restored to the specs (reset) or moved by the crush of the zones (end of step).</summary>
    private void UpdateCrushedSpheres(bool reset)
    {
        if (_crushedSpheres is not { } crushed || _specs.ChassisCollisionSpheres is not { } nominal) return;
        for (int i = 0; i < crushed.Length; i++)
        {
            float crush = reset ? 0f : _damage!.State.CrushMeters[(int)nominal[i].Zone];
            crushed[i] = nominal[i] with { CenterMeters = nominal[i].CenterMeters + CrushDirection(nominal[i].Zone) * crush };
        }
    }
}
