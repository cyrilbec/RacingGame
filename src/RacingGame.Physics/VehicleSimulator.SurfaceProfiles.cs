using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Physics;

public sealed partial class VehicleSimulator
{
    private KerbTeethField? _kerbTeeth;
    private SlabJointField? _slabJoints;
    private readonly float[] _wheelKerbCoverage = new float[4];
    private float _sampledKerbCoverage;

    /// <summary>Profils de relief ajoutés par la piste sous le centre du contact : dents de vibreur, puis joints de dalles.</summary>
    private void ApplySurfaceProfiles(Vector3 center, Vector3 wheelForward, float halfLength, float halfWidth, ref TrackSurfaceSample surface)
    {
        ApplyKerbTeeth(center, wheelForward, halfLength, halfWidth, ref surface);
        ApplySlabJoints(center, wheelForward, halfLength, halfWidth, ref surface);
    }

    /// <summary>Ajoute les dents de vibreur sous le centre du contact : hauteur, normale inclinée par la pente, couverture mémorisée.</summary>
    private void ApplyKerbTeeth(Vector3 center, Vector3 wheelForward, float halfLength, float halfWidth, ref TrackSurfaceSample surface)
    {
        _sampledKerbCoverage = 0f;
        if (_kerbTeeth is null) return;
        Vector3 heading = TangentDirection(wheelForward, Vector3.UnitZ);
        if (!_kerbTeeth.TrySample(new(center.X, center.Y), new(heading.X, heading.Y), halfLength, halfWidth, out KerbTeethSample teeth))
            return;
        _sampledKerbCoverage = teeth.Coverage;
        surface.HeightMeters += teeth.HeightMeters;
        Vector3 n = surface.Normal;
        float k = n.Z * teeth.Slope;
        Vector3 tilted = new(n.X - k * teeth.AlongXY.X, n.Y - k * teeth.AlongXY.Y, n.Z);
        if (tilted.LengthSquared() > 1e-6f) surface.Normal = Vector3.Normalize(tilted);
    }

    /// <summary>Ajoute les marches des joints de dalles : hauteur, normale n' = normalize(n - n.Z (pente, 0)). Rugosité inchangée.</summary>
    private void ApplySlabJoints(Vector3 center, Vector3 wheelForward, float halfLength, float halfWidth, ref TrackSurfaceSample surface)
    {
        if (_slabJoints is null) return;
        Vector3 heading = TangentDirection(wheelForward, Vector3.UnitZ);
        if (!_slabJoints.TrySample(new(center.X, center.Y), new(heading.X, heading.Y), halfLength, halfWidth, out SlabJointSample joints))
            return;
        surface.HeightMeters += joints.HeightMeters;
        Vector3 n = surface.Normal;
        Vector3 tilted = new(n.X - n.Z * joints.SlopeXY.X, n.Y - n.Z * joints.SlopeXY.Y, n.Z);
        if (tilted.LengthSquared() > 1e-6f) surface.Normal = Vector3.Normalize(tilted);
    }
}
