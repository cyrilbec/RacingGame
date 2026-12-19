using System.Runtime.InteropServices;
using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// État de la route (gomme, billes, débris, eau) publié en uniformes globaux <c>rg_road_*</c>, lus par
/// <c>RoadState.gdshaderinc</c>. Cartes relues dans les tampons de l'hôte quand leur révision change, au plus toutes les 0,25 s.
/// Les ressources Godot ne sont créées que sur le fil de scène. La gomme (6,9 Mo sur Sebring) est copiée au fil de scène, élargie en RGBA8
/// sur un fil de fond (Godot convertissait le RGB8 à chaque envoi), puis envoyée à l'image où l'élargissement est fini.
/// </summary>
internal sealed class RoadStateTextures
{
    public const string RubberParameter = "rg_road_rubber", WaterParameter = "rg_road_water", GridParameter = "rg_road_grid",
        GridBParameter = "rg_road_grid_b", WaterLookParameter = "rg_road_water_look", FlagsParameter = "rg_road_flags";
    // Noms conservés : convertir une chaîne en StringName à chaque envoi alloue.
    private static readonly StringName GridName = GridParameter, GridBName = GridBParameter, WaterLookName = WaterLookParameter, FlagsName = FlagsParameter;

    private readonly StageInfo? _stage;
    private ImageTexture? _texture, _waterTexture;
    private Image? _rubberImage, _waterImage;
    private int _version = -1, _waterVersion = -1;
    private double _elapsed = .25, _waterElapsed = .25;
    private Vector4 _grid, _gridB, _look, _flags;
    private float _wetness, _rainDensity;
    private byte[] _rubberBytes = [], _rubberRgba = [], _waterBytes = [];
    private Task? _rubberExpansion;
    private (int StationCells, int LateralCells, float HalfWidthMeters, int Width, int Height, int Version) _rubberPending = (0, 0, 0, 0, 0, -1);
    private readonly Action _expandRubber;

    /// <summary>Révision de la copie CPU : change à chaque mise à jour de la carte (-1 sans gomme affichée).</summary>
    internal int RubberRevision => _version;

    public bool RubberShown { get; private set; }
    public bool WaterShown { get; private set; }

    public float Wetness { get => _wetness; set { _wetness = Mathf.Clamp(value, 0, 1); _look.Y = _wetness; Publish(WaterLookName, _look); } }
    /// <summary>Densité de pluie de 0 à 1 (intensité météo / 100).</summary>
    public float RainDensity01 { get => _rainDensity; set { _rainDensity = Mathf.Clamp(value, 0, 1); _look.W = _rainDensity; Publish(WaterLookName, _look); } }

    public RoadStateTextures(StageInfo stage)
    {
        _expandRubber = () => ExpandRgb(_rubberBytes, _rubberRgba);
        _stage = stage;
        _grid.W = stage.RoadLengthMeters;
        _look.Z = .00028f;
        _look.Y = _wetness;
        _look.W = _rainDensity;
        PublishAll();
    }

    /// <summary>Mode de diagnostic de la route : 0 aucun, 1 coordonnées, 2 classement.</summary>
    public void SetDebugMode(int mode) { _flags.Z = mode; Publish(FlagsName, _flags); }

    /// <summary>Remet les uniformes à zéro (sortie de la scène) : un autre circuit ne reprend pas ces données.</summary>
    public void Clear()
    {
        _grid = _gridB = _look = _flags = default;
        PublishAll();
        RubberShown = WaterShown = false;
    }

    /// <summary>
    /// Cartes de gomme et d'eau lues dans <paramref name="buffers"/> quand leur révision change (au plus tous les 0,25 s ; l'hôte publie la gomme toutes les secondes) ;
    /// à appeler à chaque image après <see cref="IGameSession.Tick"/>.
    /// </summary>
    internal void Present(in FrameView view, IHostBuffers buffers, double delta)
    {
        if (_stage is null) return;
        _elapsed += delta;
        _waterElapsed += delta;
        if (_rubberExpansion is { IsCompleted: true } expansion)
        {
            _rubberExpansion = null;
            var pending = _rubberPending;
            if (expansion.IsCompletedSuccessfully && pending.Version >= 0 && view.Ground.RubberRevision != 0)
            {
                UploadExpandedRubber(pending.StationCells, pending.LateralCells, pending.HalfWidthMeters, pending.Width, pending.Height, pending.Version);
            }
        }
        if (_stage.RubberTexture is { } rubberInfo && view.Ground.RubberRevision != 0)
        {
            if (_rubberExpansion is null && _elapsed >= .25 && (int)view.Ground.RubberRevision != _version)
            {
                _elapsed = 0;
                ReadOnlySpan<byte> pixels = buffers.RubberTexture;
                if (_stage.Rubber is { } grid && pixels.Length >= rubberInfo.Width * rubberInfo.Height * 3)
                {
                    CopyRubber(rubberInfo.Width, rubberInfo.Height, pixels);
                    _rubberPending = (grid.StationCells, grid.LateralCells, grid.HalfWidthMeters, rubberInfo.Width, rubberInfo.Height,
                        (int)view.Ground.RubberRevision);
                    _rubberExpansion = Task.Run(_expandRubber);
                }
            }
        }
        else if (RubberShown) { _flags.X = 0; Publish(FlagsName, _flags); RubberShown = false; _version = -1; }
        if (_stage.WaterTexture is { } waterInfo)
        {
            if (view.Ground.WaterRevision != 0 && _waterElapsed >= .25 && (int)view.Ground.WaterRevision != _waterVersion)
            {
                _waterElapsed = 0;
                ReadOnlySpan<byte> pixels = buffers.WaterTexture;
                if (_stage.Water is { } layout && pixels.Length >= waterInfo.Width * waterInfo.Height)
                    UploadWater(layout, waterInfo.Width, waterInfo.Height, pixels, (int)view.Ground.WaterRevision);
            }
        }
        else if (WaterShown) { _flags.Y = 0; Publish(FlagsName, _flags); WaterShown = false; _waterVersion = -1; }
    }

    /// <summary>Envoi immédiat d'une carte RGB8 (outils de vérification) ; le jeu passe par <see cref="Present"/>, élargissement en tâche de fond.</summary>
    internal void UploadRubber(int stationCells, int lateralCells, float halfWidthMeters, int width, int height, ReadOnlySpan<byte> pixels, int version)
    {
        _rubberExpansion?.Wait();
        _rubberExpansion = null;
        CopyRubber(width, height, pixels);
        ExpandRgb(_rubberBytes, _rubberRgba);
        UploadExpandedRubber(stationCells, lateralCells, halfWidthMeters, width, height, version);
    }

    private void CopyRubber(int width, int height, ReadOnlySpan<byte> pixels)
    {
        int size = width * height * 3;
        if (_rubberBytes.Length != size) _rubberBytes = new byte[size];
        if (_rubberRgba.Length != width * height * 4) _rubberRgba = new byte[width * height * 4];
        pixels[..size].CopyTo(_rubberBytes);
    }

    /// <summary>RGB8 vers RGBA8 opaque : la texture se lit par <c>texelFetch(...).rgb</c>, le canal alpha n'est pas lu.</summary>
    private static void ExpandRgb(ReadOnlySpan<byte> rgb, Span<byte> rgba)
    {
        Span<uint> words = MemoryMarshal.Cast<byte, uint>(rgba);
        if (BitConverter.IsLittleEndian)
            for (int i = 0, j = 0; i < words.Length; i++, j += 3)
                words[i] = rgb[j] | (uint)rgb[j + 1] << 8 | (uint)rgb[j + 2] << 16 | 0xFF000000u;
        else
            for (int i = 0, j = 0; i < words.Length; i++, j += 3)
                (rgba[4 * i], rgba[4 * i + 1], rgba[4 * i + 2], rgba[4 * i + 3]) = (rgb[j], rgb[j + 1], rgb[j + 2], 255);
    }

    private static Image Refill(ref Image? image, int width, int height, Image.Format format, byte[] data)
    {
        if (image is null) image = Image.CreateFromData(width, height, false, format, data);
        else image.SetData(width, height, false, format, data);
        return image;
    }

    private void UploadExpandedRubber(int stationCells, int lateralCells, float halfWidthMeters, int width, int height, int version)
    {
        // Image conservée et remplie en place : en créer une par envoi créerait aussi son enveloppe gérée.
        Image image = Refill(ref _rubberImage, width, height, Image.Format.Rgba8, _rubberRgba);
        if (_texture == null || _texture.GetWidth() != width || _texture.GetHeight() != height)
        {
            _texture = ImageTexture.CreateFromImage(image);
            RenderingServer.GlobalShaderParameterSet(RubberParameter, _texture);
        }
        else _texture.Update(image);
        _grid.X = stationCells; _grid.Y = lateralCells; _grid.Z = width;
        _gridB.X = halfWidthMeters;
        _flags.X = 1;
        Publish(GridName, _grid);
        Publish(GridBName, _gridB);
        Publish(FlagsName, _flags);
        _version = version;
        RubberShown = true;
    }

    /// <summary>Carte R8 d'eau déjà repliée par l'hôte.</summary>
    internal void UploadWater(WaterGridInfo layout, int width, int height, ReadOnlySpan<byte> pixels, int version)
    {
        if (_waterBytes.Length != width * height) _waterBytes = new byte[width * height];
        pixels[..(width * height)].CopyTo(_waterBytes);
        Image image = Refill(ref _waterImage, width, height, Image.Format.R8, _waterBytes);
        if (_waterTexture == null || _waterTexture.GetWidth() != width || _waterTexture.GetHeight() != height)
        {
            _waterTexture = ImageTexture.CreateFromImage(image);
            RenderingServer.GlobalShaderParameterSet(WaterParameter, _waterTexture);
        }
        else _waterTexture.Update(image);
        _gridB.Y = layout.StationCells; _gridB.Z = layout.LateralCells; _gridB.W = width;
        _look.X = layout.HalfWidthMeters;
        _look.Z = layout.WetnessReferenceMeters;
        _flags.Y = 1;
        Publish(GridBName, _gridB);
        Publish(WaterLookName, _look);
        Publish(FlagsName, _flags);
        _waterVersion = version;
        WaterShown = true;
    }

    private void PublishAll()
    {
        Publish(GridName, _grid);
        Publish(GridBName, _gridB);
        Publish(WaterLookName, _look);
        Publish(FlagsName, _flags);
    }

    private static void Publish(StringName name, Vector4 value) => RenderingServer.GlobalShaderParameterSet(name, value);
}
