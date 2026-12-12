using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Suspension;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Anchor points of the shipped cars: the Porsche 992 GT3 R and the Mercedes-AMG GT3 Evo run on the kinematic
/// double wishbone. The same manifest with the <c>kinematics</c> blocks removed and the former slope-based settings
/// put back (<see cref="Legacy"/>) is the reference: wheel rates, ride height, heave period, roll, dive, squat, column torque and
/// the steering angles must stay near it, and every gap is printed. The rates of the manifest are coil-over rates, so that the
/// wheel rates (rate times the lever ratio squared) keep the body frequencies of the sliding wheel.
/// </summary>
internal static class VehicleKinematicsScenarios
{
    private const float G = 9.80665f;
    private const float Deg = 180f / MathF.PI;
    private const int Hz = 400;
    private const float Dt = 1f / Hz;

    private static string F(double value, string format = "F2") => value.ToString(format, CultureInfo.InvariantCulture);

    private static void Require(bool condition, string message) => SuspensionIntegrationScenarios.Require(condition, message);

    // ---- reference: the slope-based car -----------------------------------------------------------------------------

    /// <summary>The settings of the sliding wheel that the <c>kinematics</c> blocks replaced: wheel rates of the springs and of
    /// the bars, steering geometry in slopes, Ackermann fraction.</summary>
    internal sealed record LegacySettings(
        float FrontSpring, float FrontBar, float RearSpring, float RearBar, float Ackermann, string FrontGeometry);

    internal static readonly LegacySettings PorscheLegacy = new(83000f, 24000f, 103000f, 8000f, 0.42f,
        """{ "casterRadians": 0.165, "kingpinInclinationRadians": 0.14, "scrubRadiusMeters": 0.012, "camberRadians": -0.04, "camberGainRadiansPerMeter": -0.3 }""");

    internal static readonly LegacySettings MercedesLegacy = new(92000f, 22000f, 98000f, 10000f, 0.35f,
        """{ "casterRadians": 0.14, "kingpinInclinationRadians": 0.12, "scrubRadiusMeters": 0.01 }""");

    /// <summary>The shipped manifest with the kinematic blocks removed and the legacy settings put back.</summary>
    internal static VehicleSpecs Legacy(string manifestPath, LegacySettings legacy) =>
        VehicleConfigLoader.LoadPackage(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(LegacyManifest(manifestPath, legacy)))).Physics.ToVehicleSpecs();

    /// <summary>Text of the manifest of <see cref="Legacy"/>.</summary>
    internal static string LegacyManifest(string manifestPath, LegacySettings legacy)
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(manifestPath))!;
        // La voiture à roue coulissante est celle du mode historique : un bloc physicsModel (voiture basculée) exige les tables cinématiques.
        root.AsObject().Remove("physicsModel");
        JsonObject physics = root["physics"]!.AsObject();
        foreach ((string axle, float spring, float bar) in new[] { ("front", legacy.FrontSpring, legacy.FrontBar), ("rear", legacy.RearSpring, legacy.RearBar) })
        {
            JsonObject node = physics["suspension"]![axle]!.AsObject();
            node.Remove("kinematics");
            node.Remove("dampingNsPerMeter");
            node["springRateNPerMeter"] = spring;
            node["antiRollRateNPerMeter"] = bar;
        }
        JsonObject steering = physics["steering"]!.AsObject();
        steering["ackermannFraction"] = legacy.Ackermann;
        steering["front"] = JsonNode.Parse(legacy.FrontGeometry);
        return root.ToJsonString();
    }

    // ---- rest pose -------------------------------------------------------------------------------------------------

    private readonly record struct Rest(float SpringRatio, float BarRatio, float RollCenter, float InstantCenterY, float InstantCenterZ,
        float Caster, float Kingpin, float Scrub, float Trail, float Camber, float CamberGain, float Toe, float ToeGain, float PathX,
        float Reference);

    private static Rest RestOf(in VehicleSpecs specs, bool front)
    {
        AxleKinematics axle = AxleKinematics.Create(in specs, front) ?? throw new InvalidOperationException("l'essieu doit porter un bloc kinematics");
        axle.Tables.Sample(0f, 0f, out KinematicPose p);
        p.TryRollCenterHeight(out float rc);
        p.TryFrontViewInstantCenter(out float iy, out float iz);
        return new Rest(p.SpringRatio, p.AntiRollRatio, rc, iy, iz, p.CasterRadians, p.KingpinInclinationRadians, p.ScrubRadiusMeters,
            p.MechanicalTrailMeters, p.CamberRadians, -p.RotationPerTravel.X, p.ToeInRadians, p.RotationPerTravel.Z, p.WheelCenterPerTravel.X,
            axle.ReferenceCompressionMeters);
    }

    /// <summary>Per-axle quantities the wheel sees (rates at the wheel), read from the manifest and the tables.</summary>
    private static void RestReport(string name, VehicleSpecs shipped, VehicleSpecs legacy, float frontCamber, float rearCamber)
    {
        List<string> failures = [];
        void Check(bool condition, string message) { if (!condition) failures.Add(message); }
        foreach (bool front in new[] { true, false })
        {
            Rest r = RestOf(in shipped, front);
            AxleSuspensionSpecs coil = shipped.GetSuspension(front), wheel = legacy.GetSuspension(front);
            float wheelRate = coil.SpringRateNPerMeter * r.SpringRatio * r.SpringRatio;
            float wheelDamping = coil.DampingNsPerMeter * r.SpringRatio * r.SpringRatio;
            float wheelBar = coil.AntiRollRateNPerMeter * r.BarRatio * r.BarRatio;
            string axle = front ? "AV" : "AR";
            Console.WriteLine($"  {name} {axle} : combiné {F(coil.SpringRateNPerMeter / 1000, "F1")} kN/m, rapport {F(r.SpringRatio, "F3")} -> raideur à la roue {F(wheelRate / 1000, "F2")} kN/m (référence {F(wheel.SpringRateNPerMeter / 1000, "F2")}), " +
                $"amortissement {F(wheelDamping, "F0")} N·s/m (référence {F(wheel.DampingNsPerMeter, "F0")}), barre {F(wheelBar / 1000, "F2")} kN/m (référence {F(wheel.AntiRollRateNPerMeter / 1000, "F2")}), rapport de barre {F(r.BarRatio, "F3")}");
            Console.WriteLine($"  {name} {axle} : centre de roulis {F(r.RollCenter * 1000, "F0")} mm, centre instantané ({F(r.InstantCenterY, "F2")} ; {F(r.InstantCenterZ, "F2")}) m, " +
                $"chasse {F(r.Caster * Deg, "F2")} deg, inclinaison {F(r.Kingpin * Deg, "F2")} deg, déport {F(r.Scrub * 1000, "F1")} mm, chasse mécanique {F(r.Trail * 1000, "F1")} mm, " +
                $"carrossage {F(r.Camber * Deg, "F2")} deg ({F(r.CamberGain, "F3")} rad/m), pincement {F(r.Toe * Deg, "F3")} deg ({F(r.ToeGain, "F3")} rad/m), pente du chemin en X {F(r.PathX, "F3")}, compression statique {F(r.Reference * 1000, "F1")} mm");
            Check(MathF.Abs(wheelRate / wheel.SpringRateNPerMeter - 1f) < .03f,
                $"{name} {axle} : raideur à la roue {wheelRate:F0} N/m contre {wheel.SpringRateNPerMeter:F0} N/m (écart > 3 % : recaler le combiné)");
            Check(MathF.Abs(wheelDamping / wheel.DampingNsPerMeter - 1f) < .03f,
                $"{name} {axle} : amortissement à la roue {wheelDamping:F0} N·s/m contre {wheel.DampingNsPerMeter:F0} N·s/m (écart > 3 %)");
            Check(MathF.Abs(wheelBar / wheel.AntiRollRateNPerMeter - 1f) < .03f,
                $"{name} {axle} : barre à la roue {wheelBar:F0} N/m contre {wheel.AntiRollRateNPerMeter:F0} N/m (écart > 3 %)");
            // Plausible values of a GT3 car of the manifest (estimation, see SPECIFICATIONS.md).
            Check(r.RollCenter is > .01f and < .18f, $"{name} {axle} : centre de roulis {r.RollCenter * 1000:F0} mm hors de 10 à 180 mm");
            float camber = front ? frontCamber : rearCamber;
            Check(MathF.Abs(r.Camber - camber) < .004f, $"{name} {axle} : carrossage statique {r.Camber * Deg:F2} deg, celui de la référence est {camber * Deg:F2} deg");
            Check(MathF.Abs(r.Toe) < .0035f, $"{name} {axle} : pincement statique {r.Toe * Deg:F3} deg (plus de 0,2 deg)");
            Check(r.CamberGain is < -.05f and > -.8f, $"{name} {axle} : gain de carrossage {r.CamberGain:F3} rad/m hors de -0,8 à -0,05");
            Check(MathF.Abs(r.ToeGain) < .08f, $"{name} {axle} : variation du pincement {r.ToeGain:F3} rad/m (braquage induit à plus de 0,08 rad/m)");
        }
        Require(failures.Count == 0, string.Join(" ; ", failures));
    }

    // ---- dynamic measurements --------------------------------------------------------------------------------------

    private readonly record struct Pose(float RideHeight, float FrontCompression, float RearCompression, float HeavePeriod);

    /// <summary>Ride height and compression at rest, and the period of the heave oscillation released 4 mm above the rest height
    /// (mean of the free oscillation read through a 40 ms moving average, between two upward crossings of the final height).</summary>
    private static Pose Static(VehicleSpecs specs)
    {
        VehicleSimulator sim = CalibrationScenarios.Create(specs);
        PhysicsTelemetry t = sim.ReadTelemetry();
        float rest = sim.ReadSnapshot().PositionMeters.Z;
        float frontCompression = (t.FrontLeft.SuspensionCompressionMeters + t.FrontRight.SuspensionCompressionMeters) * .5f;
        float rearCompression = (t.RearLeft.SuspensionCompressionMeters + t.RearRight.SuspensionCompressionMeters) * .5f;
        sim.ResetVehicle(new Vector3(0f, 0f, rest + .004f), Quaternion.Identity);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        float[] z = new float[3 * Hz];
        for (int i = 0; i < z.Length; i++)
        {
            sim.Step(Dt);
            z[i] = sim.ReadSnapshot().PositionMeters.Z;
        }
        int window = Hz / 25;
        float[] smooth = new float[z.Length - window];
        for (int i = 0; i < smooth.Length; i++)
        {
            float sum = 0f;
            for (int k = 0; k < window; k++) sum += z[i + k];
            smooth[i] = sum / window;
        }
        float final = smooth[^1], mean = 0f;
        for (int i = smooth.Length - Hz / 2; i < smooth.Length; i++) mean += smooth[i];
        final = mean / (Hz / 2);
        List<float> crossings = [];
        for (int i = 1; i < smooth.Length && crossings.Count < 3; i++)
            if (smooth[i - 1] < final && smooth[i] >= final) crossings.Add(i / (float)Hz);
        float period = crossings.Count >= 2 ? crossings[1] - crossings[0] : float.NaN;
        return new Pose(rest, frontCompression, rearCompression, period);
    }

    /// <summary>Road wheel angles of the front wheels for a steering wheel angle held at 10 m/s (mean of the last half second), rad.</summary>
    internal static (float Left, float Right) SteeringAnglesOf(VehicleSpecs specs, float columnRadians) => SteeringAngles(specs, columnRadians);

    private static (float Left, float Right) SteeringAngles(VehicleSpecs specs, float columnRadians)
    {
        VehicleSimulator sim = CalibrationScenarios.Create(specs);
        var driver = new CalibrationScenarios.StraightDriver(sim, specs);
        driver.ReachSpeed(10f);
        double left = 0, right = 0;
        int count = 0;
        for (int i = 0; i < 3 * Hz; i++)
        {
            float v = sim.ReadSnapshot().LinearVelocityMps.Length();
            sim.SetDriverInputs(new DriverInputs { RequestedGear = driver.Gear, SteeringWheelAngleRad = columnRadians, Throttle = Math.Clamp(.3f + .1f * (10f - v), 0f, 1f) });
            sim.Step(Dt);
            if (i < 5 * Hz / 2) continue;
            PhysicsTelemetry t = sim.ReadTelemetry();
            left += t.FrontLeft.SteeringAngleRadians;
            right += t.FrontRight.SteeringAngleRadians;
            count++;
        }
        return ((float)(left / count), (float)(right / count));
    }

    /// <summary>Pitch at the second half of a 3 s full-throttle launch, rad (nose up positive).</summary>
    private static float Squat(VehicleSpecs specs)
    {
        VehicleSimulator sim = CalibrationScenarios.Create(specs);
        var driver = new CalibrationScenarios.StraightDriver(sim, specs);
        double sum = 0;
        int count = 0;
        for (int i = 0; i < 3 * Hz; i++)
        {
            driver.Step(1f, 0f);
            if (i < 3 * Hz / 2) continue;
            Vector3 up = Vector3.Transform(Vector3.UnitZ, Quaternion.Conjugate(sim.ReadSnapshot().Orientation));
            sum += MathF.Asin(Math.Clamp(up.X, -1f, 1f));
            count++;
        }
        return (float)(sum / count);
    }

    internal static void Verify(string name, VehicleSpecs shipped, VehicleSpecs legacy, float frontCamber, float rearCamber)
    {
        RestReport(name, shipped, legacy, frontCamber, rearCamber);

        Pose a = Static(shipped), b = Static(legacy);
        Console.WriteLine($"  {name} : au repos, hauteur du centre de gravité {F(a.RideHeight * 1000, "F1")} mm (référence {F(b.RideHeight * 1000, "F1")}), compression AV/AR " +
            $"{F(a.FrontCompression * 1000, "F1")}/{F(a.RearCompression * 1000, "F1")} mm (référence {F(b.FrontCompression * 1000, "F1")}/{F(b.RearCompression * 1000, "F1")}), " +
            $"période de caisse {F(a.HeavePeriod * 1000, "F0")} ms (référence {F(b.HeavePeriod * 1000, "F0")}, {F(1f / a.HeavePeriod, "F2")} / {F(1f / b.HeavePeriod, "F2")} Hz)");
        Require(MathF.Abs(a.RideHeight - b.RideHeight) < .004f && MathF.Abs(a.FrontCompression - b.FrontCompression) < .004f && MathF.Abs(a.RearCompression - b.RearCompression) < .004f,
            $"{name} : assiette statique à plus de 4 mm de la référence ({a.RideHeight * 1000:F1} contre {b.RideHeight * 1000:F1} mm)");
        Require(MathF.Abs(a.HeavePeriod / b.HeavePeriod - 1f) < .05f, $"{name} : période de caisse {a.HeavePeriod * 1000:F0} ms contre {b.HeavePeriod * 1000:F0} ms (écart > 5 %)");

        foreach ((float radius, float kph, float rollTolerance, float torqueTolerance) in new[] { (60f, 80f, .22f, .25f), (150f, 150f, .22f, .25f) })
        {
            SuspensionIntegrationScenarios.Turn k = SuspensionIntegrationScenarios.SteadyTurn(shipped, radius, kph / 3.6f);
            SuspensionIntegrationScenarios.Turn l = SuspensionIntegrationScenarios.SteadyTurn(legacy, radius, kph / 3.6f);
            float rollK = k.RollRad / k.LateralG * Deg, rollL = l.RollRad / l.LateralG * Deg;
            Console.WriteLine($"  {name} : virage {radius:F0} m à {kph:F0} km/h : {F(k.LateralG)} g (référence {F(l.LateralG)}), roulis {F(rollK)} deg/g (référence {F(rollL)}), " +
                $"transfert AV/AR {F(k.FrontLoad, "F0")}/{F(k.RearLoad, "F0")} N (référence {F(l.FrontLoad, "F0")}/{F(l.RearLoad, "F0")}), couple au volant {F(k.ColumnTorqueNm, "F1")} N·m (référence {F(l.ColumnTorqueNm, "F1")})");
            Require(MathF.Abs(k.LateralG / l.LateralG - 1f) < .03f, $"{name} {kph:F0} km/h : accélération latérale {k.LateralG:F3} g contre {l.LateralG:F3} g (écart > 3 %)");
            Require(MathF.Abs(rollK / rollL - 1f) < rollTolerance, $"{name} {kph:F0} km/h : roulis {rollK:F3} deg/g contre {rollL:F3} deg/g (écart > {rollTolerance * 100:F0} %)");
            Require(MathF.Abs(k.ColumnTorqueNm / l.ColumnTorqueNm - 1f) < torqueTolerance, $"{name} {kph:F0} km/h : couple au volant {k.ColumnTorqueNm:F1} N·m contre {l.ColumnTorqueNm:F1} N·m (écart > {torqueTolerance * 100:F0} %)");
        }

        SuspensionIntegrationScenarios.Brake bk = SuspensionIntegrationScenarios.Braking(shipped, 150f, .6f), bl = SuspensionIntegrationScenarios.Braking(legacy, 150f, .6f);
        float squatK = Squat(shipped), squatL = Squat(legacy);
        Console.WriteLine($"  {name} : freinage 150 km/h : {F(bk.DecelerationG)} g (référence {F(bl.DecelerationG)}), tangage {F(bk.PitchRad * Deg)} deg (référence {F(bl.PitchRad * Deg)}) ; " +
            $"accélération : tangage {F(squatK * Deg)} deg (référence {F(squatL * Deg)})");
        Require(MathF.Abs(bk.DecelerationG / bl.DecelerationG - 1f) < .03f, $"{name} : décélération {bk.DecelerationG:F3} g contre {bl.DecelerationG:F3} g (écart > 3 %)");
        Require(MathF.Abs(bk.PitchRad / bl.PitchRad - 1f) < .30f, $"{name} : plongée {bk.PitchRad * Deg:F3} deg contre {bl.PitchRad * Deg:F3} deg (écart > 30 %)");
        Require(MathF.Abs(squatK - squatL) < .15f / Deg, $"{name} : tangage à l'accélération {squatK * Deg:F3} deg contre {squatL * Deg:F3} deg (écart > 0,15 deg)");

        foreach (float column in new[] { 1.0f, 3.0f, shipped.EffectiveMaximumRoadWheelAngleRadians * shipped.SteeringRatio })
        {
            (float lk, float rk) = SteeringAngles(shipped, column);
            (float ll, float rl) = SteeringAngles(legacy, column);
            float meanK = (lk + rk) * .5f, meanL = (ll + rl) * .5f, spreadK = lk - rk, spreadL = ll - rl;
            Console.WriteLine($"  {name} : volant {F(column * Deg, "F0")} deg : angle de roue moyen {F(meanK * Deg, "F3")} deg (référence {F(meanL * Deg, "F3")}), " +
                $"intérieure moins extérieure {F(spreadK * Deg, "F3")} deg (référence {F(spreadL * Deg, "F3")})");
            Require(MathF.Abs(meanK / meanL - 1f) < .06f, $"{name} volant {column * Deg:F0} deg : angle de roue moyen {meanK * Deg:F3} deg contre {meanL * Deg:F3} deg (écart > 6 %)");
            Require(MathF.Abs(spreadK - spreadL) < .25f * MathF.Abs(spreadL) + .05f / Deg,
                $"{name} volant {column * Deg:F0} deg : Ackermann (écart des roues) {spreadK * Deg:F3} deg contre {spreadL * Deg:F3} deg");
        }
    }
}
