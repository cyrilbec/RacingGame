using System.Numerics;
using System.Text.Json;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>Champ de dents de vibreur : valeurs de référence du contrat, bornes, allocation et continuité.</summary>
internal static class KerbTeethScenarios
{
    public static void Verify()
    {
        KerbTeethField field = new([Strip(Straight(10f))]);
        Vector2 along = new(1f, 0f), across = new(0f, 1f);

        Case(field, new(1.50f, 0f), along, .10f, .12f, 0.0023460f, 0f);
        Case(field, new(1.575f, 0f), along, .10f, .12f, 0.0040000f, 0.034641f);
        Case(field, new(1.65f, 0f), along, .10f, .12f, 0.0056540f, 0f);
        Case(field, new(1.65f, 0f), along, 0f, 0f, 0.0080000f, 0f);
        Case(field, new(1.65f, .45f), along, .10f, .12f, 0.0028270f, 0f);
        Require(!field.TrySample(new(1.65f, .57f), along, .10f, .12f, out _), "d 0,57 : couverture nulle attendue.");
        Case(field, new(0.15f, 0f), along, .10f, .12f, 0.0028270f, 0f);
        Case(field, new(1.65f, 0f), across, .10f, .12f, 0.0049355f, 0f);
        Require(!field.TrySample(new(-0.5f, 0f), along, .10f, .12f, out _), "avant s = 0 : rien attendu.");
        Require(!field.TrySample(new(10.5f, 0f), along, .10f, .12f, out _), "après Len : rien attendu.");

        Refused("pas trop petit", s => s with { PitchMeters = .04f });
        Refused("pas trop grand", s => s with { PitchMeters = 2.1f });
        Refused("hauteur négative", s => s with { HeightMeters = -.001f });
        Refused("hauteur trop grande", s => s with { HeightMeters = .06f });
        Refused("demi-largeur nulle", s => s with { HalfWidthMeters = 0f });
        Refused("demi-largeur trop grande", s => s with { HalfWidthMeters = 3.1f });
        Refused("hauteur non finie", s => s with { HeightMeters = float.NaN });
        Refused("un seul point", s => s with { Points = [[0f, 0f]] });
        Refused("points espacés de plus de 1 m", s => s with { Points = [[0f, 0f], [1.5f, 0f]] });

        long before = GC.GetAllocatedBytesForCurrentThread();
        float sink = 0;
        for (int i = 0; i < 10_000; i++)
            if (field.TrySample(new(1f + i * 0.0007f, (i % 7) * .05f), along, .10f, .12f, out KerbTeethSample s)) sink += s.HeightMeters;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0 && sink > 0, $"10 000 requêtes : {allocated} octets alloués (0 attendu).");

        Curve();
    }

    /// <summary>Paquet Sebring : champ chargé, et en chaque milieu de bande un contact et une couverture d'au moins 0,9.</summary>
    public static void Sebring(string stagesDirectory) => Package(stagesDirectory, "sebring", "Sebring");

    /// <summary>Paquet Long Beach : mêmes contrôles que Sebring, plus pas 0,30 m, hauteur 6 mm et coude entre points sous 3°.</summary>
    public static void LongBeach(string stagesDirectory)
    {
        Package(stagesDirectory, "long_beach", "Long Beach");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(stagesDirectory, "long_beach", "kerbs.json")));
        foreach (JsonElement strip in json.RootElement.GetProperty("strips").EnumerateArray())
        {
            string id = strip.GetProperty("id").GetString()!;
            Require(strip.GetProperty("pitchMeters").GetSingle() == .30f && strip.GetProperty("heightMeters").GetSingle() == .006f,
                $"Long Beach {id} : pas 0,30 m et hauteur 0,006 m attendus.");
            Vector2[] points = [.. strip.GetProperty("points").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle()))];
            for (int i = 2; i < points.Length; i++)
            {
                Vector2 a = points[i - 1] - points[i - 2], b = points[i] - points[i - 1];
                float turn = MathF.Abs(MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b))) * 180f / MathF.PI;
                Require(turn < 3f, $"Long Beach {id} : coude de {turn:F2}° au point {i - 1} (< 3° attendu).");
            }
        }
    }

    /// <summary>Paquet Road Atlanta : mêmes contrôles que Sebring, plus pas 0,30 m, hauteur 6 mm et coude entre points sous 3°.</summary>
    public static void RoadAtlanta(string stagesDirectory)
    {
        Package(stagesDirectory, "road_atlanta", "Road Atlanta");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(stagesDirectory, "road_atlanta", "kerbs.json")));
        foreach (JsonElement strip in json.RootElement.GetProperty("strips").EnumerateArray())
        {
            string id = strip.GetProperty("id").GetString()!;
            Require(strip.GetProperty("pitchMeters").GetSingle() == .30f && strip.GetProperty("heightMeters").GetSingle() == .006f,
                $"Road Atlanta {id} : pas 0,30 m et hauteur 0,006 m attendus.");
            Vector2[] points = [.. strip.GetProperty("points").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle()))];
            for (int i = 2; i < points.Length; i++)
            {
                Vector2 a = points[i - 1] - points[i - 2], b = points[i] - points[i - 1];
                float turn = MathF.Abs(MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b))) * 180f / MathF.PI;
                Require(turn < 3f, $"Road Atlanta {id} : coude de {turn:F2}° au point {i - 1} (< 3° attendu).");
            }
        }
    }

    /// <summary>Paquet Daytona : mêmes contrôles que Sebring, plus pas 0,30 m, hauteur 6 mm et coude entre points sous 3°.</summary>
    public static void Daytona(string stagesDirectory)
    {
        Package(stagesDirectory, "daytona", "Daytona");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(stagesDirectory, "daytona", "kerbs.json")));
        foreach (JsonElement strip in json.RootElement.GetProperty("strips").EnumerateArray())
        {
            string id = strip.GetProperty("id").GetString()!;
            Require(strip.GetProperty("pitchMeters").GetSingle() == .30f && strip.GetProperty("heightMeters").GetSingle() == .006f,
                $"Daytona {id} : pas 0,30 m et hauteur 0,006 m attendus.");
            Vector2[] points = [.. strip.GetProperty("points").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle()))];
            for (int i = 2; i < points.Length; i++)
            {
                Vector2 a = points[i - 1] - points[i - 2], b = points[i] - points[i - 1];
                float turn = MathF.Abs(MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b))) * 180f / MathF.PI;
                Require(turn < 3f, $"Daytona {id} : coude de {turn:F2}° au point {i - 1} (< 3° attendu).");
            }
        }
    }

    /// <summary>Paquet Imola : mêmes contrôles que Daytona (pas 0,30 m, hauteur 6 mm, coude sous 3°).</summary>
    public static void Imola(string stagesDirectory)
    {
        Package(stagesDirectory, "imola_2024", "Imola");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(stagesDirectory, "imola_2024", "kerbs.json")));
        foreach (JsonElement strip in json.RootElement.GetProperty("strips").EnumerateArray())
        {
            string id = strip.GetProperty("id").GetString()!;
            Require(strip.GetProperty("pitchMeters").GetSingle() == .30f && strip.GetProperty("heightMeters").GetSingle() == .006f,
                $"Imola {id} : pas 0,30 m et hauteur 0,006 m attendus.");
            Vector2[] points = [.. strip.GetProperty("points").EnumerateArray().Select(p => new Vector2(p[0].GetSingle(), p[1].GetSingle()))];
            for (int i = 2; i < points.Length; i++)
            {
                Vector2 a = points[i - 1] - points[i - 2], b = points[i] - points[i - 1];
                float turn = MathF.Abs(MathF.Atan2(a.X * b.Y - a.Y * b.X, Vector2.Dot(a, b))) * 180f / MathF.PI;
                Require(turn < 3f, $"Imola {id} : coude de {turn:F2}° au point {i - 1} (< 3° attendu).");
            }
        }
    }

    private static void Package(string stagesDirectory, string stageId, string label)
    {
        string directory = Path.Combine(stagesDirectory, stageId);
        Stream Open(string name) => File.OpenRead(Path.Combine(directory, name));
        StageSetup stage = StagePackage.Read(Open).Load(Open);
        KerbTeethField? field = stage.Terrain.KerbTeeth;
        Require(field is not null, $"{label} : champ de dents attendu.");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "kerbs.json")));
        JsonElement strips = json.RootElement.GetProperty("strips");
        Require(strips.GetArrayLength() > 0, $"{label} : au moins une bande attendue.");
        foreach (JsonElement strip in strips.EnumerateArray())
        {
            JsonElement points = strip.GetProperty("points");
            int middle = points.GetArrayLength() / 2;
            Vector2 p = new(points[middle][0].GetSingle(), points[middle][1].GetSingle());
            Vector2 q = new(points[middle + 1][0].GetSingle(), points[middle + 1][1].GetSingle());
            string id = strip.GetProperty("id").GetString()!;
            Require(stage.Terrain.TryQuery(new Vector3(p, 1000f), out _), $"{label} {id} : pas de contact au milieu de bande {p}.");
            Require(field!.TrySample(p, Vector2.Normalize(q - p), .10f, .12f, out KerbTeethSample s) && s.Coverage >= .9f,
                $"{label} {id} : couverture au milieu {p} sous 0,9.");
        }
    }

    private static void Curve()
    {
        // Bande avec un coude de 3° (courbe à ~19 m de rayon, points tous les mètres) en (5 ; 0).
        List<float[]> points = [];
        for (int i = 0; i <= 5; i++) points.Add([i, 0f]);
        Vector2 dir = new(MathF.Cos(3f * MathF.PI / 180f), MathF.Sin(3f * MathF.PI / 180f));
        for (int i = 1; i <= 5; i++) points.Add([5f + dir.X * i, dir.Y * i]);
        KerbTeethField field = new([Strip([.. points])]);
        Vector2 heading = new(1f, 0f);
        foreach (float offsetY in new[] { 0f, .1f, -.1f })
        {
            float previous = float.NaN, worst = 0;
            for (float x = 3.5f; x < 6.5f; x += .01f)
            {
                // Chemin parallèle à l'axe d'entrée, décalé de offsetY : traverse la bissectrice du coude.
                float height = field.TrySample(new(x, offsetY), heading, .10f, .12f, out KerbTeethSample s) ? s.HeightMeters : 0f;
                if (!float.IsNaN(previous)) worst = MathF.Max(worst, MathF.Abs(height - previous));
                previous = height;
            }
            Require(worst < .0005f, $"coude, décalage {offsetY} m : écart {worst * 1000f:F3} mm pour 1 cm (< 0,5 mm attendu).");
        }
    }

    private static void Case(KerbTeethField field, Vector2 position, Vector2 heading, float a, float w, float height, float slope)
    {
        Require(field.TrySample(position, heading, a, w, out KerbTeethSample s), $"{position} : échantillon attendu.");
        Require(MathF.Abs(s.HeightMeters - height) <= 1e-6f, $"{position} cap {heading} : hauteur {s.HeightMeters:F7} (attendu {height:F7}).");
        Require(MathF.Abs(s.Slope - slope) <= 1e-5f, $"{position} cap {heading} : pente {s.Slope:F6} (attendu {slope:F6}).");
    }

    private static void Refused(string label, Func<KerbStripDefinition, KerbStripDefinition> change)
    {
        try { _ = new KerbTeethField([change(Strip(Straight(10f)))]); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException($"dents : {label} accepté, InvalidDataException attendue.");
    }

    private static float[][] Straight(float length)
    {
        List<float[]> points = [];
        for (float x = 0; x < length; x += 1f) points.Add([x, 0f]);
        points.Add([length, 0f]);
        return [.. points];
    }

    private static KerbStripDefinition Strip(float[][] points) => new("test", .45f, .30f, .008f, 0f, points);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"dents : {message}");
    }
}
