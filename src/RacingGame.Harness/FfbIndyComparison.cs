using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

public sealed partial class FfbPhysicsScenarios
{
    public void IndyComparison()
    {
        var front = vehicle.GetSuspension(true);
        var k = front.Kinematics!;
        var aero = vehicle.Aerodynamics!;
        var map = aero.AeroMap!;
        var cells = map.Cells.Select(row => row.Select(c => c with { FrontBalance = c.FrontBalance + .02f }).ToArray()).ToArray();
        // Reference hardpoint in vehicle coordinates, before the 3 mm caster adjustment.
        var stock = vehicle with { FrontSuspension = front with {
            Kinematics = k with { UpperOuter = k.UpperOuter with { X = 1.5021f } } } };
        Run("stock", stock);
        Run("caster", vehicle);
        Run("balance", stock with { Aerodynamics = aero with { AeroMap = map with { Cells = cells } } });

        void Run(string label, VehicleSpecs candidate)
        {
            VehicleSpecs specs = WithoutSyntheticRoughness(candidate);
            Trial Start() => new(specs, new FlatTrack(SurfaceType.TarmacDry), StaticSpawn(in specs), label, trace, Dt, Hz,
                tires: TireStartConditions.Optimal(in specs, 20f));
            static float Load(Trial t) => t.Telemetry.FrontLeft.NormalLoadNewtons + t.Telemetry.FrontRight.NormalLoadNewtons;
            static int Gear(float v) => v switch { < 34 => 1, < 43 => 2, < 53 => 3, < 61 => 4, _ => 5 };
            Trial line = Start();
            line.Accelerate(70 / 3.6f, gear: 1, timeoutSeconds: 20f);
            int gear = 1;
            float start = line.Speed, accel = 0f;
            for (int i = 1; i <= 20 * Hz && line.Speed < 228 / 3.6f; i++)
            {
                gear = Math.Max(gear, Gear(line.Speed));
                line.Step(new DriverInputs { RequestedGear = gear, Throttle = 1f });
                if (accel == 0 && line.Speed >= 130 / 3.6f) accel = (line.Speed - start) / (i * Dt * 9.81f);
            }
            if (line.Speed < 228 / 3.6f) throw new InvalidOperationException($"Indy134 {label} launch {line.Speed}");
            float load = Load(line), height = line.Telemetry.Aero!.Value.FrontRideHeightMeters * 1000f;
            float v0 = line.Speed;
            for (int i = 0; i < Hz / 2; i++) line.Step(new DriverInputs { RequestedGear = 5, Brake = .5f });
            Console.WriteLine(FormattableString.Invariant($"Indy134 {label} accel={accel:F4} load={load:F0} height={height:F3} brakeG={(v0-line.Speed)/4.905f:F4}"));

            foreach (float speed in new[] { 22f, 53f })
            {
                Trial t = Start();
                gear = 1;
                for (int j = 0; j < 20 * Hz && t.Speed < speed; j++)
                {
                    gear = Math.Max(gear, Gear(t.Speed));
                    t.Step(new DriverInputs { RequestedGear = gear, Throttle = .85f });
                }
                List<float> ratios = [], loads = [], velocities = [];
                for (int i = 0; i < 5 * Hz; i++)
                {
                    float angle = Math.Max(0, i * Dt - 2f) * (speed < 30 ? .55f : .28f);
                    t.Step(new DriverInputs { RequestedGear = Gear(speed), SteeringWheelAngleRad = angle,
                        Throttle = Math.Clamp(.22f + .3f * (speed - t.Speed), 0f, 1f) });
                    var l = t.Telemetry.FrontLeft;
                    var r = t.Telemetry.FrontRight;
                    float slip = MathF.Abs(l.SlipAngleRadians + r.SlipAngleRadians) * 90f / MathF.PI;
                    float fy = MathF.Abs(l.LateralForceNewtons + r.LateralForceNewtons);
                    float fz = Load(t);
                    if (slip is < 1.8f or > 2.2f || fy <= 0f || (speed < 30 ? fz >= 4000 : fz is < 5000 or > 6500)) continue;
                    ratios.Add(1000f * MathF.Abs(t.Torque) / fy);
                    loads.Add(fz);
                    velocities.Add(t.Speed);
                }
                if (ratios.Count == 0) throw new InvalidOperationException($"Indy134 {label} no samples at {speed}, final load={Load(t)} speed={t.Speed}");
                ratios.Sort();
                Console.WriteLine(FormattableString.Invariant($"Indy134 {label} v={velocities.Average():F2} Fz={loads.Average():F0} n={ratios.Count} mm={(ratios[(ratios.Count - 1) / 2] + ratios[ratios.Count / 2]) * .5f:F4}"));
            }
            var m = HandlingBench.VehicleLimit(specs, HandlingBench.TireLimit(specs, true).PeakSlipDeg,
                HandlingBench.TireLimit(specs, false).PeakSlipDeg);
            if (!float.IsFinite(m.AyAtTorquePeakRatio + m.TorqueAtAyPeakRatio + load + height + accel))
                throw new InvalidOperationException($"Indy134 {label} non-finite result");
            Console.WriteLine(FormattableString.Invariant($"Indy134 {label} L8={m.AyAtTorquePeakRatio:F4} L9={m.TorqueAtAyPeakRatio:F4}"));
        }
    }
}
