using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// Billes et débris instanciés : de vrais grains posés sur la route. L'hôte calcule tout (positions, tailles, teintes : pavés de 8 m autour du véhicule,
/// <c>FrameView.Scatter</c> et <c>IHostBuffers.ScatterBlob</c>) ; ce nœud n'instancie que : un <see cref="MultiMeshInstance3D"/> par pavé et par sorte, construits à l'assemblage (pile préparée selon le rayon de l'hôte) puis recyclés,
/// rechargés seulement quand l'empreinte du pavé change. Aucun tirage ni index de triangles ici. Calque exclu des rétroviseurs, comme <see cref="GrassBlades"/>.
/// </summary>
internal sealed partial class RoadScatter : Node3D
{
    internal const uint RenderLayer = GrassBlades.RenderLayer;

    // Format du contenu : voir ScatterPublisher (Host/Presentation).
    private const int HeaderBytes = 32, ChunkBytes = 48, MarbleFloats = 12, DebrisFloats = 16;
    /// <summary>Instances par pavé et par sorte (plafond de l'hôte).</summary>
    private const int MarbleCapacity = 6144, DebrisCapacity = 4608;
    /// <summary>Pavé de l'hôte (m) et plafond de pavés publiés (<c>ScatterPublisher</c>) ; images où les nœuds préparés restent visibles pour compiler leurs pipelines.</summary>
    private const float ChunkMeters = 8f;
    private const int MaxChunks = 64, WarmUpFrames = 3;

    private sealed class Slot
    {
        public required MultiMeshInstance3D Marbles, Debris;
        public int Chunk = -1, MarbleCount, DebrisCount;
        public ulong Hash;
    }

    private readonly Dictionary<int, Slot> _live = [];
    private readonly Stack<Slot> _pool = new();
    private readonly List<int> _gone = [];
    private readonly HashSet<int> _seen = [];
    private readonly float[] _marbleBuffer = new float[MarbleCapacity * MarbleFloats];
    private readonly float[] _debrisBuffer = new float[DebrisCapacity * DebrisFloats];
    private readonly SphereMesh _marbleMesh, _debrisMesh;
    private readonly StandardMaterial3D _marbleMaterial, _debrisMaterial;
    private uint _revision;
    private int _warmFrames;

    /// <summary>Instances posées (billes + débris) dans les pavés publiés.</summary>
    internal int InstanceCount { get; private set; }

    internal RoadScatter()
    {
        Name = "RoadScatter";
        _marbleMesh = CreateGrain(6, 3);
        _debrisMesh = CreateGrain(5, 3);
        _marbleMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.05f, 0.05f), Roughness = 0.75f, Metallic = 0f };
        _debrisMaterial = new StandardMaterial3D
        {
            AlbedoColor = Colors.White, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f, Metallic = 0f
        };
        // Les nœuds sont construits ici, à l'assemblage (derrière l'écran de chargement) : en roulant, un pavé ne fait que prendre un nœud de la pile.
        int wanted = WarmSlotCount(RenderQualitySettings.ScatterRadius);
        for (int i = 0; i < wanted; i++)
        {
            Slot slot = NewSlot();
            ShowForWarmUp(slot.Marbles);
            ShowForWarmUp(slot.Debris);
            _pool.Push(slot);
        }
        _warmFrames = wanted > 0 ? WarmUpFrames : 0;
        SetProcess(_warmFrames > 0);
    }

    /// <summary>
    /// Pavés à préparer pour un rayon d'hôte donné : ceux de la bande de route autour du véhicule (diamètre plus un pavé, plus un de marge de chaque côté),
    /// avec une réserve de moitié pour les pavés qui entrent avant que les sortants soient rendus. Plafonné comme l'hôte. Un virage serré qui en demande davantage en crée en roulant.
    /// </summary>
    internal static int WarmSlotCount(float radiusMeters) =>
        radiusMeters <= 0f ? 0 : Math.Min(MaxChunks, (int)MathF.Ceiling(((int)MathF.Ceiling((2f * radiusMeters + ChunkMeters) / ChunkMeters) + 2) * 1.5f));

    /// <summary>Un grain dégénéré (matrice nulle) dessiné quelques images : les pipelines des deux matériaux se compilent pendant le chargement, pas au premier pavé.</summary>
    private static void ShowForWarmUp(MultiMeshInstance3D node)
    {
        node.CustomAabb = new Aabb(new Vector3(-1e5f, -1e5f, -1e5f), new Vector3(2e5f, 2e5f, 2e5f));
        node.Multimesh.SetInstanceTransform(0, new Transform3D(new Basis(Vector3.Zero, Vector3.Zero, Vector3.Zero), Vector3.Zero));
        node.Multimesh.VisibleInstanceCount = 1;
        node.Visible = true;
    }

    public override void _Process(double delta)
    {
        if (--_warmFrames > 0) return;
        foreach (Slot slot in _pool)
        {
            slot.Marbles.Visible = slot.Debris.Visible = false;
            slot.Marbles.Multimesh.VisibleInstanceCount = slot.Debris.Multimesh.VisibleInstanceCount = 0;
        }
        SetProcess(false);
    }

    /// <summary>À appeler à chaque image après <see cref="IGameSession.Tick"/> : applique le contenu de l'hôte quand sa révision change.</summary>
    internal void Present(in FrameView view, IHostBuffers buffers)
    {
        uint revision = view.Scatter.Revision;
        if (revision == _revision) return;
        _revision = revision;
        ReadOnlySpan<byte> blob = buffers.ScatterBlob;
        _seen.Clear();
        if (blob.Length >= HeaderBytes && revision != 0)
        {
            // Les comptes sont ceux de la vue (le contenu les répète dans son en-tête) : pavés, billes, débris.
            int chunks = view.Scatter.ChunkCount, marbles = view.Scatter.MarbleCount, debris = view.Scatter.DebrisCount;
            int marbleStart = HeaderBytes + chunks * ChunkBytes, debrisStart = marbleStart + marbles * MarbleFloats * 4;
            if (debrisStart + debris * DebrisFloats * 4 > blob.Length) chunks = 0;   // contenu plus ancien que la vue : attendre la révision suivante
            for (int c = 0; c < chunks; c++)
            {
                ReadOnlySpan<byte> row = blob[(HeaderBytes + c * ChunkBytes)..];
                int chunk = BinaryPrimitives.ReadInt32LittleEndian(row);
                int marbleFirst = BinaryPrimitives.ReadInt32LittleEndian(row[4..]), marbleCount = Math.Min(BinaryPrimitives.ReadInt32LittleEndian(row[8..]), MarbleCapacity);
                int debrisFirst = BinaryPrimitives.ReadInt32LittleEndian(row[12..]), debrisCount = Math.Min(BinaryPrimitives.ReadInt32LittleEndian(row[16..]), DebrisCapacity);
                ulong hash = BinaryPrimitives.ReadUInt64LittleEndian(row[24..]);
                _seen.Add(chunk);
                if (_live.TryGetValue(chunk, out Slot? known) && known.Hash == hash) continue;
                Slot slot = known ?? (_pool.TryPop(out Slot? pooled) ? pooled : NewSlot());
                slot.Chunk = chunk;
                _live[chunk] = slot;
                InstanceCount += marbleCount + debrisCount - slot.MarbleCount - slot.DebrisCount;
                slot.Hash = hash;
                slot.MarbleCount = marbleCount;
                slot.DebrisCount = debrisCount;
                Aabb box = Load(blob, marbleStart + marbleFirst * MarbleFloats * 4, marbleCount, MarbleFloats, _marbleBuffer, slot.Marbles, default);
                Load(blob, debrisStart + debrisFirst * DebrisFloats * 4, debrisCount, DebrisFloats, _debrisBuffer, slot.Debris, box);
            }
        }
        _gone.Clear();
        foreach (int chunk in _live.Keys) if (!_seen.Contains(chunk)) _gone.Add(chunk);
        foreach (int chunk in _gone)
        {
            Slot slot = _live[chunk];
            _live.Remove(chunk);
            slot.Marbles.Visible = slot.Debris.Visible = false;
            InstanceCount -= slot.MarbleCount + slot.DebrisCount;
            slot.MarbleCount = slot.DebrisCount = 0;
            slot.Chunk = -1;
            _pool.Push(slot);
        }
    }

    /// <summary>Copie les grains d'un pavé dans le MultiMesh ; renvoie la boîte englobante (celle du premier appel sert aux deux sortes).</summary>
    private static Aabb Load(ReadOnlySpan<byte> blob, int start, int count, int floats, float[] scratch, MultiMeshInstance3D node, Aabb shared)
    {
        node.Visible = count > 0;
        if (count == 0) { node.Multimesh.VisibleInstanceCount = 0; return shared; }
        MemoryMarshal.Cast<byte, float>(blob.Slice(start, count * floats * 4)).CopyTo(scratch);
        Aabb box = shared;
        if (box.Size == default)
        {
            Vector3 low = new(float.MaxValue, float.MaxValue, float.MaxValue), high = new(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = new(scratch[i * floats + 3], scratch[i * floats + 7], scratch[i * floats + 11]);
                low = new Vector3(MathF.Min(low.X, p.X), MathF.Min(low.Y, p.Y), MathF.Min(low.Z, p.Z));
                high = new Vector3(MathF.Max(high.X, p.X), MathF.Max(high.Y, p.Y), MathF.Max(high.Z, p.Z));
            }
            box = new Aabb(low - new Vector3(0.05f, 0.05f, 0.05f), high - low + new Vector3(0.1f, 0.1f, 0.1f));
        }
        node.Multimesh.Buffer = scratch;
        node.Multimesh.VisibleInstanceCount = count;
        node.CustomAabb = box;
        return box;
    }

    private Slot NewSlot() => new()
    {
        Marbles = NewNode("Marbles", _marbleMesh, _marbleMaterial, MarbleCapacity, false),
        Debris = NewNode("Debris", _debrisMesh, _debrisMaterial, DebrisCapacity, true)
    };

    private MultiMeshInstance3D NewNode(string name, Mesh mesh, Material material, int capacity, bool colors)
    {
        MultiMesh multimesh = new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = colors, Mesh = mesh, InstanceCount = capacity };
        multimesh.VisibleInstanceCount = 0;
        MultiMeshInstance3D node = new()
        {
            Name = name, Multimesh = multimesh, MaterialOverride = material, Layers = RenderLayer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false
        };
        AddChild(node);
        return node;
    }

    /// <summary>Un grain : sphère aplatie par la transformation de l'instance.</summary>
    private static SphereMesh CreateGrain(int radialSegments, int rings) =>
        new() { Radius = 0.5f, Height = 1f, RadialSegments = radialSegments, Rings = rings };
}
