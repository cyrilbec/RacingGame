using static RacingGame.Harness.FrontiereClientScenarios;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using RacingGame.Host;

namespace RacingGame.Physics.Headless;

/// <summary>
/// « hôte : vue rejouée identique » (plan 118) : une session factice rejouée (Sebring, deux adversaires, pluie, oiseaux, changement d'essai
/// à l'image 300) dont l'empreinte de chaque champ de premier niveau de <see cref="FrameView"/>, image par image, égale le fichier de
/// référence capturé sur l'hôte avant la modularisation. La référence, le masque et la séquence ne changent plus après le prompt 01.
/// </summary>
internal static class HoteReferenceVerify
{
    /// <summary>Champs écartés de la comparaison, constitués en jouant deux fois la séquence (chaque entrée avec sa raison).</summary>
    private static readonly Dictionary<string, string> Masked = new()
    {
        ["Ffb"] = "cadences et mesures de la boucle FFB lues sur l'horloge réelle du travailleur (359 images sur 600 diffèrent entre deux passages)",
        ["Scatter"] = "billes et débris de bord de piste : diffèrent entre deux passages à partir de l'image 463 (137 images ; cause non élucidée, sans doute un calcul asynchrone)",
    };

    public static void Verify()
    {
        HoteReferenceScenarios.Sequence run = FrontiereClientHote.PlayHoteReference();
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
        if (lines.Length != HoteReferenceScenarios.Frames) throw new InvalidOperationException($"référence de {lines.Length} images, attendu {HoteReferenceScenarios.Frames}");
        for (int frame = 0; frame < HoteReferenceScenarios.Frames; frame++)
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

    private static void Write(string path, HoteReferenceScenarios.Sequence run)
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
        for (int frame = 0; frame < HoteReferenceScenarios.Frames; frame++)
        {
            text.Append(frame.ToString(CultureInfo.InvariantCulture));
            for (int f = 0; f < run.Names.Length; f++) text.Append(' ').Append(run.Names[f]).Append('=').Append(run.Hashes[frame][f].ToString("x16", CultureInfo.InvariantCulture));
            text.Append('\n');
        }
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text.ToString());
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
