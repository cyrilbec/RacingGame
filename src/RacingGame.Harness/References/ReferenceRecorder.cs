using System.Numerics;
using RacingGame.Physics.Contracts;

namespace RacingGame.Harness.References;

public sealed class ReferenceRecorder
{
    private static readonly (string Name, string Unit, double Abs, double Rel)[] Defaults =
    [
        ("x", "m", 0.05, 0), ("y", "m", 0.05, 0), ("speed_mps", "m/s", 0.02, 0.001), ("yaw_rad", "rad", 0.002, 0),
        ("yaw_rate_rps", "rad/s", 0.005, 0.01), ("rpm", "tr/min", 20, 0.002), ("gear", "-", 0, 0), ("steer_rad", "rad", 0.002, 0.01),
        ("fz_fl", "N", 25, 0.01), ("fz_fr", "N", 25, 0.01), ("fz_rl", "N", 25, 0.01), ("fz_rr", "N", 25, 0.01),
    ];

    private readonly string _description;
    private readonly int _hz;
    private readonly int _sampleHz;
    private readonly List<double>[] _values = Enumerable.Range(0, Defaults.Length).Select(_ => new List<double>()).ToArray();
    private readonly List<(string Name, string Unit, double Abs, double Rel, List<double> Values)> _extras = [];
    private double _yaw;
    private bool _hasYaw;

    public ReferenceRecorder(string id, string description, int hz, int sampleHz = 20)
    {
        if (sampleHz <= 0 || hz % sampleHz != 0)
            throw new ArgumentException($"hz ({hz}) doit être multiple de sampleHz ({sampleHz}).");
        Id = id;
        _description = description;
        _hz = hz;
        _sampleHz = sampleHz;
    }

    public string Id { get; }

    public void Sample(in VehicleState state, in PhysicsTelemetry telemetry, float roadWheelAngleRad)
    {
        Vector3 f = Vector3.Transform(Vector3.UnitX, state.Orientation);
        double raw = Math.Atan2(f.Y, f.X);
        if (!_hasYaw) { _yaw = raw; _hasYaw = true; }
        else
        {
            double d = raw - _yaw;
            while (d > Math.PI) d -= 2 * Math.PI;
            while (d <= -Math.PI) d += 2 * Math.PI;
            _yaw += d;
        }
        double[] row =
        [
            state.PositionMeters.X, state.PositionMeters.Y, state.LinearVelocityMps.Length(), _yaw, state.AngularVelocityRadPerSec.Z,
            state.EngineRpm, state.Gear, roadWheelAngleRad,
            telemetry.FrontLeft.NormalLoadNewtons, telemetry.FrontRight.NormalLoadNewtons,
            telemetry.RearLeft.NormalLoadNewtons, telemetry.RearRight.NormalLoadNewtons,
        ];
        for (int i = 0; i < row.Length; i++) _values[i].Add(row[i]);
    }

    public void Extra(string name, string unit, double abs, double rel, double value)
    {
        int at = _extras.FindIndex(e => e.Name == name);
        if (at < 0) { _extras.Add((name, unit, abs, rel, [])); at = _extras.Count - 1; }
        _extras[at].Values.Add(value);
    }

    public ReferenceTrace Build()
    {
        var channels = new List<ReferenceChannel>();
        for (int i = 0; i < Defaults.Length; i++)
            channels.Add(new ReferenceChannel(Defaults[i].Name, Defaults[i].Unit, Defaults[i].Abs, Defaults[i].Rel, _values[i].ToArray()));
        foreach (var e in _extras)
            channels.Add(new ReferenceChannel(e.Name, e.Unit, e.Abs, e.Rel, e.Values.ToArray()));
        return new ReferenceTrace(Id, _description, _hz, _sampleHz, channels.ToArray());
    }
}
