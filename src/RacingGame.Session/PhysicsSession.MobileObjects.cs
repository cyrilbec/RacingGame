using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>One stable slot per original body or piece, expressed in ISO 8855 and SI units.</summary>
public struct MobileObjectState
{
    public Vector3 PositionMeters { get; internal set; }
    public Quaternion Orientation { get; internal set; }
    public Vector3 VelocityMps { get; internal set; }
    public Vector3 AngularVelocityRadPerSec { get; internal set; }
    public float MeanForceNewtons { get; internal set; }
    public bool Active { get; internal set; }
    public bool Sleeping { get; internal set; }
    public bool Broken { get; internal set; }
    internal float RestSeconds;
    internal int WindowCursor;
    internal double WindowImpulseNs;
}

public sealed partial class PhysicsSession
{
    private MobileObjectWorld? _mobileWorld;
    public ReadOnlySpan<MobileObjectState> MobileObjects => _mobileWorld is { } world ? world.States : [];
    /// <summary>Headless fingerprint scenario only: false runs the full contact loops instead of the grid.</summary>
    internal bool MobileGridEnabled
    {
        get => _mobileWorld?.UseGrid ?? true;
        set { if (_mobileWorld is { } world) world.UseGrid = value; }
    }
    public ReadOnlySpan<string> MobileObjectIds => _mobileWorld is { } world ? world.Ids : [];

    public void ConfigureMobileObjects(MobileObjectDefinition[] definitions, ITrackQuery terrain)
    {
        if (Attempt != 0) throw new InvalidOperationException("Configure mobile objects before the first reset.");
        _mobileWorld = definitions.Length == 0 ? null : new(definitions, terrain, Rate);
        RefreshTracksideBindingIds();
    }
}
