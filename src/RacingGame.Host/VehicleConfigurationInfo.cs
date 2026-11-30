using System.Numerics;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;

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
    public const string Race = DashboardPage.Race;
    public const string Tyres = DashboardPage.Tyres;
    public const string Engine = DashboardPage.Engine;
    public const string Timing = DashboardPage.Timing;
    public const string Setup = DashboardPage.Setup;
    public const string Race1 = DashboardPage.Race1;
    public const string Race2 = DashboardPage.Race2;
    public const string Qual = DashboardPage.Qual;
    public const string Drive = DashboardPage.Drive;
    public const string Timer = DashboardPage.Timer;
}

/// <summary>Noms des mises en page de tableau de bord (jumeau de <c>DashboardLayout</c>).</summary>
public static class DashboardLayoutId
{
    public const string Generic = DashboardLayout.Generic;
    public const string Gt3 = DashboardLayout.Gt3;
    public const string Amg = DashboardLayout.Amg;
    public const string LapTimer = DashboardLayout.LapTimer;
}

/// <summary>Une lame placée sur le modèle : repère de la vitre (rotation du repère ISO du corps vers la vitre) et pivot dans le repère du corps (m).</summary>
public readonly record struct WiperBladeGeometry(Quaternion GlassFromBody, Vector3 PivotBodyMeters);

/// <summary>Ce que le client résout sur le modèle (jumeau de la partie « repères » de <c>WiperSpecs</c>) : lames et moteur dans le repère ISO du corps.</summary>
public sealed record WiperGeometry(IReadOnlyList<WiperBladeGeometry> Blades, Vector3 MotorBodyMeters);

/// <summary>
/// Essuie-glaces joués hors boucle pour les outils de vérification du client : un <see cref="WiperSystem"/> construit des
/// spécifications de l'hôte, publié en <see cref="WipersView"/>.
/// </summary>
public sealed class WiperRehearsal
{
    private readonly WiperSystem _system;
    private readonly WiperSpecs _specs;

    internal WiperRehearsal(WiperSpecs specs)
    {
        _specs = specs;
        _system = new WiperSystem(specs);
    }

    public bool IsParked => _system.IsParked;

    /// <summary>Angle mené par la timonerie de la lame (rad).</summary>
    public float DriveAngleRad(int blade) => _system.Blade(blade).DriveAngleRad;

    /// <summary>Un pas : <paramref name="mode"/> 0 arrêt, 1 intermittent, 2 lent, 3 rapide.</summary>
    public void Step(float seconds, int mode, bool sweepFirst, Vector3 air, Vector3 gravity) =>
        _system.Step(seconds, (WiperMode)mode, sweepFirst, air, gravity);

    public WipersView View()
    {
        WiperPresentation p = _system.Presentation();
        return new WipersView { BladeCount = p.BladeCount, YawRad = p.YawRad, DriveAnglesRad = p.DriveAnglesRad, LiftRad = p.LiftRad };
    }

    /// <summary>Dynamique passive de la première lame sous un air et une force spécifique constants, à 120 Hz ; renvoie l'état publié (lacet, soulèvement).</summary>
    public WipersView Settle(Vector3 air, Vector3 specificForce, float seconds)
    {
        WiperDynamics dynamics = new(_specs.Dynamics);
        for (int i = 0; i < (int)(seconds * 120f); i++) dynamics.Step(1f / 120f, air, specificForce);
        return new WipersView { BladeCount = 1, YawRad = new Vector4(dynamics.YawRad, 0f, 0f, 0f), LiftRad = new Vector4(dynamics.LiftRad, 0f, 0f, 0f) };
    }
}

/// <summary>Transcription des sections du manifeste vers les jumeaux et résolution des spécifications d'essuie-glaces.</summary>
internal static class VehicleConfigurationInfo
{
    public static WipersInfo? Wipers(VehicleWipersConfiguration? wipers) => wipers is null ? null
        : new WipersInfo([.. wipers.Blades.Select(b => new WiperBladeInfo(b.Node, b.PivotMarker, b.SweepAngleDeg, b.RestAngleDeg, b.PhaseDeg, b.RadiusMeters))],
            wipers.Motor.Marker);

    public static DashboardDisplayInfo? Display(DashboardDisplayConfiguration? display) => display is null ? null
        : new DashboardDisplayInfo(display.Node, display.WidthPixels, display.HeightPixels, [.. display.UvOrigin], [.. display.UvSize],
            display.UvTransposed, display.Layout, [.. display.EffectivePages], display.FirstPage);

    /// <summary>Spécifications du solveur : celles du manifeste, avec les repères et positions que le client a relevés sur le modèle.</summary>
    public static WiperSpecs ResolveSpecs(VehicleWipersConfiguration configuration, WiperGeometry geometry)
    {
        WiperSpecs specs = configuration.ToSpecs();
        if (geometry.Blades.Count != specs.Blades.Count)
            throw new InvalidOperationException($"{geometry.Blades.Count} lames placées sur le modèle, {specs.Blades.Count} déclarées.");
        List<WiperBladeSpecs> blades = [];
        for (int i = 0; i < specs.Blades.Count; i++)
            blades.Add(specs.Blades[i] with { GlassFromBody = geometry.Blades[i].GlassFromBody, PivotBodyMeters = geometry.Blades[i].PivotBodyMeters });
        return specs with { Blades = blades, MotorBodyMeters = geometry.MotorBodyMeters };
    }
}
