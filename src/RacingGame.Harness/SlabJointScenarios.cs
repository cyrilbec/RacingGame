using RacingGame.Physics;
using System.Numerics;
using System.Text.Json;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Champ de joints de dalles : valeurs de référence du contrat, bornes de lecture, allocation.</summary>
public static class SlabJointScenarios
{
    private const float A = .10f, W = .12f;

    public static void Profil()
    {
        // Joint droit de longueur 10 le long de -Y : tangente (0,-1), normale (1,0). Position (d ; t).
        SlabJointField field = Field(.004f, 2f);
        Vector2 n = new(1f, 0f), across = new(0f, 1f);

        Case(field, "d -0,2", new(-.2f, 5f), n, A, W, 0f, 0f);
        Case(field, "d 0", new(0f, 5f), n, A, W, 0.0019500f, 0.019000f);
        Case(field, "d 0,15", new(.15f, 5f), n, A, W, 0.0037000f, -0.002000f);
        Case(field, "d 1,0", new(1f, 5f), n, A, W, 0.0020000f, -0.002000f);
        Case(field, "d 2,5", new(2.5f, 5f), n, A, W, 0f, 0f);
        Case(field, "a = w = 0, d 1,0", new(1f, 5f), n, 0f, 0f, 0.0020000f, -0.002000f);
        Case(field, "cap ⟂ n, d 0", new(0f, 5f), across, A, W, 0.0019400f, 0.015667f);
        Case(field, "d 1,0, t 0,15", new(1f, 9.85f), n, A, W, 0.0010000f, -0.001000f);
        Case(Field(-.004f, 2f), "Δ -0,004, d 1,0", new(1f, 5f), n, A, W, -0.0020000f, 0.002000f);

        Require(!field.TrySample(new(1f, 10.5f), n, A, W, out _), "hors de [0 ; Len] : rien attendu.");
        Require(!field.TrySample(new(1f, -.5f), n, A, W, out _), "avant t = 0 : rien attendu.");

        // Plusieurs joints : somme des hauteurs.
        SlabsDefinition two = new(1, 2f, [Joint("a", .004f), Joint("b", .004f)]);
        Require(new SlabJointField(two).TrySample(new(1f, 5f), n, A, W, out SlabJointSample sum) &&
            MathF.Abs(sum.HeightMeters - .004f) <= 1e-6f, $"deux joints superposés : hauteur {sum.HeightMeters:F7} (0,004 attendu).");
    }

    public static void Lecture()
    {
        Refused("relaxMeters 0,4", 0.4f, .004f, Points());
        Refused("relaxMeters 5,1", 5.1f, .004f, Points());
        Refused("relaxMeters NaN", float.NaN, .004f, Points());
        Refused("marche 0,021", 2f, .021f, Points());
        Refused("marche -0,021", 2f, -.021f, Points());
        Refused("marche infinie", 2f, float.PositiveInfinity, Points());
        Refused("un seul point", 2f, .004f, [[0f, 0f]]);
        Refused("points espacés de plus de 1 m", 2f, .004f, [[0f, 0f], [0f, -1.5f]]);
        Refused("point non fini", 2f, .004f, [[0f, 0f], [float.NaN, -1f]]);
        Refused("longueur nulle", 2f, .004f, [[0f, 0f], [0f, 0f]]);
        _ = new SlabJointField(new(1, .5f, [Joint("min", .02f)]));
        _ = new SlabJointField(new(1, 5f, [Joint("max", -.02f)]));
    }

    /// <summary>Paquet Sebring : champ chargé, et à chaque joint un contact au milieu et une réponse au pied du joint (|hauteur| ou pente non nuls).</summary>
    public static void Sebring(string stagesDirectory)
    {
        string directory = Path.Combine(stagesDirectory, "sebring");
        Stream Open(string name) => File.OpenRead(Path.Combine(directory, name));
        StageSetup stage = StagePackage.Read(Open).Load(Open);
        SlabJointField? field = stage.Terrain.SlabJoints;
        Require(field is not null, "Sebring : champ de joints attendu.");
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Path.Combine(directory, "slabs.json")));
        JsonElement joints = json.RootElement.GetProperty("joints");
        Require(joints.GetArrayLength() >= 50, "Sebring : au moins 50 joints attendus.");
        foreach (JsonElement joint in joints.EnumerateArray())
        {
            JsonElement points = joint.GetProperty("points");
            int middle = (points.GetArrayLength() - 1) / 2;
            Vector2 a = new(points[middle][0].GetSingle(), points[middle][1].GetSingle());
            Vector2 q = new(points[middle + 1][0].GetSingle(), points[middle + 1][1].GetSingle());
            Vector2 p = (a + q) / 2f, t = Vector2.Normalize(q - a), n = new(-t.Y, t.X); // milieu d'un segment, hors sommet
            string id = joint.GetProperty("id").GetString()!;
            Require(stage.Terrain.TryQuery(new Vector3(p, 1000f), out _), $"Sebring {id} : pas de contact au milieu du joint {p}.");
            // Cap le long de la normale, point juste devant le joint : la hauteur vaut environ Δ.
            Require(field!.TrySample(p + n * .05f, n, .10f, .12f, out SlabJointSample s) && (MathF.Abs(s.HeightMeters) > 1e-4f || s.SlopeXY != Vector2.Zero),
                $"Sebring {id} : aucune réponse du champ en {p}.");
        }
    }

    public static void Allocation()
    {
        SlabJointField field = Field(.004f, 2f);
        Vector2 n = new(1f, 0f);
        long before = GC.GetAllocatedBytesForCurrentThread();
        float sink = 0;
        for (int i = 0; i < 10_000; i++)
            if (field.TrySample(new(.001f * (i % 1500), 1f + i * .0008f), n, A, W, out SlabJointSample s)) sink += s.HeightMeters + s.SlopeXY.X;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0 && sink != 0, $"10 000 requêtes : {allocated} octets alloués (0 attendu).");
    }

    private static void Case(SlabJointField field, string label, Vector2 position, Vector2 heading, float a, float w, float height, float slope)
    {
        bool hit = field.TrySample(position, heading, a, w, out SlabJointSample s);
        if (height == 0f && slope == 0f && !hit) return;
        Require(hit, $"{label} : échantillon attendu.");
        Require(MathF.Abs(s.HeightMeters - height) <= 1e-6f, $"{label} : hauteur {s.HeightMeters:F7} (attendu {height:F7}).");
        Require(MathF.Abs(s.SlopeXY.X - slope) <= 1e-5f && MathF.Abs(s.SlopeXY.Y) <= 1e-6f, $"{label} : pente {s.SlopeXY} (attendu {slope:F6}).");
    }

    private static void Refused(string label, float relax, float step, float[][] points)
    {
        try { _ = new SlabJointField(new(1, relax, [new("test", step, points)])); }
        catch (InvalidDataException) { return; }
        throw new InvalidOperationException($"dalles : {label} accepté, InvalidDataException attendue.");
    }

    private static SlabJointField Field(float step, float relax) => new(new(1, relax, [Joint("test", step)]));

    private static SlabJointDefinition Joint(string id, float step) => new(id, step, Points());

    private static float[][] Points()
    {
        List<float[]> points = [];
        for (int y = 10; y >= 0; y--) points.Add([0f, y]);
        return [.. points];
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"dalles : {message}");
    }
}
