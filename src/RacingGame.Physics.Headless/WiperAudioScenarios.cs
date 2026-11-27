using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Audio;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Presentation;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Synthesis of the wiper sound (<see cref="WiperAudioSynth"/>), its configuration and its mounting in the audio runtime.</summary>
internal static class WiperAudioScenarios
{
    private const int OutputRate = 48000;
    private const int Block = 480;
    private const int Hz = 400;

    private static WiperAudioSpec Spec(float exterior = 0f, float teeth = 9, float lowPass = 3000f, float hum = 0f, float ceiling = .5f) =>
        new(FrictionGain: .5f, FrictionBandHz: 2000f, FrictionBandQ: 1.5f, SqueakGain: .25f, ReferenceNewtons: 10f, ReferenceSpeedMps: .4f,
            MotorGain: .35f, MotorTeeth: (int)teeth, HumGainPerAmp: hum, MotorLowPassHz: lowPass, ClackLevel: .8f,
            ExteriorGain: exterior, LimiterCeiling: ceiling, LatencyMilliseconds: 6f, FadeSeconds: .15f);

    private static WiperAudioSample Sample(long attempt, long step, float rpm = 0f, float amps = 0f, float force = 0f, float speed = 0f,
        float stick = 0f, WiperEvents events = WiperEvents.None, int blades = 1) =>
        new(attempt, step, blades, rpm, amps, rpm > 0f ? WiperMotorState.Running : WiperMotorState.Stopped, events,
            new WiperAudioBlade(speed, force, stick), default, default, default);

    /// <summary>Feeds <paramref name="seconds"/> of constant samples through a synth, 10 ms blocks, and returns the left channel.</summary>
    private static float[] Render(WiperAudioSynth synth, WiperAudioQueue queue, double seconds, Func<long, WiperAudioSample> sample, long attempt = 1,
        float view = 1f, Func<long, float>? viewAt = null)
    {
        synth.Attach(queue);
        synth.Reset(attempt);
        float[] left = new float[(int)(seconds * OutputRate)], right = new float[left.Length];
        long step = 0;
        int frames = 0;
        // Fill a first batch so that the latency buffer is ready, then keep the queue topped up block by block.
        while (frames < left.Length)
        {
            while (queue.Count < 40) queue.TryWrite(sample(++step));
            synth.SetViewGain(viewAt is null ? view : viewAt(step));
            int n = Math.Min(Block, left.Length - frames);
            synth.Render(left.AsSpan(frames, n), right.AsSpan(frames, n));
            frames += n;
        }
        return left;
    }

    private static WiperAudioQueue Queue() => new(4096, Hz);

    private static float Rms(float[] data, int from, int count)
    {
        double sum = 0d;
        for (int i = from; i < from + count; i++) sum += data[i] * (double)data[i];
        return (float)Math.Sqrt(sum / count);
    }

    // Frequency of the strongest component between 100 and 1000 Hz (1 Hz bins) over the last second.
    private static float PeakHz(float[] data)
    {
        int n = OutputRate;
        int start = data.Length - n;
        double best = 0d; int bestHz = 0;
        for (int hz = 100; hz <= 1000; hz++)
        {
            double re = 0d, im = 0d, w = 2d * Math.PI * hz / OutputRate;
            for (int i = 0; i < n; i += 2)
            {
                double x = data[start + i] * (.5d - .5d * Math.Cos(2d * Math.PI * i / n));
                re += x * Math.Cos(w * i); im += x * Math.Sin(w * i);
            }
            double magnitude = re * re + im * im;
            if (magnitude > best) { best = magnitude; bestHz = hz; }
        }
        return bestHz;
    }

    /// <summary>Synthesis checks (vehicle-independent, <paramref name="shared"/>), then the vehicle's <c>audio.wipers</c> block.</summary>
    public static void Verify(string porscheManifest, bool shared = true)
    {
        if (shared)
        {
            SilenceGateAndAttempts();
            BoundsAndDeterminism();
            LevelsAndExterior();
            PitchAndFriction();
            Events();
            Allocations();
        }
        Configuration(porscheManifest);
        if (shared) Runtime();
    }

    private static void SilenceGateAndAttempts()
    {
        WiperAudioSynth synth = new(Spec(), OutputRate);
        float[] silent = new float[Block * 20], right = new float[Block * 20];
        synth.Render(silent, right);
        Require(silent.All(x => x == 0f), "sans file : silence");
        WiperAudioQueue queue = Queue();
        synth.Attach(queue);
        synth.Render(silent, right);
        Require(silent.All(x => x == 0f) && !synth.IsPlaying, "file vide : silence");

        // Starting from data: no click (the first samples are tiny), then sound.
        float[] start = Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), .5, step => Sample(1, step, force: 9f, speed: 2f));
        Require(MathF.Abs(start[0]) < 1e-4f && start.Take(8).All(x => MathF.Abs(x) < 2e-3f) && Rms(start, OutputRate / 4, 4800) > 1e-3f,
            "démarrage sans clic, puis le frottement se fait entendre");

        // Elements of another attempt are ignored.
        WiperAudioSynth other = new(Spec(), OutputRate);
        WiperAudioQueue stale = Queue();
        other.Attach(stale);
        other.Reset(2);
        for (int i = 1; i <= 200; i++) stale.TryWrite(Sample(1, i, rpm: 3000f, force: 9f, speed: 2f));
        float[] mute = new float[Block * 10], muteRight = new float[Block * 10];
        other.Render(mute, muteRight);
        Require(mute.All(x => x == 0f) && other.DiscardedSamples >= 200, $"tentative périmée : {other.DiscardedSamples} éléments ignorés, silence");

        // The gate closes when the queue runs dry (8 ms), without a jump.
        WiperAudioSynth dry = new(Spec(), OutputRate);
        WiperAudioQueue short_ = Queue();
        dry.Attach(short_);
        dry.Reset(1);
        dry.SetViewGain(1f);
        for (int i = 1; i <= 30; i++) short_.TryWrite(Sample(1, i, force: 9f, speed: 2f));
        float[] tail = new float[Block * 20], tailRight = new float[Block * 20];
        for (int block = 0; block < 20; block++) dry.Render(tail.AsSpan(block * Block, Block), tailRight.AsSpan(block * Block, Block));
        Require(Rms(tail, 0, Block * 8) > 1e-4f, "la file alimentée se fait entendre avant de s’assécher");
        Require(dry.Underruns >= 1 && Rms(tail, Block * 19, Block) < 1e-5f, $"file à sec : le son se tait (sous-alimentations {dry.Underruns}, niveau final {Rms(tail, Block * 19, Block):E2}, jeu {Rms(tail, Block * 3, Block):E2})");
    }

    private static void BoundsAndDeterminism()
    {
        float ceiling = .5f;
        Func<long, WiperAudioSample> extreme = step => new(1, step, 4, 1e9f, 1e9f, WiperMotorState.Running, WiperEvents.Park | WiperEvents.Start,
            new WiperAudioBlade(1e6f, 1e9f, 1f), new WiperAudioBlade(1e6f, 1e9f, 1f), new WiperAudioBlade(float.NaN, float.PositiveInfinity, float.NaN), new WiperAudioBlade(1e6f, 1e9f, 1f));
        float[] loud = Render(new WiperAudioSynth(Spec(hum: .2f, ceiling: ceiling), OutputRate), Queue(), 1, extreme);
        Require(loud.All(float.IsFinite) && loud.All(x => MathF.Abs(x) <= ceiling * 1.42f + 1e-3f), "sortie bornée et finie sous entrées extrêmes");

        Func<long, WiperAudioSample> run = step => Sample(1, step, rpm: 2500f, amps: 6f, force: 8f, speed: 1.5f, stick: step % 90 < 5 ? 1f : 0f,
            events: step % 200 == 0 ? WiperEvents.Park : WiperEvents.None);
        float[] a = Render(new WiperAudioSynth(Spec(hum: .01f), OutputRate), Queue(), 1, run);
        float[] b = Render(new WiperAudioSynth(Spec(hum: .01f), OutputRate), Queue(), 1, run);
        Require(a.SequenceEqual(b), "rendu déterministe");
        WiperAudioSynth again = new(Spec(hum: .01f), OutputRate);
        Render(again, Queue(), 1, run, attempt: 1);
        // Reset reseeds the generators: the second attempt (shifted attempt numbers) renders as the first one.
        float[] e = Render(again, Queue(), 1, step => Sample(2, step, rpm: 2500f, amps: 6f, force: 8f, speed: 1.5f, stick: step % 90 < 5 ? 1f : 0f,
            events: step % 200 == 0 ? WiperEvents.Park : WiperEvents.None), attempt: 2);
        Require(e.SequenceEqual(a), "Reset : mêmes graines, même rendu");
    }

    private static void LevelsAndExterior()
    {
        Func<long, WiperAudioSample> run = step => Sample(1, step, rpm: 2500f, amps: 6f, force: 8f, speed: 1.5f);
        float[] exteriorDefault = Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), .6, run, view: 0f);
        Require(exteriorDefault.All(x => x == 0f), "vue extérieure muette par défaut (exteriorGain 0)");
        float[] interior = Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), .6, run, view: 1f);
        float[] exterior = Render(new WiperAudioSynth(Spec(exterior: 1f), OutputRate), Queue(), .6, run, view: 0f);
        float rmsInterior = Rms(interior, 12000, 12000), rmsExterior = Rms(exterior, 12000, 12000);
        Require(rmsInterior > 1e-3f && MathF.Abs(rmsExterior / rmsInterior - 1f) < .05f, $"exteriorGain 1 : même niveau dehors que dedans ({rmsExterior:E2} / {rmsInterior:E2})");
        // Fade between the views is progressive: no jump.
        float[] fade = Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), 1.2, run, viewAt: step => step < 240 ? 0f : 1f);
        Require(Rms(fade, 0, 4000) == 0f && Rms(fade, OutputRate, 4800) > 1e-3f, "fondu de vue : muet dehors, audible dedans");
    }

    private static void PitchAndFriction()
    {
        // Whine: gear-mesh frequency = rotor speed × teeth, so 1500 rpm gives 225 Hz and 3000 rpm 450 Hz (9 teeth).
        float slow = PeakHz(Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), 2, step => Sample(1, step, rpm: 1500f, amps: 3f)));
        float fast = PeakHz(Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), 2, step => Sample(1, step, rpm: 3000f, amps: 3f)));
        Require(MathF.Abs(slow - 225f) <= 3f && MathF.Abs(fast - 450f) <= 3f, $"hauteur du sifflement : {slow} Hz et {fast} Hz au lieu de 225 et 450");
        float teeth = PeakHz(Render(new WiperAudioSynth(Spec(teeth: 5), OutputRate), Queue(), 2, step => Sample(1, step, rpm: 3000f, amps: 3f)));
        Require(MathF.Abs(teeth - 250f) <= 3f, $"nombre de dents : {teeth} Hz au lieu de 250");

        // Friction: amplitude follows the normal force and the sliding speed; nothing without force or without motion.
        float Level(float force, float speed, float stick = 0f) =>
            Rms(Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), .8, step => Sample(1, step, force: force, speed: speed, stick: stick)), 12000, 24000);
        float full = Level(10f, 3f), half = Level(5f, 3f), slowSpeed = Level(10f, .2f);
        Require(full > 1e-3f && MathF.Abs(half / full - .5f) < .1f, $"frottement proportionnel à la force normale ({half:E2} / {full:E2})");
        Require(slowSpeed < full * .6f && slowSpeed > 0f, $"frottement croissant avec la vitesse ({slowSpeed:E2} < {full:E2})");
        Require(Level(0f, 3f) == 0f && Level(10f, 0f) == 0f, "balai décollé ou immobile : pas de frottement");
        Require(Level(10f, .02f, stick: 1f) > Level(10f, .02f) * 2f, "l’adhérence-glissement ajoute le grincement et le broutement");
        // Each blade has its own noise: two blades with the same excitation are not a doubled copy.
        Func<long, WiperAudioSample> two = step => new(1, step, 2, 0f, 0f, WiperMotorState.Stopped, WiperEvents.None,
            new WiperAudioBlade(3f, 10f, 0f), new WiperAudioBlade(3f, 10f, 0f), default, default);
        float both = Rms(Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), .8, two), 12000, 24000);
        Require(both > full * 1.2f && both < full * 1.6f, $"deux balais indépendants : niveaux incohérents ({both:E2} contre {full:E2})");
    }

    private static void Events()
    {
        Func<long, WiperAudioSample> quiet = step => Sample(1, step);
        Func<long, WiperAudioSample> clack = step => Sample(1, step, events: step == 100 ? WiperEvents.Park : WiperEvents.None);
        float[] none = Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), 1, quiet);
        float[] park = Render(new WiperAudioSynth(Spec(), OutputRate), Queue(), 1, clack);
        Require(Rms(none, 0, none.Length) == 0f, "rien en Off au repos");
        float burst = 0f;
        for (int i = 0; i + 480 <= park.Length; i += 480) burst = MathF.Max(burst, Rms(park, i, 480));
        Require(burst > 1e-3f && Rms(park, park.Length - 4800, 4800) < 1e-5f, $"le clac du parking s’entend puis s’éteint ({burst:E2})");
    }

    private static void Allocations()
    {
        WiperAudioSynth synth = new(Spec(hum: .01f), OutputRate);
        WiperAudioQueue queue = Queue();
        synth.Attach(queue);
        synth.Reset(1);
        float[] left = new float[Block], right = new float[Block];
        long step = 0;
        void Cycle()
        {
            while (queue.Count < 40) queue.TryWrite(Sample(1, ++step, rpm: 2800f, amps: 5f, force: 8f, speed: 1.2f, stick: step % 50 < 3 ? 1f : 0f,
                events: step % 120 == 0 ? WiperEvents.Reversal : WiperEvents.None));
            synth.SetViewGain(1f);
            synth.SetSourceSpatial(1, .3f, .8f);
            synth.Render(left, right);
        }
        for (int i = 0; i < 100; i++) Cycle();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 2000; i++) Cycle();
        Require(GC.GetAllocatedBytesForCurrentThread() - before == 0, "aucune allocation dans le callback de synthèse");
    }

    private static void Configuration(string porscheManifest)
    {
        WiperAudioSpec? defaults = WiperAudioSpec.Parse(JsonDocument.Parse("{}").RootElement);
        Require(defaults is { ExteriorGain: 0f, MotorTeeth: 9 } && defaults.LimiterCeiling == .5f, "valeurs par défaut de audio.wipers");
        Require(WiperAudioSpec.Parse(JsonDocument.Parse("{\"enabled\":false}").RootElement) is null, "enabled: false désactive la couche");
        foreach (string bad in new[]
                 {
                     "{\"bogus\":1}", "{\"friction\":{\"bogus\":1}}", "{\"motor\":{\"bogus\":1}}", "{\"friction\":{\"gain\":9}}", "{\"friction\":{\"bandHz\":50}}",
                     "{\"motor\":{\"teeth\":0}}", "{\"motor\":{\"teeth\":99}}", "{\"motor\":{\"lowPassHz\":10}}", "{\"exteriorGain\":9}", "{\"limiterCeiling\":0}",
                     "{\"latencyMs\":0}", "{\"fadeSeconds\":9}", "{\"friction\":3}", "[]"
                 })
        {
            try { WiperAudioSpec.Parse(JsonDocument.Parse(bad).RootElement); throw new InvalidOperationException($"{bad} doit être rejeté"); }
            catch (InvalidDataException) { }
        }

        VehiclePackageDefinition porsche = VehicleConfigLoader.LoadPackage(porscheManifest);
        WiperAudioSpec spec = AudioProfile.FromVehicle(porsche.Audio).Wipers ?? throw new InvalidOperationException("la Porsche doit déclarer audio.wipers");
        Require(spec.ExteriorGain == 0f && spec.FrictionBandHz is >= 1000f and <= 3000f && spec.MotorTeeth >= 1, "audio.wipers de la Porsche");
        JsonNode root = JsonNode.Parse(File.ReadAllText(porscheManifest))!;
        root["audio"]!.AsObject().Remove("wipers");
        using MemoryStream stream = new(System.Text.Encoding.UTF8.GetBytes(root.ToJsonString()));
        Require(AudioProfile.FromVehicle(VehicleConfigLoader.LoadPackage(stream).Audio).Wipers is null, "section absente : balais silencieux");
        // The physical values are not redeclared in the audio section.
        foreach (string physical in new[] { "preloadNewtons", "radiusMeters", "staticCoefficient", "dynamicCoefficient", "stallTorqueRatio" })
            Require(!porsche.Audio!.Wipers!.Value.GetRawText().Contains(physical), $"{physical} appartient à visual.wipers");
    }

    private static void Runtime()
    {
        RecordingAudioBackend backend = new();
        AudioRuntime runtime = new(backend, new AudioProfile());
        runtime.ConfigureWipers([new Vector3(1f, 0f, .5f), new Vector3(1f, .3f, .6f)]);
        WiperAudioQueue queue = Queue();
        Quaternion yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
        VehicleFrame frame = new(new VehicleState(new Vector3(10f, 20f, 0f), yaw, Vector3.Zero, Vector3.Zero, 900f, 1));
        PublishedStep step = new(1, 1, 0d, frame, default);
        runtime.Update(step, 1, new SimulationAudioEventQueue(), new AudioListener(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, Vector3.Zero), .016f,
            null, 1f, queue);
        Require(ReferenceEquals(backend.WiperQueue, queue) && backend.WiperViewGain == 1f && backend.WiperSources.Length == 2, "le runtime relaie la file, la vue et les sources");
        // Yawed by 90°, the body X points to world +Y: the motor is 1 m ahead of the reference point.
        Vector3 motor = backend.WiperSources[0];
        Require(Vector3.Distance(motor, new Vector3(10f, 21f, .5f)) < 1e-4f, $"position monde du moteur : {motor}");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
