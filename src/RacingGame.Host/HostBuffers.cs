using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using RacingGame.Frontend;

namespace RacingGame.Host;

/// <summary>Données variables d'une image, possédées par GameHost, valables jusqu'au Tick suivant. Tableaux préalloués.</summary>
public sealed class HostBuffers(int skidCapacity, int rubberTextureBytes, int waterTextureBytes, int particleCapacity = HostBufferLimits.ParticleSpawnCapacity, int birdCapacity = 0, int tracksideCapacity = 128) : IHostBuffers
{
    private readonly SkidPointView[] _skid = new SkidPointView[skidCapacity];
    private readonly byte[] _rubber = new byte[rubberTextureBytes];
    private readonly byte[] _water = new byte[waterTextureBytes];
    private readonly byte[] _grassDamage = new byte[GroundFieldTexels * GroundFieldTexels * 4];
    private readonly byte[] _soilRuts = new byte[SoilRutTexels * SoilRutTexels];
    private int _skidCount;
    private readonly HostFfbPoint[] _ffb = new HostFfbPoint[FfbTelemetryCapacity];
    private int _ffbCount;
    private readonly TracksideObjectView[] _tracksideObjects = new TracksideObjectView[tracksideCapacity];
    private int _tracksideObjectCount;

    public const int FfbTelemetryCapacity = 1200;
    /// <summary>Texte de refus de changement de rapport ; même référence tant que le texte ne change pas.</summary>
    public string? GearDiagnostic { get; internal set; }
    /// <summary>État de la sortie FFB.</summary>
    public string FfbStatus { get; internal set; } = "";
    /// <summary>Derniers points de télémétrie FFB (ordre du temps), rafraîchis toutes les 0,05 s tant que le HUD de télémétrie est visible.</summary>
    public ReadOnlySpan<HostFfbPoint> FfbTelemetry => _ffb.AsSpan(0, _ffbCount);
    public int FfbTelemetryCount => _ffbCount;
    public ReadOnlySpan<TracksideObjectView> TracksideObjects => _tracksideObjects.AsSpan(0, _tracksideObjectCount);
    private TracksideBindingView[] _tracksideBindings = [];
    private nint[] _visualKeyTable = [];
    private readonly List<byte[]> _visualKeyText = [];
    /// <summary>Table statique de liaison (API 25), ordre SessionInfo.TracksideObjects ; vide tant que non configurée.</summary>
    public ReadOnlySpan<TracksideBindingView> TracksideBindings => _tracksideBindings;

    /// <summary>Construit une fois la table de liaison ; les chaînes et pointeurs restent épinglés jusqu'à la fin de l'hôte.</summary>
    internal void ConfigureTrackside(IReadOnlyList<TracksideObjectInfo> objects)
    {
        Dictionary<string, int> ranks = [];
        for (int i = 0; i < objects.Count; i++) ranks[objects[i].Id] = i;
        int keyCount = objects.Sum(o => o.VisualBindings.Count);
        nint[] table = GC.AllocateArray<nint>(Math.Max(keyCount, 1), pinned: true);
        TracksideBindingView[] bindings = new TracksideBindingView[objects.Count];
        int next = 0;
        for (int i = 0; i < objects.Count; i++)
        {
            TracksideObjectInfo o = objects[i];
            int first = next;
            foreach (string key in o.VisualBindings)
            {
                byte[] text = GC.AllocateArray<byte>(Encoding.UTF8.GetByteCount(key) + 1, pinned: true);
                Encoding.UTF8.GetBytes(key, 0, key.Length, text, 0);
                table[next++] = Marshal.UnsafeAddrOfPinnedArrayElement(text, 0);
                _visualKeyText.Add(text);
            }
            bindings[i] = new TracksideBindingView
            {
                BindingIndex = (uint)i,
                ParentIndex = o.ParentId is null ? -1 : ranks[o.ParentId],
                Family = o.Family,
                VisualCount = o.VisualBindings.Count,
                ClipCenterMeters = o.ClipCenterMeters,
                ClipHalfSizeMeters = o.ClipHalfSizeMeters,
                VisualKeys = o.VisualBindings.Count == 0 ? 0 : Marshal.UnsafeAddrOfPinnedArrayElement(table, first),
                VisualOriginOffsetMeters = o.VisualOriginOffsetMeters,
                LocalOffsetMeters = o.LocalOffsetMeters,
                HalfSizeMeters = o.HalfSizeMeters,
            };
        }
        _visualKeyTable = table;
        _tracksideBindings = bindings;
    }
    internal void PublishTrackside(in RacingGame.Session.PublishedStep step, EngineCoordinates coordinates)
    {
        int count = step.TracksideObjectCount;
        if (count > _tracksideObjects.Length) throw new InvalidOperationException("Trackside host buffer is smaller than the published session state.");
        for (int i = 0; i < count; i++)
        {
            RacingGame.Session.TracksideMotion motion = step.TracksideObjects[i];
            _tracksideObjects[i] = new TracksideObjectView
            {
                BindingIndex = motion.BindingIndex,
                Pose = new EngineTransform
                {
                    Position = coordinates.Position(motion.PositionMeters),
                    Rotation = coordinates.Rotation(motion.Orientation)
                },
                CompressionMeters = motion.CompressionMeters,
                Family = motion.Family,
                Flags = motion.Flags
            };
        }
        _tracksideObjectCount = count;
    }
    /// <summary>Libellé d'un <see cref="HostFfbPoint.Status"/>.</summary>
    string IHostBuffers.DescribeFfbStatus(byte status) => DescribeFfbStatus(status);
    public static string DescribeFfbStatus(byte status) => RacingGame.Controls.ForceFeedbackRuntime.Describe((RacingGame.ForceFeedback.ForceFeedbackStatus)status);
    internal Span<HostFfbPoint> FfbWriteArea => _ffb;
    internal void CommitFfb(int count) => _ffbCount = Math.Clamp(count, 0, _ffb.Length);

    public ReadOnlySpan<SkidPointView> SkidPoints => _skid.AsSpan(0, _skidCount);

    private readonly BirdInstanceView[] _birds = birdCapacity > 0 ? new BirdInstanceView[birdCapacity] : [];
    private int _birdCount;
    /// <summary>Oiseaux de la dernière image (plan 64) ; capacité 0 quand les oiseaux sont désactivés.</summary>
    public ReadOnlySpan<BirdInstanceView> Birds => _birds.AsSpan(0, _birdCount);
    internal Span<BirdInstanceView> BirdWriteArea => _birds;
    internal void CommitBirds(int count) => _birdCount = Math.Clamp(count, 0, _birds.Length);

    private readonly ParticleSpawnView[] _particles = new ParticleSpawnView[particleCapacity];
    private int _particleCount;
    /// <summary>Particules de la dernière image présentée (plan 81 : rempli au prompt 04, vide pour l'instant).</summary>
    public ReadOnlySpan<ParticleSpawnView> ParticleSpawns => _particles.AsSpan(0, _particleCount);
    /// <summary>Particules abandonnées faute de capacité à cette image.</summary>
    public int ParticleSpawnsDropped { get; private set; }
    internal Span<ParticleSpawnView> ParticleWriteArea => _particles;
    internal void CommitParticles(int count, int dropped)
    {
        _particleCount = Math.Clamp(count, 0, _particles.Length);
        ParticleSpawnsDropped = Math.Max(dropped, 0);
    }
    /// <summary>Texture de gomme prête (RGB8 : gomme RG, débris B), format dans <see cref="StageInfo.RubberTexture"/> ; vide sans état de gomme.</summary>
    public ReadOnlySpan<byte> RubberTexture => _rubber;
    /// <summary>Texture d'eau prête (R8), format dans <see cref="StageInfo.WaterTexture"/> ; vide sans eau.</summary>
    public ReadOnlySpan<byte> WaterTexture => _water;

    /// <summary>Côté (texels) de la texture d'herbe écrasée ; 0,08 m par texel (plan 68).</summary>
    public const int GroundFieldTexels = 512;
    /// <summary>Côté (texels) de la texture d'ornières ; 0,04 m par texel, soit la même étendue (40,96 m) que l'herbe.</summary>
    public const int SoilRutTexels = 1024;
    /// <summary>Herbe écrasée (RGBA8, <see cref="GroundFieldTexels"/>² : couchée, arrachée, direction X et Z, 128 = 0), réécrite quand <c>Effects.GrassDamageRevision</c> change.</summary>
    public ReadOnlySpan<byte> GrassDamage => _grassDamage;
    /// <summary>Ornières (R8, <see cref="SoilRutTexels"/>², 191 = sol intact), réécrites quand <c>Effects.SoilRutRevision</c> change.</summary>
    public ReadOnlySpan<byte> SoilRuts => _soilRuts;
    internal Span<byte> GrassDamageWriteArea => _grassDamage;
    internal Span<byte> SoilRutsWriteArea => _soilRuts;

    /// <summary>Carte des bas-côtés (plan 71, prompt 06) : publieur possédé par l'hôte.</summary>
    internal VergePublisher? Verge { get; init; }
    /// <summary>Distance au bitume et aux vibreurs (R8, <see cref="RacingGame.Frontend.Scene.VergeMap.Texels"/>², 5 m sur 255), valable depuis <see cref="VergeRevision"/> ; vide sans carte.</summary>
    public ReadOnlySpan<byte> VergeMap => Verge is { Revision: > 0 } v ? v.Map : default;
    /// <summary>Origine de la fenêtre des bas-côtés dans le plan du sol du moteur (m) ; fenêtre de <see cref="RacingGame.Frontend.Scene.VergeMap.WindowMeters"/> m.</summary>
    public System.Numerics.Vector2 VergeOriginMeters => Verge?.Origin ?? default;
    /// <summary>0 sans carte ; croît à chaque nouvelle fenêtre.</summary>
    public uint VergeRevision => Verge?.Revision ?? 0u;

    /// <summary>Billes et débris de bord de piste (plan 71, prompt 07) : publieur possédé par l'hôte.</summary>
    internal ScatterPublisher? Scatter { get; init; }
    /// <summary>Billes et débris posés par l'hôte (format de <see cref="ScatterPublisher"/>), valables depuis <c>Scatter.Revision</c> de la vue ; vide sans révision.</summary>
    public ReadOnlySpan<byte> ScatterBlob => Scatter is { } s ? s.Blob : default;

    public int SkidCapacity => _skid.Length;

    /// <summary>Eau du pare-brise ; null tant que le client n'a pas décrit sa vitre (<see cref="HostCommands.SetWindscreen"/>).</summary>
    public WindscreenBuffer? Windscreen { get; internal set; }
    IWindscreenBuffer? IHostBuffers.Windscreen => Windscreen;

    /// <summary>Zone d'écriture des points ; publier ensuite le nombre valide par <see cref="CommitSkidPoints"/>.</summary>
    public Span<SkidPointView> SkidWriteArea => _skid;
    public void CommitSkidPoints(int count) => _skidCount = Math.Clamp(count, 0, _skid.Length);

    internal Span<byte> RubberWriteArea => _rubber;
    internal Span<byte> WaterWriteArea => _water;
}

/// <summary>Repliement des cartes de gomme et d'eau en textures, pour les fixtures de vérification du client (le jeu les reçoit prêtes par <see cref="HostBuffers"/>).</summary>
public static class HostTextureFolding
{
    public static byte[] FoldRubber(int stationCells, int lateralCells, ReadOnlySpan<byte> rg8, ReadOnlySpan<byte> debris8, out int width, out int height) =>
        Frontend.Track.RubberOverlayGeometry.FoldRubber(stationCells, lateralCells, rg8, debris8, out width, out height);

    public static byte[] FoldWater(int stationCells, int lateralCells, ReadOnlySpan<byte> r8, out int width, out int height) =>
        Frontend.Track.RubberOverlayGeometry.FoldWater(stationCells, lateralCells, r8, out width, out height);
}
