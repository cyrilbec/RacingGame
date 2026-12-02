using System.Globalization;
using System.Numerics;
using System.Text;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Reference driver for lap-time validation on a closed circuit. The racing line is computed from geometry
/// alone (minimum curvature inside the drivable width); the speed profile and braking points come from the
/// car's measured envelope (quasi-steady state). The driver then follows that profile in the real solver and
/// learns local speed scales. The quasi-steady lap time is the theoretical reference that separates the car
/// from the driver: the simulated lap should stay within a few percent of it.
/// </summary>
internal sealed class LapDriver
{
    private const float NominalSpacing = 5f;
    private const float Gravity = 9.80665f;
    // Car centre to the edge of asphalt or kerb: the outer wheels may run just past the kerb, as track limits allow.
    private const float EdgeMargin = 0f;
    // Fraction of the target speed on the tyre warm-up laps (cold tyres, nothing is timed).
    private const float WarmUpPace = .7f;
    // Local speed scale applied around the point where a lap left the line (about 60 m before it).
    private const float FailureScale = .9f;

    public sealed record Corner(float Station, float SpeedKph);

    public sealed record Result(bool Completed, double LapSeconds, double[] SplitSeconds, float MaxSpeedKph,
        float MaxLateralG, Corner[] Corners, int Iterations, float FailureStation,
        float MaxFrontTireC = 0, float MaxRearTireC = 0, float ColumnMaxNm = 0, float ColumnP99Nm = 0, float BaseMaxNm = 0, float BaseP99Nm = 0, float WeightedMaxNm = 0, float WeightedP99Nm = 0, float ColumnMaxStation = 0);

    private readonly StageSetup _stage;
    private readonly VehicleSpecs _specs;
    private readonly CalibrationScenarios.Envelope _envelope;
    private readonly int _count;
    private readonly float _spacing;
    private readonly float _startStation;
    private readonly Vector2[] _centre;
    private readonly Vector2[] _normal;
    private readonly Vector2[] _line;
    private readonly float[] _lower;
    private readonly float[] _upper;
    private readonly float[] _curvature;
    private readonly float[] _grade;
    private readonly float[] _scale;
    private float[] _target = [];

    public float QuasiSteadySeconds { get; }
    public float[] QuasiSteadySpeeds { get; }

    public LapDriver(StageSetup stage, VehicleSpecs specs, CalibrationScenarios.Envelope envelope)
    {
        _stage = stage;
        _specs = specs;
        _envelope = envelope;
        StageCourse course = stage.Course;
        _startStation = course.StartStation;
        float loop = course.FinishStation - course.StartStation;
        _count = (int)MathF.Round(loop / NominalSpacing);
        _spacing = loop / _count;
        _centre = new Vector2[_count];
        _normal = new Vector2[_count];
        _line = new Vector2[_count];
        _lower = new float[_count];
        _upper = new float[_count];
        _curvature = new float[_count];
        _grade = new float[_count];
        float[] height = new float[_count];
        _scale = new float[_count];
        Array.Fill(_scale, 1f);
        for (int i = 0; i < _count; i++)
        {
            RoadFrame frame = course.Road.At(_startStation + i * _spacing);
            _centre[i] = frame.XY;
            height[i] = frame.Center.Z;
            _normal[i] = frame.Right;
            _lower[i] = -Reach(stage.Terrain, frame, -1) + EdgeMargin;
            _upper[i] = Reach(stage.Terrain, frame, +1) - EdgeMargin;
            if (_lower[i] > _upper[i]) _lower[i] = _upper[i] = (_lower[i] + _upper[i]) / 2;
        }
        SmoothBounds(_lower);
        SmoothBounds(_upper);
        RelaxLine();
        for (int i = 0; i < _count; i++) _curvature[i] = Curvature(i);
        // Sine of the road grade along the lap, over a 20 m base: climbs cost drive force and help braking.
        for (int i = 0; i < _count; i++) _grade[i] = (height[Wrap(i + 2)] - height[Wrap(i - 2)]) / (4 * _spacing);
        QuasiSteadySpeeds = Profile(useScale: false);
        QuasiSteadySeconds = LapTime(QuasiSteadySpeeds);
        _target = Profile(useScale: true);
    }

    private int Wrap(int i) => ((i % _count) + _count) % _count;

    private static float Reach(ImportedTrack terrain, RoadFrame frame, int side)
    {
        float reach = 0;
        for (float d = .25f; d <= 14f; d += .25f)
        {
            Vector2 point = frame.XY + side * d * frame.Right;
            if (!terrain.TryQuery(new Vector3(point, frame.Center.Z + .5f), out TrackSurfaceSample sample) ||
                (sample.MaterialId != SurfaceMaterialId.Asphalt && sample.MaterialId != SurfaceMaterialId.Curb) ||
                MathF.Abs(sample.HeightMeters - frame.Center.Z) > .6f ||
                terrain.TryQueryCollision(new Vector3(point, sample.HeightMeters + .65f), .4f, out _))
                break;
            reach = d;
        }
        return reach;
    }

    /// <summary>Minimises the summed squared geometric curvature (circle through three points) under width
    /// bounds, by coordinate descent from coarse (80 m) to fine nodes so long bends converge as well as chicanes.</summary>
    private void RelaxLine()
    {
        float[] offset = new float[_count];
        for (int stride = 16; stride >= 1; stride /= 2)
        {
            int nodes = _count / stride;
            Vector2 Point(int k)
            {
                int i = Wrap(k * stride);
                return _centre[i] + offset[i] * _normal[i];
            }
            float Cost(int k)
            {
                float sum = 0;
                for (int m = k - 1; m <= k + 1; m++)
                {
                    float c = Menger(Point(m - 1), Point(m), Point(m + 1));
                    sum += c * c;
                }
                return sum;
            }
            for (float step = 1f; step > .01f; step *= .5f)
                for (int pass = 0; pass < 400; pass++)
                {
                    bool moved = false;
                    for (int k = 0; k < nodes; k++)
                    {
                        int i = k * stride;
                        float original = offset[i], best = Cost(k);
                        foreach (float trial in (ReadOnlySpan<float>)[original + step, original - step])
                        {
                            float bounded = Math.Clamp(trial, _lower[i], _upper[i]);
                            if (bounded == offset[i]) continue;
                            float previous = offset[i];
                            offset[i] = bounded;
                            float cost = Cost(k);
                            if (cost < best - 1e-12f) { best = cost; moved = true; }
                            else offset[i] = previous;
                        }
                    }
                    if (!moved) break;
                }
            if (stride == 1) break;
            for (int k = 0; k < nodes; k++)
            {
                int i = k * stride, next = (k + 1) % nodes * stride, end = k == nodes - 1 ? _count : next;
                for (int j = i + 1; j < end; j++)
                {
                    float u = (j - i) / (float)(end - i);
                    offset[j] = Math.Clamp(float.Lerp(offset[i], offset[next], u), _lower[j], _upper[j]);
                }
            }
        }
        for (int i = 0; i < _count; i++) _line[i] = _centre[i] + offset[i] * _normal[i];
    }

    private static float Menger(Vector2 p0, Vector2 p1, Vector2 p2)
    {
        Vector2 a = p1 - p0, b = p2 - p1;
        float cross = a.X * b.Y - a.Y * b.X;
        float denominator = a.Length() * b.Length() * (p2 - p0).Length();
        return denominator < 1e-6f ? 0 : 2 * cross / denominator;
    }

    // 10 m chords: centimetre ripples of the line must not read as bends.
    private float Curvature(int i) => MathF.Abs(Menger(_line[Wrap(i - 2)], _line[i], _line[Wrap(i + 2)]));

    /// <summary>The width scan is quantised to 0.25 m; a moving average keeps the bound from carving ripples.</summary>
    private void SmoothBounds(float[] bound)
    {
        float[] copy = (float[])bound.Clone();
        for (int i = 0; i < _count; i++)
        {
            float sum = 0;
            for (int k = -3; k <= 3; k++) sum += copy[Wrap(i + k)];
            bound[i] = sum / 7;
        }
        for (int i = 0; i < _count; i++)
            if (_lower[i] > _upper[i]) _lower[i] = _upper[i] = (_lower[i] + _upper[i]) / 2;
    }

    /// <summary>Quasi-steady speed profile on the closed loop with a friction ellipse.</summary>
    private float[] Profile(bool useScale)
    {
        CalibrationScenarios.Envelope e = _envelope;
        float[] cap = new float[_count];
        for (int i = 0; i < _count; i++)
        {
            float k = _curvature[i];
            float denominator = k - e.LateralPerSpeedSqG * Gravity;
            float limit = denominator <= 1e-6f ? e.MaxSpeedMps : MathF.Sqrt(e.LateralBaseG * Gravity / denominator);
            cap[i] = MathF.Min(e.MaxSpeedMps, limit) * (useScale ? _scale[i] : 1f);
        }
        float Ellipse(int i, float v)
        {
            float use = v * v * _curvature[i] / e.LateralMps2(v);
            return MathF.Sqrt(MathF.Max(.06f, 1 - use * use));
        }
        float[] v = (float[])cap.Clone();
        for (int pass = 0; pass < 2; pass++)
            for (int n = 2 * _count; n > 0; n--)
            {
                int i = Wrap(n - 1), next = Wrap(n);
                float vn = v[next];
                v[i] = MathF.Min(v[i], MathF.Sqrt(MathF.Max(1f, vn * vn + 2 * _spacing * (e.Deceleration(vn) * Ellipse(next, vn) + Gravity * _grade[next]))));
            }
        for (int pass = 0; pass < 2; pass++)
            for (int n = 0; n < 2 * _count; n++)
            {
                int i = Wrap(n), next = Wrap(n + 1);
                float vi = v[i];
                v[next] = MathF.Min(v[next], MathF.Sqrt(MathF.Max(1f, vi * vi + 2 * _spacing * (e.Acceleration(vi) * Ellipse(i, vi) - Gravity * _grade[i]))));
            }
        return v;
    }

    private float LapTime(float[] v)
    {
        double t = 0;
        for (int i = 0; i < _count; i++) t += 2 * _spacing / (v[i] + v[Wrap(i + 1)]);
        return (float)t;
    }

    public Result Calibrate(int maxIterations, string? tracePath, string? scalePath)
    {
        if (scalePath is not null && File.Exists(scalePath))
        {
            string[] saved = File.ReadAllText(scalePath).Split(';', StringSplitOptions.RemoveEmptyEntries);
            if (saved.Length == _count)
                for (int i = 0; i < _count; i++) _scale[i] = float.Parse(saved[i], CultureInfo.InvariantCulture);
        }
        Result? best = null;
        float[] bestScale = (float[])_scale.Clone();
        int stale = 0, iteration = 0;
        Result last = new(false, 0, [], 0, 0, [], 0, 0);
        for (iteration = 1; iteration <= maxIterations && stale < 3; iteration++)
        {
            _target = Profile(useScale: true);
            last = Drive(Environment.GetEnvironmentVariable("LAP_DEBUG") is { } debug ? debug : null);
            if (!last.Completed)
            {
                int failure = (int)MathF.Round(last.FailureStation / _spacing);
                for (int k = failure - 12; k <= failure + 2; k++) _scale[Wrap(k)] *= FailureScale;
                continue;
            }
            if (best is null || last.LapSeconds < best.LapSeconds - .05)
            {
                best = last;
                bestScale = (float[])_scale.Clone();
                stale = 0;
            }
            else stale++;
            for (int i = 0; i < _count; i++) _scale[i] = MathF.Min(1.04f, _scale[i] * 1.01f);
        }
        if (best is null) return last with { Iterations = iteration - 1 };
        Array.Copy(bestScale, _scale, _count);
        _target = Profile(useScale: true);
        if (scalePath is not null)
            File.WriteAllText(scalePath, string.Join(';', _scale.Select(v => v.ToString("F4", CultureInfo.InvariantCulture))));
        Result final = Drive(tracePath);
        return (final.Completed ? final : best) with { Iterations = iteration - 1 };
    }

    private int RequiredGear(float speed, int gear, float engineRpm)
    {
        float[] ratios = _specs.ForwardGearRatios!;
        float redline = _specs.EngineRedlineRpm;
        float wheelRpm = speed / (_specs.WheelRadiusMeters * .97f) * 60f / MathF.Tau;
        // With the clutch engaged the measured engine speed is the truth (wheel slip and loaded radius bias the estimate).
        bool measured = speed > 15f && gear >= 1 && gear <= ratios.Length;
        float Rpm(int g) => measured ? engineRpm * ratios[g - 1] / ratios[gear - 1] : wheelRpm * ratios[g - 1] * _specs.FinalDriveRatio;
        if (!measured)
        {
            for (int g = 1; g <= ratios.Length; g++) if (Rpm(g) < redline * .94f) return g;
            return ratios.Length;
        }
        // Up at 94 % of the redline, down only when the lower gear stays under 88 %: the gap keeps a shift from being
        // undone at once (hunting between two gears held a car at the limiter on the first straight, 50 km/h below its target).
        int wanted = gear;
        while (wanted < ratios.Length && Rpm(wanted) > redline * .94f) wanted++;
        while (wanted > 1 && Rpm(wanted - 1) < redline * .88f) wanted--;
        return wanted;
    }

    private Result Drive(string? tracePath)
    {
        StageCourse course = _stage.Course;
        VehicleSpawn spawn = _stage.GetSpawn(in _specs, out _);
        VehicleSimulator simulator = new(new SimulationSetup(_specs, _stage.Terrain, _stage.Terrain));
        IVehicleSimulation car = simulator;
        VehicleState state = car.Reset(in spawn).State;
        float dt = PhysicsSession.ReferenceStepDeltaSeconds;
        int[] checkpoints = new int[course.CheckpointStations.Length];
        for (int c = 0; c < checkpoints.Length; c++) checkpoints[c] = (int)MathF.Round((course.CheckpointStations[c] - _startStation) / _spacing);
        double[] splits = new double[checkpoints.Length];

        Vector2 origin = new(state.PositionMeters.X, state.PositionMeters.Y);
        int index = 0;
        for (int i = 1; i < _count; i++)
            if (Vector2.DistanceSquared(origin, _line[i]) < Vector2.DistanceSquared(origin, _line[index])) index = i;
        int crossings = 0, gear = 1;
        double lapStart = 0;
        float shiftCooldown = 0, filteredLateral = 0, maxSpeed = 0, maxLateral = 0, throttle = 0, brake = 0, lastSteer = 0;
        float maxFrontTire = 0, maxRearTire = 0;
        FfbMeter meter = new(_specs, (int)MathF.Round(1f / dt));
        List<float> columnTorque = [], baseTorque = [], weightedTorque = [];
        float columnPeak = 0, columnPeakStation = 0;
        float[] lapSpeed = new float[_count];
        StringBuilder? trace = tracePath is null ? null : new StringBuilder("station;kph;targetKph;qssKph;throttle;brake;gear;latG\n");

        for (long tick = 1; tick * dt < 400f; tick++)
        {
            double time = tick * (double)dt;
            Vector2 point = new(state.PositionMeters.X, state.PositionMeters.Y);
            while (Vector2.DistanceSquared(point, _line[Wrap(index + 1)]) < Vector2.DistanceSquared(point, _line[index]))
            {
                index = Wrap(index + 1);
                if (index == 0)
                {
                    crossings++;
                    if (crossings == 2) lapStart = time;
                    if (crossings == 3)
                    {
                        if (trace is not null) File.WriteAllText(tracePath!, trace.ToString());
                        return new Result(true, time - lapStart, splits, maxSpeed * 3.6f, maxLateral, Corners(lapSpeed), 0, 0,
                            maxFrontTire, maxRearTire, Peak(columnTorque, 1f), Peak(columnTorque, .99f), Peak(baseTorque, 1f), Peak(baseTorque, .99f),
                            Peak(weightedTorque, 1f), Peak(weightedTorque, .99f), columnPeakStation);
                    }
                }
                if (crossings == 2)
                {
                    for (int c = 0; c < checkpoints.Length; c++) if (index == checkpoints[c]) splits[c] = time - lapStart;
                    lapSpeed[index] = state.LinearVelocityMps.Length();
                }
            }
            float speed = state.LinearVelocityMps.Length();
            Vector3 forward = Vector3.Transform(Vector3.UnitX, state.Orientation);
            Vector2 heading = Vector2.Normalize(new(forward.X, forward.Y));
            Vector2 along = Vector2.Normalize(_line[Wrap(index + 1)] - _line[Wrap(index - 1)]);
            // The car starts on the centre line; the racing line may run several metres away until the first crossing.
            float offLine = MathF.Abs(Vector2.Dot(point - _line[index], new Vector2(-along.Y, along.X)));
            if (crossings > 0 && (offLine > 4f || Vector2.Dot(heading, along) < .5f))
            {
                if (trace is not null) File.WriteAllText(tracePath!, trace.ToString());
                return new Result(false, 0, splits, maxSpeed * 3.6f, maxLateral, [], 0, index * _spacing);
            }

            // Line tracking with a short preview: curvature feed-forward, heading and lateral-offset feedback,
            // and yaw damping. A far pure-pursuit target reacts too slowly for a car rotating on the brakes.
            int ahead = Wrap(index + 1 + (int)MathF.Round(speed * .12f / _spacing));
            float pathCurvature = Menger(_line[Wrap(ahead - 2)], _line[ahead], _line[Wrap(ahead + 2)]);
            Vector2 left = new(-along.Y, along.X);
            float lateralError = Vector2.Dot(_line[index] - point, left);
            float desiredYaw = MathF.Atan2(along.Y, along.X) + MathF.Atan(lateralError / (8f + .3f * speed));
            float headingError = MathF.IEEERemainder(desiredYaw - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
            float steer = MathF.Atan(_specs.WheelbaseMeters * pathCurvature) + .8f * headingError;
            // Yaw damping: counter-steer when the car rotates faster than the path asks for.
            float yawError = state.AngularVelocityRadPerSec.Z - speed * pathCurvature;
            steer -= .2f * yawError;
            // Keep the front tyres at their peak slip angle: steering further only saturates the front.
            float frontSlip = MathF.Abs(Slip(simulator, true)), rearSlip = MathF.Abs(Slip(simulator, false));
            float peakSlip = _specs.TarmacDryProfile.PeakSlipAngleRadians * 57.2958f + .5f;
            if (frontSlip > peakSlip && MathF.Sign(steer) == MathF.Sign(lastSteer) && MathF.Abs(steer) > MathF.Abs(lastSteer))
                steer = lastSteer - MathF.Sign(lastSteer) * MathF.Min(MathF.Abs(lastSteer), (frontSlip - peakSlip) * .01745f * .5f);
            lastSteer = steer;
            int preview = Wrap(index + 1 + (int)MathF.Round(speed * .1f / _spacing));
            // Out-lap: the tyres start cold (about 20 C), so the car spins its rear wheels on the straights and runs wide at the
            // first braking zone at race pace. Only the second lap is timed; the first two (start to line, then one lap) are driven slower.
            float pace = crossings < 2 ? WarmUpPace : 1f;
            float targetSpeed = _target[preview] * pace, nextSpeed = _target[Wrap(preview + 1)] * pace;
            float required = (nextSpeed * nextSpeed - targetSpeed * targetSpeed) / (2 * _spacing);
            float error = targetSpeed - speed;
            float wantedThrottle = 0, wantedBrake = 0;
            // Longitudinal force only within the grip left by the cornering load (friction ellipse).
            // Grip left for drive or brake force, from the lateral acceleration actually being used.
            float lateralUse = Math.Clamp(filteredLateral * Gravity / _envelope.LateralMps2(speed), 0f, 1f);
            float available = MathF.Sqrt(MathF.Max(.05f, 1 - lateralUse * lateralUse));
            if (error < -.5f || (required < -1.5f && error < 1f))
            {
                wantedBrake = Math.Clamp(MathF.Max(0, -required) / _envelope.Deceleration(speed) + .2f * -error, 0f, 1f);
                // The profile already accounts for the friction ellipse; only back off when the rear lets go.
                if (MathF.Abs(yawError) > .15f || rearSlip > peakSlip) wantedBrake *= .6f;
            }
            else
            {
                wantedThrottle = Math.Clamp(MathF.Max(0, required) / _envelope.Acceleration(speed) + .25f * error + .15f, 0f, 1f);
                wantedThrottle = MathF.Min(wantedThrottle, MathF.Max(.15f, available));
                // Power only while the rear holds: a sliding rear gets a near-closed throttle.
                if (rearSlip > peakSlip + .5f) wantedThrottle = MathF.Min(wantedThrottle, .12f);
                else if (MathF.Abs(yawError) > .12f || rearSlip > peakSlip - 1.5f) wantedThrottle *= .5f;
            }
            throttle = Approach(throttle, wantedThrottle, (wantedThrottle > throttle ? 4f : 8f) * dt);
            brake = Approach(brake, wantedBrake, 10f * dt);

            shiftCooldown = MathF.Max(0, shiftCooldown - dt);
            // Downshift only once the actual speed allows it, as a driver does on the brakes.
            int wanted = RequiredGear(speed, gear, state.EngineRpm);
            if (shiftCooldown <= 0 && wanted != gear)
            {
                gear += Math.Sign(wanted - gear);
                shiftCooldown = .22f;
            }
            DriverInputs command = new()
            {
                RequestedGear = gear,
                SteeringWheelAngleRad = steer * _specs.SteeringRatio,
                Throttle = throttle,
                Brake = brake,
            };
            VehicleFrame frame = car.Step(dt, in command);
            state = frame.State;
            float lateral = MathF.Abs(state.AngularVelocityRadPerSec.Z * speed) / Gravity;
            filteredLateral += (lateral - filteredLateral) * MathF.Min(1f, dt / .2f);
            if (trace is not null && crossings >= 1 && tick % 20 == 0 && (crossings == 2 || tracePath!.Contains("debug")))
                trace.Append(string.Create(CultureInfo.InvariantCulture,
                    $"{index * _spacing:F0};{speed * 3.6f:F1};{_target[index] * 3.6f:F1};{QuasiSteadySpeeds[index] * 3.6f:F1};{throttle:F2};{brake:F2};{gear};{filteredLateral:F2};{offLine:F2};{state.AngularVelocityRadPerSec.Z:F2};{steer:F3};{Slip(simulator, true):F1};{Slip(simulator, false):F1};{simulator.ReadTelemetry().RearLeft.LongitudinalSlipRatio:F3};{simulator.ReadTelemetry().RearRight.LongitudinalSlipRatio:F3};{simulator.ReadTelemetry().RearLeft.DriveTorqueNm + simulator.ReadTelemetry().RearRight.DriveTorqueNm:F0};{state.EngineRpm:F0};{(frame.Presentation.TireTemperatureC ?? default).X:F0};{(frame.Presentation.TireTemperatureC ?? default).Y:F0};{(frame.Presentation.TireTemperatureC ?? default).Z:F0};{(frame.Presentation.TireTemperatureC ?? default).W:F0}\n"));
            (float totalNm, float weightedNm) = meter.Update(frame.ForceFeedback, command.SteeringWheelAngleRad);
            if (crossings == 2)
            {
                float columnNm = MathF.Abs(frame.ForceFeedback?.SteeringWheelTorqueNm ?? 0f);
                columnTorque.Add(columnNm);
                baseTorque.Add(MathF.Abs(totalNm));
                weightedTorque.Add(MathF.Abs(weightedNm));
                if (columnNm > columnPeak) (columnPeak, columnPeakStation) = (columnNm, index * _spacing);
                maxSpeed = MathF.Max(maxSpeed, speed);
                maxLateral = MathF.Max(maxLateral, filteredLateral);
                if (frame.Presentation.TireTemperatureC is Vector4 tires)
                {
                    maxFrontTire = MathF.Max(maxFrontTire, MathF.Max(tires.X, tires.Y));
                    maxRearTire = MathF.Max(maxRearTire, MathF.Max(tires.Z, tires.W));
                }
            }
        }
        return new Result(false, 0, splits, maxSpeed * 3.6f, maxLateral, [], 0, index * _spacing);
    }

    /// <summary>Centile <paramref name="fraction"/> (1 = maximum) du couple relevé sur le tour chronométré.</summary>
    private static float Peak(List<float> values, float fraction)
    {
        values.Sort();
        return FfbMeter.Percentile(values, fraction);
    }

    private void WriteProfile(string path)
    {
        StringBuilder text = new("station;lower;upper;offset;curvature;qssKph;x;y\n");
        for (int i = 0; i < _count; i++)
            text.Append(string.Create(CultureInfo.InvariantCulture,
                $"{i * _spacing:F1};{_lower[i]:F2};{_upper[i]:F2};{Vector2.Dot(_line[i] - _centre[i], _normal[i]):F2};{_curvature[i]:F5};{QuasiSteadySpeeds[i] * 3.6f:F1};{_line[i].X:F2};{_line[i].Y:F2}\n"));
        File.WriteAllText(path, text.ToString());
    }

    private static float Slip(VehicleSimulator sim, bool front)
    {
        PhysicsTelemetry t = sim.ReadTelemetry();
        return front ? (t.FrontLeft.SlipAngleRadians + t.FrontRight.SlipAngleRadians) * 28.65f
            : (t.RearLeft.SlipAngleRadians + t.RearRight.SlipAngleRadians) * 28.65f;
    }

    private static float Approach(float value, float target, float step) =>
        value + Math.Clamp(target - value, -step, step);

    private Corner[] Corners(float[] speeds)
    {
        List<Corner> corners = [];
        const int window = 30;
        for (int i = 0; i < _count; i++)
        {
            float v = speeds[i];
            if (v <= 0 || v > 230f / 3.6f) continue;
            bool minimum = true;
            for (int k = -window; k <= window && minimum; k++)
                if (k != 0 && speeds[Wrap(i + k)] > 0 && speeds[Wrap(i + k)] < v) minimum = false;
            if (minimum) corners.Add(new Corner(i * _spacing, v * 3.6f));
        }
        return corners.ToArray();
    }

    /// <summary>Measures the envelope, runs the quasi-steady estimate and the reference driver, and prints key figures.</summary>
    public static Result Report(StageSetup stage, VehicleSpecs specs, string name, string artifactDirectory, int maxIterations = 300)
    {
        Directory.CreateDirectory(artifactDirectory);
        CalibrationScenarios.Envelope envelope = CalibrationScenarios.MeasureEnvelope(specs);
        LapDriver driver = new(stage, specs, envelope);
        CultureInfo c = CultureInfo.InvariantCulture;
        Console.WriteLine(string.Create(c, $"LAP  {name} : quasi-statique {Format(driver.QuasiSteadySeconds)} " +
            $"(latéral {envelope.LateralBaseG:F2} g + {envelope.LateralPerSpeedSqG * 1e4:F2}e-4 v², vmax {envelope.MaxSpeedMps * 3.6f:F0} km/h)"));
        driver.WriteProfile(Path.Combine(artifactDirectory, $"{name}_profile.csv"));
        StringBuilder table = new();
        for (int kph = 40; kph <= 260; kph += 20)
            table.Append(string.Create(c, $" {kph}:{envelope.Acceleration(kph / 3.6f) / Gravity:F2}/{envelope.Deceleration(kph / 3.6f) / Gravity:F2}"));
        Console.WriteLine($"LAP  enveloppe km/h:accélération/décélération (g){table}");
        if (Environment.GetEnvironmentVariable("LAP_QSS_ONLY") == "1") return new Result(false, 0, [], 0, 0, [], 0, 0);
        Result result = driver.Calibrate(maxIterations, Path.Combine(artifactDirectory, $"{name}_lap.csv"),
            Path.Combine(artifactDirectory, $"{name}_scales.txt"));
        if (!result.Completed)
        {
            Console.WriteLine(string.Create(c, $"LAP  {name} : tour non terminé après {result.Iterations} essais (sortie à {result.FailureStation:F0} m)"));
            return result;
        }
        string splits = string.Join(" / ", result.SplitSeconds.Select(s => s.ToString("F1", c)));
        string corners = string.Join(", ", result.Corners.Select(k => k.Station.ToString("F0", c) + " m " + k.SpeedKph.ToString("F0", c)));
        float gap = (float)(result.LapSeconds / driver.QuasiSteadySeconds - 1);
        Console.WriteLine(string.Create(c, $"LAP  {name} : tour lancé {Format((float)result.LapSeconds)} (écart QSS {gap:P1}), passages {splits} s, " +
            $"vmax {result.MaxSpeedKph:F0} km/h, g lat. max {result.MaxLateralG:F2}, {result.Iterations} essais"));
        Console.WriteLine(string.Create(c, $"LAP  F3 couple de colonne sur le tour : maximum {result.ColumnMaxNm:F1} N·m, 99e centile {result.ColumnP99Nm:F1} N·m ; " +
            $"demandé à la base (poids 0,19, 12 N·m) : poids seul maximum {result.WeightedMaxNm:F2} N·m, 99e centile {result.WeightedP99Nm:F2} N·m ; " +
            $"avec la mécanique de direction (pilote IA, volant rapide) maximum {result.BaseMaxNm:F2} N·m, 99e centile {result.BaseP99Nm:F2} N·m ; maximum de la colonne à {result.ColumnMaxStation:F0} m"));
        Console.WriteLine(string.Create(c, $"LAP  pneus (bande moyenne max) : avant {result.MaxFrontTireC:F0} °C, arrière {result.MaxRearTireC:F0} °C"));
        Console.WriteLine($"LAP  vitesses mini (station km/h) : {corners}");
        return result;
    }

    private static string Format(float seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return $"{t.Minutes}:{t.Seconds:00}.{t.Milliseconds:000}";
    }
}
