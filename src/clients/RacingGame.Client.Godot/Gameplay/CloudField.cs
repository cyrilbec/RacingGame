using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Couverture nuageuse partagée : texture R8 de 1024² générée une fois, dérive du vent à l'heure de
/// présentation, couverture lissée sur 10 s depuis <c>FrameView.Weather.CloudCover01</c>. Publiée par les uniformes globaux
/// <c>rg_cloud_coverage</c>, <c>rg_cloud_params</c> et <c>rg_cloud_params_b</c>, lus par SkyShader.gdshader et l'effet d'ombres de nuages.
/// </summary>
internal sealed class CloudField
{
    internal const string CoverageParameter = "rg_cloud_coverage";
    internal const string ParamsParameter = "rg_cloud_params";
    internal const string ParamsBParameter = "rg_cloud_params_b";

    internal const int TextureSize = 1024;
    internal const float PeriodMeters = (float)RacingGame.Host.PresentationConstants.CloudPeriodMeters;
    internal const float BaseAltitudeMeters = (float)RacingGame.Host.PresentationConstants.CloudBaseAltitudeMeters;
    internal const float ThicknessMeters = (float)RacingGame.Host.PresentationConstants.CloudThicknessMeters;
    internal const float Density = 0.04f;
    internal const int Seed = RacingGame.Host.PresentationConstants.CloudCoverageSeed;
    internal const float WindAzimuthDegrees = 45f;

    /// <summary>Direction du vent dans le plan XZ (x, z) : azimut depuis le nord (-Z) vers l'est (+X). Lue par le feuillage.</summary>
    internal static Vector2 WindDirection { get; } = new(Mathf.Sin(Mathf.DegToRad(WindAzimuthDegrees)), -Mathf.Cos(Mathf.DegToRad(WindAzimuthDegrees)));

    private static readonly StringName ParamsName = ParamsParameter, ParamsBName = ParamsBParameter;

    private readonly DirectionalLight3D _sun;
    private Vector4 _publishedParams = new(float.NaN, 0f, 0f, 0f), _publishedParamsB = new(float.NaN, 0f, 0f, 0f);
    private Vector2 _offset;
    private float _coverage = 0.2f;
    private float _sunY = 0.74f;

    internal CloudField(DirectionalLight3D sun)
    {
        _sun = sun;
        CoverageTexture = CreateTexture();
        RenderingServer.GlobalShaderParameterSet(CoverageParameter, CoverageTexture);
        RenderingServer.GlobalShaderParameterSet(CloudNoise.ShapeParameter, CloudNoise.CreateShape());
        RenderingServer.GlobalShaderParameterSet(CloudNoise.DetailParameter, CloudNoise.CreateDetail());
        Publish();
    }

    /// <summary>Texture de couverture partagée (lue par le ciel et par l'effet d'ombres de nuages).</summary>
    internal ImageTexture CoverageTexture { get; }

    /// <summary>Direction vers l'astre dominant (soleil, ou lune la nuit en mode date et heure ; unitaire), mise à jour à chaque image présentée.</summary>
    internal Vector3 SunDirection { get; private set; } = Vector3.Up;

    /// <summary>Couverture lissée actuelle (0..1).</summary>
    internal float Coverage => _coverage;

    /// <summary>Décalage de dérive actuel (m) : x, z.</summary>
    internal Vector2 Offset => _offset;

    /// <summary>
    /// À appeler à chaque image présentée ; décalage de dérive et couverture lissée viennent de <c>FrameView.WeatherFx</c> (calculés par l'hôte).
    /// </summary>
    internal void Present(in RacingGame.Host.WeatherFxView fx)
    {
        _offset = new Vector2(fx.CloudOffsetMeters.X, fx.CloudOffsetMeters.Y);
        _coverage = fx.CloudCover01;
        // Mode date et heure : astre dominant (soleil ou lune) ; sinon, la lumière du soleil.
        SunDirection = Assembly.SkyDriver.DateMode ? Assembly.SkyDriver.DominantDirection : _sun.GlobalTransform.Basis.Z.Normalized();
        _sunY = SunDirection.Y;
        Publish();
    }

    private void Publish()
    {
        // Noms en StringName conservés et valeurs écrites au changement seulement : aucune allocation par image.
        Vector4 parameters = new(_offset.X, _offset.Y, _coverage, BaseAltitudeMeters);
        if (parameters != _publishedParams)
        {
            _publishedParams = parameters;
            RenderingServer.GlobalShaderParameterSet(ParamsName, parameters);
        }
        Vector4 parametersB = new(ThicknessMeters, Density, _sunY, 0f);
        if (parametersB != _publishedParamsB)
        {
            _publishedParamsB = parametersB;
            RenderingServer.GlobalShaderParameterSet(ParamsBName, parametersB);
        }
    }

    /// <summary>
    /// Bruit de Perlin à 5 octaves, périodique sur 1024 pixels, normalisé puis égalisé : le rang de chaque pixel devient sa valeur, si bien
    /// que la fraction du ciel couverte est exactement la couverture demandée.
    /// </summary>
    internal static ImageTexture CreateTexture()
    {
        FastNoiseLite noise = new()
        {
            NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = 5,
            FractalLacunarity = 2f,
            FractalGain = 0.5f,
            Frequency = 1f / 130f,
            Seed = Seed
        };
        Image image = noise.GetSeamlessImage(TextureSize, TextureSize, false, false, 0.1f, true);
        image.Convert(Image.Format.L8);
        byte[] pixels = image.GetData();
        int[] histogram = new int[256];
        foreach (byte value in pixels) histogram[value]++;
        byte[] equalized = new byte[256];
        long below = 0;
        for (int level = 0; level < 256; level++)
        {
            equalized[level] = (byte)Mathf.Clamp(Mathf.RoundToInt(255f * (below + histogram[level] * 0.5f) / pixels.Length), 0, 255);
            below += histogram[level];
        }
        for (int i = 0; i < pixels.Length; i++) pixels[i] = equalized[pixels[i]];
        Image result = Image.CreateFromData(TextureSize, TextureSize, false, Image.Format.R8, pixels);
        return ImageTexture.CreateFromImage(result);
    }
}
