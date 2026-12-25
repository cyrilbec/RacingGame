using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using RacingGame.ForceFeedback;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Driving;
using RacingGame.Session.Replay;

namespace RacingGame.ForceFeedback.Tests;

/// <summary>
/// Butée de crémaillère avec l'angle tel que le chemin réel le publie : <see cref="WheelDriver"/> borne l'angle au braquage maximal du
/// véhicule et publie le dépassement à part. Au-delà de la butée, seul le dépassement varie.
/// </summary>
internal static class FfbRackStopScenarios
{
    private const int Hz = 1000;
    private const float Dt = 1f / Hz, SteeringRatio = 12f, RoadLockRad = .5f, VehicleLockRad = SteeringRatio * RoadLockRad;
    /// <summary>Demi-course de la plage par défaut (900°), en radians : l'axe calibré donne l'angle physique 1:1.</summary>
    private const float HalfRangeRad = MathF.PI * 900f / 360f;
    private static readonly long TickDuration = Stopwatch.Frequency / Hz;
    private static readonly GearboxConfiguration Gearbox = new() { ForwardRatios = [3f, 2f], ReverseRatio = 2.5f };

    /// <summary>Volant réel et processeur, pas à 1 000 Hz.</summary>
    private sealed class Pipeline(ForceFeedbackSettings settings, SteeringSystemSpecs? system)
    {
        private readonly WheelDriver _driver = new(SteeringRatio, Gearbox, false, RoadLockRad);
        private readonly ForceFeedbackProcessor _processor = new(settings, 100, new SimulationRate(Hz), system);
        private readonly SimulatedForceFeedbackOutput _output = new();
        private long _tick;

        /// <summary>Publie l'angle physique <paramref name="angleRad"/> et rend le couple envoyé à la base, en N·m.</summary>
        public float Step(float angleRad)
        {
            _tick++;
            _driver.Capture(1, new WheelControls(true, angleRad / HalfRangeRad, 0f, 0f, false), false);
            DriverInputs command = _driver.GetCommand(new DriverStep(_tick, Dt, 1), default);
            SteeringTorqueSample sample = new(1, _tick, TickDuration * _tick, true, 0f,
                SteeringLockExcessRad: _driver.SteeringLockExcessRadians) { SteeringWheelAngleRad = command.SteeringWheelAngleRad };
            _processor.Update(sample, 1, true, TickDuration * _tick, _output);
            return _output.Command * settings.ReferenceTorqueNm;
        }
    }

    private static ForceFeedbackSettings Immediate => new(GainRampSeconds: 0f);

    /// <summary>L'amortissement de butée agit : à pénétration égale, le volant qui s'enfonce est plus retenu que celui qui ressort.</summary>
    public static void DampingActsBeyondTheLock()
    {
        const float speed = 2f, probe = .03f;
        float Probe(float from, float velocity)
        {
            Pipeline pipeline = new(Immediate, null);
            float torque = 0f;
            int steps = (int)MathF.Round((VehicleLockRad + probe - from) / (velocity * Dt));
            for (int i = 0; i <= steps; i++) torque = pipeline.Step(from + velocity * Dt * i);
            return torque;
        }
        float into = Probe(VehicleLockRad - .05f, speed), away = Probe(VehicleLockRad + .1f, -speed);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  butée à {probe} rad et {speed} rad/s : {into:F2} N·m en s'enfonçant, {away:F2} N·m en ressortant"));
        // Ressort 6 N·m à mi-rampe ; amortissement 2 N·m·s/rad × pénétration 0,5 × 2 rad/s = 2 N·m.
        Check(MathF.Abs(into + 8f) < .2f && MathF.Abs(away + 4f) < .2f,
            $"l'amortissement de butée n'agit pas : {into:F2} N·m en s'enfonçant, {away:F2} N·m en ressortant (attendu -8 et -4)");
    }

    /// <summary>Le couple de butée ne tire jamais vers la butée au retour, et ne fait pas de marche à l'impact.</summary>
    public static void NeverPullsIntoTheStopAndBuildsUp()
    {
        foreach (float side in new[] { 1f, -1f })
        {
            Pipeline leaving = new(Immediate, null);
            for (float excess = .2f; excess > 0f; excess -= 10f * Dt)
            {
                float torque = side * leaving.Step(side * (VehicleLockRad + excess));
                Check(torque <= 0f, $"le couple de butée tire vers la butée au retour ({torque:F2} N·m à {excess:F3} rad)");
            }

            Pipeline entering = new(Immediate, null);
            for (float angle = VehicleLockRad - .1f; angle <= VehicleLockRad + .006f; angle += 10f * Dt)
            {
                float torque = side * entering.Step(side * angle);
                if (angle > VehicleLockRad)
                    Check(MathF.Abs(torque) <= 3f, $"marche à l'impact : {torque:F2} N·m à {angle - VehicleLockRad:F3} rad de pénétration");
            }
        }
    }

    /// <summary>
    /// Volant lâché (inertie 0,035 kg·m²) lancé à 5 rad/s dans la butée, couple appliqué 3 à 5 ms après son calcul, mécanique de la
    /// 992 GT3 R : la butée ne rend pas plus de vitesse qu'elle n'en reçoit et le volant se stabilise en moins de 0,5 s.
    /// </summary>
    public static void ReleasedWheelDoesNotGainSpeed()
    {
        const float inertia = .035f, entrySpeed = 5f;
        SteeringSystemSpecs mechanics = new() { InertiaKgM2 = .02f, FrictionNm = .07f, DampingNmsPerRad = .7f };
        List<string> failures = [];
        foreach (int delayMs in new[] { 3, 4, 5 })
        {
            Pipeline pipeline = new(new ForceFeedbackSettings(), mechanics);
            float angle = VehicleLockRad - .005f, omega = 0f, rebound = 0f, settle = 0f;
            float[] delayed = new float[delayMs];
            for (int i = 0; i < 300; i++) pipeline.Step(angle); // volant tenu : rampes terminées, vitesse nulle
            omega = entrySpeed;
            bool entered = false;
            for (int i = 0; i < 1500; i++)
            {
                float torque = pipeline.Step(angle);
                float applied = delayed[i % delayMs];
                delayed[i % delayMs] = torque;
                omega += applied / inertia * Dt;
                angle += omega * Dt;
                entered |= angle > VehicleLockRad;
                if (entered) rebound = MathF.Max(rebound, -omega);
                if (MathF.Abs(omega) > .2f) settle = (i + 1) * Dt;
            }
            string result = string.Create(CultureInfo.InvariantCulture,
                $"retard {delayMs} ms : rebond {rebound / entrySpeed:F2} × la vitesse d'entrée, stabilisé en {settle:F2} s");
            Console.WriteLine("  " + result);
            if (!entered || rebound >= entrySpeed || settle >= .5f) failures.Add(result);
        }
        Check(failures.Count == 0, "butée qui renvoie le volant : " + string.Join(" ; ", failures));
    }

    /// <summary>
    /// Volant au-delà de la butée à la première acquisition ou à la reprise (arrêt, pause, perte de focus ou d'acquisition, flux périmé,
    /// nouvel essai, retour d'une force globale à 0 %) : la force de butée repart de zéro sur la rampe de reprise, quelle que soit la force
    /// globale.
    /// </summary>
    public static void RampsBackAfterAnInterruption()
    {
        foreach (int gain in new[] { 100, 30 })
        {
            ForceFeedbackProcessor processor = new(new ForceFeedbackSettings(), gain, new SimulationRate(Hz));
            SimulatedForceFeedbackOutput output = new();
            long tick = 0, attempt = 1;
            float Run(int milliseconds, bool running = true, bool focused = true, bool published = true)
            {
                for (int i = 0; i < milliseconds; i++)
                {
                    tick++;
                    SteeringTorqueSample? sample = published
                        ? new SteeringTorqueSample(attempt, tick, TickDuration * tick, true, 0f, SteeringLockExcessRad: .5f)
                            { SteeringWheelAngleRad = VehicleLockRad }
                        : null;
                    processor.Update(sample, attempt, running, TickDuration * tick, output, focused);
                }
                return MathF.Abs(output.Command) * 12f;
            }
            void Resumes(string after)
            {
                float first = Run(1), half = Run(69), full = Run(90);
                Check(first < 1f && half is > 4f and < 8f && MathF.Abs(full - 12f) < 1e-4f,
                    $"butée {after} (force globale {gain} %) : {first:F2} N·m au premier envoi, {half:F2} à 70 ms, {full:F2} à 160 ms");
            }

            Resumes("à la première acquisition");
            processor.Stop(TickDuration * tick, output);
            Resumes("après un arrêt");
            processor.Stop(TickDuration * tick, output);
            tick += 5000; // page de réglages ouverte : le runtime n'appelle plus le traitement
            Resumes("après un arrêt de 5 s sans traitement");
            Run(50, running: false);
            Resumes("après une pause");
            Run(50, focused: false);
            Resumes("après une perte de focus");
            output.Status = ForceFeedbackStatus.AcquisitionLost;
            Run(50);
            output.Status = ForceFeedbackStatus.Ready;
            Resumes("après une perte d'acquisition");
            Run(50, published: false);
            Resumes("après un flux périmé");
            attempt++;
            Run(1);
            Resumes("après un changement de tentative");
            processor.GlobalGainPercent = 0;
            Run(50);
            processor.GlobalGainPercent = gain;
            Resumes("après une force globale à 0 %");
        }
    }

    /// <summary>
    /// Un échantillon moyenné (sous-pas à 2 000 Hz, lecture à cadence réduite) garde l'angle physique moyen : angle borné et dépassement
    /// sont moyennés ensemble, sinon la vitesse vue à la butée est fausse.
    /// </summary>
    public static void MeanKeepsThePhysicalAngle()
    {
        SteeringTorqueSample inside = new(1, 1, 1, true, 0f) { SteeringWheelAngleRad = VehicleLockRad - .1f };
        SteeringTorqueSample beyond = new(1, 2, 2, true, 0f, SteeringLockExcessRad: .02f) { SteeringWheelAngleRad = VehicleLockRad };
        SteeringTorqueAccumulator sum = default;
        sum.Add(in inside);
        sum.Add(in beyond);
        SteeringTorqueSample mean = sum.Mean(in beyond);
        float physical = mean.SteeringWheelAngleRad + mean.SteeringLockExcessRad;
        Check(MathF.Abs(physical - (VehicleLockRad - .04f)) < 1e-5f, $"angle physique moyen faux : {physical} au lieu de {VehicleLockRad - .04f}");
    }

    /// <summary>
    /// Volant tourné à vitesse constante, lu par la boucle de sortie (360, 500 ou 1 000 Hz, avec gigue) et appliqué à 1 000 ou 2 000 Hz :
    /// la vitesse tirée des échantillons moyennés est celle du volant. Chaîne réelle : axe rapide, <see cref="ConfiguredDriver"/>,
    /// <see cref="ReplayRecorder"/>, <see cref="PhysicsSession"/>, file des lots et processeur, amortisseur seul.
    /// </summary>
    public static void WheelSpeedFollowsTheReadings()
    {
        const float speed = 2f, damping = .7f;
        List<string> failures = [];
        foreach ((int physicsHz, int outputHz) in new[] { (1000, 360), (1000, 500), (1000, 1000), (2000, 360) })
        {
            FastAxisChannel channel = new();
            ConfiguredDriver driver = new(new VehicleConfiguration
            {
                SteeringRatio = SteeringRatio, MaximumRoadWheelAngleRadians = RoadLockRad, WheelbaseMeters = 2.5f, Gearbox = Gearbox
            });
            driver.AttachFastAxes(channel);
            PhysicsSession session = new(new RestSolver(), new ReplayRecorder(driver), rate: new SimulationRate(physicsHz));
            session.Reset(new VehicleSpawn(Vector3.Zero, Quaternion.Identity));
            session.TryReadSteeringTorqueMean(session.Attempt, out _);
            ForceFeedbackProcessor processor = new(new(GainRampSeconds: 0f), 100, new SimulationRate(physicsHz),
                new SteeringSystemSpecs { DampingNmsPerRad = damping });
            SimulatedForceFeedbackOutput output = new();
            DriverControlSettings settings = new(TransmissionMode.Automatic);
            NormalizedDrivingControls controls = new() { Enabled = true };
            // Lectures datées en avance sur l'horloge réelle : le pilote ne les tient jamais pour périmées, et leurs écarts sont ceux voulus.
            const long origin = long.MaxValue / 4;
            int loop = 0;
            double nextLoop = .0005;
            List<double> torques = [];
            for (int milliseconds = 1; milliseconds <= 2500; milliseconds++)
            {
                while (nextLoop <= milliseconds * .001)
                {
                    // La boucle de sortie lit le volant puis traite les lots écoulés, comme le worker DirectInput.
                    channel.Publish(new FastAxes(origin + (long)(nextLoop * Stopwatch.Frequency), 1, FastAxisMask.Steering,
                        (float)(speed * nextLoop) / HalfRangeRad, 0f, 0f, 0f));
                    if (session.TryReadSteeringTorqueMean(session.Attempt, out SteeringTorqueSample mean))
                    {
                        var point = processor.Update(mean, session.Attempt, true, mean.Timestamp, output);
                        if (milliseconds > 500) torques.Add(point.SteeringSystemNm.GetValueOrDefault());
                    }
                    // Gigue reproductible de la boucle : ±0,2 ms.
                    nextLoop += 1d / outputHz + (++loop * 7919 % 401 - 200) * 1e-6;
                }
                driver.Capture(session.Attempt, 1, in settings, in controls);
                session.AdvanceBatch(out _);
            }
            double average = torques.Average(), deviation = Math.Sqrt(torques.Sum(t => (t - average) * (t - average)) / torques.Count);
            string result = string.Create(CultureInfo.InvariantCulture,
                $"physique {physicsHz} Hz, sortie {outputHz} Hz : amortissement {average:F3} N·m, écart-type {deviation / Math.Abs(average):P1}");
            Console.WriteLine("  " + result);
            if (Math.Abs(average + speed * damping) > .03 * speed * damping || deviation > .03 * Math.Abs(average)) failures.Add(result);
        }
        Check(failures.Count == 0, "vitesse du volant fausse : " + string.Join(" ; ", failures));
    }

    /// <summary>Voiture immobile, couple de colonne nul et valide : seule la mécanique de direction agit.</summary>
    private sealed class RestSolver : IVehicleSimulation
    {
        private VehicleFrame _frame;

        public VehicleFrame Reset(in VehicleSpawn spawn)
        {
            _frame = new(new(spawn.PositionMeters, spawn.Orientation, Vector3.Zero, Vector3.Zero, 0f, spawn.InitialGear));
            return _frame;
        }

        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command) =>
            _frame with { ForceFeedback = new ForceFeedbackOutput { IsValid = true } };
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
