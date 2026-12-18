using System.Numerics;
using System.Text;
using System.Text.Json;
using RacingGame.Frontend.Content;
using RacingGame.Frontend.Scene;
using Xunit;

namespace RacingGame.Frontend.Tests;

/// <summary>Zones d'herbe calculées par le cœur (<see cref="GrassZoneGrid"/>) et lecture des maillages d'un GLB (<see cref="GlbMeshes"/>).</summary>
public sealed class GrassZoneGridTests
{
    private const float Step = 0.5f, Reach = 0.75f;

    /// <summary>Carré d'herbe plat (0 à 12 m, y = 1) en deux triangles, UV = position / 12.</summary>
    private static GrassZoneGrid Square(float y = 1f)
    {
        GrassZoneGrid grid = new(GrassLayout.Default, ["herbe"]);
        Vector3 a = new(0f, y, 0f), b = new(12f, y, 0f), c = new(12f, y, 12f), d = new(0f, y, 12f);
        grid.AddGrass(a, b, c, new(0f, 0f), new(1f, 0f), new(1f, 1f), 0);
        grid.AddGrass(a, c, d, new(0f, 0f), new(1f, 1f), new(0f, 1f), 0);
        return grid;
    }

    /// <summary>Valeurs du point (i, j) de la zone de la cellule : sol (hauteur, U, V, bord d'herbe), bord de vibreur, matériau.</summary>
    private static (float Height, float U, float V, float Grass, float Kerb, float Material) At(GrassZoneSet set, int cellX, int cellZ, int i, int j)
    {
        int tile = Array.FindIndex(set.Zones, z => z.CellX == cellX && z.CellZ == cellZ);
        Assert.True(tile >= 0, $"zone ({cellX}, {cellZ}) absente");
        int width = set.Columns * set.Side;
        long texel = (long)(tile / set.Columns * set.Side + j) * width + tile % set.Columns * set.Side + i;
        return (set.Ground[texel * 4], set.Ground[texel * 4 + 1], set.Ground[texel * 4 + 2], set.Ground[texel * 4 + 3], set.Edges[texel * 2], set.Edges[texel * 2 + 1]);
    }

    [Fact(DisplayName = "herbe : zones d'un carré (hauteur, UV, bord exact, diagonale intérieure sans bord, ordre et atlas)")]
    public void Carre()
    {
        GrassZoneSet set = Square().Build(cancel: TestContext.Current.CancellationToken);
        Assert.Equal(GrassZoneGrid.Side, set.Side);
        Assert.Equal(["herbe"], set.Materials);
        // Zones triées (z, x) ; les pavés voisins dont un bord touche l'herbe en font partie.
        Assert.Equal(set.Zones.OrderBy(z => z.CellZ).ThenBy(z => z.CellX), set.Zones);
        Assert.Contains(set.Zones, z => z is { CellX: 0, CellZ: 0 });
        Assert.Contains(set.Zones, z => z is { CellX: 1, CellZ: 1 });
        Assert.True(set.Zones.Length <= set.Columns);
        Assert.Equal(1, set.Rows);
        Assert.True(set.Ground.Length >= set.Rows * set.Side * set.Columns * set.Side * 4);

        (float height, float u, float v, float grass, float kerb, float material) = At(set, 0, 0, 6, 6);
        Assert.Equal(1f, height, 4);
        Assert.Equal(0.25f, u, 4);
        Assert.Equal(0.25f, v, 4);
        Assert.Equal(Reach, grass, 4);
        Assert.Equal(-Reach, kerb, 4);
        Assert.Equal(0f, material);
        // Point sur la diagonale commune aux deux triangles : aucun bord.
        Assert.Equal(Reach, At(set, 0, 0, 3, 3).Grass, 4);
        // Bord de l'herbe (x = 0) : distance nulle ; à 0,5 m dedans : 0,5 ; à 0,5 m dehors (pavé voisin) : -0,5.
        Assert.Equal(0f, At(set, 0, 0, 0, 6).Grass, 4);
        Assert.Equal(Step, At(set, 0, 0, 1, 6).Grass, 4);
        Assert.Equal(-Step, At(set, -1, 0, 11, 6).Grass, 4);
        Assert.Equal(1f, At(set, -1, 0, 11, 6).Height, 4);
        // Zone de bord : ses matériaux et ses hauteurs.
        GrassZone corner = set.Zones.Single(z => z is { CellX: 0, CellZ: 0 });
        Assert.Equal([0], set.ZoneMaterials.AsSpan(corner.FirstMaterial, corner.MaterialCount).ToArray());
        Assert.Equal(1f, corner.Low, 4);
        Assert.Equal(1f, corner.High, 4);
    }

    [Fact(DisplayName = "herbe : vibreur posé sur l'herbe (distance signée), vibreur trop haut ignoré, triangle d'herbe le plus haut retenu")]
    public void VibreurEtSuperposition()
    {
        GrassZoneGrid grid = Square();
        // Bande de vibreur de x = 4 à 5 m, posée sur l'herbe ; une autre, 2 m au-dessus, de x = 8 à 9 m, ne compte pas.
        grid.AddCover(new(4f, 1.01f, 0f), new(5f, 1.01f, 0f), new(5f, 1.01f, 12f));
        grid.AddCover(new(4f, 1.01f, 0f), new(5f, 1.01f, 12f), new(4f, 1.01f, 12f));
        grid.AddCover(new(8f, 3f, 0f), new(9f, 3f, 0f), new(9f, 3f, 12f));
        grid.AddCover(new(8f, 3f, 0f), new(9f, 3f, 12f), new(8f, 3f, 12f));
        // Herbe plus haute au-dessus du coin (0 à 2 m) : son sol l'emporte.
        grid.AddGrass(new(0f, 2f, 0f), new(2f, 2f, 0f), new(0f, 2f, 2f), default, default, default, 0);
        GrassZoneSet set = grid.Build(cancel: TestContext.Current.CancellationToken);
        Assert.Equal(Step, At(set, 0, 0, 9, 6).Kerb, 4);
        Assert.Equal(-Step, At(set, 0, 0, 7, 6).Kerb, 4);
        Assert.Equal(-Reach, At(set, 0, 0, 5, 6).Kerb, 4);
        Assert.Equal(-Reach, At(set, 1, 0, 5, 6).Kerb, 4);
        Assert.Equal(2f, At(set, 0, 0, 1, 1).Height, 4);
        Assert.Equal(1f, At(set, 0, 0, 6, 6).Height, 4);
    }

    [Fact(DisplayName = "herbe : zones identiques quel que soit le nombre de fils, triangle pentu écarté")]
    public void Determinisme()
    {
        GrassZoneGrid one = Square(), many = Square();
        foreach (GrassZoneGrid grid in new[] { one, many })
        {
            for (int n = 0; n < 40; n++)
            {
                float x = 20f + n * 3.7f, z = -15f + n * 1.3f, y = 0.1f * n;
                grid.AddGrass(new(x, y, z), new(x + 5f, y + 0.4f, z), new(x, y, z + 4f), new(n, 0f), new(n + 1f, 0f), new(n, 1f), 0);
            }
            grid.AddCover(new(22f, 0.01f, -14f), new(30f, 0.01f, -14f), new(22f, 0.01f, -6f));
            // Mur vertical : jamais d'herbe.
            grid.AddGrass(new(-30f, 0f, -30f), new(-24f, 0f, -30f), new(-30f, 5f, -30f), default, default, default, 0);
        }
        GrassZoneSet a = one.Build(1, TestContext.Current.CancellationToken), b = many.Build(4, TestContext.Current.CancellationToken);
        Assert.Equal(a.Zones, b.Zones);
        Assert.Equal(a.ZoneMaterials, b.ZoneMaterials);
        Assert.True(a.Ground.AsSpan().SequenceEqual(b.Ground));
        Assert.True(a.Edges.AsSpan().SequenceEqual(b.Edges));
        Assert.DoesNotContain(a.Zones, z => z.CellX < -3);
    }

    [Fact(DisplayName = "herbe : sans triangle d'herbe, aucune zone")]
    public void Vide()
    {
        GrassZoneGrid grid = new(GrassLayout.Default, ["herbe"]);
        grid.AddCover(new(0f, 0f, 0f), new(1f, 0f, 0f), new(0f, 0f, 1f));
        GrassZoneSet set = grid.Build(cancel: TestContext.Current.CancellationToken);
        Assert.Empty(set.Zones);
        Assert.Empty(set.Ground);
    }

    [Fact(DisplayName = "GLB : primitives retenues par matériau, matrices des nœuds composées (TRS et matrice), indices et UV lus")]
    public void LectureGlb()
    {
        float[] positions = [0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f];
        float[] uvs = [0f, 0f, 1f, 0f, 0f, 1f];
        ushort[] indices = [0, 1, 2];
        byte[] bin = [.. MemoryMarshalBytes(positions), .. MemoryMarshalBytes(uvs), .. indices.SelectMany(BitConverter.GetBytes), 0, 0];
        var json = new
        {
            asset = new { version = "2.0" },
            scene = 0,
            scenes = new[] { new { nodes = new[] { 0, 3 } } },
            nodes = new object[]
            {
                new { name = "racine", translation = new[] { 10f, 0f, 0f }, children = new[] { 1, 2 } },
                new { name = "herbe", mesh = 0, scale = new[] { 2f, 2f, 2f } },
                new { name = "vibreur", mesh = 1, matrix = new[] { 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 5f, 0f, 1f } },
                new { name = "autre", mesh = 2 },
            },
            meshes = new object[]
            {
                new { primitives = new[] { new { attributes = new { POSITION = 0, TEXCOORD_0 = 1 }, indices = 2, material = 0 } } },
                new { primitives = new[] { new { attributes = new { POSITION = 0 }, material = 1 } } },
                new { primitives = new[] { new { attributes = new { POSITION = 0 }, material = 2 } } },
            },
            materials = new object[] { new { name = "herbe" }, new { name = "vibreur", alphaMode = "MASK" }, new { name = "autre" } },
            buffers = new[] { new { byteLength = bin.Length } },
            bufferViews = new[]
            {
                new { buffer = 0, byteOffset = 0, byteLength = 36 },
                new { buffer = 0, byteOffset = 36, byteLength = 24 },
                new { buffer = 0, byteOffset = 60, byteLength = 6 },
            },
            accessors = new object[]
            {
                new { bufferView = 0, componentType = 5126, count = 3, type = "VEC3" },
                new { bufferView = 1, componentType = 5126, count = 3, type = "VEC2" },
                new { bufferView = 2, componentType = 5123, count = 3, type = "SCALAR" },
            },
        };
        MemoryStore store = new("piste.glb", Glb(JsonSerializer.SerializeToUtf8Bytes(json), bin));
        using GlbMeshes glb = GlbMeshes.Open(store, "piste.glb")!;
        Assert.Equal(new (string, string)[] { ("herbe", "OPAQUE"), ("vibreur", "MASK"), ("autre", "OPAQUE") }, glb.Materials());
        GlbMeshes.Primitive[] primitives = [.. glb.Primitives((m, _) => m != 2)];
        Assert.Equal(["herbe", "vibreur"], primitives.Select(p => p.Node));
        GlbMeshes.Primitive grass = primitives[0], kerb = primitives[1];
        Assert.Equal(new Vector3(12f, 0f, 0f), Vector3.Transform(new Vector3(1f, 0f, 0f), grass.World));
        Assert.Equal(new Vector3(11f, 5f, 0f), Vector3.Transform(new Vector3(1f, 0f, 0f), kerb.World));
        Assert.Equal(uvs, grass.Uvs);
        Assert.Equal([0, 1, 2], grass.Indices!);
        Assert.Null(kerb.Uvs);
        Assert.Null(kerb.Indices);
        Assert.Null(GlbMeshes.Open(store, "absent.glb"));
    }

    private static byte[] MemoryMarshalBytes(float[] values) => [.. values.SelectMany(BitConverter.GetBytes)];

    private static byte[] Glb(byte[] json, byte[] bin)
    {
        int jsonLength = (json.Length + 3) & ~3, binLength = (bin.Length + 3) & ~3;
        using MemoryStream stream = new();
        using BinaryWriter writer = new(stream);
        writer.Write(0x46546C67u);
        writer.Write(2u);
        writer.Write((uint)(12 + 8 + jsonLength + 8 + binLength));
        writer.Write((uint)jsonLength);
        writer.Write(0x4E4F534Au);
        writer.Write(json);
        for (int i = json.Length; i < jsonLength; i++) writer.Write((byte)' ');
        writer.Write((uint)binLength);
        writer.Write(0x004E4942u);
        writer.Write(bin);
        for (int i = bin.Length; i < binLength; i++) writer.Write((byte)0);
        writer.Flush();
        return stream.ToArray();
    }

    private sealed class MemoryStore(string path, byte[] data) : IContentStore
    {
        public bool FileExists(string p) => p == path;
        public Stream OpenRead(string p) => p == path ? new MemoryStream(data, writable: false) : throw new FileNotFoundException(p);
        public IReadOnlyList<string> ListDirectories(string p) => [];
    }
}
