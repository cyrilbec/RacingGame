using System.Diagnostics;
using System.Globalization;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Track;

/// <summary>
/// Billes et débris instanciés (plan 37, prompt 15) : de vrais grains posés sur la route là où la simulation publie des billes
/// (canal G de la gomme) et des débris (canal B), autour de la caméra. Pavés de 8 m le long de la route, un <see cref="MultiMeshInstance3D"/>
/// par pavé et par sorte, recyclés. Positions : index CPU des triangles de <see cref="StageInfo.OverlayMesh"/> dans l'espace (station, décalage),
/// construit une fois en tâche de fond. Reconstruction quand la gomme d'un pavé change ou quand la caméra a bougé de plus de 2 m, par tranches
/// de <see cref="BudgetMs"/> par image (sauf déplacement brusque : départ, replacement). La disposition ne dépend que de la gomme et des cellules :
/// un pavé recréé est identique. Calque exclu des rétroviseurs, comme <see cref="GrassBlades"/>.
/// </summary>
internal sealed partial class RoadScatter : Node3D
{
    internal const uint RenderLayer = GrassBlades.RenderLayer;

    private const float ChunkMeters = 8f, RetargetMeters = 2f, HalfChunkMeters = ChunkMeters / 2f, ReleaseMarginMeters = 2f;
    /// <summary>Temps de calcul des grains par image (ms) ; l'envoi des tampons du pavé terminé complète jusqu'à 0,3 ms par tranche. Un saut de plus de <see cref="JumpChunks"/> pavés manquants est fait d'un coup.</summary>
    private const double BudgetMs = 0.15;
    private const int JumpChunks = 5, ClockEvery = 24;
    /// <summary>Instances par pavé et par sorte (pleine gomme : 16 cellules de station × 112 latérales × 5 billes = 9 000 ; le surplus est ignoré).</summary>
    private const int MarbleCapacity = 6144, DebrisCapacity = 4608, TransformFloats = 12, DebrisFloats = 16;
    private const float MaxMarbles = 5f, MaxDebris = 4f, MaxSpan = 100f;
    private const int LoggedPasses = 12;

    private sealed class Slot
    {
        public required MultiMeshInstance3D Marbles, Debris;
        public int Chunk = -1, MarbleCount, DebrisCount;
        public ulong Hash;
    }

    private readonly StageInfo _stage;
    private readonly RoadStateTextures _state;
    private readonly Dictionary<int, Slot> _live = [];
    private readonly Stack<Slot> _pool = new(), _toHide = new();
    private readonly List<(int Chunk, float Distance)> _queue = [];
    private readonly List<int> _leaving = [];
    private readonly float[] _marbleBuffer = new float[MarbleCapacity * TransformFloats];
    private readonly float[] _debrisBuffer = new float[DebrisCapacity * DebrisFloats];
    private readonly SphereMesh _marbleMesh, _debrisMesh;
    private readonly StandardMaterial3D _marbleMaterial, _debrisMaterial;
    private readonly long _budgetTicks = (long)(BudgetMs * 1e-3 * Stopwatch.Frequency);

    private Task<RoadIndex>? _indexTask;
    private RoadIndex? _index;
    private Vector3[] _centres = [];
    private bool _hasCamera;
    private Vector3 _lastCamera;
    private int _seenRevision = int.MinValue;

    // Tâche de reconstruction en cours (un seul pavé à la fois, reprise d'une image à l'autre).
    private bool _jobActive;
    private int _jobRevision, _jobChunk, _jobCell, _jobCells, _jobStation0, _jobMarbles, _jobDebris;
    private ulong _jobHash;
    private Vector3 _jobLow, _jobHigh;
    private Color _gravel, _sand;

    // Mesures : une « passe » va du premier pavé en file à la file vide.
    private bool _passOpen, _passJump;
    private int _passChunks, _passSlices, _loggedPasses;
    private double _passTotalMs, _passMaxMs;
    private double _retargetMs, _worstSliceMs, _passMaxUploadMs, _passMaxPrepareMs;

    /// <summary>Instances posées (billes + débris) dans les pavés construits.</summary>
    internal int InstanceCount { get; private set; }

    /// <summary>Plus longue tranche de reconstruction hors saut (ms), pour la vérification.</summary>
    internal double WorstSliceMs => _worstSliceMs;

    internal RoadScatter(StageInfo stage, RoadStateTextures state)
    {
        Name = "RoadScatter";
        _stage = stage;
        _state = state;
        _marbleMesh = CreateGrain(6, 3);
        _debrisMesh = CreateGrain(5, 3);
        _marbleMaterial = new StandardMaterial3D { AlbedoColor = new Color(0.05f, 0.05f, 0.05f), Roughness = 0.75f, Metallic = 0f };
        _debrisMaterial = new StandardMaterial3D
        {
            AlbedoColor = Colors.White, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f, Metallic = 0f
        };
    }

    public override void _Process(double delta)
    {
        float radius = RenderQualitySettings.ScatterRadius;
        if (radius <= 0f || GetViewport()?.GetCamera3D() is not { } camera)
        {
            if (_live.Count > 0) ReleaseAll();
            return;
        }
        if (_index is null && !TryGetIndex()) return;
        ReadOnlySpan<byte> bytes = _state.RubberBytes;
        (int stationCells, int lateralCells, float halfWidth, int width) = _state.RubberLayout;
        if (bytes.Length == 0 || stationCells <= 0 || lateralCells <= 1 || width <= 0 || _state.RubberRevision < 0)
        {
            if (_live.Count > 0) ReleaseAll();
            return;
        }

        long start = Stopwatch.GetTimestamp();
        bool worked = false;
        Vector3 eye = camera.GlobalPosition;
        if (!_hasCamera || eye.DistanceTo(_lastCamera) > RetargetMeters)
        {
            _hasCamera = true;
            _lastCamera = eye;
            Retarget(eye, radius);
            _retargetMs = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            worked = true;
        }
        if (_state.RubberRevision != _seenRevision)
        {
            _seenRevision = _state.RubberRevision;
            Revalidate(bytes, stationCells, lateralCells, width);
            worked = true;
        }
        double prepareMs = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        bool jump = _queue.Count > JumpChunks;
        if (_queue.Count > 0 || _jobActive || _toHide.Count > 0)
        {
            if (!_passOpen) { _passOpen = true; _passJump = jump; _passSlices = _passChunks = 0; _passTotalMs = _passMaxMs = _passMaxUploadMs = _passMaxPrepareMs = 0; }
            _passJump |= jump;
            _passMaxPrepareMs = Math.Max(_passMaxPrepareMs, prepareMs);
            Work(bytes, stationCells, lateralCells, halfWidth, width, start, jump);
            worked = true;
        }
        if (!worked) return;

        double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
        if (_passOpen)
        {
            _passSlices++;
            _passTotalMs += ms;
            _passMaxMs = Math.Max(_passMaxMs, ms);
            if (!_passJump) _worstSliceMs = Math.Max(_worstSliceMs, ms);
            if (_queue.Count == 0 && !_jobActive) EndPass(radius);
        }
    }

    public override void _ExitTree() => _index = null;

    private bool TryGetIndex()
    {
        if (_indexTask is null)
        {
            if (!_stage.OverlayReady) return false;
            OverlayMeshInfo overlay = _stage.OverlayMesh.Result;
            _indexTask = Task.Run(() => RoadIndex.Build(overlay));
            return false;
        }
        if (!_indexTask.IsCompleted) return false;
        if (_indexTask.IsFaulted)
        {
            GD.PushError($"RoadScatter: index construction failed: {_indexTask.Exception?.GetBaseException().Message}");
            SetProcess(false);
            return false;
        }
        _index = _indexTask.Result;
        long start = Stopwatch.GetTimestamp();
        int count = Math.Max(1, (int)MathF.Ceiling(_stage.RoadLengthMeters / ChunkMeters));
        _centres = new Vector3[count];
        for (int k = 0; k < count; k++)
        {
            RoadFrameInfo frame = _stage.RoadFrameAt(MathF.Min((k + 0.5f) * ChunkMeters, _stage.RoadLengthMeters));
            _centres[k] = new Vector3(frame.Center.X, frame.Center.Y, frame.Center.Z);
        }
        // Les nœuds et tampons des pavés coûtent ~0,2 ms chacun : créés d'avance (une fois), pas pendant la conduite.
        int spare = (int)MathF.Ceiling(2f * (RenderQualitySettings.ScatterRadius + HalfChunkMeters + ReleaseMarginMeters) / ChunkMeters) + 4;
        while (_pool.Count + _live.Count < spare) _pool.Push(NewSlot());
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"SCATTER index triangles={_index.TriangleCount} cases={_index.CellCount} pavés={count} (centres {(Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency:F2} ms)"));
        return true;
    }

    private void ReleaseAll()
    {
        foreach (Slot slot in _live.Values) Free(slot);
        while (_toHide.Count > 0)
        {
            Slot hidden = _toHide.Pop();
            hidden.Marbles.Visible = hidden.Debris.Visible = false;
            hidden.MarbleCount = hidden.DebrisCount = 0;
            _pool.Push(hidden);
        }
        _live.Clear();
        _queue.Clear();
        _jobActive = false;
        _hasCamera = false;
        _seenRevision = int.MinValue;
        InstanceCount = 0;
    }

    private void Free(Slot slot)
    {
        if (slot.MarbleCount > 0) slot.Marbles.Visible = false;
        if (slot.DebrisCount > 0) slot.Debris.Visible = false;
        slot.Chunk = -1;
        InstanceCount -= slot.MarbleCount + slot.DebrisCount;
        slot.MarbleCount = slot.DebrisCount = 0;
        _pool.Push(slot);
    }

    /// <summary>Pavés à moins du rayon : libère ceux qui sortent, met en file ceux qui manquent (le plus proche d'abord).</summary>
    private void Retarget(Vector3 eye, float radius)
    {
        float keep = radius + HalfChunkMeters + ReleaseMarginMeters, want = radius + HalfChunkMeters;
        _leaving.Clear();
        foreach ((int chunk, Slot slot) in _live)
            if (eye.DistanceTo(_centres[chunk]) > keep) _leaving.Add(chunk);
        foreach (int chunk in _leaving)
        {
            // Masquage différé (Work) : basculer la visibilité d'un nœud coûte plus que tout le reste du reciblage.
            Slot slot = _live[chunk];
            InstanceCount -= slot.MarbleCount + slot.DebrisCount;
            slot.Chunk = -1;
            _toHide.Push(slot);
            _live.Remove(chunk);
        }
        _queue.Clear();
        for (int k = 0; k < _centres.Length; k++)
        {
            if (_live.ContainsKey(k) || (_jobActive && _jobChunk == k)) continue;
            float distance = eye.DistanceTo(_centres[k]);
            if (distance <= want) _queue.Add((k, distance));
        }
        _queue.Sort(static (a, b) => b.Distance.CompareTo(a.Distance)); // le plus proche en fin de liste, retiré en premier
        if (_jobActive && eye.DistanceTo(_centres[_jobChunk]) > keep) _jobActive = false;
    }

    /// <summary>Gomme revue : un pavé construit dont les octets ont changé repasse en file.</summary>
    private void Revalidate(ReadOnlySpan<byte> bytes, int stationCells, int lateralCells, int width)
    {
        foreach ((int chunk, Slot slot) in _live)
        {
            if (HashChunk(chunk, bytes, stationCells, lateralCells, width) == slot.Hash) continue;
            if (_jobActive && _jobChunk == chunk) continue;
            if (InQueue(chunk)) continue;
            _queue.Insert(0, (chunk, 0f)); // les mises à jour de gomme passent après les pavés qui entrent
            _queue.Sort(static (a, b) => b.Distance.CompareTo(a.Distance));
        }
    }

    private bool InQueue(int chunk)
    {
        for (int i = 0; i < _queue.Count; i++)
            if (_queue[i].Chunk == chunk) return true;
        return false;
    }

    private void Work(ReadOnlySpan<byte> bytes, int stationCells, int lateralCells, float halfWidth, int width, long start, bool jump)
    {
        while (_toHide.Count > 0 && (jump || Stopwatch.GetTimestamp() - start < _budgetTicks))
        {
            Slot slot = _toHide.Pop();
            if (slot.MarbleCount > 0) slot.Marbles.Visible = false;
            if (slot.DebrisCount > 0) slot.Debris.Visible = false;
            slot.MarbleCount = slot.DebrisCount = 0;
            _pool.Push(slot);
        }
        while (_jobActive || _queue.Count > 0)
        {
            if (!_jobActive)
            {
                (int chunk, _) = _queue[^1];
                _queue.RemoveAt(_queue.Count - 1);
                BeginJob(chunk, bytes, stationCells, lateralCells, width);
            }
            if (!Advance(bytes, stationCells, lateralCells, halfWidth, width, start, jump)) return;
            Finish();
            if (!jump && Stopwatch.GetTimestamp() - start >= _budgetTicks) return;
        }
    }

    private void BeginJob(int chunk, ReadOnlySpan<byte> bytes, int stationCells, int lateralCells, int width)
    {
        float cell = _stage.RoadLengthMeters / stationCells;
        _jobChunk = chunk;
        _jobStation0 = Math.Clamp((int)MathF.Floor(chunk * ChunkMeters / cell + 0.5f), 0, stationCells);
        int end = chunk == _centres.Length - 1 ? stationCells : Math.Clamp((int)MathF.Floor((chunk + 1) * ChunkMeters / cell + 0.5f), 0, stationCells);
        _jobCells = Math.Max(0, end - _jobStation0) * lateralCells;
        _jobCell = 0;
        _jobMarbles = _jobDebris = 0;
        _jobLow = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        _jobHigh = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        _jobRevision = _state.RubberRevision;
        _jobHash = HashChunk(chunk, bytes, stationCells, lateralCells, width);
        _gravel = SoilPalette.For(HostSurfaceKind.Gravel);
        _sand = SoilPalette.For(HostSurfaceKind.Sand);
        _jobActive = true;
    }

    /// <summary>Pose les grains des cellules du pavé jusqu'à la fin ou jusqu'au budget ; vrai quand le pavé est terminé.</summary>
    private bool Advance(ReadOnlySpan<byte> bytes, int stationCells, int lateralCells, float halfWidth, int width, long start, bool jump)
    {
        RoadIndex index = _index!;
        float length = _stage.RoadLengthMeters, stationStep = length / stationCells, lateralStep = 2f * halfWidth / (lateralCells - 1);
        while (_jobCell < _jobCells)
        {
            int si = _jobStation0 + _jobCell / lateralCells, li = _jobCell % lateralCells;
            int pixel = ((si / width) * lateralCells + li) * width + si % width;
            int g = bytes[pixel * 3 + 1], b = bytes[pixel * 3 + 2];
            // Horloge : à chaque cellule porteuse de grains (la recherche de triangle coûte), toutes les ClockEvery cellules vides.
            if (!jump && (g != 0 || b != 0 || _jobCell % ClockEvery == 0) && Stopwatch.GetTimestamp() - start >= _budgetTicks) return false;
            _jobCell++;
            if (g == 0 && b == 0) continue;
            float station = si * stationStep, offset = -halfWidth + li * lateralStep;
            int marbles = g == 0 ? 0 : (int)MathF.Floor(g / 255f * MaxMarbles + Hash(si, li, 1));
            for (int k = 0; k < marbles && _jobMarbles < MarbleCapacity; k++)
            {
                if (!Place(index, si, li, 10 + k * 8, station, offset, stationStep, lateralStep, length, out Vector3 point, out Vector3 normal)) continue;
                WriteMarble(si, li, 10 + k * 8, point, normal);
            }
            int debris = b == 0 ? 0 : (int)MathF.Floor(b / 255f * MaxDebris + Hash(si, li, 2));
            for (int k = 0; k < debris && _jobDebris < DebrisCapacity; k++)
            {
                if (!Place(index, si, li, 60 + k * 8, station, offset, stationStep, lateralStep, length, out Vector3 point, out Vector3 normal)) continue;
                WriteDebris(si, li, 60 + k * 8, point, normal);
            }
        }
        // Budget épuisé en fin de pavé : l'envoi des tampons attend l'image suivante.
        return jump || Stopwatch.GetTimestamp() - start < _budgetTicks;
    }

    /// <summary>Position d'un grain dans sa cellule (hachage), sur la route.</summary>
    private static bool Place(RoadIndex index, int si, int li, int salt, float station, float offset, float stationStep, float lateralStep,
        float length, out Vector3 point, out Vector3 normal)
    {
        float s = station + (Hash(si, li, salt) - 0.5f) * stationStep, o = offset + (Hash(si, li, salt + 1) - 0.5f) * lateralStep;
        s -= MathF.Floor(s / length) * length;
        point = normal = default;
        if (!index.TryPoint(s, o, out Vector3 surface, out normal)) return false;
        point = surface;
        return true;
    }

    private void WriteMarble(int si, int li, int salt, Vector3 point, Vector3 normal)
    {
        float diameter = 0.003f + 0.003f * Hash(si, li, salt + 2);
        float sx = diameter, sz = diameter * (0.75f + 0.5f * Hash(si, li, salt + 3)), sy = diameter * 0.7f;
        WriteTransform(_marbleBuffer, _jobMarbles * TransformFloats, point, normal, sx, sy, sz, Hash(si, li, salt + 4) * Mathf.Tau);
        _jobMarbles++;
        Bound(point);
    }

    private void WriteDebris(int si, int li, int salt, Vector3 point, Vector3 normal)
    {
        float diameter = 0.004f + 0.006f * Hash(si, li, salt + 2);
        float sx = diameter, sz = diameter * (0.65f + 0.35f * Hash(si, li, salt + 3)), sy = diameter * 0.6f;
        int at = _jobDebris * DebrisFloats;
        WriteTransform(_debrisBuffer, at, point, normal, sx, sy, sz, Hash(si, li, salt + 4) * Mathf.Tau);
        // Gravier ou sable (SoilPalette), selon le hachage, avec une variation de valeur par galet.
        Color baseColor = Hash(si, li, salt + 5) < 0.65f ? _gravel : _sand;
        float shade = 0.75f + 0.5f * Hash(si, li, salt + 6);
        _debrisBuffer[at + 12] = baseColor.R * shade;
        _debrisBuffer[at + 13] = baseColor.G * shade;
        _debrisBuffer[at + 14] = baseColor.B * shade;
        _debrisBuffer[at + 15] = 1f;
        _jobDebris++;
        Bound(point);
    }

    private void Bound(Vector3 point)
    {
        _jobLow = new Vector3(MathF.Min(_jobLow.X, point.X), MathF.Min(_jobLow.Y, point.Y), MathF.Min(_jobLow.Z, point.Z));
        _jobHigh = new Vector3(MathF.Max(_jobHigh.X, point.X), MathF.Max(_jobHigh.Y, point.Y), MathF.Max(_jobHigh.Z, point.Z));
    }

    /// <summary>Transformation d'un grain (tampon MultiMesh, lignes de 3 × 4) : base alignée sur la normale, posé sur la route.</summary>
    private static void WriteTransform(float[] buffer, int at, Vector3 point, Vector3 normal, float sx, float sy, float sz, float yaw)
    {
        Vector3 up = normal.Normalized();
        Vector3 x = Vector3.Right - up * up.X;
        x = x.LengthSquared() < 1e-6f ? Vector3.Forward.Cross(up).Normalized() : x.Normalized();
        Vector3 z = x.Cross(up);
        float cos = MathF.Cos(yaw), sin = MathF.Sin(yaw);
        Vector3 bx = (x * cos + z * sin) * sx, bz = (z * cos - x * sin) * sz, by = up * sy;
        Vector3 centre = point + up * (0.0005f + sy * 0.5f * 0.85f);
        buffer[at] = bx.X; buffer[at + 1] = by.X; buffer[at + 2] = bz.X; buffer[at + 3] = centre.X;
        buffer[at + 4] = bx.Y; buffer[at + 5] = by.Y; buffer[at + 6] = bz.Y; buffer[at + 7] = centre.Y;
        buffer[at + 8] = bx.Z; buffer[at + 9] = by.Z; buffer[at + 10] = bz.Z; buffer[at + 11] = centre.Z;
    }

    /// <summary>Pavé terminé : envoie les tampons au MultiMesh du pavé (créé à la demande).</summary>
    private void Finish()
    {
        _jobActive = false;
        if (_state.RubberRevision != _jobRevision) _seenRevision = int.MinValue; // gomme changée pendant le pavé : revérifier
        if (!_live.TryGetValue(_jobChunk, out Slot? slot))
        {
            slot = _pool.TryPop(out Slot? pooled) ? pooled : NewSlot();
            slot.Chunk = _jobChunk;
            _live[_jobChunk] = slot;
        }
        InstanceCount += _jobMarbles + _jobDebris - slot.MarbleCount - slot.DebrisCount;
        slot.Hash = _jobHash;
        slot.MarbleCount = _jobMarbles;
        slot.DebrisCount = _jobDebris;
        Aabb box = _jobMarbles + _jobDebris == 0 ? default
            : new Aabb(_jobLow - new Vector3(0.05f, 0.05f, 0.05f), _jobHigh - _jobLow + new Vector3(0.1f, 0.1f, 0.1f));
        long uploadStart = Stopwatch.GetTimestamp();
        Upload(slot.Marbles, _marbleBuffer, _jobMarbles, box);
        Upload(slot.Debris, _debrisBuffer, _jobDebris, box);
        _passMaxUploadMs = Math.Max(_passMaxUploadMs, (Stopwatch.GetTimestamp() - uploadStart) * 1000.0 / Stopwatch.Frequency);
        _passChunks++;
    }

    private static void Upload(MultiMeshInstance3D node, float[] buffer, int count, Aabb box)
    {
        node.Visible = count > 0;
        if (count == 0) { node.Multimesh.VisibleInstanceCount = 0; return; }
        node.Multimesh.Buffer = buffer;
        node.Multimesh.VisibleInstanceCount = count;
        node.CustomAabb = box;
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

    private void EndPass(float radius)
    {
        _passOpen = false;
        if (_passChunks == 0 || (_loggedPasses >= LoggedPasses && (_passMaxMs <= 0.3 || _passJump))) return;
        _loggedPasses++;
        GD.Print(string.Create(CultureInfo.InvariantCulture,
            $"SCATTER passe rayon={radius:F0} m pavés={_passChunks} saut={_passJump} tranches={_passSlices} max_tranche_ms={_passMaxMs:F3} " +
            $"total_ms={_passTotalMs:F3} envoi_max_ms={_passMaxUploadMs:F3} prepa_max_ms={_passMaxPrepareMs:F3} (dont reciblage {_retargetMs:F3}) instances={InstanceCount} (pavés vivants={_live.Count}, plus longue tranche hors saut={_worstSliceMs:F3} ms)"));
    }

    /// <summary>Empreinte des octets G et B des cellules d'un pavé (FNV-1a).</summary>
    private ulong HashChunk(int chunk, ReadOnlySpan<byte> bytes, int stationCells, int lateralCells, int width)
    {
        float cell = _stage.RoadLengthMeters / stationCells;
        int first = Math.Clamp((int)MathF.Floor(chunk * ChunkMeters / cell + 0.5f), 0, stationCells);
        int end = chunk == _centres.Length - 1 ? stationCells : Math.Clamp((int)MathF.Floor((chunk + 1) * ChunkMeters / cell + 0.5f), 0, stationCells);
        ulong hash = 14695981039346656037UL;
        for (int li = 0; li < lateralCells; li++)
            for (int si = first; si < end;)
            {
                // Une rangée de la texture est un bloc de `width` stations : une division par rangée, pas par cellule.
                int x = si % width, run = Math.Min(end - si, width - x), pixel = (((si / width) * lateralCells + li) * width + x) * 3;
                for (int k = 0; k < run; k++, pixel += 3)
                    hash = (hash ^ (uint)(bytes[pixel + 1] | bytes[pixel + 2] << 8)) * 1099511628211UL;
                si += run;
            }
        return hash;
    }

    /// <summary>Un grain : sphère aplatie par la transformation de l'instance.</summary>
    private static SphereMesh CreateGrain(int radialSegments, int rings) =>
        new() { Radius = 0.5f, Height = 1f, RadialSegments = radialSegments, Rings = rings };

    /// <summary>Tirage stable dans [0, 1[ attaché à une cellule de gomme.</summary>
    private static float Hash(int x, int z, int salt)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + z * 668265263 + salt * 1274126177);
            h = (h ^ (h >> 13)) * 1103515245u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    /// <summary>
    /// Index des triangles de la surcouche dans l'espace (station, décalage), en cases de 2 m × 1 m (rangées contiguës, sans allocation à la
    /// recherche). Les triangles qui enjambent le raccord de la boucle sont ignorés.
    /// </summary>
    private sealed class RoadIndex
    {
        private const float StationCase = 2f, OffsetCase = 1f;

        private readonly OverlayMeshInfo _mesh;
        private readonly int[] _start, _triangles;
        private readonly int _sBase, _oBase, _sCases, _oCases;

        public int TriangleCount { get; }
        public int CellCount => _sCases * _oCases;

        private RoadIndex(OverlayMeshInfo mesh, int[] start, int[] triangles, int sBase, int oBase, int sCases, int oCases, int triangleCount)
        {
            _mesh = mesh; _start = start; _triangles = triangles;
            _sBase = sBase; _oBase = oBase; _sCases = sCases; _oCases = oCases; TriangleCount = triangleCount;
        }

        public static RoadIndex Build(OverlayMeshInfo mesh)
        {
            int[] indices = mesh.Indices;
            int count = indices.Length / 3;
            float minS = float.MaxValue, maxS = float.MinValue, minO = float.MaxValue, maxO = float.MinValue;
            int valid = 0;
            for (int t = 0; t < count; t++)
            {
                if (!Bounds(mesh, indices, t, out float s0, out float s1, out float o0, out float o1)) continue;
                valid++;
                minS = MathF.Min(minS, s0); maxS = MathF.Max(maxS, s1); minO = MathF.Min(minO, o0); maxO = MathF.Max(maxO, o1);
            }
            if (valid == 0) return new RoadIndex(mesh, [0, 0], [], 0, 0, 1, 1, 0);
            int sBase = (int)MathF.Floor(minS / StationCase), oBase = (int)MathF.Floor(minO / OffsetCase);
            int sCases = (int)MathF.Floor(maxS / StationCase) - sBase + 1, oCases = (int)MathF.Floor(maxO / OffsetCase) - oBase + 1;
            int[] start = new int[sCases * oCases + 1];
            for (int pass = 0; pass < 2; pass++)
            {
                int[] fill = pass == 0 ? start : (int[])start.Clone();
                int[] list = pass == 0 ? [] : new int[start[^1]];
                for (int t = 0; t < count; t++)
                {
                    if (!Bounds(mesh, indices, t, out float s0, out float s1, out float o0, out float o1)) continue;
                    int i0 = (int)MathF.Floor(s0 / StationCase) - sBase, i1 = (int)MathF.Floor(s1 / StationCase) - sBase;
                    int j0 = (int)MathF.Floor(o0 / OffsetCase) - oBase, j1 = (int)MathF.Floor(o1 / OffsetCase) - oBase;
                    for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        int cell = j * sCases + i;
                        if (pass == 0) start[cell + 1]++;
                        else list[fill[cell]++] = t;
                    }
                }
                if (pass == 0)
                {
                    for (int c = 0; c < sCases * oCases; c++) start[c + 1] += start[c];
                }
                else return new RoadIndex(mesh, start, list, sBase, oBase, sCases, oCases, valid);
            }
            throw new InvalidOperationException();
        }

        private static bool Bounds(OverlayMeshInfo mesh, int[] indices, int t, out float s0, out float s1, out float o0, out float o1)
        {
            var a = mesh.Uvs[indices[3 * t]]; var b = mesh.Uvs[indices[3 * t + 1]]; var c = mesh.Uvs[indices[3 * t + 2]];
            s0 = MathF.Min(a.X, MathF.Min(b.X, c.X)); s1 = MathF.Max(a.X, MathF.Max(b.X, c.X));
            o0 = MathF.Min(a.Y, MathF.Min(b.Y, c.Y)); o1 = MathF.Max(a.Y, MathF.Max(b.Y, c.Y));
            return s1 - s0 <= MaxSpan && o1 - o0 <= MaxSpan && MathF.Abs(o0) < 500f && MathF.Abs(o1) < 500f && s0 > -MaxSpan && s1 < 1e6f;
        }

        /// <summary>Point de la route à (station, décalage), relevé de 3 mm le long de la normale, et sa normale.</summary>
        public bool TryPoint(float s, float o, out Vector3 point, out Vector3 normal)
        {
            point = normal = default;
            int i = (int)MathF.Floor(s / StationCase) - _sBase, j = (int)MathF.Floor(o / OffsetCase) - _oBase;
            if (i < 0 || i >= _sCases || j < 0 || j >= _oCases) return false;
            int cell = j * _sCases + i;
            for (int n = _start[cell]; n < _start[cell + 1]; n++)
            {
                int t = _triangles[n], ia = _mesh.Indices[3 * t], ib = _mesh.Indices[3 * t + 1], ic = _mesh.Indices[3 * t + 2];
                var a = _mesh.Uvs[ia]; var b = _mesh.Uvs[ib]; var c = _mesh.Uvs[ic];
                float d = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
                if (MathF.Abs(d) < 1e-9f) continue;
                float w0 = ((b.Y - c.Y) * (s - c.X) + (c.X - b.X) * (o - c.Y)) / d;
                float w1 = ((c.Y - a.Y) * (s - c.X) + (a.X - c.X) * (o - c.Y)) / d;
                float w2 = 1f - w0 - w1;
                if (w0 < 0f || w1 < 0f || w2 < 0f) continue;
                var pa = _mesh.Positions[ia]; var pb = _mesh.Positions[ib]; var pc = _mesh.Positions[ic];
                var na = _mesh.Normals[ia]; var nb = _mesh.Normals[ib]; var nc = _mesh.Normals[ic];
                Vector3 n3 = new(na.X * w0 + nb.X * w1 + nc.X * w2, na.Y * w0 + nb.Y * w1 + nc.Y * w2, na.Z * w0 + nb.Z * w1 + nc.Z * w2);
                if (n3.LengthSquared() < 1e-8f) continue;
                normal = n3.Normalized();
                point = new Vector3(pa.X * w0 + pb.X * w1 + pc.X * w2, pa.Y * w0 + pb.Y * w1 + pc.Y * w2, pa.Z * w0 + pb.Z * w1 + pc.Z * w2);
                return true;
            }
            return false;
        }
    }
}
