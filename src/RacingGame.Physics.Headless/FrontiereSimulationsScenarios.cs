using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Host.Presentation;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence des simulations de présentation (plan 22, prompt 16) : une trajectoire par simulation (corps du pilote, peluche,
/// filet de vitre, eau du pare-brise, voyants du tableau de bord), dont chaque valeur est condensée en un haché FNV-1a des bits
/// de tous les flottants. Les hachés de référence ont été relevés sur le code d'avant le déplacement vers l'hôte, puis figés ici :
/// la transcription fait les mêmes opérations dans le même ordre, donc égalité au bit près.
/// </summary>
internal static class FrontiereSimulationsScenarios
{
    // Références relevées avant déplacement (plan 22, prompt 16), puis figées.
    private const ulong RefDriverBody = 0x86A4D3858A31E268UL, RefKeychain = 0x763D2209440C88BBUL, RefWindowNet = 0x9EF475EB11799164UL,
        RefWindscreenWater = 0xF18CED7A33A6F9B6UL, RefDashboardLights = 0x6860E965204E675BUL;

    private sealed class Fnv
    {
        public ulong Hash = 14695981039346656037UL;
        public void Add(float value) => Add((ulong)BitConverter.SingleToUInt32Bits(value));
        public void Add(double value) => Add(BitConverter.DoubleToUInt64Bits(value));
        public void Add(Vector3 v) { Add(v.X); Add(v.Y); Add(v.Z); }
        public void Add(Vector2 v) { Add(v.X); Add(v.Y); }
        public void Add(ulong value)
        {
            for (int i = 0; i < 8; i++) Hash = (Hash ^ ((value >> (8 * i)) & 0xFF)) * 1099511628211UL;
        }
        public void Add(int value) => Add((ulong)(uint)value);
        public void Add(bool value) => Add(value ? 1 : 0);
    }

    public static void Verify()
    {
        (string Name, ulong Value, ulong Ref)[] results =
        [
            ("corps du pilote", DriverBody(), RefDriverBody),
            ("peluche", Keychain(), RefKeychain),
            ("filet de vitre", WindowNet(), RefWindowNet),
            ("eau du pare-brise", WindscreenWater(), RefWindscreenWater),
            ("voyants du tableau de bord", DashboardLights(), RefDashboardLights),
        ];
        if (Environment.GetEnvironmentVariable("RG_DUMP_SIMS") == "1")
            foreach (var r in results) Console.WriteLine($"DUMP {r.Name} 0x{r.Value:X16}UL");
        foreach (var r in results)
            Require(r.Value == r.Ref, $"{r.Name} : haché 0x{r.Value:X16} au lieu de 0x{r.Ref:X16} (trajectoire différente de la référence)");
    }

    /// <summary>Force spécifique scriptée, axes du modèle (X droite, Y haut, Z arrière) : virage, freinage, secousse.</summary>
    private static Vector3 Force(int step)
    {
        float t = step / 120f;
        return new Vector3(8f * MathF.Sin(t * 1.3f), 9.80665f + 3f * MathF.Sin(t * 5.1f), 6f * MathF.Cos(t * .7f) + (step % 200 == 0 ? 20f : 0f));
    }

    private static ulong DriverBody()
    {
        DriverBodyDynamics body = new();
        Fnv hash = new();
        for (int i = 0; i < 1200; i++)
        {
            body.Step(i % 7 == 0 ? 1f / 60f : 1f / 120f, Force(i));
            hash.Add(body.HeadOffsetMeters); hash.Add(body.HeadAnglesRad); hash.Add(body.TorsoOffsetMeters);
        }
        return hash.Hash;
    }

    private static ulong Keychain()
    {
        KeychainPlane[] planes = [new(new Vector3(0f, .02f, -.05f), new Vector3(0f, .3f, 1f))];
        KeychainBox[] boxes = [new(new Vector3(-.03f, -.05f, -.03f), new Vector3(.03f, -.01f, .03f))];
        KeychainPendulumDynamics plush = new(new KeychainPendulumSettings(), planes, boxes);
        Fnv hash = new();
        for (int i = 0; i < 1200; i++)
        {
            plush.Step(1f / 120f, Force(i));
            hash.Add(plush.PositionMeters); hash.Add(plush.VelocityMps); hash.Add(plush.TwistRad); hash.Add(plush.Squash);
            hash.Add(plush.Slackness); hash.Add(plush.IsTaut);
        }
        return hash.Hash;
    }

    private static ulong WindowNet()
    {
        WindowNetDynamics net = new();
        Fnv hash = new();
        for (int i = 0; i < 1200; i++)
        {
            net.Step(1f / 120f, Force(i));
            hash.Add(net.CenterOffsetMeters); hash.Add(net.Ripple);
        }
        return hash.Hash;
    }

    private static ulong WindscreenWater()
    {
        WindscreenWaterSpecs specs = new() { InclinationRad = .5f };
        WindscreenBladeGeometry[] blades =
        [
            new(new Vector2(.3f, .02f), new Vector2(1f, 0f), 1f, .15f, .6f),
            new(new Vector2(.9f, .02f), new Vector2(1f, 0f), 1f, .15f, .6f)
        ];
        WindscreenGlass glass = new() { WidthMeters = 1.4f, HeightMeters = .8f, InclinationRad = .5f, Blades = blades };
        WindscreenWater water = new(specs, 2, glass, new WindscreenDropSpecs());
        Fnv hash = new();
        float[] angles = new float[2];
        for (int i = 0; i < 1200; i++)
        {
            float t = i / 120f;
            angles[0] = angles[1] = .8f * (.5f - .5f * MathF.Cos(t * 3f));
            Vector3 air = new(-(10f + 15f * MathF.Sin(t * .5f)), 2f * MathF.Sin(t), 0f);
            Vector3 force = Force(i);
            water.Step(1f / 120f, 40f + 20f * MathF.Sin(t * .3f), in air, in force, angles, 0f, .8f, 0f);
            for (int b = 0; b < 2; b++)
            {
                foreach (float c in water.Coverage(b)) hash.Add(c);
                hash.Add(water.WetnessUnderBlade(b)); hash.Add(water.BladeLoad(b)); hash.Add(water.EdgeWater(b, true));
            }
            hash.Add(water.UnsweptCoverage); hash.Add(water.FlowDirectionGlass); hash.Add(water.RenewPhase);
            WindscreenDrops drops = water.Drops!;
            hash.Add(drops.Count);
            for (int d = 0; d < drops.Count; d++) { hash.Add(drops.X[d]); hash.Add(drops.Y[d]); hash.Add(drops.Volume[d]); }
            hash.Add(drops.Film.Volume());
        }
        return hash.Hash;
    }

    private static ulong DashboardLights()
    {
        var config = VehicleConfigLoader.ParseDashboardLights("""
        { "elements": [ { "type": "startupTest", "durationSeconds": 0.8 },
            { "type": "segmentBar", "signal": "rpm", "relativeTo": "upshiftRpm", "nodes": ["N0","N1","N2","N3"],
              "thresholds": [-2000,-1500,-1000,-500], "hysteresis": 75, "blinkSignal": "revLimiter", "frequencyHz": 8 },
            { "type": "centerBar", "signal": "lapDeltaSeconds", "gainNodes": ["G0","G1"], "lossNodes": ["L0","L1"], "scale": 1, "deadband": 0.05 },
            { "type": "indicator", "signal": "absActive", "nodes": ["abs"], "minHoldSeconds": 0.2 },
            { "type": "indicator", "signal": "lowFuel", "nodes": ["fuel"], "mode": "blink", "frequencyHz": 4 } ] }
        """);
        DashboardLightsEngine engine = new(DashboardLightsConversion.From(config)!);
        Fnv hash = new();
        float[] values = new float[DashboardSignal.Count];
        ulong mask = 0;
        void Set(string id, float value)
        {
            int index = DashboardSignal.IndexOf(id);
            values[index] = value;
            mask |= 1UL << index;
        }
        for (int i = 0; i < 1200; i++)
        {
            double time = i / 120d;
            Set(DashboardSignal.EngineRunning, i >= 20 ? 1f : 0f);
            Set(DashboardSignal.Rpm, 3000f + 5500f * (.5f + .5f * MathF.Sin(i / 90f)));
            Set(DashboardSignal.UpshiftRpm, 8200f);
            Set(DashboardSignal.RevLimiter, i % 400 > 330 ? 1f : 0f);
            Set(DashboardSignal.AbsActive, i % 300 is > 100 and < 112 ? 1f : 0f);
            Set(DashboardSignal.LowFuel, i > 600 ? 1f : 0f);
            Set(DashboardSignal.LapDeltaSeconds, 1.5f * MathF.Sin(i / 150f));
            foreach (LedState led in engine.Update(values, mask, time))
            {
                hash.Add(led.Lit); hash.Add(led.R); hash.Add(led.G); hash.Add(led.B); hash.Add(led.Intensity);
            }
        }
        return hash.Hash;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
