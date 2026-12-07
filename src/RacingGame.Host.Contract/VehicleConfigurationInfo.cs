using System.Numerics;

namespace RacingGame.Host;

/// <summary>Essuie-glaces du manifeste (<c>visual.wipers</c>), partie géométrie lue par le client ; moteur et friction restent à l'hôte.</summary>
/// <param name="Blades">1 à 4 lames.</param>
/// <param name="MotorMarker">Marqueur du modèle qui place le moteur pour le son ; absent = le pivot de la première lame.</param>
public sealed record WipersInfo(IReadOnlyList<WiperBladeInfo> Blades, string? MotorMarker);

/// <summary>Une lame : nœud, marqueur du pivot, balayage et position de repos (degrés), phase (degrés), rayon (m).</summary>
public sealed record WiperBladeInfo(string Node, string PivotMarker, float SweepAngleDeg, float RestAngleDeg, float PhaseDeg, float RadiusMeters);

/// <summary>Écran de tableau de bord du manifeste (<c>dashboardDisplay</c>, <c>lapTimerDisplay</c>) ; pages effectives résolues.</summary>
public sealed record DashboardDisplayInfo(string Node, int WidthPixels, int HeightPixels, IReadOnlyList<float> UvOrigin, IReadOnlyList<float> UvSize,
    bool UvTransposed, string Layout, IReadOnlyList<string> Pages, string? FirstPage);

/// <summary>Noms des pages de tableau de bord (jumeau de <c>DashboardPage</c>).</summary>
public static class DashboardPageId
{
    public const string Race = "race";
    public const string Tyres = "tyres";
    public const string Engine = "engine";
    public const string Timing = "timing";
    public const string Setup = "setup";
    public const string Race1 = "race1";
    public const string Race2 = "race2";
    public const string Qual = "qual";
    public const string Drive = "drive";
    public const string Timer = "timer";
}

/// <summary>Noms des mises en page de tableau de bord (jumeau de <c>DashboardLayout</c>).</summary>
public static class DashboardLayoutId
{
    public const string Generic = "generic";
    public const string Gt3 = "gt3";
    public const string Amg = "amg";
    public const string LapTimer = "lapTimer";
}

/// <summary>Une lame placée sur le modèle : repère de la vitre (rotation du repère ISO du corps vers la vitre) et pivot dans le repère du corps (m).</summary>
public readonly record struct WiperBladeGeometry(Quaternion GlassFromBody, Vector3 PivotBodyMeters);

/// <summary>Ce que le client résout sur le modèle (jumeau de la partie « repères » de <c>WiperSpecs</c>) : lames et moteur dans le repère ISO du corps.</summary>
public sealed record WiperGeometry(IReadOnlyList<WiperBladeGeometry> Blades, Vector3 MotorBodyMeters);
