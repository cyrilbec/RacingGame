using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Audio;

/// <summary>
/// Un essieu, tel que la physique le décrit : c'est la raideur de sa gomme qui donne la hauteur du crissement, et la baisse de son
/// frottement avec la vitesse de glissement qui l'entretient.
/// </summary>
/// <param name="StiffnessLongitudinal">Raideur de cisaillement de la gomme par mètre d'empreinte (N/m²), vers l'avant puis de côté.</param>
/// <param name="KineticShare">Part de l'adhérence qui reste à grande vitesse de glissement.</param>
/// <param name="FadeMps">Vitesse de glissement qui fait perdre l'essentiel du reste.</param>
public readonly record struct TireAcoustics(double StiffnessLongitudinal, double StiffnessLateral, double WidthM, double RadiusM,
    double RadialStiffness, double KineticShare, double FadeMps, double NominalLoadN)
{
    public static TireAcoustics Default => new(6.3e6, 9.3e6, .3, .34, 280000, .8, 5, 3300);

    public static TireAcoustics From(in VehicleSpecs specs, bool front)
    {
        TireAcoustics d = Default;
        PhysicsModelAxleSpecs? axle = front ? specs.PhysicsModel?.Front : specs.PhysicsModel?.Rear;
        SurfacePhysicsProfile road = specs.GetSurfaceProfile(SurfaceType.TarmacDry, front);
        return new(axle?.BrushStiffnessLongitudinalNPerM2 is > 0f and var x ? x : d.StiffnessLongitudinal,
            axle?.BrushStiffnessLateralNPerM2 is > 0f and var y ? y : d.StiffnessLateral,
            specs.GetTireModel(front).WidthMeters, specs.WheelRadius(front), specs.GetUnsprungWheel(front)?.TireRateNPerMeter ?? d.RadialStiffness,
            road.LateralSlidingGripFraction > 0f ? road.LateralSlidingGripFraction : .7, road.SlidingVelocityScaleMps > 0f ? road.SlidingVelocityScaleMps : 4,
            Math.Max(1000, specs.MassKg * 9.80665 / 4));
    }
}

/// <summary>Résistance des zones de la caisse, dans l'ordre de <see cref="DamageZone"/>, tirée de la loi d'écrasement de la physique.</summary>
public sealed record BodyAcoustics(double MassKg, double[] CrushForceN, double[] ElasticEnergyJ)
{
    public static BodyAcoustics From(in VehicleSpecs specs)
    {
        DamageSpecs law = specs.Damage ?? new DamageSpecs();
        DamageZone[] zones = Enum.GetValues<DamageZone>();
        return new(specs.MassKg, [.. zones.Select(z => (double)law.Zone(z).PlateauForceN)], [.. zones.Select(z => (double)law.Zone(z).ElasticEnergyJ)]);
    }
}

/// <summary>Niveaux choisis par l'utilisateur : pneus, secousses de roue, carrosserie.</summary>
public readonly record struct ContactGains(float Tires, float Bumps, float Body)
{
    public static ContactGains Full => new(1, 1, 1);
}

/// <summary>Ce que la physique dit de la voiture aux sons de contact.</summary>
public sealed record ContactAcoustics(TireAcoustics Front, TireAcoustics Rear, BodyAcoustics Body)
{
    /// <summary>Habitacle, d'où le pilote écoute.</summary>
    public CabinAcoustics Cabin { get; init; } = new(1.9, 1.4, 1.02, 0);
    /// <summary>Centre de masse depuis le milieu des essieux, au sol : la physique place la voiture par lui.</summary>
    public Vector3 CenterOfMass { get; init; }

    /// <summary>Demi-empattement, puis demi-voies avant et arrière (m) : d'où sort le son de chaque pneu.</summary>
    public Vector3 Layout { get; init; } = new(1.3f, .82f, .8f);

    /// <summary>Niveau du roulement des pneus ; 1 : le niveau calculé.</summary>
    public double RollLevel { get; init; } = 1;

    /// <param name="openCockpit01">1 : monoplace, sans toit.</param>
    /// <param name="rollLevel">Niveau du roulement des pneus de cette voiture.</param>
    public static ContactAcoustics From(in VehicleSpecs specs, double openCockpit01 = 0, double rollLevel = 1) =>
        new(TireAcoustics.From(in specs, true), TireAcoustics.From(in specs, false), BodyAcoustics.From(in specs))
        {
            Cabin = CabinAcoustics.From(in specs, openCockpit01),
            RollLevel = rollLevel,
            CenterOfMass = specs.CenterOfMassFromAxleMidpointMeters,
            Layout = .5f * new Vector3(specs.WheelbaseMeters, specs.FrontTrackMeters, specs.RearTrackMeters)
        };

    /// <summary>Empreinte d'une roue (avant gauche, avant droite, arrière gauche, arrière droite) dans le repère de la voiture.</summary>
    internal Vector3 Wheel(int wheel) => new(wheel < 2 ? Layout.X : -Layout.X, (wheel < 2 ? Layout.Y : Layout.Z) * (wheel % 2 == 0 ? 1 : -1), .05f);
}

/// <summary>
/// Ce que la physique ne dit pas : épaisseur et perte de la gomme, matériau de la carrosserie, et niveau de chaque famille (1 : le
/// niveau calculé). Les valeurs sont des ordres de grandeur, à valider à l'oreille.
/// </summary>
public sealed record ContactSoundSpec
{
    public double Squeal { get; set; } = 1;
    public double Scrub { get; set; } = 1;
    public double Roll { get; set; } = 1;
    public double Bumps { get; set; } = 1;
    public double Loose { get; set; } = 1;
    public double Crush { get; set; } = 1;
    public double Scrape { get; set; } = 1;
    public double Debris { get; set; } = 1;

    /// <summary>Épaisseur de gomme (mm) : plus elle est mince, plus le crissement est aigu.</summary>
    public double TreadMm { get; set; } = 5;
    /// <summary>Énergie perdue par la gomme à chaque oscillation : trop forte, le pneu ne crisse plus.</summary>
    public double TreadLoss { get; set; } = .1;
    /// <summary>Panneaux : stratifié de carbone de 2 mm par défaut.</summary>
    public PlateMaterial Panel { get; set; } = new(60e9, 1550, .002, .03);
    /// <summary>Longueur écrasée entre deux ruptures (mm) : courte pour un composite qui éclate, longue pour une tôle qui plie.</summary>
    public double RuptureMm { get; set; } = 4;
    /// <summary>Son à un mètre qui remplirait l'échelle numérique (Pa) ; le limiteur tasse ce qui dépasse la moitié.</summary>
    public double FullScalePa { get; set; } = 24;
}

/// <summary>
/// Un obstacle vu par le son. <paramref name="GrainM"/> : distance entre deux aspérités ; <paramref name="JointM"/> : entre deux
/// poteaux ou joints ; <paramref name="TouchSeconds"/> : durée d'un choc ponctuel, longue sur du mou ; <paramref name="Screech01"/> :
/// tendance à hurler sous le frottement.
/// </summary>
internal readonly record struct ObstacleAcoustics(PlateMaterial Plate, double LengthM, double HeightM, double CurvatureHz,
    double GrainM, double JointM, double TouchSeconds, double Screech01)
{
    /// <summary>Modules et masses volumiques usuels des matériaux ; pertes, fixations et grains estimés.</summary>
    public static ObstacleAcoustics Of(ImpactMaterial material) => material switch
    {
        // Profil W de 2,7 mm, 4 m entre éclissages, un poteau tous les 2 m.
        ImpactMaterial.Armco => new(new(200e9, 7850, .0027, .012), 4, .31, 90, .0015, 2, .00015, .7),
        ImpactMaterial.Tyres => new(new(8e6, 1100, .02, .35), .65, .65, 25, .012, .6, .006, 0),
        ImpactMaterial.Fence => new(new(200e9, 2200, .003, .02), 2.5, 2, 20, .05, 2.5, .0004, .1),
        ImpactMaterial.Grandstand => new(new(200e9, 7850, .0015, .02), 2, 1, 50, .003, 2, .0002, .3),
        ImpactMaterial.Ground => new(new(5e9, 2300, .2, .15), 3, 3, 0, .008, 0, .0003, 0),
        // Autre voiture : un panneau contre un panneau.
        ImpactMaterial.None => new(new(70e9, 2700, .0012, .04), 1.2, .7, 70, .002, 0, .0004, .15),
        _ => new(new(30e9, 2400, .2, .03), 4, .8, 0, .004, 4, .00025, .05)
    };
}
