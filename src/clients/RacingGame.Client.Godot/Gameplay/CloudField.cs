using Godot;

namespace RacingGame.Client.Godot;

/// <summary>
/// Couverture nuageuse partagée (plan 37, contrat-nuages.md) : texture R8 de 1024² générée une fois, dérive du vent à l'heure de
/// présentation, couverture lissée sur 10 s depuis <c>FrameView.Weather.CloudCover01</c>. Publiée par les uniformes globaux
/// <c>rg_cloud_coverage</c>, <c>rg_cloud_params</c> et <c>rg_cloud_params_b</c>, lus par SkyShader.gdshader et l'effet d'ombres de nuages.
/// </summary>
internal sealed class CloudField
{
    internal const string CoverageParameter = "rg_cloud_coverage";
    internal const string ParamsParameter = "rg_cloud_params";
    internal const string ParamsBParameter = "rg_cloud_params_b";

    internal const int TextureSize = 1024;
    internal const float PeriodMeters = 12000f;
    internal const float BaseAltitudeMeters = 1200f;
    internal const float ThicknessMeters = 1000f;
    internal const float Density = 0.04f;
    internal const int Seed = 37;
    internal const float WindSpeed = 6f;
    internal const float WindAzimuthDegrees = 45f;
    private const float SmoothingSeconds = 10f;

    /// <summary>Direction du vent dans le plan XZ (x, z) : azimut depuis le nord (-Z) vers l'est (+X). Lue par le feuillage.</summary>
    internal static Vector2 WindDirection { get; } = new(Mathf.Sin(Mathf.DegToRad(WindAzimuthDegrees)), -Mathf.Cos(Mathf.DegToRad(WindAzimuthDegrees)));

    private readonly DirectionalLight3D _sun;
    private readonly Vector2 _wind;
    private Vector2 _offset;
    private float _coverage = 0.2f;
    private bool _coverageKnown;
    private float _sunY = 0.74f;

    internal CloudField(DirectionalLight3D sun)
    {
        _sun = sun;
        // Azimut mesuré depuis le nord (-Z) vers l'est (+X), comme le soleil du panorama ; le décalage de lecture est opposé au sens du vent.
        float azimuth = Mathf.DegToRad(WindAzimuthDegrees);
        _wind = new Vector2(-Mathf.Sin(azimuth), Mathf.Cos(azimuth)) * WindSpeed;
        CoverageTexture = CreateTexture();
        RenderingServer.GlobalShaderParameterSet(CoverageParameter, CoverageTexture);
        Publish();
    }

    /// <summary>Texture de couverture partagée (lue par le ciel et par l'effet d'ombres de nuages).</summary>
    internal ImageTexture CoverageTexture { get; }

    /// <summary>Direction vers le soleil (unitaire), mise à jour à chaque image présentée.</summary>
    internal Vector3 SunDirection { get; private set; } = Vector3.Up;

    /// <summary>Couverture lissée actuelle (0..1).</summary>
    internal float Coverage => _coverage;

    /// <summary>Décalage de dérive actuel (m) : x, z.</summary>
    internal Vector2 Offset => _offset;

    /// <summary>À appeler à chaque image présentée ; <paramref name="cloudCover01"/> vient de la vue de l'hôte (NaN : inchangée).</summary>
    internal void Present(float cloudCover01, double delta)
    {
        float step = (float)delta;
        _offset += _wind * step;
        // Le décalage reste borné (précision flottante) : la texture est périodique.
        _offset = new Vector2(Mathf.PosMod(_offset.X, PeriodMeters), Mathf.PosMod(_offset.Y, PeriodMeters));
        if (!float.IsNaN(cloudCover01))
        {
            float target = Mathf.Clamp(cloudCover01, 0f, 1f);
            _coverage = !_coverageKnown ? target : Mathf.Lerp(_coverage, target, 1f - Mathf.Exp(-step / SmoothingSeconds));
            _coverageKnown = true;
        }
        SunDirection = _sun.GlobalTransform.Basis.Z.Normalized();
        _sunY = SunDirection.Y;
        Publish();
    }

    private void Publish()
    {
        RenderingServer.GlobalShaderParameterSet(ParamsParameter, new Vector4(_offset.X, _offset.Y, _coverage, BaseAltitudeMeters));
        RenderingServer.GlobalShaderParameterSet(ParamsBParameter, new Vector4(ThicknessMeters, Density, _sunY, 0f));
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
