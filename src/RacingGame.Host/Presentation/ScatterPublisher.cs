using System.Buffers.Binary;
using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Frontend.Scene;
using RacingGame.Host.Features;

namespace RacingGame.Host;

/// <summary>
/// Billes et débris de bord de piste posés par l'hôte (plan 71, prompts 07 et 14) : de vrais grains sur la route là où la simulation publie des billes
/// (canal G de la gomme) et des débris (canal B), dans les pavés de 8 m à moins du rayon du véhicule. Les clients n'instancient que ce qui est publié ;
/// plus aucun tirage (<see cref="ScatterHash"/>) ni index de triangles côté client. Reconstruit hors du fil principal quand la gomme change (au plus
/// tous les 0,25 s) ou que le véhicule s'est éloigné de plus de <see cref="RebuildMeters"/> du centre précédent. Purement visuel.
/// </summary>
/// <remarks>
/// Contenu (little endian) lu par <c>rg_host_copy_road_texture</c> kind 6 : en-tête de <see cref="HeaderBytes"/> octets (uint32 révision, int32 pavés,
/// int32 billes, int32 débris, 16 octets réservés), table de pavés de <see cref="ChunkBytes"/> octets chacun (int32 pavé, int32 première bille, int32 billes,
/// int32 premier débris, int32 débris, int32 réservé, uint64 empreinte des octets G et B de la gomme du pavé, float centre X, Y, Z en repère moteur, float réservé),
/// puis les billes (12 flottants : matrice 3 × 4 par lignes, repère moteur, unités du moteur) puis les débris (16 flottants : matrice 3 × 4, puis couleur RGBA
/// sRGB). Une empreinte inchangée d'une révision à l'autre garantit des grains inchangés pour ce pavé.
/// </remarks>
internal sealed class ScatterPublisher : IHostFeature, IResettableFeature, IDisposable
{
    private HostBuffers? _buffers;

    public string Name => "scatter";

    /// <summary>Tampons dont la texture de gomme alimente <see cref="Update"/> à chaque image.</summary>
    internal void Attach(HostBuffers buffers) => _buffers = buffers;

    public void Publish(in FrameContext context, ref FrameView view)
    {
        Update(_buffers!.RubberTexture, view.Ground.RubberRevision, context.Coordinates.Position(context.Player.State.PositionMeters), context.StepSeconds);
        view.Scatter = new ScatterView { Revision = Revision, ChunkCount = ChunkCount, MarbleCount = MarbleCount, DebrisCount = DebrisCount };
    }

    public const int HeaderBytes = 32, ChunkBytes = 48, MarbleFloats = 12, DebrisFloats = 16;
    public const float ChunkMeters = 8f, RebuildMeters = 4f, MinIntervalSeconds = .25f;
    private const float MaxMarbles = 5f, MaxDebris = 4f, MinRadiusProbeSeconds = 1f;
    private const int MarbleCapacity = 6144, DebrisCapacity = 4608, MaxChunks = 64;

    private static readonly Vector3 Gravel = new(0.58f, 0.56f, 0.53f), Sand = new(0.84f, 0.73f, 0.54f);

    private readonly Func<float> _radiusMeters;
    private StageInfo? _stage;
    private EngineCoordinates _coordinates;
    private ScatterRoadIndex? _index;
    private Vector3[] _centres = [];
    private byte[] _blob = [];
    private int _blobLength;
    private Vector3 _lastFocus;
    private bool _placed, _dirty = true;
    private uint _seenRubberRevision, _buildRubberRevision;
    private float _sinceBuild = 10f, _sinceRadius = 10f, _radius, _buildRadius = -1f;

    // Calculs d'arrière-plan (un seul à la fois, sur un fil réutilisé : aucun objet par image). Les paramètres sont déposés avant le lancement,
    // le travailleur y lit et y dépose son résultat, la publication le reprend quand il est redevenu inactif.
    private enum Job { None, Index, Radius, Build }
    private readonly BackgroundWorker _worker;
    private Job _job;
    private bool _indexStarted, _discard;
    private byte[] _rubberCopy = [];
    private byte[]? _built;
    private int _builtLength;
    private Vector3 _buildFocus;
    private float _buildRadiusEngine, _probedRadius;
    private OverlayMeshInfo? _indexSource;
    private ScatterRoadIndex? _indexBuilt;
    private Vector3[] _centresBuilt = [];
    private readonly byte[] _emptyBlob = new byte[HeaderBytes];
    // Tampons de reconstruction réutilisés (le travailleur seul y écrit) : tables vidées à chaque construction, capacité gardée. Le résultat
    // alterne entre deux tampons : le travailleur écrit toujours dans celui qui n'est pas publié, jamais dans celui que le client peut lire.
    private readonly List<(int Chunk, ulong Hash, int MarbleFirst, int MarbleCount, int DebrisFirst, int DebrisCount)> _table = [];
    private readonly List<float> _marbles = [], _debris = [];
    private readonly byte[][] _blobs = [[], []];
    private int _publishedSlot = 1;

    public ScatterPublisher(Func<float> radiusMeters)
    {
        _radiusMeters = radiusMeters;
        _worker = new BackgroundWorker(Work, "RacingGame.Scatter");
    }

    public void Dispose() => _worker.Dispose();

    private void Work()
    {
        switch (_job)
        {
            case Job.Index:
                _indexBuilt = ScatterRoadIndex.Build(_indexSource!);
                StageInfo stage = _stage!;
                Vector3[] centres = new Vector3[Math.Max(1, (int)MathF.Ceiling(stage.RoadLengthMeters / ChunkMeters))];
                for (int k = 0; k < centres.Length; k++)
                    centres[k] = stage.RoadFrameAt(MathF.Min((k + 0.5f) * ChunkMeters, stage.RoadLengthMeters)).Center;
                _centresBuilt = centres;
                break;
            case Job.Radius:
                // Le préréglage se lit dans un fichier : jamais sur le fil du moteur.
                _probedRadius = _radiusMeters();
                break;
            case Job.Build:
                _built = Build(_stage!.Rubber!.Value, _stage.RubberTexture!.Value.Width, _stage.RoadLengthMeters, _index!, _centres, _rubberCopy,
                    _buildFocus, _buildRadiusEngine, _coordinates.MetersToEngineUnits, out _builtLength);
                break;
        }
    }

    private bool Start(Job job)
    {
        _job = job;
        if (_worker.Run()) return true;
        _job = Job.None;
        return false;
    }

    /// <summary>Contenu publié (voir les remarques de la classe) ; vide tant que <see cref="Revision"/> vaut 0.</summary>
    public ReadOnlySpan<byte> Blob => Revision == 0 ? default : _blob.AsSpan(0, _blobLength);
    public uint Revision { get; private set; }
    public int ChunkCount { get; private set; }
    public int MarbleCount { get; private set; }
    public int DebrisCount { get; private set; }

    /// <summary>Spéciale de la session : sans grille de gomme ni maillage, rien n'est publié.</summary>
    public void Configure(StageInfo? stage, EngineCoordinates coordinates, int rubberBytes)
    {
        if (_rubberCopy.Length != rubberBytes) _rubberCopy = new byte[rubberBytes];
        _stage = stage is { Rubber: not null, RubberTexture: not null } ? stage : null;
        _coordinates = coordinates;
        _indexStarted = false;
        _index = null;
        _centres = [];
        _discard = _job != Job.None;
        Reset();
    }

    /// <summary>Nouvel essai : la gomme repart de son état de départ, tout est recalculé.</summary>
    public void Reset()
    {
        if (_job == Job.Build) _discard = true;
        _dirty = true;
        _placed = false;
        _seenRubberRevision = 0;
        _sinceBuild = 10f;
        if (Revision != 0) Publish(0, 0, 0);
    }

    /// <summary>À appeler à chaque image : publie le résultat prêt, lance un recalcul quand la gomme ou le véhicule ont changé.</summary>
    public void Update(ReadOnlySpan<byte> rubber, uint rubberRevision, Vector3 focusEngine, float deltaSeconds)
    {
        if (_stage is null) return;
        _sinceBuild += deltaSeconds;
        _sinceRadius += deltaSeconds;
        if (_job != Job.None)
        {
            if (!_worker.IsIdle) return;
            Finish();
        }
        if (_sinceRadius >= MinRadiusProbeSeconds)
        {
            _sinceRadius = 0f;
            Start(Job.Radius);
            return;
        }
        if (!float.IsFinite(focusEngine.X) || !float.IsFinite(focusEngine.Y) || !float.IsFinite(focusEngine.Z)) return;
        if (!EnsureIndex()) return;
        if (_radius <= 0f || rubber.Length == 0 || rubberRevision == 0)
        {
            if (Revision != 0 && ChunkCount != 0) Publish(0, 0, 0);
            return;
        }
        float unit = _coordinates.MetersToEngineUnits;
        bool moved = !_placed || (focusEngine - _lastFocus).LengthSquared() > RebuildMeters * RebuildMeters * unit * unit;
        bool changed = _dirty || rubberRevision != _seenRubberRevision;
        if (!(moved || (changed && _sinceBuild >= MinIntervalSeconds))) return;
        _sinceBuild = 0f;
        _seenRubberRevision = _buildRubberRevision = rubberRevision;
        _lastFocus = focusEngine;
        _placed = true;
        _dirty = false;
        _buildRadius = _radius;
        if (_rubberCopy.Length != rubber.Length) _rubberCopy = new byte[rubber.Length];
        rubber.CopyTo(_rubberCopy);
        _buildFocus = focusEngine;
        _buildRadiusEngine = _radius * unit;
        Start(Job.Build);
    }

    /// <summary>Reprend le résultat du calcul fini ; un résultat d'avant <see cref="Configure"/> ou <see cref="Reset"/> (pour une construction) est jeté.</summary>
    private void Finish()
    {
        Job job = _job;
        bool discard = _discard, failed = _worker.Failure is not null;
        _job = Job.None;
        _discard = false;
        switch (job)
        {
            case Job.Index:
                if (discard) break;
                if (failed || _indexBuilt is null) _stage = null;
                else { _index = _indexBuilt; _centres = _centresBuilt; }
                _indexBuilt = null;
                _centresBuilt = [];
                break;
            case Job.Radius:
                if (!failed && _probedRadius != _radius) { _radius = _probedRadius; _dirty = true; }
                break;
            case Job.Build:
                if (!discard && !failed && _buildRadius == _radius && _built is { } built) Accept(built, _builtLength);
                _built = null;
                break;
        }
    }

    private bool EnsureIndex()
    {
        if (_index is not null) return true;
        if (_indexStarted || !_stage!.OverlayReady) return false;
        _indexSource = _stage.OverlayMesh.Result;
        _indexStarted = Start(Job.Index);
        return false;
    }

    private void Accept(byte[] blob, int length)
    {
        _publishedSlot ^= 1;
        ReadOnlySpan<byte> header = blob;
        Publish(blob, length, BinaryPrimitives.ReadInt32LittleEndian(header[4..]), BinaryPrimitives.ReadInt32LittleEndian(header[8..]), BinaryPrimitives.ReadInt32LittleEndian(header[12..]));
    }

    private void Publish(int chunks, int marbles, int debris) => Publish(_emptyBlob, HeaderBytes, chunks, marbles, debris);

    private void Publish(byte[] blob, int length, int chunks, int marbles, int debris)
    {
        Revision++;
        BinaryPrimitives.WriteUInt32LittleEndian(blob, Revision);
        _blob = blob;
        _blobLength = length;
        ChunkCount = chunks; MarbleCount = marbles; DebrisCount = debris;
    }

    /// <summary>
    /// Construit le contenu publié dans le tampon libre (jamais celui que le client peut lire) et rend ce tampon ; <paramref name="blobLength"/> en est la
    /// partie utile. Aucune allocation une fois les tables et le tampon à leur taille.
    /// </summary>
    internal byte[] Build(RubberGridInfo grid, int width, float length, ScatterRoadIndex index, Vector3[] centres, byte[] bytes, Vector3 focus, float radiusEngine,
        float unit, out int blobLength)
    {
        int stationCells = grid.StationCells, lateralCells = grid.LateralCells;
        float halfWidth = grid.HalfWidthMeters;
        float keep = radiusEngine + ChunkMeters * 0.5f * unit;
        List<(int Chunk, ulong Hash, int MarbleFirst, int MarbleCount, int DebrisFirst, int DebrisCount)> table = _table;
        List<float> marbles = _marbles, debris = _debris;
        table.Clear();
        marbles.Clear();
        debris.Clear();
        for (int chunk = 0; chunk < centres.Length && table.Count < MaxChunks; chunk++)
        {
            if (Vector3.Distance(centres[chunk], focus) > keep) continue;
            float cell = length / stationCells;
            int first = Math.Clamp((int)MathF.Floor(chunk * ChunkMeters / cell + 0.5f), 0, stationCells);
            int end = chunk == centres.Length - 1 ? stationCells : Math.Clamp((int)MathF.Floor((chunk + 1) * ChunkMeters / cell + 0.5f), 0, stationCells);
            ulong hash = ScatterHash.HashChunk(bytes, first, end, lateralCells, width);
            int marbleFirst = marbles.Count / MarbleFloats, debrisFirst = debris.Count / DebrisFloats, marbleCount = 0, debrisCount = 0;
            float stationStep = length / stationCells, lateralStep = 2f * halfWidth / (lateralCells - 1);
            int cells = Math.Max(0, end - first) * lateralCells;
            for (int c = 0; c < cells; c++)
            {
                int si = first + c / lateralCells, li = c % lateralCells;
                int pixel = ((si / width) * lateralCells + li) * width + si % width;
                int g = bytes[pixel * 3 + 1], b = bytes[pixel * 3 + 2];
                if (g == 0 && b == 0) continue;
                float station = si * stationStep, offset = -halfWidth + li * lateralStep;
                int marbleWanted = g == 0 ? 0 : (int)MathF.Floor(g / 255f * MaxMarbles + ScatterHash.Unit(si, li, 1));
                for (int k = 0; k < marbleWanted && marbleCount < MarbleCapacity; k++)
                {
                    int salt = 10 + k * 8;
                    if (!Place(index, si, li, salt, station, offset, stationStep, lateralStep, length, out Vector3 point, out Vector3 normal)) continue;
                    float diameter = 0.012f + 0.012f * ScatterHash.Unit(si, li, salt + 2);
                    float sx = diameter, sz = diameter * (0.75f + 0.5f * ScatterHash.Unit(si, li, salt + 3)), sy = diameter * 0.7f;
                    WriteTransform(marbles, point, normal, sx, sy, sz, ScatterHash.Unit(si, li, salt + 4) * MathF.Tau, unit);
                    marbleCount++;
                }
                int debrisWanted = b == 0 ? 0 : (int)MathF.Floor(b / 255f * MaxDebris + ScatterHash.Unit(si, li, 2));
                for (int k = 0; k < debrisWanted && debrisCount < DebrisCapacity; k++)
                {
                    int salt = 60 + k * 8;
                    if (!Place(index, si, li, salt, station, offset, stationStep, lateralStep, length, out Vector3 point, out Vector3 normal)) continue;
                    float diameter = 0.004f + 0.006f * ScatterHash.Unit(si, li, salt + 2);
                    float sx = diameter, sz = diameter * (0.65f + 0.35f * ScatterHash.Unit(si, li, salt + 3)), sy = diameter * 0.6f;
                    WriteTransform(debris, point, normal, sx, sy, sz, ScatterHash.Unit(si, li, salt + 4) * MathF.Tau, unit);
                    // Gravier ou sable selon le hachage, avec une variation de valeur par galet.
                    Vector3 baseColor = ScatterHash.Unit(si, li, salt + 5) < 0.65f ? Gravel : Sand;
                    float shade = 0.75f + 0.5f * ScatterHash.Unit(si, li, salt + 6);
                    debris.Add(baseColor.X * shade); debris.Add(baseColor.Y * shade); debris.Add(baseColor.Z * shade); debris.Add(1f);
                    debrisCount++;
                }
            }
            table.Add((chunk, hash, marbleFirst, marbleCount, debrisFirst, debrisCount));
        }
        int marbleTotal = marbles.Count / MarbleFloats, debrisTotal = debris.Count / DebrisFloats;
        blobLength = HeaderBytes + ChunkBytes * table.Count + marbles.Count * 4 + debris.Count * 4;
        // Les deux tampons grandissent ensemble : l'alternance ne réalloue pas à la deuxième publication.
        for (int i = 0; i < _blobs.Length; i++)
            if (_blobs[i].Length < blobLength) _blobs[i] = new byte[Math.Max(blobLength, _blobs[i].Length * 2)];
        byte[] blob = _blobs[_publishedSlot ^ 1];
        Span<byte> span = blob.AsSpan(0, blobLength);
        span.Clear();
        BinaryPrimitives.WriteInt32LittleEndian(span[4..], table.Count);
        BinaryPrimitives.WriteInt32LittleEndian(span[8..], marbleTotal);
        BinaryPrimitives.WriteInt32LittleEndian(span[12..], debrisTotal);
        int at = HeaderBytes;
        foreach (var entry in table)
        {
            Span<byte> row = span[at..];
            BinaryPrimitives.WriteInt32LittleEndian(row, entry.Chunk);
            BinaryPrimitives.WriteInt32LittleEndian(row[4..], entry.MarbleFirst);
            BinaryPrimitives.WriteInt32LittleEndian(row[8..], entry.MarbleCount);
            BinaryPrimitives.WriteInt32LittleEndian(row[12..], entry.DebrisFirst);
            BinaryPrimitives.WriteInt32LittleEndian(row[16..], entry.DebrisCount);
            BinaryPrimitives.WriteUInt64LittleEndian(row[24..], entry.Hash);
            Vector3 centre = centres[entry.Chunk];
            BinaryPrimitives.WriteSingleLittleEndian(row[32..], centre.X);
            BinaryPrimitives.WriteSingleLittleEndian(row[36..], centre.Y);
            BinaryPrimitives.WriteSingleLittleEndian(row[40..], centre.Z);
            at += ChunkBytes;
        }
        System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(marbles)).CopyTo(span[at..]);
        at += marbles.Count * 4;
        System.Runtime.InteropServices.MemoryMarshal.AsBytes(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(debris)).CopyTo(span[at..]);
        return blob;
    }

    /// <summary>Position d'un grain dans sa cellule (hachage), sur la route.</summary>
    private static bool Place(ScatterRoadIndex index, int si, int li, int salt, float station, float offset, float stationStep, float lateralStep,
        float length, out Vector3 point, out Vector3 normal)
    {
        float s = station + (ScatterHash.Unit(si, li, salt) - 0.5f) * stationStep, o = offset + (ScatterHash.Unit(si, li, salt + 1) - 0.5f) * lateralStep;
        s -= MathF.Floor(s / length) * length;
        return index.TryPoint(s, o, out point, out normal);
    }

    /// <summary>Transformation d'un grain (3 lignes de 4 : colonnes X, Y, Z de la base puis position) : base alignée sur la normale, posé sur la route, tailles en mètres.</summary>
    private static void WriteTransform(List<float> buffer, Vector3 point, Vector3 normal, float sx, float sy, float sz, float yaw, float unit)
    {
        Vector3 up = Vector3.Normalize(normal);
        Vector3 x = Vector3.UnitX - up * up.X;
        x = x.LengthSquared() < 1e-6f ? Vector3.Normalize(Vector3.Cross(Vector3.UnitY, up)) : Vector3.Normalize(x);
        Vector3 z = Vector3.Cross(x, up);
        float cos = MathF.Cos(yaw), sin = MathF.Sin(yaw);
        Vector3 bx = (x * cos + z * sin) * (sx * unit), bz = (z * cos - x * sin) * (sz * unit), by = up * (sy * unit);
        Vector3 centre = point + up * ((0.0005f + sy * 0.5f * 0.85f) * unit);
        buffer.Add(bx.X); buffer.Add(by.X); buffer.Add(bz.X); buffer.Add(centre.X);
        buffer.Add(bx.Y); buffer.Add(by.Y); buffer.Add(bz.Y); buffer.Add(centre.Y);
        buffer.Add(bx.Z); buffer.Add(by.Z); buffer.Add(bz.Z); buffer.Add(centre.Z);
    }
}
