using Godot;
using RacingGame.Host;

namespace RacingGame.Client.Godot.Track;

/// <summary>
/// État de la route (gomme, billes, débris, eau) publié en uniformes globaux <c>rg_road_*</c> (contrat-etat-route.md), lus par
/// <c>RoadState.gdshaderinc</c>. Cartes relues dans les tampons de l'hôte quand leur révision change, au plus toutes les 0,25 s.
/// Les ressources Godot ne sont créées que sur le fil de scène.
/// </summary>
internal sealed class RoadStateTextures
{
    public const string RubberParameter = "rg_road_rubber", WaterParameter = "rg_road_water", GridParameter = "rg_road_grid",
        GridBParameter = "rg_road_grid_b", WaterLookParameter = "rg_road_water_look", FlagsParameter = "rg_road_flags";

    private readonly StageInfo? _stage;
    private ImageTexture? _texture, _waterTexture;
    private int _version = -1, _waterVersion = -1;
    private double _elapsed = .25, _waterElapsed = .25;
    private Vector4 _grid, _gridB, _look, _flags;
    private float _wetness, _rainDensity;
    private byte[] _rubberBytes = [];
    private (int StationCells, int LateralCells, float HalfWidthMeters, int Width) _rubberLayout;

    /// <summary>Copie CPU des octets RGB8 de la carte de gomme (R gomme, G billes, B débris) : lue par <see cref="RoadScatter"/> sur le fil de scène.</summary>
    internal ReadOnlySpan<byte> RubberBytes => _rubberBytes;

    /// <summary>Révision de la copie CPU : change à chaque mise à jour de la carte (-1 sans gomme affichée).</summary>
    internal int RubberRevision => _version;

    /// <summary>Grille de la carte de gomme : cellules en station, cellules latérales, demi-largeur (m), largeur de la texture (pixels).</summary>
    internal (int StationCells, int LateralCells, float HalfWidthMeters, int Width) RubberLayout => _rubberLayout;

    public bool RubberShown { get; private set; }
    public bool WaterShown { get; private set; }

    public float Wetness { get => _wetness; set { _wetness = Mathf.Clamp(value, 0, 1); _look.Y = _wetness; Publish(WaterLookParameter, _look); } }
    /// <summary>Densité de pluie de 0 à 1 (intensité météo / 100).</summary>
    public float RainDensity01 { get => _rainDensity; set { _rainDensity = Mathf.Clamp(value, 0, 1); _look.W = _rainDensity; Publish(WaterLookParameter, _look); } }

    public RoadStateTextures(StageInfo stage)
    {
        _stage = stage;
        _grid.W = stage.RoadLengthMeters;
        _look.Z = .00028f;
        _look.Y = _wetness;
        _look.W = _rainDensity;
        PublishAll();
    }

    /// <summary>Mode de diagnostic de la route : 0 aucun, 1 coordonnées, 2 classement.</summary>
    public void SetDebugMode(int mode) { _flags.Z = mode; Publish(FlagsParameter, _flags); }

    /// <summary>Remet les uniformes à zéro (sortie de la scène) : un autre circuit ne reprend pas ces données.</summary>
    public void Clear()
    {
        _grid = _gridB = _look = _flags = default;
        PublishAll();
        RubberShown = WaterShown = false;
    }

    /// <summary>
    /// Cartes de gomme et d'eau lues dans <paramref name="buffers"/> quand leur révision change (au plus tous les 0,25 s) ;
    /// à appeler à chaque image après <see cref="GameHost.Tick"/>.
    /// </summary>
    internal void Present(in FrameView view, HostBuffers buffers, double delta)
    {
        if (_stage is null) return;
        _elapsed += delta;
        _waterElapsed += delta;
        if (_stage.RubberTexture is { } rubberInfo && view.Ground.RubberRevision != 0)
        {
            if (_elapsed >= .25 && (int)view.Ground.RubberRevision != _version)
            {
                _elapsed = 0;
                ReadOnlySpan<byte> pixels = buffers.RubberTexture;
                if (_stage.Rubber is { } grid && pixels.Length >= rubberInfo.Width * rubberInfo.Height * 3)
                    UploadRubber(grid.StationCells, grid.LateralCells, grid.HalfWidthMeters, rubberInfo.Width, rubberInfo.Height, pixels,
                        (int)view.Ground.RubberRevision);
            }
        }
        else if (RubberShown) { _flags.X = 0; Publish(FlagsParameter, _flags); RubberShown = false; _version = -1; }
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
        else if (WaterShown) { _flags.Y = 0; Publish(FlagsParameter, _flags); WaterShown = false; _waterVersion = -1; }
    }

    internal void UploadRubber(int stationCells, int lateralCells, float halfWidthMeters, int width, int height, ReadOnlySpan<byte> pixels, int version)
    {
        int size = width * height * 3;
        if (_rubberBytes.Length != size) _rubberBytes = new byte[size];
        pixels[..size].CopyTo(_rubberBytes);
        _rubberLayout = (stationCells, lateralCells, halfWidthMeters, width);
        using Image image = Image.CreateFromData(width, height, false, Image.Format.Rgb8, _rubberBytes);
        if (_texture == null || _texture.GetWidth() != width || _texture.GetHeight() != height)
        {
            _texture = ImageTexture.CreateFromImage(image);
            RenderingServer.GlobalShaderParameterSet(RubberParameter, _texture);
        }
        else _texture.Update(image);
        _grid.X = stationCells; _grid.Y = lateralCells; _grid.Z = width;
        _gridB.X = halfWidthMeters;
        _flags.X = 1;
        Publish(GridParameter, _grid);
        Publish(GridBParameter, _gridB);
        Publish(FlagsParameter, _flags);
        _version = version;
        RubberShown = true;
    }

    /// <summary>Carte R8 d'eau déjà repliée par l'hôte.</summary>
    internal void UploadWater(WaterGridInfo layout, int width, int height, ReadOnlySpan<byte> pixels, int version)
    {
        using Image image = Image.CreateFromData(width, height, false, Image.Format.R8, pixels[..(width * height)].ToArray());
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
        Publish(GridBParameter, _gridB);
        Publish(WaterLookParameter, _look);
        Publish(FlagsParameter, _flags);
        _waterVersion = version;
        WaterShown = true;
    }

    private void PublishAll()
    {
        Publish(GridParameter, _grid);
        Publish(GridBParameter, _gridB);
        Publish(WaterLookParameter, _look);
        Publish(FlagsParameter, _flags);
    }

    private static void Publish(string name, Vector4 value) => RenderingServer.GlobalShaderParameterSet(name, value);
}
