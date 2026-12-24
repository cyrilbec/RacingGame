using System.Numerics;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Harness;

/// <summary>
/// Simulateur de route plate, pilote en ligne droite et enveloppe de performance mesurée : socle commun des bancs de calibrage
/// et des contrôles (scission de <c>CalibrationScenarios</c>, plan 125).
/// </summary>
public static class CalibrationEnvelope
{
    private const int Hz = 400;
    private const float Dt = 1f / Hz;
    private const float G = 9.80665f;
    private const int SettleTicks = Hz; // la mise en vitesse finit parfois au rupteur : une seconde pour se poser sur le cercle

    public static VehicleSimulator Create(VehicleSpecs specs, SurfaceType surface = SurfaceType.TarmacDry, TrackWaterState? water = null, TireStartConditions? tires = null)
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

    /// <summary>Simple straight-line driver: keeps the heading, shifts at the limiter and holds a target speed.</summary>
    public sealed class StraightDriver(VehicleSimulator sim, VehicleSpecs specs)
    {
        public int Gear = 1;
        /// <summary>Cockpit settings sent with every command; null fields keep the vehicle's defaults.</summary>
        public CockpitSelection Cockpit;
        /// <summary>Angle au volant imposé (rad) à la place du maintien de cap ; null garde le maintien de cap.</summary>
        public float? SteeringWheelOverrideRad;
        /// <summary>Sur l'eau, sans antipatinage : la mise en vitesse dose les gaz au lieu de rouler pied à fond (tête-à-queue).</summary>
        public bool LimitWheelspin;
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
                Step(LimitWheelspin ? WheelspinLimitedThrottle(sim) : 1f, 0f);
            }
            return false;
        }
    }

    /// <summary>
    /// Rampe lente de vitesse sur un cercle : l'accélération latérale la plus haute tenue sur le rayon. Chaque rampe se fait à rapport
    /// fixe (ISO 4138) : un passage à la limite d'adhérence ferait partir l'arrière et la mesure dépendrait de son instant. Au rupteur,
    /// la rampe recommence du début au rapport suivant ; la meilleure valeur est gardée.
    /// </summary>
    public static (float G, float Speed) Circle(VehicleSpecs specs, float radius, float startSpeed, TrackWaterState? water = null, float depth = 0f, TireStartConditions? tires = null)
    {
        (float G, float Speed) best = default;
        for (int gear = 0; ;)
        {
            (float g, float speed, gear) = CircleInGear(specs, radius, startSpeed, gear, water, depth, tires);
            if (g > best.G) best = (g, speed);
            if (gear == 0) return best;
        }
    }

    /// <summary>Rampe à rapport fixe (<paramref name="gear"/>, 0 : celui de la mise en vitesse) ; rend aussi le rapport à essayer ensuite, 0 si la rampe a atteint la limite d'adhérence.</summary>
    private static (float G, float Speed, int NextGear) CircleInGear(VehicleSpecs specs, float radius, float startSpeed, int gear, TrackWaterState? water, float depth, TireStartConditions? tires)
    {
        water?.Fill(0f);
        VehicleSimulator sim = Create(specs, water: water, tires: tires);
        StraightDriver straight = new(sim, specs) { LimitWheelspin = water is not null && specs.TractionControl is null };
        straight.ReachSpeed(startSpeed);
        water?.Fill(depth);
        VehicleRenderSnapshot state = sim.ReadSnapshot();
        Vector2 centre = new(state.PositionMeters.X, state.PositionMeters.Y + radius);
        float peakG = 0, peakSpeed = 0, integral = 0;
        if (gear == 0) gear = straight.Gear;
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
            sim.SetDriverInputs(new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = steer * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + .35f * (target - speed), 0f, 1f),
                Brake = Math.Clamp((speed - target - 1f) * .15f, 0f, .4f),
            });
            sim.Step(Dt);
            state = sim.ReadSnapshot();
            if (tick > SettleTicks && gear < specs.ForwardGearRatios!.Length && state.EngineRpm > specs.EngineRedlineRpm * .95f) return (peakG, peakSpeed, gear + 1);
            // Held lateral acceleration: v²/R with the measured radius, only while the car stays on it.
            if (MathF.Abs(error) < radius * .03f && tick % 40 == 0)
            {
                float g = speed * speed / radial.Length() / G;
                if (g > peakG) (peakG, peakSpeed) = (g, speed);
            }
        }
        return (peakG, peakSpeed, 0);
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
    /// <param name="modulatePedals">Étude d'enveloppe : le pilote dose gaz et frein (glissement visé 0,10) même sur sol sec, comme sur l'eau ; faux par défaut, résultat inchangé.</param>
    public static Envelope MeasureEnvelope(VehicleSpecs specs, TrackWaterState? water = null, float depth = 0f, TireStartConditions? tires = null, bool modulatePedals = false)
    {
        specs.TarmacDryProfile = specs.TarmacDryProfile with { RoughnessLoadAmplitude = 0f };
        const int bins = 50;
        float[] accel = new float[bins], decel = new float[bins];
        int[] accelCount = new int[bins], decelCount = new int[bins];

        VehicleSimulator sim = Create(specs, water: water, tires: tires);
        water?.Fill(depth);
        StraightDriver driver = new(sim, specs);
        // Sur l'eau, une voiture sans antipatinage ni ABS ne peut pas rouler pied à fond : le pilote dose les pédales.
        bool limitWheelspin = (water is not null || modulatePedals) && specs.TractionControl is null, limitLock = (water is not null || modulatePedals) && specs.Abs is null;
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
        StraightDriver braking = new(brakeSim, specs) { LimitWheelspin = limitWheelspin };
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
}
