using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness.References.Courses;

/// <summary>
/// Ligne droite à 40 m/s (1 000 Hz, fréquence des raies des dents et des dalles) sur une bosse de 30 mm, une bande de dents de vibreur
/// et une suite de joints de dalles : charges verticales des quatre roues (canaux par défaut).
/// </summary>
public sealed class AVibreursBossesDallesGt3r() : SolverCourse("a-vibreurs-bosses-dalles-gt3r",
    "Porsche 992 GT3 R, ligne droite à 40 m/s sur bosse, dents et dalles (30 s, 1 000 Hz)", "2024_porsche_992_gt3_r", 1000, 30f)
{
    private const float Speed = 40f, BumpStart = 250f, BumpLength = 1f, BumpHeight = .03f;
    private float _integral;

    private sealed class ProfileTrack : ITrackQuery, ITrackKerbTeeth, ITrackSlabJoints
    {
        public KerbTeethField? KerbTeeth { get; set; }
        public SlabJointField? SlabJoints { get; set; }

        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            float u = (point.X - BumpStart) / BumpLength;
            float height = u is > 0f and < 1f ? BumpHeight * MathF.Sin(MathF.PI * u) : 0f;
            sample = new TrackSurfaceSample
            {
                HeightMeters = height, Normal = Vector3.UnitZ, GripScale = 1f, Surface = SurfaceType.TarmacDry, MaterialId = SurfaceMaterialId.Asphalt
            };
            return true;
        }
    }

    protected override (VehicleSimulator Solver, VehicleFrame Frame) Build(VehicleSpecs specs)
    {
        _integral = 0f;
        List<float[]> strip = [];
        for (int i = 0; i <= 120; i++) strip.Add([300f + i, 1.3f]);
        List<SlabJointDefinition> joints = [];
        for (int j = 0; j < 60; j++)
        {
            float x = 500f + j * 6f;
            List<float[]> points = [];
            for (int i = 0; i <= 12; i++) points.Add([x, 6f - i]);
            joints.Add(new SlabJointDefinition($"j{j:D4}", .004f, [.. points]));
        }
        ProfileTrack track = new()
        {
            KerbTeeth = new KerbTeethField([new KerbStripDefinition("course", 1.0f, .30f, .008f, 0f, [.. strip])]),
            SlabJoints = new SlabJointField(new SlabsDefinition(1, 2f, [.. joints]))
        };
        VehicleSimulator solver = new(new SimulationSetup(specs, track));
        VehicleFrame frame = solver.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - .07f), Quaternion.Identity));
        return (solver, frame);
    }

    protected override DriverInputs Inputs(VehicleSpecs specs, int step, float seconds, in VehicleFrame last)
    {
        float v = last.State.LinearVelocityMps.X;
        _integral = Math.Clamp(_integral + (Speed - v) * .3f / 1000f, 0f, 1f);
        return new DriverInputs
        {
            RequestedGear = v < 14f ? 2 : v < 24f ? 3 : v < 33f ? 4 : v < 44f ? 5 : 6,
            Throttle = Math.Clamp(.1f * (Speed - v) + _integral, 0f, 1f), Brake = Math.Clamp((v - Speed - 1f) * .2f, 0f, .4f)
        };
    }
}
