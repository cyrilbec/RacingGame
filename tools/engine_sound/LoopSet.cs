using System.Globalization;
using System.Text.RegularExpressions;
using RacingGame.Audio;

namespace EngineSound;

/// <summary>Une boucle de la bank : vue, charge, régime d'enregistrement et échantillons.</summary>
public sealed record Loop(bool Interior, bool OnLoad, double Rpm, float[] Samples, bool Recorded)
{
    public string Name => string.Create(CultureInfo.InvariantCulture,
        $"{(Interior ? "int" : "ext")}_{(OnLoad ? "on" : "off")}_{Rpm:0}");
}

/// <summary>
/// Jeu de boucles et lois de mélange. Ces lois servent à la fois à l'aperçu et au script FMOD : ce qu'on écoute ici est
/// ce que la bank doit jouer.
/// </summary>
public sealed class LoopSet
{
    public const int Rate = 48000;
    public const double Spacing = 1.25, LoopSeconds = 3, CrossfadeSeconds = 0.08;

    public required IReadOnlyList<Loop> Loops { get; init; }
    public required float[] PopExt { get; init; }
    public required float[] PopInt { get; init; }

    public IReadOnlyList<Loop> Group(bool interior, bool onLoad) =>
        Loops.Where(l => l.Interior == interior && l.OnLoad == onLoad).OrderBy(l => l.Rpm).ToList();

    public static IReadOnlyList<double> Points(EnginePreset p)
    {
        int count = Math.Max(2, (int)Math.Ceiling(Math.Log(p.RedlineRpm / p.IdleRpm) / Math.Log(Spacing)) + 1);
        return Enumerable.Range(0, count).Select(i => p.IdleRpm * Math.Pow(p.RedlineRpm / p.IdleRpm, i / (double)(count - 1))).ToList();
    }

    /// <summary>Gain de la boucle <paramref name="k"/> au régime <paramref name="rpm"/> : fondu à puissance constante entre voisines, en log du régime.</summary>
    public static double RpmGain(IReadOnlyList<double> points, int k, double rpm)
    {
        if (rpm <= points[0]) return k == 0 ? 1 : 0;
        if (rpm >= points[^1]) return k == points.Count - 1 ? 1 : 0;
        int i = 0;
        while (rpm >= points[i + 1]) i++;
        double t = Math.Log(rpm / points[i]) / Math.Log(points[i + 1] / points[i]);
        return k == i ? Math.Cos(t * Math.PI / 2) : k == i + 1 ? Math.Sin(t * Math.PI / 2) : 0;
    }

    public static double LoadGain(bool onLoad, double load) =>
        onLoad ? Math.Sin(Math.Clamp(load, 0, 1) * Math.PI / 2) : Math.Cos(Math.Clamp(load, 0, 1) * Math.PI / 2);

    /// <summary>
    /// Génère toutes les boucles. Les enregistrements de <paramref name="recordings"/> nommés
    /// « ext|int_on|off_RÉGIME.wav » remplacent les boucles synthétiques proches ; « ext|int_pop.wav » remplace le retour de flamme.
    /// </summary>
    public static LoopSet Render(EnginePreset p, string? recordings = null, IProgress<string>? progress = null)
    {
        IReadOnlyList<double> points = Points(p);
        List<Loop> loops = new();
        // Une passe par (charge, régime) donne les deux vues.
        var passes = (from onLoad in new[] { true, false } from i in Enumerable.Range(0, points.Count) select (onLoad, i)).ToList();
        object gate = new();
        Parallel.ForEach(passes, pass =>
        {
            var (ext, inside, rpm) = RenderLoop(p, points[pass.i], pass.onLoad ? 1 : 0, (uint)(pass.i * 2 + (pass.onLoad ? 1 : 2)) * 7919u);
            lock (gate)
            {
                loops.Add(new Loop(false, pass.onLoad, rpm, ext, false));
                loops.Add(new Loop(true, pass.onLoad, rpm, inside, false));
                progress?.Report($"{(pass.onLoad ? "en charge" : "à vide")} {rpm:0} tr/min");
            }
        });
        // Un seul gain par vue : les écarts de niveau entre régimes et charges sont conservés.
        foreach (bool interior in new[] { false, true }) Normalize(loops.Where(l => l.Interior == interior).Select(l => l.Samples).ToList(), 0.7f);
        float[] popExt = RenderPop(p, false), popInt = RenderPop(p, true);
        if (recordings is not null && Directory.Exists(recordings)) Override(loops, recordings, ref popExt, ref popInt, progress);
        return new LoopSet { Loops = loops.OrderBy(l => l.Name, StringComparer.Ordinal).ToList(), PopExt = popExt, PopInt = popInt };
    }

    /// <summary>Boucle d'un nombre entier de cycles moteur ; le régime est ajusté au nombre entier d'échantillons.</summary>
    public static (float[] Ext, float[] Int, double Rpm) RenderLoop(EnginePreset p, double rpm, double load, uint seed)
    {
        const int rate = Rate;
        int cycles = Math.Max(8, (int)Math.Ceiling(LoopSeconds * rpm / 120));
        int length = (int)Math.Round(cycles * 120.0 / rpm * rate);
        rpm = cycles * 120.0 * rate / length;
        int fade = (int)(CrossfadeSeconds * rate);
        EngineSynthCore synth = new(p.Spec, rate, p.IdleRpm, p.RedlineRpm, seed);
        for (int i = 0; i < rate; i++) synth.Step(rpm, load, false, out _);
        float[] ext = new float[length + fade], inside = new float[length + fade];
        for (int i = 0; i < ext.Length; i++)
        {
            ext[i] = (float)synth.Step(rpm, load, false, out double cabin);
            inside[i] = (float)cabin;
        }
        return (Seam(ext, fade), Seam(inside, fade), rpm);
    }

    /// <summary>Fond l'excédent de fin dans le début : le dernier échantillon s'enchaîne sur le premier.</summary>
    public static float[] Seam(float[] x, int fade)
    {
        int length = x.Length - fade;
        float[] y = x.AsSpan(0, length).ToArray();
        for (int i = 0; i < fade; i++)
        {
            float w = i / (float)fade;
            y[i] = x[length + i] * (1 - w) + x[i] * w;
        }
        return y;
    }

    private static float[] RenderPop(EnginePreset p, bool interior)
    {
        EngineNoise noise = new(4242);
        EnginePop voice = new();
        voice.Start(1, p.Spec, false, ref noise, Rate);
        EngineBiquad filter = default;
        filter.LowPass(interior ? p.Spec.CabinHz : 7000, 0.7, Rate);
        float[] pop = new float[Rate / 3];
        for (int i = 0; i < pop.Length; i++)
            pop[i] = (float)(filter.Process(voice.Active ? voice.Next() : 0) * Math.Min(1, (pop.Length - i) / 480.0));
        Normalize([pop], interior ? 0.5f : 0.8f);
        return pop;
    }

    private static void Normalize(IReadOnlyList<float[]> group, float peak)
    {
        float max = group.SelectMany(s => s).Max(Math.Abs);
        if (max < 1e-6f) return;
        float gain = peak / max;
        foreach (float[] s in group)
            for (int i = 0; i < s.Length; i++) s[i] *= gain;
    }

    private static void Override(List<Loop> loops, string folder, ref float[] popExt, ref float[] popInt, IProgress<string>? progress)
    {
        Regex name = new(@"^(ext|int)_(?:(on|off)_(\d+)|pop)$", RegexOptions.IgnoreCase);
        List<Loop> recorded = new();
        foreach (string file in Directory.GetFiles(folder, "*.wav"))
        {
            Match m = name.Match(Path.GetFileNameWithoutExtension(file));
            if (!m.Success) { progress?.Report($"ignoré (nom non reconnu) : {Path.GetFileName(file)}"); continue; }
            bool interior = m.Groups[1].Value.Equals("int", StringComparison.OrdinalIgnoreCase);
            float[] samples = Wav.Read(file);
            if (!m.Groups[2].Success)
            {
                if (interior) popInt = samples; else popExt = samples;
                continue;
            }
            int fade = Math.Min((int)(CrossfadeSeconds * LoopSet.Rate), samples.Length / 4);
            recorded.Add(new Loop(interior, m.Groups[2].Value.Equals("on", StringComparison.OrdinalIgnoreCase),
                double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), Seam(samples, fade), true));
            progress?.Report($"enregistrement utilisé : {Path.GetFileName(file)}");
        }
        double near = Math.Sqrt(Spacing);
        loops.RemoveAll(l => recorded.Any(r => r.Interior == l.Interior && r.OnLoad == l.OnLoad && l.Rpm / r.Rpm < near && r.Rpm / l.Rpm < near));
        loops.AddRange(recorded);
    }
}

/// <summary>Lecteur des boucles avec les mêmes lois de volume et de hauteur que la bank.</summary>
public sealed class LoopPlayer(LoopSet set)
{
    private readonly Dictionary<(bool, bool), (IReadOnlyList<Loop> Loops, double[] Rpm, double[] Phase)> _groups =
        new[] { (false, false), (false, true), (true, false), (true, true) }.ToDictionary(k => k, k =>
        {
            IReadOnlyList<Loop> loops = set.Group(k.Item1, k.Item2);
            return (loops, loops.Select(l => l.Rpm).ToArray(), new double[loops.Count]);
        });

    public float Step(bool interior, double rpm, double load)
    {
        double sum = 0;
        for (int side = 0; side < 2; side++)
        {
            bool onLoad = side == 1;
            var (loops, points, phase) = _groups[(interior, onLoad)];
            double loadGain = LoopSet.LoadGain(onLoad, load);
            for (int k = 0; k < loops.Count; k++)
            {
                float[] x = loops[k].Samples;
                phase[k] = (phase[k] + rpm / points[k]) % x.Length;
                double gain = loadGain * LoopSet.RpmGain(points, k, rpm);
                if (gain <= 0) continue;
                int i = (int)phase[k];
                sum += gain * (x[i] + (x[(i + 1) % x.Length] - x[i]) * (phase[k] - i));
            }
        }
        return (float)sum;
    }
}
