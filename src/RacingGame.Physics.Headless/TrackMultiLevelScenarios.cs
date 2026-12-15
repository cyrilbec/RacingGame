using System.Numerics;
using RacingGame.Physics.Track;

namespace RacingGame.Physics.Headless;

/// <summary>Requête de sol sur des surfaces superposées : pont, vibreur posé sur l'asphalte.</summary>
internal static class TrackMultiLevelScenarios
{
    public static void Verify()
    {
        var triangles = new List<TrackTriangle>();
        AddGrid(triangles, 0f, 0f, 24f, 24f, 0f, 6, SurfaceMaterialId.Asphalt);           // niveau bas, 0 m
        AddGrid(triangles, 8f, 8f, 16f, 16f, 6f, 3, SurfaceMaterialId.Grass);             // tablier, 6 m
        AddGrid(triangles, 0f, 0f, 4f, 4f, .1f, 2, SurfaceMaterialId.Curb);               // vibreur à 10 cm, indices postérieurs
        Span<int> slots = stackalloc int[512];
        foreach (bool prefer in new[] { false, true })
        {
            var q = new FlatBvhTrackQuery([.. triangles], default, copyTriangles: false, preferEarlierTriangles: prefer);
            Vector3 under = new(12f, 12f, .3f), onBridge = new(12f, 12f, 6.3f), between = new(12f, 12f, 3f), away = new(2f, 20f, .3f);
            Require(q.TryQuery(in under, out TrackSurfaceSample a) && MathF.Abs(a.HeightMeters) < 1e-4f, "roue sous le pont : niveau bas");
            Require(q.TryQuery(in onBridge, out TrackSurfaceSample b) && MathF.Abs(b.HeightMeters - 6f) < 1e-4f &&
                b.MaterialId == SurfaceMaterialId.Grass, "roue sur le pont : niveau haut");
            Require(q.TryQuery(in between, out TrackSurfaceSample m) && MathF.Abs(m.HeightMeters) < 1e-4f, "point à 3 m : niveau bas");
            Vector3 below = new(12f, 12f, -5f);
            Require(q.TryQuery(in below, out TrackSurfaceSample c) && MathF.Abs(c.HeightMeters) < 1e-4f,
                "point sous tout : surface la plus basse au-dessus");
            Require(q.TryQuery(in away, out TrackSurfaceSample d) && MathF.Abs(d.HeightMeters) < 1e-4f, "hors du pont");
            // Vibreur 10 cm au-dessus de l'asphalte : même surface, ordre historique (premier trouvé, ou plus petit indice).
            Vector3 kerb = new(2f, 2f, .3f);
            Require(q.TryQuery(in kerb, out TrackSurfaceSample k), "vibreur sans réponse");
            SurfaceMaterialId expected = SurfaceMaterialId.Asphalt;
            Require(k.MaterialId == expected || !prefer, $"vibreur : plus petit indice attendu (prefer), obtenu {k.MaterialId}");

            int n = q.GatherRegion(new Vector2(10f, 10f), new Vector2(14f, 14f), slots, out float top);
            Require(n > 0 && top >= 6f, "région du pont : borne de hauteur");
            Require(q.TryQueryRegion(slots[..n], in under, out TrackSurfaceSample ra) && MathF.Abs(ra.HeightMeters) < 1e-4f &&
                q.TryQueryRegion(slots[..n], in onBridge, out TrackSurfaceSample rb) && MathF.Abs(rb.HeightMeters - 6f) < 1e-4f,
                "requête de région : mêmes niveaux que la requête directe");
        }
    }

    private static void AddGrid(List<TrackTriangle> list, float x0, float y0, float x1, float y1, float z, int cells, SurfaceMaterialId material)
    {
        for (int i = 0; i < cells; i++)
            for (int j = 0; j < cells; j++)
            {
                float xa = x0 + (x1 - x0) * i / cells, xb = x0 + (x1 - x0) * (i + 1) / cells;
                float ya = y0 + (y1 - y0) * j / cells, yb = y0 + (y1 - y0) * (j + 1) / cells;
                list.Add(new(new(xa, ya, z), new(xb, ya, z), new(xb, yb, z), material, 1f));
                list.Add(new(new(xa, ya, z), new(xb, yb, z), new(xa, yb, z), material, 1f));
            }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
