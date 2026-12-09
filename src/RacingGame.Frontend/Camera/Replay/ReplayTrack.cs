using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>Route échantillonnée tous les 2 m (repère ISO) : stations, tangentes, plus proche échantillon. Squelette : corps vides.</summary>
public sealed class ReplayTrack
{
    public const float StepMeters = 2f;

    private readonly Vector3[] _centers;

    public ReplayTrack(ReadOnlySpan<Vector3> centers, float lapMeters)
    {
        _centers = centers.ToArray();
        LapMeters = lapMeters;
    }

    public float LengthMeters => _centers.Length > 1 ? (_centers.Length - 1) * StepMeters : 0f;
    public float LapMeters { get; }

    public Vector3 CenterAt(float station) => default;
    public Vector3 ForwardAt(float station) => Vector3.UnitX;
    public float NearestStation(Vector3 position) => 0f;
    public float AheadMeters(float from, float to) => 0f;
}
