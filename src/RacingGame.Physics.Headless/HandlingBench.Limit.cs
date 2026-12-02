using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Simulation;
using RacingGame.Physics.Track;
using static RacingGame.Physics.Headless.CalibrationBenchSetup;

namespace RacingGame.Physics.Headless;

/// <summary>Mesures L1 à L7 d'un essieu (contrat-limite.md). Courbes au signe du solveur : Fy négatif pour une dérive positive, Mz positif.</summary>
internal readonly record struct TireLimitResult(
    float PeakSlipDeg, float LateralDrop, float MzPeakRatio, float MzResidual, float LoadSensitivity, float PeakSlipRatio, float LongitudinalDrop,
    float[] AlphaDeg, float[] FyNewtons, float[] MzNewtonMeters, float[] Kappa, float[] FxNewtons);

/// <summary>Mesures L8 à L12 de la voiture (contrat-limite.md) et la courbe couple de colonne (lissé 0,5 s) en fonction de a_y.</summary>
internal readonly record struct VehicleLimitResult(
    float AyAtTorquePeakRatio, float TorqueAtAyPeakRatio, float SteerWindowDeg, float TrailBrakeRearSlipDeg, float PowerRearSlipDeg,
    float PeakLateralG, float PeakTorqueNm, bool SteerWindowReached, bool PowerSpun, bool TorqueOpposesSteering, float[] CurveLateralG, float[] CurveTorqueNm);

/// <summary>Banc de limite : lisibilité du décrochage. Mesure seulement, aucune assertion ; le modèle est lu tel qu'il est.</summary>
internal static partial class HandlingBench
{
    private const float LimitSpeedMps = 100f / 3.6f, LimitAlphaStepDeg = .25f, LimitAlphaMaxDeg = 20f, LimitKappaStep = .005f, LimitKappaMax = .30f;
    private const float LimitRadiusMeters = 80f, TorqueSmoothSeconds = .5f, CornerRadiusMeters = 40f;
    private const float WindowSpeedMps = 120f / 3.6f, WindowRampRadps = 10f * MathF.PI / 180f;
    /// <summary>Amortissement du lacet du conducteur correcteur de <c>CAL_TRAIL_CLOSED</c> (colonne « 0,2 »), repris pour L11 et L12.</summary>
    internal const float LimitYawDamping = .2f;

    /// <summary>L1 à L7 d'un essieu (L2, L4 et L7 en valeur absolue, sans signe) : pneu isolé (sans voiture) par les fonctions du solveur, au milieu de la fenêtre de température, à 100 km/h.</summary>
    public static TireLimitResult TireLimit(VehicleSpecs specs, bool front, SurfaceType surface = SurfaceType.TarmacDry)
    {
        VehicleSimulator sim = NewSim(specs, null);
        TireModelSettings tire = specs.GetTireModel(front);
        PhysicsTelemetry t = sim.ReadTelemetry();
        // Carrossage de repos de la roue gauche : celui de la géométrie quand elle le porte, sinon le carrossage statique du pneu (GetInwardCamber).
        float geometryCamber = front ? t.FrontLeft.CamberAngleRadians : t.RearLeft.CamberAngleRadians;
        float inward = tire.UsesCamber ? -(geometryCamber != 0f ? geometryCamber : tire.StaticCamberRadians) : 0f;
        float nominal = tire.NominalLoadNewtons > 0f ? tire.NominalLoadNewtons : specs.MassKg * Gravity * .25f;
        return TireLimit(sim.ReadSurfaceProfile(front, surface), tire, nominal, LimitSpeedMps, inward);
    }

    /// <summary>Même mesure pour un pneu donné (profil de surface, réglages, charge nominale, carrossage vers l'intérieur de la roue gauche).</summary>
    internal static TireLimitResult TireLimit(in SurfacePhysicsProfile profile, in TireModelSettings tire, float nominalLoadNewtons, float speedMps, float inwardCamber)
    {
        SurfacePhysicsProfile baseProfile = profile;
        TireModelSettings settings = tire;
        float camberGrip = settings.CamberGripFactor(inwardCamber);
        float camberThrust = settings.CamberThrustPerRad != 0f ? -inwardCamber * settings.CamberThrustPerRad : 0f;

        (float Fy, float Mz) Lateral(float alpha, float relativeLoad)
        {
            SurfacePhysicsProfile p = TireLoadScaling.ScaleForLoad(baseProfile, relativeLoad);
            float loadScale = p.LoadSensitivity > 0f ? MathF.Pow(relativeLoad, -p.LoadSensitivity) : 1f, fz = relativeLoad * nominalLoadNewtons;
            float side = MathF.Tan(alpha);
            NormalizedTireForce brush = BrushTireForceModel.Instance.Evaluate(p, 0f, false, side, speedMps * side);
            float fy = -brush.Y * p.LateralGrip * loadScale * fz * camberGrip + camberThrust * loadScale * fz, mz = 0f;
            if (p.PneumaticTrail is { } trail)
            {
                float nominalTrail = trail.NominalMeters * MathF.Pow(Math.Clamp(relativeLoad, .2f, 3f), trail.LoadExponent);
                mz = -nominalTrail * BrushTireForceModel.Instance.TrailShape(brush.Saturation, trail.DecayExponent, trail.SlidingTrailFraction) * fy;
            }
            return (fy, mz);
        }

        float Longitudinal(float kappa)
        {
            NormalizedTireForce brush = BrushTireForceModel.Instance.Evaluate(baseProfile, kappa, false, 0f, kappa * speedMps);
            return brush.X * baseProfile.LongitudinalGrip * nominalLoadNewtons;
        }

        float PeakGrip(float relativeLoad)
        {
            float best = 0f;
            for (int i = 0; i * LimitAlphaStepDeg <= LimitAlphaMaxDeg; i++)
                best = MathF.Max(best, -Lateral(i * LimitAlphaStepDeg * MathF.PI / 180f, relativeLoad).Fy);
            return best / (relativeLoad * nominalLoadNewtons);
        }

        int alphaCount = (int)MathF.Round(LimitAlphaMaxDeg / LimitAlphaStepDeg) + 1, kappaCount = (int)MathF.Round(LimitKappaMax / LimitKappaStep) + 1;
        float[] alphaDeg = new float[alphaCount], fyCurve = new float[alphaCount], mzCurve = new float[alphaCount], kappa = new float[kappaCount], fxCurve = new float[kappaCount];
        int peakIndex = 0, mzIndex = 0;
        for (int i = 0; i < alphaCount; i++)
        {
            alphaDeg[i] = i * LimitAlphaStepDeg;
            (fyCurve[i], mzCurve[i]) = Lateral(alphaDeg[i] * MathF.PI / 180f, 1f);
            if (-fyCurve[i] > -fyCurve[peakIndex]) peakIndex = i;
            if (mzCurve[i] > mzCurve[mzIndex]) mzIndex = i;
        }
        int kappaIndex = 0;
        for (int i = 0; i < kappaCount; i++)
        {
            kappa[i] = i * LimitKappaStep;
            fxCurve[i] = Longitudinal(kappa[i]);
            if (fxCurve[i] > fxCurve[kappaIndex]) kappaIndex = i;
        }
        float peakAlpha = alphaDeg[peakIndex] * MathF.PI / 180f, peakKappa = kappa[kappaIndex];
        float lateralDrop = MathF.Abs(Lateral(2f * peakAlpha, 1f).Fy / Lateral(peakAlpha, 1f).Fy);
        float mzPeakRatio = alphaDeg[mzIndex] / alphaDeg[peakIndex], mzResidual = MathF.Abs(Lateral(peakAlpha, 1f).Mz / mzCurve[mzIndex]);
        return new TireLimitResult(alphaDeg[peakIndex], lateralDrop, mzPeakRatio, mzResidual, PeakGrip(1.5f) / PeakGrip(1f), peakKappa,
            MathF.Abs(Longitudinal(2f * peakKappa) / fxCurve[kappaIndex]), alphaDeg, fyCurve, mzCurve, kappa, fxCurve);
    }

    /// <summary>L8 à L12 ; <paramref name="frontPeakSlipDeg"/> et <paramref name="rearPeakSlipDeg"/> sont les L1 des essieux.</summary>
    public static VehicleLimitResult VehicleLimit(VehicleSpecs specs, float frontPeakSlipDeg, float rearPeakSlipDeg)
    {
        (float ayAtTorque, float torqueAtAy, float peakAy, float peakTorque, bool opposes, float[] curveAy, float[] curveTorque) = TorqueAtLimit(specs);
        (float window, bool reached) = SteerWindow(specs, frontPeakSlipDeg, rearPeakSlipDeg);
        float trailBrake = CalibrationScenarios.TrailBrake(specs, 1.1f, .3f, yawDamping: LimitYawDamping).RearSlipDeg;
        float cornerPeak = UndersteerConstantRadius(specs, CornerRadiusMeters, 0, null).PeakLateralG;
        (float power, bool spun) = PowerOnCircle(specs, cornerPeak);
        return new VehicleLimitResult(ayAtTorque, torqueAtAy, window, trailBrake, power, peakAy, peakTorque, reached, spun, opposes, curveAy, curveTorque);
    }

    /// <summary>L8 et L9 : R 80 m, vitesse croissante ; couple de colonne et a_y lissés sur 0,5 s, échantillonnés tous les 10 ms.</summary>
    private static (float AyAtTorquePeak, float TorqueAtAyPeak, float PeakAy, float PeakTorque, bool Opposes, float[] CurveAy, float[] CurveTorque) TorqueAtLimit(VehicleSpecs specs)
    {
        int window = (int)(TorqueSmoothSeconds * Hz);
        Smoother ay = new(window), torque = new(window);
        List<float> ayCurve = [], torqueCurve = [];
        int tick = 0;
        double work = 0;
        UndersteerConstantRadius(specs, LimitRadiusMeters, 0, null, (sim, s, wheel) =>
        {
            float column = s.ForceFeedback?.SteeringWheelTorqueNm ?? 0f;
            ay.Add(LateralG(sim, s, specs));
            torque.Add(MathF.Abs(column));
            if (ay.Mean > .5f) work += column * wheel;
            if (++tick % (int)(SampleSeconds * Hz) != 0 || tick < window) return;
            ayCurve.Add(ay.Mean);
            torqueCurve.Add(torque.Mean);
        });
        if (ayCurve.Count == 0) return (float.NaN, float.NaN, float.NaN, float.NaN, false, [], []);
        int ayIndex = 0, torqueIndex = 0;
        for (int i = 1; i < ayCurve.Count; i++)
        {
            if (ayCurve[i] > ayCurve[ayIndex]) ayIndex = i;
            if (torqueCurve[i] > torqueCurve[torqueIndex]) torqueIndex = i;
        }
        return (ayCurve[torqueIndex] / ayCurve[ayIndex], torqueCurve[ayIndex] / torqueCurve[torqueIndex], ayCurve[ayIndex], torqueCurve[torqueIndex], work < 0, ayCurve.ToArray(), torqueCurve.ToArray());
    }

    /// <summary>L10 : 120 km/h tenus, volant en rampe de 10 °/s jusqu'à une dérive d'essieu égale à 2·α_pic (ou la butée de direction). Angle de volant (°) entre a_y = 0,95·max et ce point.</summary>
    private static (float WindowDeg, bool Reached) SteerWindow(VehicleSpecs specs, float frontPeakSlipDeg, float rearPeakSlipDeg)
    {
        VehicleSimulator sim = NewSim(specs, null);
        SpeedHold hold = new();
        PrepareStraight(sim, specs, WindowSpeedMps, hold);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        float lock_ = specs.SteeringRatio * specs.EffectiveMaximumRoadWheelAngleRadians, smooth = 0f;
        List<(float Wheel, float Ay)> rows = [];
        bool reached = false;
        for (int tick = 0; tick < 90 * Hz; tick++)
        {
            float wheel = WindowRampRadps * tick * Dt;
            (float throttle, float brake) = hold.Command(Speed(s), WindowSpeedMps);
            sim.SetDriverInputs(new DriverInputs { RequestedGear = GearFor(WindowSpeedMps), SteeringWheelAngleRad = wheel, Throttle = throttle, Brake = brake });
            sim.Step(Dt);
            s = sim.ReadSnapshot();
            smooth += (LateralG(sim, s, specs) - smooth) * (Dt / .1f);
            rows.Add((wheel, smooth));
            PhysicsTelemetry t = sim.ReadTelemetry();
            float front = MathF.Abs(t.FrontLeft.SlipAngleRadians + t.FrontRight.SlipAngleRadians) * 28.65f, rear = MathF.Abs(t.RearLeft.SlipAngleRadians + t.RearRight.SlipAngleRadians) * 28.65f;
            if (front >= 2f * frontPeakSlipDeg || rear >= 2f * rearPeakSlipDeg) { reached = true; break; }
            if (wheel > lock_ + .1f) break;
        }
        float peak = rows.Max(r => r.Ay);
        int at95 = rows.FindIndex(r => r.Ay >= .95f * peak);
        return ((rows[^1].Wheel - rows[at95].Wheel) * 180f / MathF.PI, reached);
    }

    /// <summary>L12 : cercle de 40 m à 0,9·a_y max, rapport au plus près du couple maximal, gaz de l'équilibre à 70 % en 0,6 s, conducteur correcteur. Dérive arrière maximale sur 3 s, 90 si le lacet cumulé dépasse 90°.</summary>
    private static (float RearSlipDeg, bool Spun) PowerOnCircle(VehicleSpecs specs, float cornerPeakG)
    {
        const float settleSeconds = 6f, rampSeconds = .6f, powerThrottle = .7f, holdSeconds = 3f, spinDeg = 90f;
        float speed = MathF.Sqrt(.9f * cornerPeakG * Gravity * CornerRadiusMeters);
        int gear = GearAtPeakTorque(specs, speed);
        VehicleSimulator sim = NewSim(specs, null);
        SpeedHold hold = new();
        PrepareStraight(sim, specs, speed, hold);
        VehicleRenderSnapshot s = sim.ReadSnapshot();
        Vector2 centre = new(s.PositionMeters.X, s.PositionMeters.Y + CornerRadiusMeters);
        float throttleSum = 0f;
        int count = 0;
        for (int tick = 0; tick < settleSeconds * Hz; tick++)
        {
            (float throttle, float brake) = hold.Command(Speed(s), speed);
            sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = CircleSteer(specs, s, centre) * specs.SteeringRatio, Throttle = throttle, Brake = brake });
            sim.Step(Dt);
            s = sim.ReadSnapshot();
            if (tick >= (settleSeconds - 1f) * Hz) { throttleSum += throttle; count++; }
        }
        float equilibrium = throttleSum / count, peak = 0f, yaw = 0f;
        for (int tick = 0; tick < holdSeconds * Hz; tick++)
        {
            float throttle = float.Lerp(equilibrium, powerThrottle, MathF.Min(1f, tick * Dt / rampSeconds));
            sim.SetDriverInputs(new DriverInputs { RequestedGear = gear, SteeringWheelAngleRad = CircleSteer(specs, s, centre) * specs.SteeringRatio, Throttle = throttle });
            sim.Step(Dt);
            s = sim.ReadSnapshot();
            PhysicsTelemetry t = sim.ReadTelemetry();
            peak = MathF.Max(peak, MathF.Abs(t.RearLeft.SlipAngleRadians + t.RearRight.SlipAngleRadians) * 28.65f);
            yaw += (s.AngularVelocityRadPerSec.Z - Speed(s) / CornerRadiusMeters) * Dt;
            if (MathF.Abs(yaw) * 180f / MathF.PI >= spinDeg) return (spinDeg, true);
        }
        return (MathF.Min(peak, spinDeg), false);
    }

    /// <summary>Conducteur correcteur de <c>CalibrationScenarios.TrailBrake</c> en boucle fermée : cercle suivi, contre-braquage sur l'excès de lacet.</summary>
    private static float CircleSteer(VehicleSpecs specs, VehicleRenderSnapshot s, Vector2 centre)
    {
        Vector2 radial = new(s.PositionMeters.X - centre.X, s.PositionMeters.Y - centre.Y);
        float error = radial.Length() - CornerRadiusMeters;
        Vector3 heading = Vector3.Transform(Vector3.UnitX, s.Orientation);
        float tangent = MathF.Atan2(radial.Y, radial.X) + MathF.PI * .5f;
        float headingError = MathF.IEEERemainder(tangent + MathF.Atan(error / 10f) - MathF.Atan2(heading.Y, heading.X), MathF.Tau);
        float yawExcess = s.AngularVelocityRadPerSec.Z - s.LinearVelocityMps.Length() / CornerRadiusMeters;
        return MathF.Atan(specs.WheelbaseMeters / CornerRadiusMeters) + headingError * .8f - LimitYawDamping * yawExcess;
    }

    /// <summary>Rapport dont le régime à <paramref name="speed"/> est le plus proche du régime du couple maximal (hors zone rouge).</summary>
    private static int GearAtPeakTorque(VehicleSpecs specs, float speed)
    {
        EngineTorquePoint peak = specs.EngineTorqueCurveNm!.MaxBy(p => p.TorqueNm);
        float[] ratios = specs.ForwardGearRatios!;
        int best = 1;
        float bestGap = float.MaxValue;
        for (int gear = 1; gear <= ratios.Length; gear++)
        {
            float rpm = speed / specs.WheelRadiusMeters * ratios[gear - 1] * specs.FinalDriveRatio * 60f / MathF.Tau;
            if (rpm > specs.EngineRedlineRpm) continue;
            if (MathF.Abs(rpm - peak.EngineRpm) < bestGap) (best, bestGap) = (gear, MathF.Abs(rpm - peak.EngineRpm));
        }
        return best;
    }

    /// <summary>Moyenne glissante sur une fenêtre fixe, en temps constant.</summary>
    private sealed class Smoother(int window)
    {
        private readonly float[] _values = new float[window];
        private double _sum;
        private int _next, _count;

        public float Mean => _count == 0 ? 0f : (float)(_sum / _count);

        public void Add(float value)
        {
            _sum += value - _values[_next];
            _values[_next] = value;
            _next = (_next + 1) % _values.Length;
            _count = Math.Min(_count + 1, _values.Length);
        }
    }
}
