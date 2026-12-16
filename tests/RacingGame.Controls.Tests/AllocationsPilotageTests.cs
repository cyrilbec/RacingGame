using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Controls.Tests;

/// <summary>Plan 129, prompt 01 : sondes de la résolution des liaisons et du mappeur de commandes (équivalence au bit et allocations).</summary>
[Collection("Allocations")]
public sealed class AllocationsPilotageTests
{
    private static readonly DeviceIdentity Wheel = new(SimulatedControlBackend.BackendId, "wheel", "wheel", "Volant");
    private static readonly DeviceIdentity Pedals = new(SimulatedControlBackend.BackendId, "pedals", "pedals", "Pédalier");
    private static readonly DeviceIdentity Shifter = new(SimulatedControlBackend.BackendId, "shifter", "shifter", "Boîte");

    private static InputElement Axis(int code) => new(InputKind.Axis, code, $"Axe {code}", 0, 1000);
    private static InputElement Button(int code) => new(InputKind.Button, code, $"Bouton {code}", 0, 1);

    private static ControlDevice WheelDevice(DeviceIdentity? identity = null, bool available = true) =>
        new(identity ?? Wheel, [Axis(0), Button(0), Button(1)], [], available);

    private static ControlDevice PedalsDevice(bool available = true) =>
        new(Pedals, [Axis(1), Axis(2), Axis(3), Button(0), Button(1)], [], available);

    private static ControlDevice ShifterDevice() =>
        new(Shifter, Enumerable.Range(1, 7).Select(Button).ToArray(), []);

    private static ControlProfile SequentialProfile()
    {
        ControlProfile profile = ControlDefaults.Hardware("Volant");
        profile.Transmission = TransmissionMode.Sequential;
        profile.Clutch = ClutchMode.Manual;
        profile.SetBindings(new(ControlActionKind.Steering, new AxisBinding(Wheel, 0, AxisCalibration.Steering(0, 500, 1000))));
        profile.SetBindings(new(ControlActionKind.Throttle, new AxisBinding(Pedals, 1, AxisCalibration.Pedal(0, 1000)), new DigitalBinding(Pedals, 0)));
        profile.SetBindings(new(ControlActionKind.Brake, new AxisBinding(Pedals, 2, AxisCalibration.Pedal(0, 1000))));
        profile.SetBindings(new(ControlActionKind.Clutch, new AxisBinding(Pedals, 3, AxisCalibration.Pedal(0, 1000))));
        profile.SetBindings(new(ControlActionKind.ShiftUp, Primary: new DigitalBinding(Wheel, 0), Secondary: new DigitalBinding(Pedals, 1)));
        profile.SetBindings(new(ControlActionKind.ShiftDown, Primary: new DigitalBinding(Wheel, 1)));
        return profile;
    }

    private static ControlProfile HPatternProfile()
    {
        ControlProfile profile = SequentialProfile();
        profile.Transmission = TransmissionMode.HPattern;
        for (int gear = 1; gear <= 3; gear++)
            profile.SetBindings(new(ControlAction.ForGear(gear), Primary: new DigitalBinding(Shifter, gear, DigitalBehavior.Held)));
        profile.SetBindings(new(ControlActionKind.Reverse, Primary: new DigitalBinding(Shifter, 7, DigitalBehavior.Held)));
        return profile;
    }

    // ---- Résolution : l'ancien code copié comme référence -------------------------------------------------------

    /// <summary>Corps de <c>BindingResolver.Resolve</c> avant le plan 129, copié tel quel ; rend la table des actions.</summary>
    private static Dictionary<ControlAction, ResolvedAction> ReferenceResolve(ControlProfile profile, IReadOnlyList<DeviceSample> samples)
    {
        var matches = new Dictionary<DeviceIdentity, DeviceSample?>();
        var devices = samples.Select(sample => sample.Device).ToArray();
        var actions = new Dictionary<ControlAction, ResolvedAction>(profile.Bindings.Count);
        foreach (ActionBindings binding in profile.Bindings)
            actions[binding.Action] = new(ReadAxis(binding.Axis), ReadDigital(binding.Primary), ReadDigital(binding.Secondary));
        return actions;

        DeviceSample? FindSample(DeviceIdentity reference)
        {
            if (matches.TryGetValue(reference, out DeviceSample? cached)) return cached;
            ControlDevice? device = DeviceMatcher.Resolve(reference, devices).Device;
            DeviceSample? sample = device is null ? null : samples.First(value => ReferenceEquals(device, value.Device));
            matches.Add(reference, sample);
            return sample;
        }

        float? ReadAxis(AxisBinding? binding) => binding is not null &&
            FindSample(binding.Device)?.TryRead(InputKind.Axis, binding.Code, out float raw) == true
            ? binding.Calibration.Normalize(raw) : null;

        ResolvedDigital? ReadDigital(DigitalBinding? binding)
        {
            if (binding is null) return null;
            DeviceSample? sample = FindSample(binding.Device);
            float raw = 0;
            bool available = sample?.TryRead(binding.Kind, binding.Code, out raw) == true;
            return new(binding, sample?.Device, available && raw > 0.5f, available);
        }
    }

    private static DeviceSample Sample(ControlDevice device, params (InputElementId Id, float Value)[] values) =>
        new(device, values.ToDictionary(pair => pair.Id, pair => pair.Value));

    private static InputElementId A(int code) => new(InputKind.Axis, code);
    private static InputElementId B(int code) => new(InputKind.Button, code);

    /// <summary>Six jeux d'échantillons : axe seul, bouton seul, appareil absent, non disponible, deux appareils proches, valeurs limites.</summary>
    private static IEnumerable<(string Name, IReadOnlyList<DeviceSample> Samples)> SampleSets()
    {
        yield return ("axe seul", [
            Sample(WheelDevice(), (A(0), 730f), (B(0), 0f), (B(1), 0f)),
            Sample(PedalsDevice(), (A(1), 0f), (A(2), 0f), (A(3), 0f), (B(0), 0f), (B(1), 0f))]);
        yield return ("bouton seul", [
            Sample(WheelDevice(), (A(0), 500f), (B(0), 1f), (B(1), 0f)),
            Sample(PedalsDevice(), (A(1), 0f), (A(2), 0f), (A(3), 0f), (B(0), 1f), (B(1), 1f))]);
        yield return ("appareil absent", [
            Sample(WheelDevice(), (A(0), 120f), (B(0), 1f), (B(1), 1f))]);
        yield return ("appareil non disponible", [
            Sample(WheelDevice(), (A(0), 120f), (B(0), 1f), (B(1), 1f)),
            Sample(PedalsDevice(available: false), (A(1), 900f), (A(2), 400f), (A(3), 100f), (B(0), 1f), (B(1), 1f))]);
        DeviceIdentity first = Wheel with { InstanceId = "wheel-a" }, second = Wheel with { InstanceId = "wheel-b" };
        yield return ("deux appareils proches", [
            Sample(WheelDevice(first), (A(0), 300f), (B(0), 1f), (B(1), 0f)),
            Sample(WheelDevice(second), (A(0), 800f), (B(0), 0f), (B(1), 1f)),
            Sample(PedalsDevice(), (A(1), 250f), (A(2), 750f), (A(3), 0f), (B(0), 0f), (B(1), 1f))]);
        yield return ("valeurs limites 0,5 et 0,5001", [
            Sample(WheelDevice(), (A(0), 1000f), (B(0), 0.5f), (B(1), 0.5001f)),
            Sample(PedalsDevice(), (A(1), 1000f), (A(2), 0f), (A(3), 1000f), (B(0), 0.5f), (B(1), 0.5001f))]);
    }

    private static bool SameBits(float? left, float? right) =>
        left.HasValue == right.HasValue && (!left.HasValue || BitConverter.SingleToInt32Bits(left.Value) == BitConverter.SingleToInt32Bits(right!.Value));

    private static bool SameSlot(ResolvedDigital? left, ResolvedDigital? right) =>
        left is null ? right is null
        : right is not null && left.Binding == right.Binding && ReferenceEquals(left.Device, right.Device) &&
          left.IsDown == right.IsDown && left.IsAvailable == right.IsAvailable;

    [Fact(DisplayName = "résolution des liaisons : identique à l'ancienne référence sur six jeux d'échantillons")]
    public void Resolution_identique_a_la_reference()
    {
        foreach (ControlProfile profile in new[] { SequentialProfile(), HPatternProfile() })
            foreach ((string name, IReadOnlyList<DeviceSample> samples) in SampleSets())
            {
                Dictionary<ControlAction, ResolvedAction> reference = ReferenceResolve(profile, samples);
                ResolvedControls current = BindingResolver.Resolve(profile, samples);
                foreach (ActionBindings row in profile.Bindings)
                {
                    ResolvedAction expected = reference[row.Action], actual = current.Get(row.Action);
                    Assert.True(SameBits(expected.Axis, actual.Axis), $"{name}, {row.Action} : axe {actual.Axis} (attendu {expected.Axis})");
                    Assert.True(SameSlot(expected.Primary, actual.Primary), $"{name}, {row.Action} : liaison principale différente");
                    Assert.True(SameSlot(expected.Secondary, actual.Secondary), $"{name}, {row.Action} : liaison secondaire différente");
                }
            }
    }

    // ---- Allocations -------------------------------------------------------------------------------------------

    private static SimulatedControlBackend NewBackend()
    {
        SimulatedControlBackend backend = new();
        backend.Connect(WheelDevice());
        backend.Connect(PedalsDevice());
        backend.Connect(ShifterDevice());
        return backend;
    }

    /// <summary>Entrées périodiques (période 100) : axes qui varient, boutons des palettes, crans de la boîte en H.</summary>
    private static void Drive(SimulatedControlBackend backend, int frame)
    {
        int phase = frame % 100;
        backend.SetInput(Wheel.InstanceId, InputKind.Axis, 0, phase * 10f);
        backend.SetInput(Pedals.InstanceId, InputKind.Axis, 1, phase * 7 % 1000);
        backend.SetInput(Pedals.InstanceId, InputKind.Axis, 2, (phase * 13 + 5) % 1000);
        backend.SetInput(Pedals.InstanceId, InputKind.Axis, 3, (phase * 3 + 1) % 1000);
        backend.SetInput(Wheel.InstanceId, InputKind.Button, 0, phase % 9 == 0 ? 1f : 0f);
        backend.SetInput(Wheel.InstanceId, InputKind.Button, 1, (phase + 4) % 11 == 0 ? 1f : 0f);
        backend.SetInput(Pedals.InstanceId, InputKind.Button, 1, phase % 13 == 0 ? 1f : 0f);
        backend.SetInput(Shifter.InstanceId, InputKind.Button, 1, phase % 20 < 5 ? 1f : 0f);
        backend.SetInput(Shifter.InstanceId, InputKind.Button, 2, phase % 20 is >= 3 and < 9 ? 1f : 0f);
        backend.SetInput(Shifter.InstanceId, InputKind.Button, 7, phase % 20 >= 15 ? 1f : 0f);
    }

    [Fact(DisplayName = "résolution des liaisons : 0 octet avec la surcharge reuse sur 2 000 appels")]
    public void Resolution_sans_allocation()
    {
        using SimulatedControlBackend backend = NewBackend();
        ControlProfile profile = SequentialProfile();
        ResolvedControls reuse = new();
        for (int frame = 0; frame < 300; frame++) { Drive(backend, frame); BindingResolver.Resolve(profile, backend.ReadDevices(), reuse); }
        long allocated = 0;
        for (int frame = 300; frame < 2300; frame++)
        {
            Drive(backend, frame);
            IReadOnlyList<DeviceSample> samples = backend.ReadDevices();
            long before = GC.GetAllocatedBytesForCurrentThread();
            BindingResolver.Resolve(profile, samples, reuse);
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
        }
        Assert.True(allocated == 0, $"Resolve(reuse) a alloué {allocated} octets sur 2 000 appels (attendu 0)");
    }

    [Fact(DisplayName = "résolution des liaisons : surcharge reuse identique à la référence, valeurs de l'image précédente effacées")]
    public void Resolution_reutilisee_identique_a_la_reference()
    {
        ControlProfile[] profiles = [SequentialProfile(), HPatternProfile(), SequentialProfile()];
        ResolvedControls reuse = new();
        List<(string Name, IReadOnlyList<DeviceSample> Samples)> sets = SampleSets().ToList();
        for (int round = 0; round < 2; round++)
            foreach (ControlProfile profile in profiles)
                foreach ((string name, IReadOnlyList<DeviceSample> samples) in sets)
                {
                    Dictionary<ControlAction, ResolvedAction> reference = ReferenceResolve(profile, samples);
                    BindingResolver.Resolve(profile, samples, reuse);
                    foreach (ActionBindings row in profile.Bindings)
                    {
                        ResolvedAction expected = reference[row.Action], actual = reuse.Get(row.Action);
                        Assert.True(SameBits(expected.Axis, actual.Axis), $"{name}, {row.Action} : axe {actual.Axis} (attendu {expected.Axis})");
                        Assert.True(SameSlot(expected.Primary, actual.Primary), $"{name}, {row.Action} : liaison principale différente");
                        Assert.True(SameSlot(expected.Secondary, actual.Secondary), $"{name}, {row.Action} : liaison secondaire différente");
                    }
                    if (!ReferenceEquals(profile, profiles[1]))
                        Assert.Equal(default, reuse.Get(ControlAction.ForGear(1))); // les actions du profil précédent sont retirées
                }
    }

    private static long MapAllocation(ControlProfile profile)
    {
        using SimulatedControlBackend backend = NewBackend();
        DrivingCommandMapper mapper = new(new CommandGates());
        DevicePress[] none = [];
        DevicePress[] one = [new(Wheel, B(0), 10), new(Pedals, B(1), 11)];
        DrivingFrame Map(int frame)
        {
            Drive(backend, frame);
            return mapper.Map(new DrivingFrameInput(profile, backend.ReadDevices(), frame % 7 == 0 ? one : none, 0, GearConfirmationRequired: false));
        }
        for (int frame = 0; frame < 300; frame++) Map(frame); // chauffe : la séquence de 100 images jouée trois fois
        long allocated = 0;
        for (int frame = 300; frame < 2300; frame++)
        {
            Drive(backend, frame);
            IReadOnlyList<DeviceSample> samples = backend.ReadDevices();
            IReadOnlyList<DevicePress> presses = frame % 7 == 0 ? one : none;
            long before = GC.GetAllocatedBytesForCurrentThread();
            mapper.Map(new DrivingFrameInput(profile, samples, presses, 0, GearConfirmationRequired: false));
            allocated += GC.GetAllocatedBytesForCurrentThread() - before;
        }
        return allocated;
    }

    [Fact(Skip = "rouge : corrigé au prompt 04", DisplayName = "mappeur de commandes : 0 octet sur 2 000 appels, volant et boîte en H (rouge)")]
    public void Mappeur_sans_allocation()
    {
        long sequential = MapAllocation(SequentialProfile());
        long hPattern = MapAllocation(HPatternProfile());
        Assert.True(sequential == 0 && hPattern == 0,
            $"Map a alloué {sequential} octets (profil A, séquentiel) et {hPattern} octets (profil B, boîte en H) sur 2 000 appels (attendu 0)");
    }
}
