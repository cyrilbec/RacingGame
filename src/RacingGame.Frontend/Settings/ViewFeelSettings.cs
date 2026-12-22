namespace RacingGame.Frontend.Settings;

// Accesseurs set et non init : avec init, le désérialiseur généré remet à false ou 0 un champ absent du fichier.
/// <summary>
/// Réglages de ressenti de la vue (<c>view-feel.json</c>), communs à tous les véhicules : volant virtuel, extrapolation, regard vers le
/// virage, horizon, géométrie de l'écran pour le calcul du champ de vision, suivi de tête OpenTrack.
/// </summary>
public sealed record ViewFeelSettings
{
    public const string FileName = "view-feel.json";

    public static ViewFeelSettings Default { get; } = new();

    /// <summary>Volant et mains affichés d'après la dernière lecture du volant physique (volant réel seulement, jamais en rejeu).</summary>
    public bool LiveWheel { get; set; } = true;
    /// <summary>Extrapolation courte de l'image (au plus 8 ms et un intervalle d'image) ; désactivée par défaut.</summary>
    public bool Extrapolation { get; set; }
    /// <summary>Regard vers le virage, en % de l'angle calculé (0 : aucun). Vues habitacle et capot.</summary>
    public float LookAheadPercent { get; set; }
    /// <summary>Part, en %, du roulis et du tangage de la caisse retirée de la vue (0 : aucune). Vues habitacle et capot.</summary>
    public float HorizonStabilizationPercent { get; set; }

    public float ScreenDiagonalInches { get; set; } = 27f;
    /// <summary>Largeur sur hauteur d'un écran (16/9 par défaut).</summary>
    public float ScreenAspect { get; set; } = 16f / 9f;
    public float EyeDistanceCm { get; set; } = 70f;
    /// <summary>Nombre d'écrans côte à côte : 1 ou 3.</summary>
    public int ScreenCount { get; set; } = 1;

    public bool HeadTracking { get; set; }
    public int HeadTrackingPort { get; set; } = DefaultHeadTrackingPort;
    /// <summary>Écoute sur toutes les interfaces au lieu de 127.0.0.1 seul ; refusé par défaut.</summary>
    public bool HeadTrackingAllInterfaces { get; set; }
    public bool HeadTrackingInvertYaw { get; set; }
    public bool HeadTrackingInvertPitch { get; set; }
    public bool HeadTrackingInvertRoll { get; set; }

    public const int DefaultHeadTrackingPort = 4242;
    public const int MinHeadTrackingPort = 1024, MaxHeadTrackingPort = 65535;
    public const float MinDiagonalInches = 10f, MaxDiagonalInches = 120f;
    public const float MinAspect = 1f, MaxAspect = 4f;
    public const float MinEyeDistanceCm = 20f, MaxEyeDistanceCm = 250f;

    /// <summary>Valeurs ramenées dans leurs plages ; une valeur non finie reprend son défaut.</summary>
    public ViewFeelSettings Normalized() => this with
    {
        LookAheadPercent = Clamp(LookAheadPercent, 0f, 100f, 0f),
        HorizonStabilizationPercent = Clamp(HorizonStabilizationPercent, 0f, 100f, 0f),
        ScreenDiagonalInches = Clamp(ScreenDiagonalInches, MinDiagonalInches, MaxDiagonalInches, 27f),
        ScreenAspect = Clamp(ScreenAspect, MinAspect, MaxAspect, 16f / 9f),
        EyeDistanceCm = Clamp(EyeDistanceCm, MinEyeDistanceCm, MaxEyeDistanceCm, 70f),
        ScreenCount = ScreenCount == 3 ? 3 : 1,
        HeadTrackingPort = Math.Clamp(HeadTrackingPort, MinHeadTrackingPort, MaxHeadTrackingPort),
    };

    private static float Clamp(float value, float min, float max, float fallback) =>
        float.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

    public static ViewFeelSettings Load(string directory) =>
        SettingsFile.Read(directory, FileName, FrontendJsonContext.Default.ViewFeelSettings)?.Normalized() ?? Default;

    public bool Save(string directory) =>
        SettingsFile.Write(directory, FileName, Normalized(), FrontendJsonContext.Default.ViewFeelSettings);
}
