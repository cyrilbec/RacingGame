using System.Numerics;

namespace RacingGame.Host;

/// <summary>Essuie-glaces du manifeste (<c>visual.wipers</c>), partie géométrie lue par le client ; moteur et friction restent à l'hôte.</summary>
/// <param name="Blades">1 à 4 lames.</param>
/// <param name="MotorMarker">Marqueur du modèle qui place le moteur pour le son ; absent = le pivot de la première lame.</param>
public sealed record WipersInfo(IReadOnlyList<WiperBladeInfo> Blades, string? MotorMarker);

/// <summary>Une lame : nœud, marqueur du pivot, balayage et position de repos (degrés), phase (degrés), rayon (m).</summary>
public sealed record WiperBladeInfo(string Node, string PivotMarker, float SweepAngleDeg, float RestAngleDeg, float PhaseDeg, float RadiusMeters);

/// <summary>
/// Écran de tableau de bord du manifeste (<c>dashboardDisplay</c>, <c>lapTimerDisplay</c>), résolu par l'hôte : géométrie de chaque élément
/// (segments et points de pages déjà développés). Le client dessine <see cref="PageLayouts"/>[page] puis <see cref="Layers"/>, chaque élément
/// avec les valeurs de <c>DashboardScreenView.Elements[Slot]</c> ; il ne formate ni ne compare rien (docs/ARCHITECTURE.md, « Écrans de bord »).
/// </summary>
/// <param name="Pages">Identifiants des pages, dans l'ordre.</param>
/// <param name="FontFile">Police TrueType de l'écran, relative au paquet du véhicule ; null = police par défaut du client.</param>
/// <param name="PageLayouts">Éléments de chaque page, dans l'ordre de <paramref name="Pages"/>.</param>
/// <param name="Layers">Éléments des calques, à plat, dessinés après la page.</param>
/// <param name="Notice">Cadre de la notification d'une valeur changée ; null pour un écran sans notification.</param>
public sealed record DashboardDisplayInfo(string Node, int WidthPixels, int HeightPixels, IReadOnlyList<float> UvOrigin, IReadOnlyList<float> UvSize,
    bool UvTransposed, IReadOnlyList<string> Pages, string? FirstPage, HudColor Background, string? FontFile,
    IReadOnlyList<DashboardPageInfo> PageLayouts, IReadOnlyList<DashboardElementInfo> Layers, DashboardNoticeInfo? Notice);

/// <summary>Une page d'écran : identifiant et éléments, dans l'ordre de dessin.</summary>
public sealed record DashboardPageInfo(string Id, IReadOnlyList<DashboardElementInfo> Elements);

/// <summary>Primitive d'écran (voir « Écrans de bord », spécification des primitives).</summary>
public enum DashboardPrimitiveKind : byte { Rect = 0, Text = 1, Bar = 2, Arc = 3, Led = 4, Image = 5 }

/// <summary>Alignement d'un texte : X est le bord gauche, le centre ou le bord droit de la boîte de largeur <c>Width</c>.</summary>
public enum DashboardTextAlign : byte { Left = 0, Center = 1, Right = 2 }

/// <summary>Police d'un texte : celle de l'écran, ou chiffres à sept segments dessinés en polygones.</summary>
public enum DashboardFont : byte { Default = 0, SevenSegment = 1 }

/// <summary>Sens de remplissage d'une barre ; <see cref="Centered"/> part du milieu, fraction de −1 à 1.</summary>
public enum DashboardBarDirection : byte { Right = 0, Left = 1, Up = 2, Down = 3, Centered = 4 }

/// <summary>
/// Élément d'écran résolu. Boîte en pixels de l'image (Y = ligne de base d'un texte de police <see cref="DashboardFont.Default"/>) ;
/// <paramref name="Slot"/> = indice de ses valeurs dans <c>DashboardScreenView.Elements</c>.
/// </summary>
/// <param name="FixedText">Texte constant (le client l'affiche tel quel, sans limite de longueur) ; null = texte publié dans la vue.</param>
/// <param name="ImagePaths">Image, ou séquence d'images, relatives au paquet du véhicule ; vide hors <see cref="DashboardPrimitiveKind.Image"/>.</param>
/// <param name="PivotX">Pivot de la transformation animée (px de l'image).</param>
public sealed record DashboardElementInfo(DashboardPrimitiveKind Kind, int Slot, float X, float Y, float Width, float Height, string? FixedText,
    float FontSize, DashboardTextAlign Align, DashboardFont Font, int MaxLines, float StrokeWidth, DashboardBarDirection Direction,
    float StartDegrees, float EndDegrees, float Thickness, IReadOnlyList<string> ImagePaths, float PivotX, float PivotY);

/// <summary>Cadre de la notification d'une valeur changée : boîte, couleurs, texte (ligne de base à <paramref name="TextBaseline"/> du haut).</summary>
public sealed record DashboardNoticeInfo(float X, float Y, float Width, float Height, HudColor Fill, HudColor Stroke, float StrokeWidth,
    HudColor TextColor, float FontSize, float TextBaseline, float Padding, DashboardTextAlign Align, int MaxLines, bool Fade);

/// <summary>
/// Catalogue des sources nommées des écrans de bord, hors signaux (jumeau de <c>DashboardSource</c>) : les noms des signaux
/// (<see cref="DashboardSignalId"/>) sont aussi des sources ; les sources par roue prennent le suffixe <c>.fl</c>, <c>.fr</c>, <c>.rl</c>, <c>.rr</c>.
/// </summary>
public static class DashboardSourceId
{
    public const string IdleRpm = "idleRpm";
    public const string RedlineRpm = "redlineRpm";
    public const string PitLimitKph = "pitLimitKph";
    public const string WaterAlarmC = "waterAlarmC";
    public const string OilAlarmC = "oilAlarmC";
    public const string RpmFraction = "rpmFraction";
    public const string UpshiftFraction = "upshiftFraction";
    public const string FuelLiters = "fuelLiters";
    public const string FuelUsedLiters = "fuelUsedLiters";
    public const string FuelPerRunLiters = "fuelPerRunLiters";
    public const string FuelFlowLitersPerMinute = "fuelFlowLitersPerMinute";
    public const string FuelRangeSeconds = "fuelRangeSeconds";
    public const string EngineOff = "engineOff";
    public const string EngineMapCount = "engineMapCount";
    public const string EngineMapFraction = "engineMapFraction";
    public const string RunTimeSeconds = "runTimeSeconds";
    public const string LapTimeSeconds = "lapTimeSeconds";
    public const string LastRunSeconds = "lastRunSeconds";
    public const string StageElapsedSeconds = "stageElapsedSeconds";
    public const string TimerSeconds = "timerSeconds";
    public const string BestSeconds = "bestSeconds";
    public const string DeltaSeconds = "deltaSeconds";
    public const string PredictedSeconds = "predictedSeconds";
    public const string StageWaiting = "stageWaiting";
    public const string StageRunning = "stageRunning";
    public const string StageFinished = "stageFinished";
    public const string StageProgress01 = "stageProgress01";
    public const string CheckpointsPassed = "checkpointsPassed";
    public const string CheckpointCount = "checkpointCount";
    public const string ClockSeconds = "clockSeconds";
    public const string PageIndex = "pageIndex";
    public const string PageCount = "pageCount";
    public const string TireTempC = "tireTempC";
    public const string TirePressureBar = "tirePressureBar";
    public const string TireWear01 = "tireWear01";
    public const string BrakeTempC = "brakeTempC";
    public const string TireOptimalMinC = "tireOptimalMinC";
    public const string TireOptimalMaxC = "tireOptimalMaxC";
    public const string FlatSpotMm = "flatSpotMm";
    public const string EngineMapName = "engineMapName";
}

/// <summary>Une lame placée sur le modèle : repère de la vitre (rotation du repère ISO du corps vers la vitre) et pivot dans le repère du corps (m).</summary>
public readonly record struct WiperBladeGeometry(Quaternion GlassFromBody, Vector3 PivotBodyMeters);

/// <summary>Ce que le client résout sur le modèle (jumeau de la partie « repères » de <c>WiperSpecs</c>) : lames et moteur dans le repère ISO du corps.</summary>
public sealed record WiperGeometry(IReadOnlyList<WiperBladeGeometry> Blades, Vector3 MotorBodyMeters);
