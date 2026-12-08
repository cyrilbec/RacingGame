using RacingGame.Audio;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Reverb model (reference table of the contract), smoothing and tuning file.</summary>
internal static class ReverbScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Near(float actual, float expected, string what, float eps = 0.05f) =>
        Require(MathF.Abs(actual - expected) <= eps, $"{what} : {actual} au lieu de {expected}");

    public static void Verify()
    {
        ReverbTuning t = new();
        ReverbParams p = ReverbModel.Target(new AcousticSample(1f, 40f, 0f, 0f, 0f), 0f, t);
        Near(p.WetDb, -80f, "champ ouvert WetDb"); Near(p.DecayMs, 300f, "champ ouvert Decay"); Near(p.EarlyDelayMs, 100f, "champ ouvert Early"); Near(p.LateDelayMs, 68f, "champ ouvert Late");
        p = ReverbModel.Target(new AcousticSample(0.8125f, 5f, 4f, 0f, 0f), 0f, t);
        Near(p.WetDb, -26.24f, "mur WetDb"); Near(p.DecayMs, 416.5f, "mur Decay"); Near(p.EarlyDelayMs, 29.15f, "mur Early"); Near(p.LateDelayMs, 25.49f, "mur Late");
        p = ReverbModel.Target(new AcousticSample(0.25f, 8f, 6f, 0f, 0f), 0f, t);
        Near(p.WetDb, -16f, "canyon WetDb"); Near(p.DecayMs, 733.3f, "canyon Decay"); Near(p.EarlyDelayMs, 46.65f, "canyon Early"); Near(p.LateDelayMs, 35.99f, "canyon Late");
        p = ReverbModel.Target(new AcousticSample(0.25f, 8f, 6f, 0f, 0f), 1f, t);
        Near(p.WetDb, -22f, "canyon intérieur WetDb"); Near(p.DecayMs, 733.3f, "canyon intérieur Decay"); Near(p.HighCutHz, 3500f, "canyon intérieur HighCut", 0.5f);
        p = ReverbModel.Target(new AcousticSample(0.5f, 6f, 5f, 1f, 6f), 0f, t);
        Near(p.WetDb, -9f, "pont WetDb"); Near(p.DecayMs, 1600f, "pont Decay", 0.5f); Near(p.EarlyDelayMs, 34.99f, "pont Early"); Near(p.LateDelayMs, 28.99f, "pont Late");
        Require(ReverbParams.Dry.WetDb == -80f, "Dry : -80 dB");

        // Smoothing at tau = 0.5 s: 63 % of the way after 0.5 s (1 ms steps).
        ReverbParams from = ReverbModel.Target(new AcousticSample(0.25f, 8f, 6f, 0f, 0f), 0f, t);
        ReverbParams to = ReverbModel.Target(new AcousticSample(0.5f, 6f, 5f, 1f, 6f), 0f, t);
        ReverbSmoother s = new();
        s.Reset(from);
        ReverbParams y = from;
        for (int i = 0; i < 500; i++) y = s.Step(to, 0.001f, 0.5f);
        float frac = (y.DecayMs - from.DecayMs) / (to.DecayMs - from.DecayMs);
        Require(MathF.Abs(frac - 0.632f) <= 0.02f, $"lissage : {frac:P1} après 0,5 s au lieu de 63 %");
        float amp0 = MathF.Pow(10f, from.WetDb / 20f), amp1 = MathF.Pow(10f, to.WetDb / 20f), ampY = MathF.Pow(10f, y.WetDb / 20f);
        Require(MathF.Abs((ampY - amp0) / (amp1 - amp0) - 0.632f) <= 0.02f, "lissage du niveau humide en amplitude");
        s.Reset(to);
        Require(s.Current == to, "Reset : saute à la cible");
        s.Reset(ReverbParams.Dry);
        Require(s.Step(ReverbParams.Dry, 0.01f, 0.5f).WetDb is > -80.01f and < -79.99f, "Dry stable à -80 dB");

        // Tuning file.
        List<string> log = [];
        Require(ReverbTuning.Load(Path.Combine(Path.GetTempPath(), $"absent-{Environment.ProcessId}.json"), log.Add) == new ReverbTuning() && log.Count == 0, "réglage absent : défauts");
        string file = Path.Combine(Path.GetTempPath(), $"tuning-{Environment.ProcessId}.json");
        try
        {
            File.WriteAllText(file, """{ "wetMaxDb": -12, "decayMaxMs": 99999 }""");
            ReverbTuning r = ReverbTuning.Load(file, log.Add);
            Require(r.WetMaxDb == -12f && r.DecayMaxMs == 1600f && log.Count == 1, "valeur hors bornes : défaut et un message");
            Require(ReverbTuning.Load(Path.Combine(GameHostScenarios.FindClientRoot(), "audio", ReverbTuning.FileName), null) == new ReverbTuning(), "content/audio/acoustics-tuning.json = défauts");
        }
        finally { File.Delete(file); }
    }

    /// <summary>Runtime application: listener position, interior view, switch, new attempt (RecordingAudioBackend, synthetic canyon).</summary>
    public static void VerifyApplied()
    {
        const int W = AcousticFieldScenarios.W, H = AcousticFieldScenarios.H;
        // Canyon everywhere in the grid: open 0.25, mean distance 8 m, height 6 m, no cover. Beyond the grid: open field.
        string dir = AcousticFieldScenarios.Write(originX: 0f, originY: 0f, fill: d =>
        {
            Array.Fill(d, (byte)64, 0, W * H);
            Array.Fill(d, (byte)32, W * H, W * H);
            Array.Fill(d, (byte)24, 2 * W * H, W * H);
        });
        try
        {
            AcousticField field = AcousticField.Load(dir, null) ?? throw new InvalidOperationException("champ acoustique de test illisible");
            RecordingAudioBackend backend = new();
            AudioRuntime runtime = new(backend) { AcousticField = field };
            AudioListener inside = new(new System.Numerics.Vector3(8f, 8f, 0f), System.Numerics.Vector3.UnitX, System.Numerics.Vector3.UnitZ, default);
            AudioListener outside = inside with { PositionMeters = new System.Numerics.Vector3(500f, 500f, 0f) };
            SimulationAudioEventQueue events = new();
            void Tick(in AudioListener l, float interior) => runtime.Update(null, 0, events, in l, 1f / 60f, null, interior);

            for (int i = 0; i < 180; i++) Tick(inside, 0f);
            Near(backend.LatestReverb.WetDb, -16f, "canyon 3 s WetDb", 0.3f);
            Require(backend.ReverbOn, "réverbération active par défaut");
            for (int i = 0; i < 180; i++) Tick(inside, 1f);
            Near(backend.LatestReverb.WetDb, -22f, "vue intérieure WetDb", 0.3f);

            float previous = backend.LatestReverb.WetDb;
            int steps = 0;
            for (int i = 0; i < 600; i++)
            {
                Tick(outside, 0f);
                float wet = backend.LatestReverb.WetDb;
                if (previous > -60f) Require(MathF.Abs(wet - previous) < 3f, $"champ ouvert : saut de {previous - wet:F2} dB");
                if (wet < previous) steps++;
                previous = wet;
            }
            Require(steps > 10 && previous < -60f, $"champ ouvert : décroissance attendue ({steps} pas, {previous:F1} dB)");

            runtime.Settings = AudioSettings.Default with { ReverbEnabled = false };
            Tick(inside, 0f);
            Require(!backend.ReverbOn, "ReverbEnabled = false : enabled faux");
            runtime.Settings = AudioSettings.Default;

            runtime.Update(null, 1, events, in inside, 1f / 60f);
            Near(backend.LatestReverb.WetDb, -16f, "nouvelle tentative : cible au premier Update", 0.3f);
        }
        finally { Directory.Delete(dir, true); }
    }
}
