using System.Numerics;
using RacingGame.AI.Limit;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Race.Server;

/// <summary>
/// Mesure l'enveloppe combinée d'un véhicule (<see cref="LimitEnvelope"/>) sur route plate, comme un banc à inertie : la voiture roule à vitesse constante, une
/// force d'inertie au centre de masse remplace l'accélération longitudinale demandée, et la demande latérale monte lentement jusqu'à la limite.
/// Modèle des adversaires, pneus à mi-fenêtre. Déterministe ; les rampes sont indépendantes et tournent en parallèle.
/// </summary>
public static class LimitEnvelopeProbe
{
    private const float Dt = 1f / PhysicsModelRevision.OpponentHz, G = 9.80665f;
    private static readonly float[] Speeds = [10f, 14f, 19f, 25f, 32f, 41f, 52f, 64f, 78f];

    /// <summary>Résultat d'une rampe latérale.</summary>
    private sealed class Ramp
    {
        public float LateralMps2, Pedal;
        public float[] Steer = [], Slip = [];
        public string End = "";
    }

    public static LimitEnvelope Measure(VehicleSpecs specs, float slipTarget = .08f, float brakeBiasOffset = 0f, int elements = PhysicsModelRevision.OpponentElementCount, int maxThreads = 0)
    {
        List<(float Time, float Speed)> run = FreeRun(specs, slipTarget, elements);
        float top = run[^1].Speed;
        float[] speeds = [.. Speeds.Where(v => v < top - 6f), top];
        int nv = speeds.Length, nl = LimitEnvelope.Levels.Length, na = LimitEnvelope.LateralStations;
        float[] brake = new float[nv], drive = new float[nv];
        Parallel.For(0, nv, new ParallelOptions { MaxDegreeOfParallelism = maxThreads > 0 ? maxThreads : -1 }, row =>
        {
            brake[row] = -StraightLimit(specs, speeds[row], slipTarget, brakeBiasOffset, elements);
            drive[row] = Around(run, speeds[row]);
        });
        Ramp[] ramps = new Ramp[nv * nl];
        Parallel.For(0, ramps.Length, new ParallelOptions { MaxDegreeOfParallelism = maxThreads > 0 ? maxThreads : -1 }, i =>
        {
            int row = i / nl;
            float level = LimitEnvelope.Levels[i % nl];
            ramps[i] = Lateral(specs, speeds[row], level < 0f ? level * brake[row] : level * drive[row], slipTarget, brakeBiasOffset, elements);
        });
        float[] steer = new float[nv * nl * na], slip = new float[nv * nl * na];
        for (int i = 0; i < ramps.Length; i++)
        {
            // Un niveau presque sans adhérence latérale (freinage maximal) reprend les angles du niveau voisin, plus près de zéro.
            int source = i;
            while (ramps[source].Steer.Length == 0 && source % nl != LimitEnvelope.ZeroLevel) source += source % nl < LimitEnvelope.ZeroLevel ? 1 : -1;
            for (int a = 0; a < na && ramps[source].Steer.Length > 0; a++) (steer[i * na + a], slip[i * na + a]) = (ramps[source].Steer[a], ramps[source].Slip[a]);
        }
        (float front, float rear) = RollingRatios(specs, elements);
        return new LimitEnvelope(new LimitEnvelopeData
        {
            SpeedsMps = speeds, BrakeMps2 = brake, DriveMps2 = drive, LateralMps2 = [.. ramps.Select(r => r.LateralMps2)],
            SteerRad = steer, SideslipRad = slip, Pedal = [.. ramps.Select(r => r.Pedal)], MaxSpeedMps = top,
            FrontRollingRatio = front, RearRollingRatio = rear,
        });
    }

    /// <summary>Banc : la voiture, sa vitesse tenue par une force au centre de masse et ses relevés filtrés.</summary>
    private sealed class Rig
    {
        public readonly VehicleSimulator Sim;
        private readonly VehicleSpecs _specs;
        private readonly int _gear;
        /// <summary>Rapports passés par le pilote ; null : le rapport de la vitesse tenue.</summary>
        public GearSelector? Gears;
        private readonly CockpitSelection _cockpit;
        private SlipRegulator _brake = SlipRegulator.Released, _throttle = SlipRegulator.Released;
        public float Speed, Yaw, YawRate, Beta;
        public Vector2 Direction = Vector2.UnitX;

        public Rig(VehicleSpecs specs, float speed, float bias, int elements)
        {
            _specs = specs;
            _cockpit = bias == 0f ? default : new CockpitSelection { BrakeBiasOffsetPercent = bias };
            Sim = new VehicleSimulator(new SimulationSetup(specs, new FlatRoad(), Tires: TireStartConditions.Optimal(in specs, 20f), BrushElements: elements));
            Sim.ResetVehicle(new Vector3(0, 0, specs.CenterOfMassHeightMeters - .03f), Quaternion.Identity);
            float[] ratios = specs.ForwardGearRatios!;
            _gear = ratios.Length;
            for (int g = 1; g <= ratios.Length; g++)
                if (speed / (specs.WheelRadiusMeters * .97f) * 60 / MathF.Tau * ratios[g - 1] * specs.FinalDriveRatio < specs.EngineRedlineRpm * .94f) { _gear = g; break; }
            Read();
            for (int i = 0; i < 40000 && Speed < speed; i++) { Push(specs.MassKg * 8f); Step(0f, 0f, 0f, 0f, neutral: true); }
        }

        private void Read()
        {
            VehicleRenderSnapshot s = Sim.ReadSnapshot();
            Vector2 v = new(s.LinearVelocityMps.X, s.LinearVelocityMps.Y);
            Speed = v.Length();
            Vector3 f = Vector3.Transform(Vector3.UnitX, s.Orientation);
            Yaw = MathF.Atan2(f.Y, f.X);
            YawRate = s.AngularVelocityRadPerSec.Z;
            if (Speed < 1f) return;
            Direction = v / Speed;
            Beta = MathF.IEEERemainder(MathF.Atan2(v.Y, v.X) - Yaw, MathF.Tau);
        }

        private int Select(float rpm)
        {
            if (Gears is not { } gears) return _gear;
            int gear = gears.Update(Dt, Speed, rpm, _specs.WheelRadiusMeters * .97f, in _specs);
            Gears = gears;
            return gear;
        }

        public void Push(float force) => Sim.ApplyExternalImpulse(new Vector3(Direction * force * Dt, 0f), Vector3.Zero, Vector3.Zero);

        /// <summary>Un pas ; <paramref name="pedal"/> positif = gaz, négatif = frein, chacun borné par le glissement de la pire roue. Rend la pédale appliquée.</summary>
        public float Step(float pedal, float steer, float slipTarget, float share, bool neutral = false)
        {
            PhysicsTelemetry t = Sim.ReadTelemetry();
            // Virages à gauche : la roue gauche est à l'intérieur.
            float lockSlip = MathF.Max(SlipRegulator.Axle(-t.FrontLeft.LongitudinalSlipRatio, -t.FrontRight.LongitudinalSlipRatio, share),
                SlipRegulator.Axle(-t.RearLeft.LongitudinalSlipRatio, -t.RearRight.LongitudinalSlipRatio, share));
            float driveSlip = MathF.Max(SlipRegulator.Axle(t.FrontLeft.LongitudinalSlipRatio, t.FrontRight.LongitudinalSlipRatio, share),
                SlipRegulator.Axle(t.RearLeft.LongitudinalSlipRatio, t.RearRight.LongitudinalSlipRatio, share));
            float limit = SlipRegulator.Target(slipTarget, share);
            pedal = _throttle.Limit(Dt, MathF.Max(pedal, 0f), driveSlip, limit) - _brake.Limit(Dt, MathF.Max(-pedal, 0f), lockSlip, limit);
            Sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = neutral ? 0 : Select(t.EngineRpm), Throttle = MathF.Max(0f, pedal), Brake = MathF.Max(0f, -pedal),
                SteeringWheelAngleRad = steer * _specs.SteeringRatio, Cockpit = _cockpit,
            });
            Sim.Step(Dt);
            Read();
            return pedal;
        }
    }

    /// <summary>Vitesse de roulement sans couple, rapportée au rayon nominal, par essieu.</summary>
    private static (float Front, float Rear) RollingRatios(VehicleSpecs specs, int elements)
    {
        Rig rig = new(specs, 40f, 0f, elements);
        for (int i = 0; i < 1f / Dt; i++) { rig.Push(specs.MassKg * 5f * (40f - rig.Speed)); rig.Step(0f, -.8f * rig.Yaw, .1f, 0f, neutral: true); }
        VehicleRenderSnapshot s = rig.Sim.ReadSnapshot();
        return (rig.Speed / (s.WheelAngularSpeedFrontLeftRadPerSec * specs.FrontWheelRadiusMeters), rig.Speed / (s.WheelAngularSpeedRearLeftRadPerSec * specs.WheelRadiusMeters));
    }

    /// <summary>
    /// Accélération libre à fond jusqu'à la vitesse maximale, avec les rapports du pilote : l'inertie des masses en rotation et le temps des passages,
    /// que le banc à vitesse tenue ne voit pas, comptent.
    /// </summary>
    private static List<(float Time, float Speed)> FreeRun(VehicleSpecs specs, float slip, int elements)
    {
        Rig rig = new(specs, 6f, 0f, elements) { Gears = GearSelector.First };
        List<(float, float)> run = [];
        float reference = 0f, since = 0f;
        for (int i = 0; i < 120f / Dt && since < 3f; i++)
        {
            rig.Step(1f, -.8f * rig.Yaw, slip, 0f);
            if (i % 5 == 0) run.Add((i * Dt, rig.Speed));
            if (rig.Speed > reference + .15f) { reference = rig.Speed; since = 0f; } else since += Dt;
        }
        return run;
    }

    /// <summary>Accélération moyenne entre 85 et 115 % d'une vitesse.</summary>
    private static float Around(List<(float Time, float Speed)> run, float speed)
    {
        float low = speed * .85f, high = MathF.Min(speed * 1.15f, run[^1].Speed - .2f);
        int a = run.FindIndex(r => r.Speed >= low), b = run.FindIndex(r => r.Speed >= high);
        return b > a && a >= 0 ? (run[b].Speed - run[a].Speed) / (run[b].Time - run[a].Time) : .05f;
    }

    /// <summary>Décélération nette à pédale bornée par le glissement, sur route droite (moyenne de 1,5 s, vitesse tenue par la force du banc).</summary>
    private static float StraightLimit(VehicleSpecs specs, float speed, float slip, float bias, int elements)
    {
        Rig rig = new(specs, speed, bias, elements);
        float integral = 0f, sum = 0f;
        int samples = 0;
        for (int i = 0; i < 3.5f / Dt; i++)
        {
            float error = speed - rig.Speed;
            integral = Math.Clamp(integral + error * Dt * 25f, -40f, 40f);
            float push = 12f * error + integral;
            rig.Push(specs.MassKg * push);
            float ramp = MathF.Min(1f, i * Dt / .6f);
            rig.Step(-ramp, -.8f * rig.Yaw, slip, 0f);
            if (i * Dt > 2f) { sum -= push; samples++; }
        }
        return sum / samples;
    }

    private static Ramp Lateral(VehicleSpecs specs, float speed, float longitudinal, float slipTarget, float bias, int elements)
    {
        const float Filter = .25f, Rate = 2f;
        Rig rig = new(specs, speed, bias, elements);
        Ramp result = new();
        float integral = 0f, steerIntegral = 0f, demand = 0f, ay = 0f, beta = 0f, steer = 0f, betaSlow = 0f, stale = 0f, pedalMean = 0f, clock = 0f;
        List<(float Ay, float Steer, float Slip)> track = [];
        float best = 0f, limitSteer = specs.EffectiveMaximumRoadWheelAngleRadians;
        while (clock < 40f)
        {
            clock += Dt;
            float now = longitudinal * MathF.Min(1f, clock);
            rig.Push(-specs.MassKg * now);
            float error = speed - rig.Speed;
            integral = Math.Clamp(integral + error * Dt * .8f, -1.5f, 1.5f);
            if (clock > 2.5f) demand += Rate * Dt;
            float yawRate = demand / speed, yawError = yawRate - rig.YawRate;
            steerIntegral = Math.Clamp(steerIntegral + 1.5f * yawError * Dt, -.4f, .4f);
            float wanted = Math.Clamp(specs.WheelbaseMeters * yawRate / speed + .25f * yawError + steerIntegral, -limitSteer, limitSteer);
            float used = Math.Clamp(ay / (1.6f * G), 0f, .95f);
            float pedal = rig.Step(now / 12f + 1.2f * error + integral, wanted, slipTarget, used);
            float blend = Dt / Filter;
            ay += (rig.YawRate * rig.Speed - ay) * blend;
            beta += (rig.Beta - beta) * blend;
            betaSlow += (rig.Beta - betaSlow) * Dt / .8f;
            steer += (wanted - steer) * blend;
            if (clock is > 1.8f and < 2.5f) pedalMean += pedal * Dt / .7f;
            if (clock < 2.5f) continue;
            // L'arrière qui part donne un pic de lacet qui n'est pas une adhérence : la dérive doit rester établie.
            bool steady = MathF.Abs(beta - betaSlow) < .012f && MathF.Abs(rig.Beta) < .16f;
            bool held = MathF.Abs(error) < .02f * speed + .3f;
            if (!held && MathF.Abs(error) > .05f * speed + .5f) { result.End = "vitesse"; break; }
            if (!steady && ay > .5f * best && MathF.Abs(rig.Beta) > .16f) { result.End = "dérive"; break; }
            if (ay > best + .02f && steady && held)
            {
                best = ay;
                stale = 0f;
                track.Add((ay, steer - specs.WheelbaseMeters * rig.YawRate / rig.Speed, beta));
            }
            else if ((stale += Dt) > 1f && clock > 4f) { result.End = "plateau"; break; }
        }
        result.LateralMps2 = best;
        result.Pedal = pedalMean;
        if (best > 2f) (result.Steer, result.Slip) = Resample(track, best);
        return result;
    }

    private static (float[] Steer, float[] Slip) Resample(List<(float Ay, float Steer, float Slip)> track, float best)
    {
        int n = LimitEnvelope.LateralStations;
        float[] steer = new float[n], slip = new float[n];
        int k = 0;
        for (int a = 1; a < n; a++)
        {
            float target = best * a / (n - 1);
            while (k < track.Count - 1 && track[k].Ay < target) k++;
            (float ay1, float s1, float b1) = track[k];
            (float ay0, float s0, float b0) = k > 0 ? track[k - 1] : (0f, 0f, 0f);
            float u = ay1 - ay0 < 1e-4f ? 1f : Math.Clamp((target - ay0) / (ay1 - ay0), 0f, 1f);
            steer[a] = float.Lerp(s0, s1, u);
            slip[a] = float.Lerp(b0, b1, u);
        }
        return (steer, slip);
    }

    /// <summary>Route plate d'asphalte sec, sans eau.</summary>
    private sealed class FlatRoad : ITrackQuery
    {
        public bool TryQuery(in Vector3 point, out TrackSurfaceSample sample)
        {
            sample = new TrackSurfaceSample
            {
                HeightMeters = 0f, Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Dirt,
                GripScale = 1f, Surface = SurfaceType.TarmacDry, WaterDepthMeters = 0f
            };
            return true;
        }
    }
}
