using System.IO.Compression;
using System.Numerics;
using RacingGame.Audio;

namespace RacingGame.Physics.Headless;

/// <summary>Acoustic field reading: layout, bilinear interpolation, material neighbourhood, absences, real Sebring file.</summary>
internal static class AcousticFieldScenarios
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static int _counter;
    internal const int W = 8, H = 8;

    internal static string Write(string version = "1", int sizeDelta = 0, Action<byte[]>? fill = null, float originX = 10f, float originY = -20f)
    {
        string dir = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName($"acoustic-field-{++_counter}-"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "acoustics.json"),
            $$"""{ "version": {{version}}, "cellSizeMeters": 2.0, "originX": {{originX.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "originY": {{originY.ToString(System.Globalization.CultureInfo.InvariantCulture)}}, "width": {{W}}, "height": {{H}}, "compression": "zlib", "layers": ["open","meanDist","meanHeight","cover","coverHeight","material"] }""");
        byte[] data = new byte[W * H * 6 + sizeDelta];
        Array.Fill(data, (byte)255, 0, W * H);                  // open
        Array.Fill(data, (byte)255, W * H, W * H);              // meanDist: none
        Array.Fill(data, (byte)255, 4 * W * H, W * H);          // coverHeight: none
        fill?.Invoke(data);
        using FileStream file = File.Create(Path.Combine(dir, "acoustics.bin"));
        using (ZLibStream z = new(file, CompressionLevel.Fastest)) z.Write(data);
        return dir;
    }

    private static Vector3 Center(int ix, int iy) => new(10f + (ix + .5f) * 2f, -20f + (iy + .5f) * 2f, 0f);

    public static void Verify()
    {
        List<string> log = [];
        string dir = Write(fill: d =>
        {
            int c = 3 * W + 3, n = 3 * W + 4;
            d[c] = 0; d[n] = 255 / 2 + 1;                      // open 0 and ~0.5
            d[W * H + c] = 20; d[W * H + n] = 40;              // meanDist 5 m, 10 m
            d[2 * W * H + c] = 16; d[2 * W * H + n] = 32;      // height 4 m, 8 m
            d[3 * W * H + c] = 255; d[3 * W * H + n] = 0;      // cover 1, 0
            d[4 * W * H + c] = 24;                             // coverHeight 6 m (neighbour: none)
            d[5 * W * H + 6 * W + 6] = (byte)ImpactMaterial.Armco;  // isolated material at (6,6)
            d[5 * W * H + 1 * W + 1] = (byte)ImpactMaterial.Tyres;
        });
        AcousticField? f = AcousticField.Load(dir, log.Add);
        Require(f is not null && f.Width == W && f.Height == H, "petit fichier : chargement");

        AcousticSample s = f!.Sample(Center(3, 3));
        Require(s.Open01 == 0f && MathF.Abs(s.MeanDistMeters - 5f) < 1e-4f && MathF.Abs(s.MeanHeightMeters - 4f) < 1e-4f
            && MathF.Abs(s.Cover01 - 1f) < 1e-4f && MathF.Abs(s.CoverHeightMeters - 6f) < 1e-4f, $"centre de cellule exact : {s}");
        Vector3 mid = (Center(3, 3) + Center(4, 3)) / 2f;
        AcousticSample m = f.Sample(mid), n = f.Sample(Center(4, 3));
        Require(MathF.Abs(m.Open01 - (s.Open01 + n.Open01) / 2f) < 1e-4f && MathF.Abs(m.MeanDistMeters - (s.MeanDistMeters + n.MeanDistMeters) / 2f) < 1e-4f
            && MathF.Abs(m.MeanHeightMeters - (s.MeanHeightMeters + n.MeanHeightMeters) / 2f) < 1e-4f
            && MathF.Abs(m.Cover01 - (s.Cover01 + n.Cover01) / 2f) < 1e-4f, "milieu de deux cellules = moyenne");
        Require(MathF.Abs(m.CoverHeightMeters - 6f) < 1e-4f, "hauteur de couverture : cellule sans couverture sans poids");
        Require(f.Sample(new Vector3(-500f, 0f, 0f)) == AcousticSample.Open && f.Sample(new Vector3(10f, 500f, 0f)) == AcousticSample.Open, "hors grille : ouvert");
        Require(AcousticSample.Open == new AcousticSample(1f, 40f, 0f, 0f, 0f), "ouvert = (1, 40, 0, 0, 0)");
        Require(f.Sample(new Vector3(10.01f, -19.99f, 0f)).Open01 > .99f, "coin de grille : ouvert (cellules du bord)");

        Require(f.MaterialAt(Center(6, 6)) == ImpactMaterial.Armco, "matière de la cellule");
        Require(f.MaterialAt(Center(5, 6)) == ImpactMaterial.Armco, "voisinage 3x3");
        Require(f.MaterialAt(Center(4, 6)) == ImpactMaterial.Armco, "voisinage 5x5");
        Require(f.MaterialAt(Center(3, 6)) == ImpactMaterial.None, "au-delà du 5x5 : None");
        Require(f.MaterialAt(new Vector3(-500f, 0f, 0f)) == ImpactMaterial.None, "matière hors grille : None");
        Require(f.MaterialAt(Center(2, 2)) == ImpactMaterial.Tyres, "plus proche non-None");

        string bad = Write(version: "2");
        List<string> badLog = [];
        Require(AcousticField.Load(bad, badLog.Add) is null && badLog.Count == 1, "version 2 : null avec un message");
        foreach (int delta in new[] { -5, 7 })
        {
            badLog.Clear();
            Require(AcousticField.Load(Write(sizeDelta: delta), badLog.Add) is null && badLog.Count == 1, $"taille fausse ({delta}) : null avec un message");
        }
        Require(AcousticField.Load(Path.Combine(dir, "absent"), log.Add) is null, "fichier absent : null");

        // Sebring réel.
        string sebring = Path.Combine(GameHostScenarios.FindClientRoot(), "stages", "sebring");
        AcousticField? real = AcousticField.Load(sebring, log.Add);
        Require(real is not null, "Sebring : acoustics.json/.bin chargés");
        const int Points = 100;
        Vector3[] axis = ReadAxis(sebring, Points);
        for (int pass = 0; pass < 2; pass++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            float acc = 0f;
            foreach (Vector3 p in axis)
            {
                AcousticSample r = real!.Sample(p);
                acc += r.Open01 + r.MeanDistMeters + r.MeanHeightMeters + r.Cover01 + r.CoverHeightMeters;
                acc += (int)real.MaterialAt(p);
                Require(float.IsFinite(r.Open01) && float.IsFinite(r.MeanDistMeters) && float.IsFinite(r.MeanHeightMeters)
                    && float.IsFinite(r.Cover01) && float.IsFinite(r.CoverHeightMeters), "Sebring : Sample fini");
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Require(float.IsFinite(acc), "Sebring : somme finie");
            if (pass == 1) Require(allocated == 0, $"Sebring : {allocated} octets alloués par Sample/MaterialAt");
        }
        Directory.Delete(dir, true);
        Directory.Delete(bad, true);
    }

    /// <summary>100 points régulièrement tirés de l'axe de route.json (x, y en ISO).</summary>
    private static Vector3[] ReadAxis(string stageDirectory, int count)
    {
        using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(stageDirectory, "route.json")));
        List<Vector3> all = [];
        foreach (System.Text.Json.JsonElement frame in doc.RootElement.GetProperty("frames").EnumerateArray())
        {
            System.Text.Json.JsonElement c = frame.GetProperty("center");
            all.Add(new Vector3(c.GetProperty("x").GetSingle(), c.GetProperty("y").GetSingle(), c.GetProperty("z").GetSingle()));
        }
        Require(all.Count >= count, "route.json : axe lisible");
        Vector3[] pick = new Vector3[count];
        for (int i = 0; i < count; i++) pick[i] = all[i * all.Count / count];
        return pick;
    }
}
