using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>dévers : patch de pneu sur un sol en pente (contrat-contact-pente.md, cas A à E), mesuré par la sonde du simulateur.</summary>
internal static class TireContactSlopeScenarios
{
    private const float Tolerance = 1e-4f;
    private static readonly float Bank31 = MathF.Tan(31f * MathF.PI / 180f);
    private static readonly float Bank5 = MathF.Tan(5f * MathF.PI / 180f);
    private static readonly Vector3 Center = new(0f, 0f, 0.3f);
    private static readonly Vector3 AlongX = Vector3.UnitX, AlongY = Vector3.UnitY;

    public static void CaseA(VehicleSpecs specs) => Check("A", specs, Bank31, AlongX, false, 0.051207f, 0.049138f, null);
    public static void CaseB(VehicleSpecs specs) =>
        Check("B", specs, Bank31, AlongX, true, 0f, 0f, Vector3.Normalize(new(0f, -Bank31, 1f)));
    public static void CaseC1(VehicleSpecs specs) => Check("C1", specs, Bank31, AlongY, false, 0.045711f, 0.044319f, null);
    public static void CaseC2(VehicleSpecs specs) =>
        Check("C2", specs, Bank31, AlongY, true, 0f, 0f, Vector3.Normalize(new(0f, -Bank31, 1f)));

    public static void CaseD(VehicleSpecs specs)
    {
        foreach (bool flag in new[] { true, false }) Check("D", specs, Bank5, AlongX, flag, 0f, 0f, null);
    }

    public static void CaseE(VehicleSpecs specs)
    {
        foreach (bool flag in new[] { true, false })
        {
            Check($"E", specs, 0f, AlongX, flag, 0.009103f, 0.007035f, Vector3.UnitZ, step: true);
        }
    }

    private static void Check(string name, VehicleSpecs specs, float bank, Vector3 forward, bool flag,
        float expectedRear, float expectedFront, Vector3? expectedNormal, bool step = false)
    {
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(new SlopeTrack(bank, flag, step));
        foreach ((bool front, float expected) in new[] { (false, expectedRear), (true, expectedFront) })
        {
            Require(sim.ProbeTireContact(Center, forward, front, out float height, out Vector3 normal), $"dévers : {name} : aucun contact");
            string axle = front ? "avant" : "arrière";
            Console.WriteLine($"  dévers {name} (drapeau {flag}) {axle} : hauteur {height:F6} m (attendu {expected:F6}), normale ({normal.X:F6} ; {normal.Y:F6} ; {normal.Z:F6})");
            Require(MathF.Abs(height - expected) <= Tolerance,
                $"dévers : {name} (drapeau {flag}) {axle} : hauteur mesurée {height:F6} m, attendue {expected:F6} m");
            if (expectedNormal is { } n)
                Require(Vector3.Distance(normal, n) <= Tolerance && MathF.Abs(normal.Y - n.Y) <= Tolerance,
                    $"dévers : {name} {axle} : normale mesurée ({normal.X:F6} ; {normal.Y:F6} ; {normal.Z:F6}), attendue ({n.X:F6} ; {n.Y:F6} ; {n.Z:F6})");
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class SlopeTrack(float bank, bool follows, bool step) : ITrackQuery, ITireContactPolicy
    {
        public bool TirePatchFollowsSlope => follows;

        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample
            {
                HeightMeters = step ? (point.Y > 0.05f ? 0.03f : 0f) : bank * point.Y,
                Normal = Vector3.Normalize(new Vector3(0f, -bank, 1f)),
                GripScale = 1f,
                Surface = SurfaceType.TarmacDry
            };
            return true;
        }
    }
}
