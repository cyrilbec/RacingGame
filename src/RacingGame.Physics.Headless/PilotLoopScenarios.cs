using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics;
using RacingGame.Controls;
using RacingGame.Physics.Configuration;
using TransmissionMode = RacingGame.Session.Driving.TransmissionMode;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Driving;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Retard de l'axe de direction entre la lecture du volant et le pas du solveur sur le chemin actuel, où l'axe est capturé
/// par l'image (<c>ConfiguredDriver.Capture</c> toutes les 16,667 ms). Mesure de référence, sans canal rapide.
/// </summary>
internal static class PilotLoopScenarios
{
    private const float SteeringRatio = 12f;
    private const float MaxRoadWheelAngle = .52f;
    private const float RangeDegrees = 900f;
    private const float AxisSlope = .05f;                  // axe = 0,05 · s(t), s(t) = (t mod 1 s) / 1 s
    private const double ImagePeriodSeconds = 1d / 60d;
    private const double WarmupSeconds = .5, MeasureSeconds = 3d, StallAtSeconds = 2d, StallSeconds = .1;
    private const int Capacity = 8192;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public static void AxisDelayThroughImage()
    {
        Delay free = Measure(stall: false);
        Delay stalled = Measure(stall: true);
        Console.WriteLine($"  retard de l'axe par l'image, sans blocage : p50 {free.P50:F2} ms, p99 {free.P99:F2} ms, max {free.Max:F2} ms ({free.Count} pas)");
        Console.WriteLine($"  retard de l'axe par l'image, image bloquée {StallSeconds * 1000:F0} ms à {StallAtSeconds:F0} s : p50 {stalled.P50:F2} ms, p99 {stalled.P99:F2} ms, max {stalled.Max:F2} ms ({stalled.Count} pas)");
        Require(free.Count > 2000, $"trop peu de pas mesurés ({free.Count})");
        Require(free.P50 >= 4d, $"l'image doit quantifier le retard : p50 {free.P50:F2} ms < 4 ms");
        Require(stalled.Max >= StallSeconds * 1000d, $"un blocage de l'image de 100 ms doit se voir : max {stalled.Max:F2} ms");
    }

    /// <summary>
    /// Même montage que la mesure de référence, plus un producteur à 1 kHz qui publie l'axe par <see cref="FastAxisChannel"/> :
    /// le retard ne dépend plus de la cadence de l'image, même image bloquée.
    /// </summary>
    public static void AxisDelayThroughFastChannel()
    {
        Delay free = Measure(stall: false, fastAxes: true);
        Delay stalled = Measure(stall: true, fastAxes: true);
        Console.WriteLine($"  retard de l'axe par le canal rapide, sans blocage : p50 {free.P50:F2} ms, p99 {free.P99:F2} ms, max {free.Max:F2} ms ({free.Count} pas)");
        Console.WriteLine($"  retard de l'axe par le canal rapide, image bloquée {StallSeconds * 1000:F0} ms à {StallAtSeconds:F0} s : p50 {stalled.P50:F2} ms, p99 {stalled.P99:F2} ms, max {stalled.Max:F2} ms ({stalled.Count} pas)");
        Require(free.Count > 2000 && stalled.Count > 2000, $"trop peu de pas mesurés ({free.Count}, {stalled.Count})");
        Require(free.P99 <= 3d && stalled.P99 <= 3d, $"p99 du retard > 3 ms : {free.P99:F2} ms (libre), {stalled.P99:F2} ms (image bloquée)");
        Require(free.Max <= 5d && stalled.Max <= 5d, $"retard maximum > 5 ms : {free.Max:F2} ms (libre), {stalled.Max:F2} ms (image bloquée)");
    }

    private readonly record struct Delay(double P50, double P99, double Max, int Count);

    private static Delay Measure(bool stall, bool fastAxes = false)
    {
        RecordingSolver solver = new();
        ConfiguredDriver driver = new(SteeringRatio, MaxRoadWheelAngle, 20f, 2.5f, new GearboxConfiguration(), false);
        FastAxisChannel channel = new();
        if (fastAxes) driver.AttachFastAxes(channel);
        DriverControlSettings settings = new(TransmissionMode.Sequential, WheelRotationRangeDegrees: RangeDegrees);
        driver.Capture(1, 1, in settings, new NormalizedDrivingControls { Enabled = true });
        RealtimePhysicsLoop loop = new(new PhysicsSession(solver, driver, rate: new SimulationRate(1000)),
            new VehicleSpawn(Vector3.Zero, Quaternion.Identity));

        long origin = Stopwatch.GetTimestamp();
        solver.Origin = origin;
        using CancellationTokenSource cancel = new();
        Thread image = new(() => ImageThread(driver, settings, origin, stall, cancel.Token)) { IsBackground = true, Name = "image factice" };
        Thread? producer = fastAxes
            ? new Thread(() => FastAxisProducer(channel, origin, cancel.Token)) { IsBackground = true, Name = "worker axes factice" }
            : null;
        loop.Start();
        image.Start();
        producer?.Start();
        try
        {
            Thread.Sleep(TimeSpan.FromSeconds(WarmupSeconds + MeasureSeconds + .1));
        }
        finally
        {
            cancel.Cancel();
            image.Join(Timeout);
            producer?.Join(Timeout);
            Require(loop.Stop(Timeout), "le thread de simulation ne s'est pas arrêté");
        }

        int count = Math.Min(solver.Count, Capacity);
        double[] delays = new double[count];
        int kept = 0;
        double axisToAngle = Math.PI * RangeDegrees / 360d;
        for (int i = 0; i < count; i++)
        {
            double step = (solver.Timestamps[i] - origin) / (double)Stopwatch.Frequency;
            if (step < WarmupSeconds || step > WarmupSeconds + MeasureSeconds) continue;
            double axis = solver.Angles[i] / axisToAngle;
            double entry = axis / AxisSlope;                   // instant d'entrée, en secondes, modulo 1 s
            double delay = step - Math.Floor(step) - entry;
            if (delay < 0d) continue;                          // s repasse de 1 à 0 entre l'entrée et le pas
            delays[kept++] = delay * 1000d;
        }
        Require(kept > 0, "aucun pas mesuré");
        Array.Sort(delays, 0, kept);
        return new(delays[kept / 2], delays[Math.Min(kept - 1, (int)(kept * .99))], delays[kept - 1], kept);
    }

    private static void ImageThread(ConfiguredDriver driver, DriverControlSettings settings, long origin, bool stall, CancellationToken token)
    {
        long period = (long)(Stopwatch.Frequency * ImagePeriodSeconds);
        long next = origin;
        bool stalled = false;
        while (!token.IsCancellationRequested)
        {
            while (Stopwatch.GetTimestamp() < next && !token.IsCancellationRequested) Thread.Yield();
            double t = (Stopwatch.GetTimestamp() - origin) / (double)Stopwatch.Frequency;
            float steering = AxisSlope * (float)(t - Math.Floor(t));
            driver.Capture(1, 1, in settings, new NormalizedDrivingControls { Enabled = true, Steering = steering });
            if (stall && !stalled && t >= StallAtSeconds)
            {
                stalled = true;
                Thread.Sleep(TimeSpan.FromSeconds(StallSeconds));
            }
            next += period;
            long now = Stopwatch.GetTimestamp();
            if (next < now - 2 * period) next = now;
        }
    }

    private static void FastAxisProducer(FastAxisChannel channel, long origin, CancellationToken token)
    {
        long period = Stopwatch.Frequency / 1000;
        long next = origin;
        while (!token.IsCancellationRequested)
        {
            while (Stopwatch.GetTimestamp() < next && !token.IsCancellationRequested) Thread.Yield();
            long now = Stopwatch.GetTimestamp();
            double t = (now - origin) / (double)Stopwatch.Frequency;
            float steering = AxisSlope * (float)(t - Math.Floor(t));
            FastAxes axes = new(now, 1, FastAxisMask.Steering, steering, 0f, 0f, 0f);
            channel.Publish(in axes);
            next += period;
            if (next < now - 2 * period) next = now;
        }
    }

    private sealed class RecordingSolver : IVehicleSimulation
    {
        private VehicleFrame _frame;
        private int _count;
        public long Origin;
        public readonly long[] Timestamps = new long[Capacity];
        public readonly float[] Angles = new float[Capacity];
        public int Count => Volatile.Read(ref _count);

        public VehicleFrame Reset(in VehicleSpawn spawn)
        {
            _frame = new(new(spawn.PositionMeters, spawn.Orientation, Vector3.Zero, Vector3.Zero, 0f, spawn.InitialGear));
            return _frame;
        }

        public VehicleFrame Step(float fixedDeltaSeconds, in DriverInputs command)
        {
            int i = _count;
            if (i < Capacity)
            {
                Timestamps[i] = Stopwatch.GetTimestamp();
                Angles[i] = command.SteeringWheelAngleRad;
                Volatile.Write(ref _count, i + 1);
            }
            return _frame;
        }
    }

    /// <summary>Carte compilée des axes rapides : mêmes valeurs que la résolution de l'image, canal sans allocation.</summary>
    public static void FastAxesMatchImage()
    {
        DeviceIdentity wheel = new(SimulatedControlBackend.BackendId, "fast-wheel", "wheel", "Volant rapide");
        DeviceIdentity pedals = new(SimulatedControlBackend.BackendId, "fast-pedals", "pedals", "Pédales rapides");
        using var backend = new SimulatedControlBackend();
        backend.Connect(new ControlDevice(wheel, [Input(0), Input(2)], []));
        backend.Connect(new ControlDevice(pedals, [Input(1), Input(3)], []));

        ControlProfile profile = ControlDefaults.Hardware("Volant rapide");
        profile.Bindings =
        [
            new ActionBindings(ControlActionKind.Steering, Axis: new AxisBinding(wheel, 0, AxisCalibration.Steering(0, 500, 1000, 20f, 10f))),
            new ActionBindings(ControlActionKind.Throttle, Axis: new AxisBinding(pedals, 1, AxisCalibration.Pedal(1000, 100, 20f, 10f))),
            new ActionBindings(ControlActionKind.Brake, Axis: new AxisBinding(pedals, 3, AxisCalibration.Pedal(0, 800))),
            new ActionBindings(ControlActionKind.Clutch, Axis: new AxisBinding(wheel, 2, AxisCalibration.Pedal(0, 1000)))
        ];
        IReadOnlyList<ControlDevice> devices = DeviceList(backend);
        FastAxisMap map = FastAxisMap.Compile(profile, devices, generation: 7);
        Require(map.Generation == 7 && map.Steering?.InstanceId == wheel.InstanceId && map.Steering.AxisCode == 0 &&
            map.Throttle?.AxisCode == 1 && map.Brake?.InstanceId == pedals.InstanceId && map.Clutch?.AxisCode == 2,
            "la carte compilée doit reprendre les appareils et les codes d'axe du profil");

        int mismatches = 0;
        for (int i = 0; i < 50; i++)
        {
            float steeringRaw = i * 20.5f, throttleRaw = 1000f - i * 19.25f, brakeRaw = i * 16.125f, clutchRaw = i * 7.75f;
            backend.SetInput(wheel.InstanceId, InputKind.Axis, 0, steeringRaw);
            backend.SetInput(wheel.InstanceId, InputKind.Axis, 2, clutchRaw);
            backend.SetInput(pedals.InstanceId, InputKind.Axis, 1, throttleRaw);
            backend.SetInput(pedals.InstanceId, InputKind.Axis, 3, brakeRaw);
            ResolvedControls resolved = BindingResolver.Resolve(profile, backend.ReadDevices());
            mismatches += Same(map.Steering!.Calibration.Normalize(steeringRaw), resolved.Axis(ControlActionKind.Steering)) ? 0 : 1;
            mismatches += Same(map.Throttle!.Calibration.Normalize(throttleRaw), resolved.Axis(ControlActionKind.Throttle)) ? 0 : 1;
            mismatches += Same(map.Brake!.Calibration.Normalize(brakeRaw), resolved.Axis(ControlActionKind.Brake)) ? 0 : 1;
            mismatches += Same(map.Clutch!.Calibration.Normalize(clutchRaw), resolved.Axis(ControlActionKind.Clutch)) ? 0 : 1;
        }
        Require(mismatches == 0, $"la carte compilée diverge de la résolution de l'image : {mismatches} écart(s) sur 200");

        ControlProfile withoutClutch = profile.Clone();
        withoutClutch.Bindings.RemoveAll(binding => binding.Action == new ControlAction(ControlActionKind.Clutch));
        Require(FastAxisMap.Compile(withoutClutch, devices, 1).Clutch is null, "une action sans axe doit donner null");
        Require(FastAxisMap.Compile(profile, [], 1).Steering is null, "un périphérique introuvable doit donner null");

        var channel = new FastAxisChannel();
        var value = new FastAxes(123, 7, FastAxisMask.Steering, .25f, 0f, 0f, 0f);
        Require(channel.Publish(in value) && channel.TryRead(out FastAxes read) && read == value,
            "publier puis lire doit rendre la valeur");
        Require(!channel.TryRead(out _), "une seconde lecture sans publication doit rendre false");

        int failures = 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            var sample = new FastAxes(i, 7, FastAxisMask.Throttle, 0f, i / 10_000f, 0f, 0f);
            if (!channel.Publish(in sample) || !channel.TryRead(out FastAxes got) || got != sample) failures++;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(failures == 0, $"{failures} couple(s) publier/lire en échec sur 10 000");
        Require(allocated == 0, $"le canal alloue {allocated} octet(s) sur 10 000 couples publier/lire");
        Console.WriteLine("  axes rapides : 50 valeurs par axe identiques à l'image ; canal : 0 octet sur 10 000 couples");

        static InputElement Input(int code) => new(InputKind.Axis, code, $"Axe {code}", 0, 1000);
        static bool Same(float left, float? right) =>
            right is float value && BitConverter.SingleToInt32Bits(left) == BitConverter.SingleToInt32Bits(value);
        static IReadOnlyList<ControlDevice> DeviceList(SimulatedControlBackend source) =>
            source.ReadDevices().Select(sample => sample.Device).ToArray();
    }

    /// <summary>Priorités de la lecture des axes rapides par le pilote.</summary>
    public static void FastAxisPriorities()
    {
        const float DeltaSeconds = PhysicsSession.ReferenceStepDeltaSeconds;
        DriverControlSettings settings = new(TransmissionMode.Sequential, ManualClutch: true, WheelRotationRangeDegrees: RangeDegrees);
        NormalizedDrivingControls captured = new() { Enabled = true, Steering = .1f, Throttle = .2f, Brake = .3f, Clutch = .4f };
        float lock_ = DriverControlRamps.VehicleLock(SteeringRatio, MaxRoadWheelAngle);
        float Angle(float axis) => Math.Clamp(DriverControlRamps.PhysicalWheelAngle(axis, RangeDegrees), -lock_, lock_);
        VirtualClock clock = new(); // figée : l'âge d'une valeur rapide est exactement celui de son horodatage
        long Now() => clock.GetTimestamp();
        ConfiguredDriver NewDriver(FastAxisChannel? channel, in NormalizedDrivingControls controls)
        {
            ConfiguredDriver driver = new(SteeringRatio, MaxRoadWheelAngle, 20f, 2.5f, new GearboxConfiguration(), false) { Clock = clock };
            driver.AttachFastAxes(channel);
            driver.Capture(1, 1, in settings, in controls);
            return driver;
        }
        DriverInputs First(ConfiguredDriver driver) => driver.GetCommand(new DriverStep(1, DeltaSeconds, 1), default);
        FastAxes All(long timestamp, long generation) => new(timestamp, generation, FastAxisMask.Steering | FastAxisMask.Throttle | FastAxisMask.Brake | FastAxisMask.Clutch,
            .5f, .6f, .7f, .8f);

        // Valeur rapide fraîche, même génération : elle remplace les quatre axes analogiques.
        FastAxisChannel channel = new();
        ConfiguredDriver fast = NewDriver(channel, in captured);
        FastAxes fresh = All(Now(), 1);
        channel.Publish(in fresh);
        DriverInputs command = First(fast);
        Require(Bits(command.SteeringWheelAngleRad, Angle(.5f)) && Bits(command.Throttle, .6f) && Bits(command.Brake, .7f) && Bits(command.Clutch, .8f),
            $"une valeur fraîche doit remplacer les axes capturés : angle {command.SteeringWheelAngleRad}, gaz {command.Throttle}, frein {command.Brake}, embrayage {command.Clutch}");

        // Direction numérique : la valeur capturée l'emporte (comme sans canal), les autres axes restent rapides.
        NormalizedDrivingControls digital = captured with { DigitalSteering = true };
        channel = new();
        ConfiguredDriver digitalFast = NewDriver(channel, in digital);
        ConfiguredDriver digitalReference = NewDriver(null, in digital);
        fresh = All(Now(), 1);
        channel.Publish(in fresh);
        command = First(digitalFast);
        DriverInputs reference = First(digitalReference);
        Require(Bits(command.SteeringWheelAngleRad, reference.SteeringWheelAngleRad) && !Bits(command.SteeringWheelAngleRad, Angle(.5f)),
            "DigitalSteering vrai : la direction capturée doit l'emporter");
        Require(Bits(command.Throttle, .6f) && Bits(command.Brake, .7f), "DigitalSteering ne doit pas empêcher les pédales rapides");

        // Génération différente ou valeur trop vieille : commande identique à celle sans canal.
        long staleTicks = (long)(Stopwatch.Frequency * (ConfiguredDriver.FastAxisMaxAgeSeconds + .01));
        foreach ((string name, FastAxes value) in new[]
        {
            ("génération différente", All(Now(), 2)),
            ("âge > 20 ms", All(Now() - staleTicks, 1))
        })
        {
            channel = new();
            ConfiguredDriver driver = NewDriver(channel, in captured);
            ConfiguredDriver noChannel = NewDriver(null, in captured);
            FastAxes published = value;
            channel.Publish(in published);
            Require(SameCommand(First(driver), First(noChannel)), $"{name} : la valeur capturée doit l'emporter");
        }

        // Valid sans Brake : le frein capturé reste.
        channel = new();
        ConfiguredDriver partial = NewDriver(channel, in captured);
        FastAxes withoutBrake = All(Now(), 1) with { Valid = FastAxisMask.Steering | FastAxisMask.Throttle };
        channel.Publish(in withoutBrake);
        command = First(partial);
        Require(Bits(command.Brake, .3f) && Bits(command.Clutch, .4f) && Bits(command.Throttle, .6f) && Bits(command.SteeringWheelAngleRad, Angle(.5f)),
            "Valid sans Brake : le frein et l'embrayage capturés doivent rester, la direction et les gaz passer en rapide");

        // Canal détaché : sortie identique au bit à celle d'un pilote sans canal, sur 2 000 commandes.
        ConfiguredDriver plain = NewDriver(null, in captured);
        ConfiguredDriver detached = NewDriver(new FastAxisChannel(), in captured);
        detached.AttachFastAxes(null);
        int differences = 0;
        for (int i = 1; i <= 2000; i++)
        {
            float phase = i * .001f;
            NormalizedDrivingControls controls = captured with
            {
                Steering = MathF.Sin(phase * 9f), Throttle = .5f + .5f * MathF.Sin(phase * 5f),
                Brake = .5f + .5f * MathF.Cos(phase * 7f), Clutch = .5f + .5f * MathF.Sin(phase * 3f)
            };
            plain.Capture(1, 1, in settings, in controls);
            detached.Capture(1, 1, in settings, in controls);
            DriverStep step = new(i, DeltaSeconds, 1);
            DriverInputs left = plain.GetCommand(step, default), right = detached.GetCommand(step, default);
            bool expected = Bits(left.SteeringWheelAngleRad, Angle(controls.Steering)) && Bits(left.Throttle, controls.Throttle) &&
                Bits(left.Brake, controls.Brake) && Bits(left.Clutch, controls.Clutch);
            if (!SameCommand(left, right) || !expected) differences++;
        }
        Require(differences == 0, $"sans canal, {differences} commande(s) sur 2 000 diffèrent de la résolution de l'image");

        // 0 octet par GetCommand, avec et sans valeur rapide neuve à chaque pas.
        channel = new();
        ConfiguredDriver measured = NewDriver(channel, in captured);
        for (int i = 1; i <= 200; i++) { fresh = All(Now(), 1); channel.Publish(in fresh); measured.GetCommand(new DriverStep(i, DeltaSeconds, 1), default); }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 201; i <= 10_200; i++)
        {
            if ((i & 1) == 0) { fresh = All(Now(), 1); channel.Publish(in fresh); }
            measured.GetCommand(new DriverStep(i, DeltaSeconds, 1), default);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"GetCommand alloue {allocated} octet(s) sur 10 000 appels avec canal rapide");
        Console.WriteLine("  axes rapides : priorités respectées, 2 000 commandes identiques sans canal, GetCommand 0 octet sur 10 000 appels");

        static bool Bits(float left, float right) => BitConverter.SingleToInt32Bits(left) == BitConverter.SingleToInt32Bits(right);
        static bool SameCommand(in DriverInputs a, in DriverInputs b) =>
            Bits(a.SteeringWheelAngleRad, b.SteeringWheelAngleRad) && Bits(a.Throttle, b.Throttle) && Bits(a.Brake, b.Brake) &&
            Bits(a.Handbrake, b.Handbrake) && Bits(a.Clutch, b.Clutch) && a.RequestedGear == b.RequestedGear &&
            a.ManualClutch == b.ManualClutch && a.DigitalClutch == b.DigitalClutch && a.ManualGate == b.ManualGate;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
