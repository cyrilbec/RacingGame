using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Track;

namespace RacingGame.AI;

/// <summary>
/// Grip the water leaves along a <see cref="RacingLine"/>: one factor per node, the mean of <c>(1 - w) + w * wetRatio</c> over
/// the swath of the car (± <see cref="HalfSwathMeters"/> around the line), and the speed above which a node aquaplanes.
/// Read from the <see cref="TrackWaterState"/> every <see cref="RefreshSeconds"/> of simulated time by the driver, outside the
/// solver step; the arrays are allocated once. A dry track gives one everywhere and no cap.
/// </summary>
public sealed class WetGripField
{
    public const float RefreshSeconds = 5f, HalfSwathMeters = 1f, AquaplaningDepthMeters = .001f, AquaplaningMargin = .9f;
    private const int Lateral = 3;
    private readonly DrivableCorridor _corridor;
    private readonly RacingLine _line;
    private readonly TrackWaterState _water;
    private readonly float _wetRatio, _pressureKpa, _evacuationMeters, _treadLeft;
    private readonly float[] _grip, _cap;

    /// <param name="wetRatio">Lateral grip of the mounted compound on a wet road over its grip on a dry one.</param>
    public WetGripField(RacingLine line, TrackWaterState water, in VehicleSpecs specs)
        : this(line, water, WetRatioOf(in specs), specs.GetTireModel(true).NominalPressureBar * 100f, specs.EvacuationMeters) { }

    public WetGripField(RacingLine line, TrackWaterState water, float wetRatio, float pressureKilopascals, float evacuationMeters, float treadLeft = 1f)
    {
        if (!(wetRatio > 0f && wetRatio <= 1.5f) || !(pressureKilopascals > 0f))
            throw new ArgumentOutOfRangeException(nameof(wetRatio), "The wet ratio and the pressure must be positive.");
        _line = line;
        _corridor = line.Corridor;
        _water = water;
        _wetRatio = wetRatio;
        _pressureKpa = pressureKilopascals;
        _evacuationMeters = evacuationMeters;
        _treadLeft = treadLeft;
        _grip = new float[_corridor.Count];
        _cap = new float[_corridor.Count];
        Array.Fill(_grip, 1f);
        Array.Fill(_cap, float.PositiveInfinity);
    }

    /// <summary>Lateral grip of the compound mounted on the wet profile over its dry profile.</summary>
    public static float WetRatioOf(in VehicleSpecs specs) =>
        specs.TarmacWetProfile.LateralGrip / specs.TarmacDryProfile.LateralGrip;

    /// <summary>Grip factor of every node, in (0, 1.5].</summary>
    public IReadOnlyList<float> Grip => _grip;
    /// <summary>Speed cap of every node in m/s: 0.9 times the onset of aquaplaning where the film exceeds 1 mm, else infinity.</summary>
    public IReadOnlyList<float> SpeedCap => _cap;

    /// <summary>Mean of <see cref="Grip"/> over the nodes, updated at every <see cref="Refresh"/> (one before the first one).</summary>
    public float MeanGrip { get; private set; } = 1f;

    /// <summary>Reads the water under the line into <see cref="Grip"/> and <see cref="SpeedCap"/>.</summary>
    public void Refresh()
    {
        float h0 = _water.Settings.WetnessReferenceMeters;
        float total = 0f;
        for (int i = 0; i < _grip.Length; i++)
        {
            float station = _corridor.FirstStation + i * _corridor.SpacingMeters;
            // Corridor offsets run to the right, the water grid to the left.
            float centre = -_line.Offsets[i], sum = 0f, cap = float.PositiveInfinity;
            for (int k = 0; k < Lateral; k++)
            {
                float depth = _water.DepthMeters(station, centre + (k - 1) * HalfSwathMeters);
                float w = TrackWaterState.Wetness(depth, h0);
                sum += (1f - w) + w * _wetRatio;
                if (depth > AquaplaningDepthMeters)
                {
                    float effective = depth - _evacuationMeters * _treadLeft;
                    if (effective > 0f) cap = MathF.Min(cap, AquaplaningMargin * Aquaplaning.OnsetSpeed(effective, _pressureKpa));
                }
            }
            _grip[i] = sum / Lateral;
            _cap[i] = cap;
            total += _grip[i];
        }
        MeanGrip = _grip.Length > 0 ? total / _grip.Length : 1f;
    }
}
