using System.Globalization;
using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Flat-ground calibration bench. Each test isolates one part of the car on a geometry whose reference is
/// analytical (straight line, circle of known radius), so the result does not depend on a racing line.
/// </summary>
internal static class CalibrationScenarios
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz;
    private const float G = 9.80665f;

    public readonly record struct Bench(
        float TotalMassKg, float FrontRideHeight, float RearRideHeight,
        (float Kph, float SCx, float SCz, float FrontBalance, float FrontHeight, float RearHeight)[] Aero,
        float To100, float To200, float From100To200, float[] ShiftKph, float VmaxKph,
        float CoastSCx, float CoastCrr,
        float Brake200Meters, float Brake200Level, float Brake200FullMeters, float Brake250Meters,
        float Circle40G, float Circle40Kph, float Circle160G, float Circle160Kph);

    public static Bench Measure(VehicleSpecs specs)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        (float mass, float front, float rear) = Static(specs);
        var aero = new[] { 150f, 200f, 250f }.Select(k => AeroAt(specs, k / 3.6f)).ToArray();
        (float to100, float to200, float from100, float[] shifts, float vmax, float scx, float crr) = Straight(specs, mass);
        (float brake200, float level) = BestBraking(specs, 200f / 3.6f);
        float brake200Full = Braking(specs, 200f / 3.6f, 1f);
        (float brake250, _) = BestBraking(specs, 250f / 3.6f);
        (float g40, float v40) = Circle(specs, 40f, 17f);
        (float g160, float v160) = Circle(specs, 160f, 38f);
        return new(mass, front, rear, aero, to100, to200, from100, shifts, vmax, scx, crr,
            brake200, level, brake200Full, brake250, g40, v40 * 3.6f, g160, v160 * 3.6f);
    }

    public static void Report(string name, VehicleSpecs specs)
    {
        Bench b = Measure(specs);
        CultureInfo c = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Create(c, $"CAL  {name} : masse roulante {b.TotalMassKg:F0} kg, hauteurs au repos AV/AR {b.FrontRideHeight * 1000:F0}/{b.RearRideHeight * 1000:F0} mm"));
        foreach (var a in b.Aero)
            Console.WriteLine(string.Create(c, $"CAL  aéro {a.Kph:F0} km/h : SCx {a.SCx:F2} m², SCz {a.SCz:F2} m², balance AV {a.FrontBalance:P1}, hauteurs {a.FrontHeight * 1000:F0}/{a.RearHeight * 1000:F0} mm"));
        Console.WriteLine(string.Create(c, $"CAL  accélération : 0-100 {b.To100:F2} s, 0-200 {b.To200:F2} s, 100-200 {b.From100To200:F2} s, passages {string.Join("/", b.ShiftKph.Select(v => v.ToString("F0", c)))} km/h, vmax {b.VmaxKph:F1} km/h"));
        Console.WriteLine(string.Create(c, $"CAL  roue libre : SCx équivalent {b.CoastSCx:F2} m², résistance au roulement {b.CoastCrr:F4}"));
        Console.WriteLine(string.Create(c, $"CAL  freinage : 200-0 {b.Brake200Meters:F1} m (pédale {b.Brake200Level:P0}), 200-0 pédale 100 % {b.Brake200FullMeters:F1} m, 250-0 {b.Brake250Meters:F1} m"));
        Console.WriteLine(string.Create(c, $"CAL  cercles : R40 {b.Circle40G:F2} g à {b.Circle40Kph:F0} km/h, R160 {b.Circle160G:F2} g à {b.Circle160Kph:F0} km/h"));
    }

    internal static VehicleSimulator Create(VehicleSpecs specs, SurfaceType surface = SurfaceType.TarmacDry, TrackWaterState? water = null, TireStartConditions? tires = null)
    {
        if (water is not null) return CalibrationBenchSetup.NewSim(specs, water);
        VehicleSimulator sim = tires is null ? new() : new(new SimulationSetup(specs, new FlatTrack(surface), Tires: tires));
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(new FlatTrack(surface));
        sim.ResetVehicle(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters - 0.03f), Quaternion.Identity);
        sim.SetDriverInputs(new DriverInputs { RequestedGear = 0 });
        for (int i = 0; i < 2 * Hz; i++) sim.Step(Dt);
        return sim;
    }

    private static (float Mass, float Front, float Rear) Static(VehicleSpecs specs)
    {
        VehicleSimulator sim = Create(specs);
        PhysicsTelemetry t = sim.ReadTelemetry();
        float front = t.Aero?.FrontRideHeightMeters ?? float.NaN, rear = t.Aero?.RearRideHeightMeters ?? float.NaN;
        return (specs.MassKg, front, rear);
    }

    /// <summary>Simple straight-line driver: keeps the heading, shifts at the limiter and holds a target speed.</summary>
    internal sealed class StraightDriver(VehicleSimulator sim, VehicleSpecs specs)
    {
        public int Gear = 1;
        /// <summary>Cockpit settings sent with every command; null fields keep the vehicle's defaults.</summary>
        public CockpitSelection Cockpit;
        /// <summary>Angle au volant imposé (rad) à la place du maintien de cap ; null garde le maintien de cap.</summary>
        public float? SteeringWheelOverrideRad;
        private float _cooldown;

        public void Step(float throttle, float brake, bool neutral = false)
        {
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
            float yawError = -MathF.Atan2(heading.Y, heading.X);
            float lateral = -s.PositionMeters.Y;
            float steer = .8f * yawError + .02f * lateral;
            _cooldown = MathF.Max(0, _cooldown - Dt);
            int maxGear = specs.ForwardGearRatios!.Length;
            if (_cooldown <= 0 && !neutral)
            {
                if (Gear < maxGear && s.EngineRpm > specs.EngineRedlineRpm * .97f) { Gear++; _cooldown = .3f; }
                else if (Gear > 1 && s.EngineRpm < specs.EngineRedlineRpm * .56f) { Gear--; _cooldown = .3f; }
            }
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = neutral ? 0 : Gear, Throttle = throttle, Brake = brake,
                SteeringWheelAngleRad = SteeringWheelOverrideRad ?? steer * specs.SteeringRatio,
                Cockpit = Cockpit,
            });
            sim.Step(Dt);
        }

        public void Hold(float speed)
        {
            float v = sim.ReadSnapshot().LinearVelocityMps.Length();
            Step(Math.Clamp(.3f + .4f * (speed - v), 0f, 1f), Math.Clamp(.1f * (v - speed - 1f), 0f, .3f));
        }

        public bool ReachSpeed(float speed, float maxSeconds = 60f)
        {
            for (int i = 0; i < maxSeconds * Hz; i++)
            {
                if (sim.ReadSnapshot().LinearVelocityMps.Length() >= speed) return true;
                Step(1f, 0f);
            }
            return false;
        }
    }

    private static (float, float, float, float, float, float) AeroAt(VehicleSpecs specs, float speed)
    {
        VehicleSimulator sim = Create(specs);
        StraightDriver driver = new(sim, specs);
        driver.ReachSpeed(speed);
        for (int i = 0; i < 3 * Hz; i++) driver.Hold(speed);
        float drag = 0, down = 0, frontDown = 0, q = 0, fh = 0, rh = 0;
        for (int i = 0; i < Hz; i++)
        {
            driver.Hold(speed);
            AeroTelemetry a = sim.ReadTelemetry().Aero!.Value;
            drag += a.DragNewtons; frontDown += a.FrontDownforceNewtons;
            down += a.FrontDownforceNewtons + a.RearDownforceNewtons; q += a.DynamicPressurePa;
            fh += a.FrontRideHeightMeters; rh += a.RearRideHeightMeters;
        }
        return (speed * 3.6f, drag / q, down / q, down > 0 ? frontDown / down : float.NaN, fh / Hz, rh / Hz);
    }

    private static (float, float, float, float[], float, float, float) Straight(VehicleSpecs specs, float mass)
    {
        VehicleSimulator sim = Create(specs);
        StraightDriver driver = new(sim, specs);
        float t = 0, to100 = float.NaN, to200 = float.NaN, previous = 0, stableSeconds = 0;
        List<float> shifts = [];
        int gear = 1;
        while (t < 120f)
        {
            driver.Step(1f, 0f);
            t += Dt;
            float v = sim.ReadSnapshot().LinearVelocityMps.Length();
            if (float.IsNaN(to100) && v >= 100f / 3.6f) to100 = t;
            if (float.IsNaN(to200) && v >= 200f / 3.6f) to200 = t;
            if (driver.Gear != gear) { shifts.Add(v * 3.6f); gear = driver.Gear; }
            stableSeconds = (v - previous) / Dt < .05f ? stableSeconds + Dt : 0;
            previous = v;
            if (stableSeconds > 3f) break;
        }
        float vmax = sim.ReadSnapshot().LinearVelocityMps.Length();

        // Coast-down in neutral: a(v) = c0 + c2 v², fitted between 250 and 100 km/h.
        List<(float V, float A)> samples = [];
        float last = vmax;
        for (int i = 0; i < 90 * Hz; i++)
        {
            driver.Step(0f, 0f, neutral: true);
            float v = sim.ReadSnapshot().LinearVelocityMps.Length();
            if (i % 40 == 0 && v is < 250f / 3.6f and > 100f / 3.6f) samples.Add(((v + last) / 2, (last - v) / (40 * Dt)));
            if (i % 40 == 0) last = v;
            if (v < 90f / 3.6f) break;
        }
        (float c0, float c2) = FitQuadratic(samples);
        float scx = 2 * mass * c2 / 1.225f;
        return (to100, to200, to200 - to100, shifts.ToArray(), vmax * 3.6f, scx, c0 / G);
    }

    private static (float C0, float C2) FitQuadratic(List<(float V, float A)> samples)
    {
        double sx = 0, sy = 0, sxx = 0, sxy = 0;
        foreach ((float v, float a) in samples)
        {
            double x = v * v;
            sx += x; sy += a; sxx += x * x; sxy += x * a;
        }
        int n = samples.Count;
        if (n < 3) return (float.NaN, float.NaN);
        double slope = (n * sxy - sx * sy) / (n * sxx - sx * sx);
        return ((float)((sy - slope * sx) / n), (float)slope);
    }

    private static float Braking(VehicleSpecs specs, float speed, float level) => Braking(specs, speed, level, out _);

    internal static float Braking(VehicleSpecs specs, float speed, float level, out float lockedSeconds,
        CockpitSelection cockpit = default)
    {
        lockedSeconds = 0;
        float locked = 0;
        VehicleSimulator sim = Create(specs);
        StraightDriver driver = new(sim, specs) { Cockpit = cockpit };
        driver.ReachSpeed(speed + .5f);
        float x0 = sim.ReadSnapshot().PositionMeters.X;
        for (int i = 0; i < 20 * Hz; i++)
        {
            driver.Step(0f, level, neutral: true);
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            PhysicsTelemetry w = sim.ReadTelemetry();
            float worst = MathF.Min(MathF.Min(w.FrontLeft.LongitudinalSlipRatio, w.FrontRight.LongitudinalSlipRatio),
                MathF.Min(w.RearLeft.LongitudinalSlipRatio, w.RearRight.LongitudinalSlipRatio));
            locked = s.LinearVelocityMps.X > 3f && worst < -.5f ? locked + Dt : 0;
            lockedSeconds = MathF.Max(lockedSeconds, locked);
            if (s.LinearVelocityMps.X < .3f) return s.PositionMeters.X - x0;
            if (MathF.Abs(s.PositionMeters.Y) > 6f) return float.NaN;
        }
        return float.NaN;
    }

    /// <summary>Full-pedal braking (ABS active) in a straight line from <paramref name="fromSpeed"/> to <paramref name="toSpeed"/> (m/s):
    /// distance (m) and duration (s); NaN when the car leaves the lane or does not slow down in time.</summary>
    internal static (float Meters, float Seconds) BrakingBetween(VehicleSpecs specs, float fromSpeed, float toSpeed)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        VehicleSimulator sim = Create(specs);
        StraightDriver driver = new(sim, specs);
        driver.ReachSpeed(fromSpeed + 1.5f, 120f);
        // Lift in neutral until the entry speed is crossed so the measure starts at a repeatable speed.
        while (sim.ReadSnapshot().LinearVelocityMps.X > fromSpeed) driver.Step(0f, 0f, neutral: true);
        float x0 = sim.ReadSnapshot().PositionMeters.X;
        for (int i = 0; i < 20 * Hz; i++)
        {
            driver.Step(0f, 1f, neutral: true);
            VehicleRenderSnapshot s = sim.ReadSnapshot();
            if (s.LinearVelocityMps.X <= toSpeed) return (s.PositionMeters.X - x0, (i + 1) * Dt);
            if (MathF.Abs(s.PositionMeters.Y) > 6f) break;
        }
        return (float.NaN, float.NaN);
    }

    private static (float Meters, float Level) BestBraking(VehicleSpecs specs, float speed)
    {
        (float best, float level) = (float.MaxValue, 1f);
        for (float b = .55f; b <= 1.001f; b += .05f)
        {
            float d = Braking(specs, speed, b);
            if (float.IsFinite(d) && d < best) (best, level) = (d, b);
        }
        return (best, level);
    }

    /// <summary>Slow speed ramp on a circle; returns the highest lateral acceleration held on the radius.</summary>
    private static (float G, float Speed) Circle(VehicleSpecs specs, float radius, float startSpeed, TrackWaterState? water = null, float depth = 0f, TireStartConditions? tires = null)
    {
        water?.Fill(0f);
        VehicleSimulator sim = Create(specs, water: water, tires: tires);
        StraightDriver straight = new(sim, specs);
        straight.ReachSpeed(startSpeed);
        water?.Fill(depth);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float peakG = 0, peakSpeed = 0, cooldown = 0, integral = 0;
        int gear = straight.Gear;
        for (int tick = 0; tick < 120 * Hz; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - radius;
            if (MathF.Abs(error) > Math.Max(3f, radius * .06f)) break;
            float speed = state.LinearVelocityMps.Length();
            float target = startSpeed + tick * Dt * .25f;
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float desired = tangent + MathF.Atan(error / (6f + radius * .08f));
            float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            float steer = MathF.Atan(specs.WheelbaseMeters / radius) + headingError * .8f + .004f * integral;
            cooldown = MathF.Max(0, cooldown - Dt);
            if (cooldown <= 0 && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) { gear++; cooldown = .4f; }
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + .35f * (target - speed), 0f, 1f),
                Brake = Math.Clamp((speed - target - 1f) * .15f, 0f, .4f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            // Held lateral acceleration: v²/R with the measured radius, only while the car stays on it.
            if (MathF.Abs(error) < radius * .03f && tick % 40 == 0)
            {
                float g = speed * speed / radial.Length() / G;
                if (g > peakG) (peakG, peakSpeed) = (g, speed);
            }
        }
        return (peakG, peakSpeed);
    }

    /// <summary>Steady cornering at a held speed on a circle: which axle reaches its slip peak first. Returns the lateral
    /// acceleration (g), the mean front and rear slip angles (degrees, absolute) over the last two seconds, the peak rear slip
    /// and whether the car stayed on the circle.</summary>
    public static (float LateralG, float FrontSlipDeg, float RearSlipDeg, float PeakRearSlipDeg, bool Held) SteadyCorner(
        VehicleSpecs specs, float radius, float speed)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        VehicleSimulator sim = Create(specs);
        StraightDriver straight = new(sim, specs);
        straight.ReachSpeed(speed * .85f);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float integral = 0, cooldown = 0, throttle = .4f, sumFront = 0, sumRear = 0, sumG = 0, peakRear = 0;
        int gear = straight.Gear, count = 0;
        const int total = 14 * Hz, measureFrom = 12 * Hz;
        for (int tick = 0; tick < total; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - radius;
            if (MathF.Abs(error) > 4f) return (0, 0, 0, peakRear, false);
            float v = state.LinearVelocityMps.Length();
            float target = speed * Math.Min(1f, .85f + tick / (6f * Hz) * .15f);
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float yaw = MathF.Atan2(heading.Y, heading.X);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float desired = tangent + MathF.Atan(error / (6f + radius * .08f));
            float headingError = MathF.IEEERemainder(desired - yaw, MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            float steer = MathF.Atan(specs.WheelbaseMeters / radius) + headingError * .8f + .004f * integral;
            cooldown = MathF.Max(0, cooldown - Dt);
            if (cooldown <= 0 && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) { gear++; cooldown = .4f; }
            throttle = Math.Clamp(throttle + (target - v) * .6f * Dt, 0f, 1f);
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(throttle + .3f * (target - v), 0f, 1f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            PhysicsTelemetry t = sim.ReadTelemetry();
            float rear = MathF.Abs(t.RearLeft.SlipAngleRadians + t.RearRight.SlipAngleRadians) * 28.65f;
            if (tick >= measureFrom)
            {
                sumFront += MathF.Abs(t.FrontLeft.SlipAngleRadians + t.FrontRight.SlipAngleRadians) * 28.65f;
                sumRear += rear;
                sumG += v * v / radial.Length() / G;
                count++;
            }
            peakRear = MathF.Max(peakRear, rear);
            if (Environment.GetEnvironmentVariable("CAL_BALANCE_DEBUG") == $"{radius:F0}/{speed * 3.6f:F0}" && tick % 20 == 0)
            {
                AeroTelemetry? aero = t.Aero;
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"DBG t={tick / (float)Hz:F2} v={v * 3.6f:F0} g={v * v / radial.Length() / G:F2} thr={throttle:F2} gear={gear} slipAV={MathF.Abs(t.FrontLeft.SlipAngleRadians + t.FrontRight.SlipAngleRadians) * 28.65f:F1} slipAR={rear:F1} " +
                    $"kappaARg/d={t.RearLeft.LongitudinalSlipRatio:F2}/{t.RearRight.LongitudinalSlipRatio:F2} FzAR={t.RearLeft.NormalLoadNewtons:F0}/{t.RearRight.NormalLoadNewtons:F0} FzAV={t.FrontLeft.NormalLoadNewtons:F0}/{t.FrontRight.NormalLoadNewtons:F0} " +
                    $"utilAV={t.FrontLeft.GripUtilization:F2}/{t.FrontRight.GripUtilization:F2} utilAR={t.RearLeft.GripUtilization:F2}/{t.RearRight.GripUtilization:F2} FyAR={t.RearLeft.LateralForceNewtons:F0}/{t.RearRight.LateralForceNewtons:F0} " +
                    $"appuiAR={aero?.RearDownforceNewtons:F0} stall={aero?.Stall01:F2} hAR={aero?.RearRideHeightMeters * 1000:F0}"));
            }
        }
        return (sumG / count, sumFront / count, sumRear / count, peakRear, true);
    }

    public static void ReportBalance(VehicleSpecs specs)
    {
        CultureInfo c = CultureInfo.InvariantCulture;
        foreach ((float radius, float[] kph) in new[] { (80f, new[] { 100f, 120f, 130f }), (160f, new[] { 150f, 170f, 185f, 195f }), (300f, new[] { 190f, 210f, 225f, 240f }) })
            foreach (float k in kph)
            {
                var r = SteadyCorner(specs, radius, k / 3.6f);
                Console.WriteLine(string.Create(c, $"BAL  R{radius:F0} {k:F0} km/h : {(r.Held ? "tenu" : "SORTIE")}, {r.LateralG:F2} g, dérive AV {r.FrontSlipDeg:F1}° AR {r.RearSlipDeg:F1}° (pic AR {r.PeakRearSlipDeg:F1}°)"));
            }
    }

    /// <summary>Measured performance envelope used by the quasi-steady lap estimate and the reference driver.
    /// Tables are indexed by speed in 2 m/s bins.</summary>
    public sealed record Envelope(float[] AccelerationMps2, float[] DecelerationMps2, float LateralBaseG, float LateralPerSpeedSqG,
        float MaxSpeedMps)
    {
        public const float BinMps = 2f;
        public float Acceleration(float v) => Lookup(AccelerationMps2, v);
        public float Deceleration(float v) => Lookup(DecelerationMps2, v);
        public float LateralMps2(float v) => (LateralBaseG + LateralPerSpeedSqG * v * v) * G;

        private static float Lookup(float[] table, float v)
        {
            float x = Math.Clamp(v / BinMps, 0f, table.Length - 1.001f);
            int i = (int)x;
            return float.Lerp(table[i], table[i + 1], x - i);
        }
    }

    /// <summary>Avec <paramref name="water"/> : route plate, hauteur <paramref name="depth"/> imposée après la mise en vitesse ; sans eau, résultat inchangé.</summary>
    public static Envelope MeasureEnvelope(VehicleSpecs specs, TrackWaterState? water = null, float depth = 0f, TireStartConditions? tires = null)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        const int bins = 50;
        float[] accel = new float[bins], decel = new float[bins];
        int[] accelCount = new int[bins], decelCount = new int[bins];

        VehicleSimulator sim = Create(specs, water: water, tires: tires);
        water?.Fill(depth);
        StraightDriver driver = new(sim, specs);
        // Sur l'eau, une voiture sans antipatinage ni ABS ne peut pas rouler pied à fond : le pilote dose les pédales.
        bool limitWheelspin = water is not null && specs.TractionControl is null, limitLock = water is not null && specs.Abs is null;
        float previous = 0, t = 0, stable = 0;
        while (t < 120f && stable < 2f)
        {
            driver.Step(limitWheelspin ? WheelspinLimitedThrottle(sim) : 1f, 0f);
            t += Dt;
            float v = sim.ReadSnapshot().LinearVelocityMps.Length();
            int bin = Math.Min(bins - 1, (int)(v / Envelope.BinMps));
            accel[bin] += (v - previous) / Dt;
            accelCount[bin]++;
            stable = (v - previous) / Dt < .05f && v > 20f ? stable + Dt : 0;
            previous = v;
        }
        float maxSpeed = previous;
        for (int i = 0; i < 2 * Hz; i++) driver.Step(0f, 1f, neutral: true);
        // Restart from top speed with full pedal; the ABS keeps the wheels at the slip peak.
        water?.Fill(0f);
        VehicleSimulator brakeSim = Create(specs, water: water, tires: tires);
        StraightDriver braking = new(brakeSim, specs);
        braking.ReachSpeed(maxSpeed - 1f, 120f);
        water?.Fill(depth);
        previous = brakeSim.ReadSnapshot().LinearVelocityMps.Length();
        for (int i = 0; i < 20 * Hz && previous > 2f; i++)
        {
            braking.Step(0f, limitLock ? LockLimitedBrake(brakeSim) : 1f, neutral: true);
            float v = brakeSim.ReadSnapshot().LinearVelocityMps.Length();
            int bin = Math.Min(bins - 1, (int)(v / Envelope.BinMps));
            decel[bin] += (previous - v) / Dt;
            decelCount[bin]++;
            previous = v;
        }
        Fill(accel, accelCount);
        Fill(decel, decelCount);
        (float g40, float v40) = Circle(specs, 40f, 17f, water, depth, tires);
        (float g160, float v160) = Circle(specs, 160f, 38f, water, depth, tires);
        float perSpeedSq = (g160 - g40) / (v160 * v160 - v40 * v40);
        return new Envelope(accel, decel, g40 - perSpeedSq * v40 * v40, perSpeedSq, maxSpeed);

        static void Fill(float[] values, int[] counts)
        {
            int last = -1;
            for (int i = 0; i < values.Length; i++)
            {
                if (counts[i] > 0) { values[i] /= counts[i]; last = i; }
                else values[i] = last >= 0 ? values[last] : float.NaN;
            }
            int first = Array.FindIndex(counts, c => c > 0);
            for (int i = 0; i < first; i++) values[i] = values[first];
            for (int i = 0; i < values.Length; i++) values[i] = MathF.Max(values[i], .05f);
        }
    }

    private const float PedalSlipTarget = .10f, PedalSlipGain = 8f;

    /// <summary>Pédale d'accélérateur d'un pilote sans antipatinage : réduite quand le glissement de l'essieu moteur dépasse 0,10 (pente 8 par unité de glissement, plancher 0,05).</summary>
    private static float WheelspinLimitedThrottle(VehicleSimulator sim)
    {
        PhysicsTelemetry t = sim.ReadTelemetry();
        float slip = MathF.Max(t.RearLeft.LongitudinalSlipRatio, t.RearRight.LongitudinalSlipRatio);
        return Math.Clamp(1f - PedalSlipGain * (slip - PedalSlipTarget), .05f, 1f);
    }

    /// <summary>Pédale de frein d'un pilote sans ABS : réduite quand le glissement de freinage d'une roue dépasse 0,10 (même pente, plancher 0,05).</summary>
    private static float LockLimitedBrake(VehicleSimulator sim)
    {
        PhysicsTelemetry t = sim.ReadTelemetry();
        float worst = MathF.Min(MathF.Min(t.FrontLeft.LongitudinalSlipRatio, t.FrontRight.LongitudinalSlipRatio), MathF.Min(t.RearLeft.LongitudinalSlipRatio, t.RearRight.LongitudinalSlipRatio));
        return Math.Clamp(1f - PedalSlipGain * (-worst - PedalSlipTarget), .05f, 1f);
    }

    /// <summary>Steady cornering on a 60 m radius, then lift and brake with the steering frozen. Returns the peak
    /// rear slip angle (degrees) over 1.5 s and the yaw-rate ratio to the steady value.</summary>
    public static (float RearSlipDeg, float YawRatio, float LateralG) TrailBrake(VehicleSpecs specs, float lateralG, float brake,
        bool neutral = false, float yawDamping = -1f)
    {
        const float radius = 60f;
        float speed = MathF.Sqrt(lateralG * G * radius);
        VehicleSimulator sim = Create(specs);
        StraightDriver straight = new(sim, specs);
        straight.ReachSpeed(speed * .9f);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float integral = 0, steer = 0, cooldown = 0;
        int gear = straight.Gear;
        for (int tick = 0; tick < 12 * Hz; tick++)
        {
            Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
            float error = radial.Length() - radius;
            float v = state.LinearVelocityMps.Length();
            Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
            float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
            float headingError = MathF.IEEERemainder(tangent + MathF.Atan(error / 10f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            integral = Math.Clamp(integral + error * Dt, -20f, 20f);
            steer = MathF.Atan(specs.WheelbaseMeters / radius) + headingError * .8f + .004f * integral;
            cooldown = MathF.Max(0, cooldown - Dt);
            if (cooldown <= 0 && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) { gear++; cooldown = .4f; }
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + .4f * (speed - v), 0f, 1f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
        }
        float steadyYaw = state.AngularVelocityRadPerSec.Z;
        float steadyG = state.LinearVelocityMps.LengthSquared() / radius / G;
        float peakRear = 0, peakYaw = 0;
        float frozen = steer;
        for (int tick = 0; tick < 1.5f * Hz; tick++)
        {
            if (yawDamping >= 0f)
            {
                // Closed loop: keep the circle and counter-steer against excess yaw, as a driver would.
                Vector2 radial = new(state.PositionMeters.X - centre.X, state.PositionMeters.Y - centre.Y);
                float error = radial.Length() - radius;
                Vector3 heading = Vector3.Transform(Vector3.UnitX, state.Orientation);
                float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
                float headingError = MathF.IEEERemainder(tangent + MathF.Atan(error / 10f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
                float yawExcess = state.AngularVelocityRadPerSec.Z - state.LinearVelocityMps.Length() / radius;
                steer = MathF.Atan(specs.WheelbaseMeters / radius) + headingError * .8f - yawDamping * yawExcess;
            }
            else steer = frozen;
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = neutral ? 0 : gear, SteeringWheelAngleRad = steer * specs.SteeringRatio, Brake = brake,
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            PhysicsTelemetry w = sim.ReadTelemetry();
            float rear = MathF.Abs(w.RearLeft.SlipAngleRadians + w.RearRight.SlipAngleRadians) * 28.65f;
            peakRear = MathF.Max(peakRear, rear);
            peakYaw = MathF.Max(peakYaw, state.AngularVelocityRadPerSec.Z / steadyYaw);
            if (Environment.GetEnvironmentVariable("CAL_TRAIL_DEBUG") is { } wanted && wanted == $"{lateralG:F1}/{brake:F1}" && tick % 20 == 0)
            {
                static string W(WheelTelemetry t) => $"Fz{t.NormalLoadNewtons,6:F0} k{t.LongitudinalSlipRatio,6:F3} a{t.SlipAngleRadians * 57.3f,6:F1} Fx{t.LongitudinalForceNewtons,6:F0} Fy{t.LateralForceNewtons,6:F0} u{t.GripUtilization:F2} T{t.DriveTorqueNm,5:F0}";
                Console.WriteLine($"t={tick * Dt:F2} yaw={state.AngularVelocityRadPerSec.Z:F2} abs={w.AbsBrakePressure.Z:F2}/{w.AbsBrakePressure.W:F2} | RL {W(w.RearLeft)} | RR {W(w.RearRight)} | FL {W(w.FrontLeft)}");
            }
        }
        return (peakRear, peakYaw, steadyG);
    }

    public static void ReportTrailBrake(VehicleSpecs specs)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        CultureInfo c = CultureInfo.InvariantCulture;
        VehicleSpecs noRear = specs; noRear.RearBrakeTorqueNm = 1f;
        VehicleSpecs noDiff = specs; noDiff.RearDifferential = specs.RearDifferential with { DecelerationLockPercent = 0f, PreloadNm = 0f };
        if (Environment.GetEnvironmentVariable("CAL_TRAIL_CLOSED") == "1")
        {
            foreach (float g in new[] { 1.1f, 1.3f })
                foreach (float b in new[] { .3f, .5f })
                {
                    string Row(float k) { var r = TrailBrake(specs, g, b, yawDamping: k); return string.Create(c, $"{r.RearSlipDeg,5:F1}°"); }
                    Console.WriteLine(string.Create(c, $"CLOSED  {g:F2} g frein {b:F1} : amortissement 0 {Row(0f)} | 0,06 {Row(.06f)} | 0,2 {Row(.2f)} | 0,4 {Row(.4f)}"));
                }
            return;
        }
        if (Environment.GetEnvironmentVariable("CAL_TRAIL_VARIANTS") == "1")
        {
            VehicleSpecs lowCg = specs; lowCg.CenterOfMassHeightMeters = .40f;
            VehicleSpecs softRear = specs; softRear.RearSuspension = specs.GetSuspension(false) with { AntiRollRateNPerMeter = 6000f };
            VehicleSpecs stiffFront = specs; stiffFront.FrontSuspension = specs.GetSuspension(true) with { AntiRollRateNPerMeter = 28000f };
            VehicleSpecs lowAbs = specs; lowAbs.Abs = specs.Abs!.Value with { TargetSlipRatio = .07f };
            foreach (float g in new[] { 1.1f, 1.3f, 1.45f })
            {
                string Row(VehicleSpecs v) { var r = TrailBrake(v, g, .3f); return string.Create(c, $"{r.RearSlipDeg,5:F1}°"); }
                Console.WriteLine(string.Create(c, $"VAR  {g:F2} g frein 0.3 : base {Row(specs)} | CG 0,40 {Row(lowCg)} | ARB AR 6000 {Row(softRear)} | ARB AV 28000 {Row(stiffFront)} | ABS 7 % {Row(lowAbs)}"));
            }
            return;
        }
        foreach (float g in new[] { 1.1f, 1.3f })
            foreach (float b in new[] { 0f, .3f, .6f })
            {
                var basis = TrailBrake(specs, g, b);
                var neutral = TrailBrake(specs, g, b, neutral: true);
                var rearOff = TrailBrake(noRear, g, b);
                var diffOff = TrailBrake(noDiff, g, b);
                Console.WriteLine(string.Create(c, $"TRAIL  {basis.LateralG:F2} g, frein {b:F1} : dérive AR max {basis.RearSlipDeg:F1}° (lacet x{basis.YawRatio:F2}) | " +
                    $"point mort {neutral.RearSlipDeg:F1}° | sans frein AR {rearOff.RearSlipDeg:F1}° | sans blocage diff {diffOff.RearSlipDeg:F1}°"));
            }
    }

    /// <summary>Straight-line performance bands of a vehicle: E1, E2, E4 of its targets file (group straight) ; braking and first shift stay local.</summary>
    public readonly record struct PerformanceBands(
        float To100Min, float To100Max, float To200Min, float To200Max, float VmaxMinKph, float VmaxMaxKph,
        float Brake200MinMeters, float Brake200MaxMeters, float FirstShiftMinKph, float FirstShiftMaxKph)
    {
        public static PerformanceBands From(string vehicleFolder)
        {
            var straight = CalibrationTargets.For(vehicleFolder).Where(t => t.Group == "straight").ToDictionary(t => t.Id);
            return new PerformanceBands(straight["E1"].Min, straight["E1"].Max, straight["E2"].Min, straight["E2"].Max, straight["E4"].Min, straight["E4"].Max,
                Brake200MinMeters: 70f, Brake200MaxMeters: 105f, FirstShiftMinKph: 70f, FirstShiftMaxKph: 110f);
        }
    }

    /// <summary>0-100 and 0-200 km/h, top speed, 200-0 km/h braking and the sequence of automatic upshifts against the vehicle's bands.</summary>
    public static void VerifyPerformance(string name, VehicleSpecs specs, in PerformanceBands bands)
    {
        Bench b = Measure(specs);
        CultureInfo c = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Create(c, $"  {name} : 0-100 {b.To100:F2} s, 0-200 {b.To200:F2} s, vmax {b.VmaxKph:F1} km/h, 200-0 {b.Brake200Meters:F1} m (pédale {b.Brake200Level:P0}), passages {string.Join("/", b.ShiftKph.Select(v => v.ToString("F0", c)))} km/h"));
        Require(b.To100 >= bands.To100Min && b.To100 <= bands.To100Max, $"{name} : 0-100 km/h {b.To100:F2} s hors de [{bands.To100Min}, {bands.To100Max}] s");
        Require(b.To200 >= bands.To200Min && b.To200 <= bands.To200Max, $"{name} : 0-200 km/h {b.To200:F2} s hors de [{bands.To200Min}, {bands.To200Max}] s");
        Require(b.VmaxKph >= bands.VmaxMinKph && b.VmaxKph <= bands.VmaxMaxKph, $"{name} : vitesse atteinte {b.VmaxKph:F0} km/h hors de [{bands.VmaxMinKph}, {bands.VmaxMaxKph}] km/h");
        Require(b.Brake200Meters >= bands.Brake200MinMeters && b.Brake200Meters <= bands.Brake200MaxMeters,
            $"{name} : freinage 200-0 {b.Brake200Meters:F1} m hors de [{bands.Brake200MinMeters}, {bands.Brake200MaxMeters}] m");
        Require(b.ShiftKph.Length == specs.ForwardGearRatios!.Length - 1, $"{name} : {b.ShiftKph.Length} passages mesurés, {specs.ForwardGearRatios.Length - 1} attendus");
        Require(b.ShiftKph[0] >= bands.FirstShiftMinKph && b.ShiftKph[0] <= bands.FirstShiftMaxKph,
            $"{name} : premier passage à {b.ShiftKph[0]:F0} km/h hors de [{bands.FirstShiftMinKph}, {bands.FirstShiftMaxKph}] km/h");
        for (int i = 1; i < b.ShiftKph.Length; i++)
            Require(b.ShiftKph[i] > b.ShiftKph[i - 1] + 10f && b.ShiftKph[i] < b.VmaxKph, $"{name} : passages non croissants ou au-delà de la vitesse atteinte");
    }

    public static void VerifyDriverAids(string name, VehicleSpecs specs)
    {
        Require(specs.Abs.HasValue && specs.TractionControl.HasValue, $"{name} : aides absentes du manifeste");
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        VehicleSpecs bare = specs;
        bare.Abs = null;
        bare.TractionControl = null;

        float withAbs = Braking(specs, 200f / 3.6f, 1f, out float lockedWith);
        float withoutAbs = Braking(bare, 200f / 3.6f, 1f, out float lockedWithout);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  {name} ABS : 200-0 pédale 100 % {withAbs:F1} m (blocage max {lockedWith:F2} s), sans ABS {withoutAbs:F1} m ({lockedWithout:F2} s)"));
        Require(float.IsFinite(withAbs) && lockedWith < .08f && withAbs <= withoutAbs + .5f,
            $"{name} : l'ABS doit empêcher le blocage sans allonger le freinage");

        (float slipWith, float timeWith) = WetLaunch(specs);
        (float slipWithout, float timeWithout) = WetLaunch(bare);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"  {name} TC sur sol mouillé : glissement moyen {slipWith:P0}, 30-100 km/h {timeWith:F2} s ; sans TC {slipWithout:P0}, {timeWithout:F2} s"));
        Require(slipWithout > specs.TractionControl!.Value.TargetSlipRatio * 1.5f,
            $"{name} : l'essai sans antipatinage doit patiner pour être probant");
        Require(slipWith < specs.TractionControl!.Value.TargetSlipRatio * 1.6f && slipWith < slipWithout && timeWith <= timeWithout + .05f,
            $"{name} : l'antipatinage doit limiter le patinage sans ralentir l'accélération");
    }

    internal static (float MeanSlip, float Seconds) WetLaunch(VehicleSpecs specs, CockpitSelection cockpit = default)
    {
        VehicleSimulator sim = Create(specs, SurfaceType.TarmacWet);
        StraightDriver driver = new(sim, specs) { Cockpit = cockpit };
        for (int i = 0; i < 20 * Hz && sim.ReadSnapshot().LinearVelocityMps.Length() < 30f / 3.6f; i++) driver.Step(.25f, 0f);
        float slip = 0, t = 0;
        int samples = 0;
        while (t < 20f && sim.ReadSnapshot().LinearVelocityMps.Length() < 100f / 3.6f)
        {
            driver.Step(1f, 0f);
            t += Dt;
            PhysicsTelemetry w = sim.ReadTelemetry();
            slip += MathF.Max(w.RearLeft.LongitudinalSlipRatio, w.RearRight.LongitudinalSlipRatio);
            samples++;
        }
        return (slip / Math.Max(1, samples), t);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
