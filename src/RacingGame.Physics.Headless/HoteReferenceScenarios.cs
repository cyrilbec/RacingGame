using static RacingGame.Harness.FrontiereClientScenarios;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// « hôte : vue rejouée identique » (plan 118) : une session factice rejouée (Sebring, deux adversaires, pluie, oiseaux, changement d'essai
/// à l'image 300) dont l'empreinte de chaque champ de premier niveau de <see cref="FrameView"/>, image par image, égale le fichier de
/// référence capturé sur l'hôte avant la modularisation. La référence, le masque et la séquence ne changent plus après le prompt 01.
/// </summary>
internal static class HoteReferenceScenarios
{
    internal const int Frames = 600, ResetFrame = 300;

    /// <summary>Champs écartés de la comparaison, constitués en jouant deux fois la séquence (chaque entrée avec sa raison).</summary>
    private static readonly Dictionary<string, string> Masked = new()
    {
        ["Ffb"] = "cadences et mesures de la boucle FFB lues sur l'horloge réelle du travailleur (359 images sur 600 diffèrent entre deux passages)",
        ["Scatter"] = "billes et débris de bord de piste : diffèrent entre deux passages à partir de l'image 463 (137 images ; cause non élucidée, sans doute un calcul asynchrone)",
    };

    internal sealed record Field(string Name, int Offset, int Size);

    internal sealed record Sequence(ulong[][] Hashes, string[] Names, double TickMeanMicros, double TickP99Micros, double TickBytesPerCall, double SamplesBytesPerCall);

    public static void Verify()
    {
        Sequence run = FrontiereClientHote.PlayHoteReference();
        Console.WriteLine($"  hôte : Tick moyen {run.TickMeanMicros:F1} µs, p99 {run.TickP99Micros:F1} µs, {run.TickBytesPerCall:F1} octets par Tick ; ControlsService.Update (RefreshSamples) {run.SamplesBytesPerCall:F1} octets par appel");
        string path = ReferencePath();
        if (Environment.GetEnvironmentVariable("RG_HOTE_REFERENCE") == "write")
        {
            Write(path, run);
            Console.WriteLine($"  hôte : référence écrite ({path})");
            return;
        }
        if (!File.Exists(path)) throw new InvalidOperationException($"fichier de référence absent : {path} (RG_HOTE_REFERENCE=write au prompt 01 seulement)");
        string[] lines = File.ReadAllLines(path);
        if (lines.Length != Frames) throw new InvalidOperationException($"référence de {lines.Length} images, attendu {Frames}");
        for (int frame = 0; frame < Frames; frame++)
        {
            string[] parts = lines[frame].Split(' ');
            if (parts[0] != frame.ToString(CultureInfo.InvariantCulture)) throw new InvalidOperationException($"référence : image {parts[0]} à la ligne {frame}");
            if (parts.Length - 1 != run.Names.Length) throw new InvalidOperationException($"référence : {parts.Length - 1} champs, FrameView en a {run.Names.Length}");
            for (int f = 0; f < run.Names.Length; f++)
            {
                string expected = parts[f + 1];
                string name = run.Names[f];
                if (Masked.ContainsKey(name)) continue;
                string actual = $"{name}={run.Hashes[frame][f]:x16}";
                if (expected != actual) throw new InvalidOperationException($"image {frame}, champ {name} : attendu {expected[(name.Length + 1)..]}, obtenu {actual[(name.Length + 1)..]}");
            }
        }
    }

    private static string ReferencePath() => Path.Combine(Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!, "src", "RacingGame.Physics.Headless", "testdata", "hote-reference.txt");

    private static void Write(string path, Sequence run)
    {
        string root = Path.GetDirectoryName(GameHostScenarios.FindClientRoot())!;
        ProcessStartInfo info = new("git", "status --porcelain -- src/RacingGame.Host") { WorkingDirectory = root, RedirectStandardOutput = true };
        using (Process git = Process.Start(info)!)
        {
            string changes = git.StandardOutput.ReadToEnd();
            git.WaitForExit();
            if (changes.Trim().Length != 0) throw new InvalidOperationException("référence refusée : src/RacingGame.Host a des modifications non commitées");
        }
        StringBuilder text = new();
        for (int frame = 0; frame < Frames; frame++)
        {
            text.Append(frame.ToString(CultureInfo.InvariantCulture));
            for (int f = 0; f < run.Names.Length; f++) text.Append(' ').Append(run.Names[f]).Append('=').Append(run.Hashes[frame][f].ToString("x16", CultureInfo.InvariantCulture));
            text.Append('\n');
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.ToString());
    }

    private static int SizeOf<T>() => Unsafe.SizeOf<T>();

    internal static List<Field> FieldsOf()
    {
        MethodInfo size = typeof(HoteReferenceScenarios).GetMethod(nameof(SizeOf), BindingFlags.NonPublic | BindingFlags.Static)!;
        List<Field> fields = [];
        foreach (FieldInfo field in typeof(FrameView).GetFields(BindingFlags.Public | BindingFlags.Instance))
            fields.Add(new(field.Name, (int)Marshal.OffsetOf<FrameView>(field.Name), (int)size.MakeGenericMethod(field.FieldType).Invoke(null, null)!));
        return fields;
    }

    /// <summary>FNV-1a 64 bits des octets de chaque champ de premier niveau, dans l'ordre de déclaration.</summary>
    internal static ulong[] Fingerprint(List<Field> fields, in FrameView view)
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in view, 1));
        ulong[] hashes = new ulong[fields.Count];
        for (int i = 0; i < fields.Count; i++)
        {
            ulong hash = 14695981039346656037UL;
            foreach (byte b in bytes.Slice(fields[i].Offset, fields[i].Size)) hash = (hash ^ b) * 1099511628211UL;
            hashes[i] = hash;
        }
        return hashes;
    }

    internal static Sequence Summarize(List<Field> fields, List<ulong[]> hashes, List<double> tickMicros, long tickBytes, long sampleBytes, int measured) =>
        new([.. hashes], [.. fields.Select(f => f.Name)], tickMicros.Average(), Percentile99(tickMicros), tickBytes / (double)measured, sampleBytes / (double)measured);

    private static double Percentile99(List<double> values)
    {
        double[] sorted = [.. values.Order()];
        return sorted[(int)Math.Ceiling(sorted.Length * .99) - 1];
    }
}

internal static class HoteReferenceBench
{
    public static long Now() => Stopwatch.GetTimestamp();

    public static double Micros(long from, long to) => (to - from) * 1e6 / Stopwatch.Frequency;
}

internal static partial class FrontiereClientHote
{
    /// <summary>Séquence de référence du plan 118 : session de pluie, deux adversaires, oiseaux, 600 images à 1/60 s, changement d'essai à l'image 300.</summary>
    internal static HoteReferenceScenarios.Sequence PlayHoteReference()
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-hote-"));
        Directory.CreateDirectory(userData);
        try
        {
            SteppedHost pace = new();
            HostOptions options = RainOptions(clientRoot, userData, pace, [VehicleId, VehicleId], HostBirdDensity.Normal);
            using GameHost host = GameHost.Create(options);
            host.Compose();
            RainSetup(host);
            ProbeClient client = new(host.Info);
            using SteppedHost running = pace.Start(host);
            var fields = HoteReferenceScenarios.FieldsOf();
            List<ulong[]> hashes = [];
            List<double> tickMicros = [];
            long tickBytes = 0, sampleBytes = 0;
            int measured = 0;
            FrameView view = default;
            for (int i = 0; i < HoteReferenceScenarios.Frames; i++)
            {
                if (i == HoteReferenceScenarios.ResetFrame) host.Commands.Send(HostAction.ResetAttempt);
                long a0 = GC.GetAllocatedBytesForCurrentThread();
                host.UpdateControls(Frame);
                long a1 = GC.GetAllocatedBytesForCurrentThread();
                long t0 = HoteReferenceBench.Now();
                host.Tick(Frame, ref view);
                long t1 = HoteReferenceBench.Now();
                long a2 = GC.GetAllocatedBytesForCurrentThread();
                client.Apply(in view, host.Buffers, host.Events);
                if (i >= 30)
                {
                    tickMicros.Add(HoteReferenceBench.Micros(t0, t1));
                    sampleBytes += a1 - a0;
                    tickBytes += a2 - a1;
                    measured++;
                }
                hashes.Add(HoteReferenceScenarios.Fingerprint(fields, in view));
                pace.Advance(Frame);
            }
            return HoteReferenceScenarios.Summarize(fields, hashes, tickMicros, tickBytes, sampleBytes, measured);
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
