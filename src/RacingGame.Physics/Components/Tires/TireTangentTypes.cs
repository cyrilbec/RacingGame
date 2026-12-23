using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>Résultat de l'étape 4 d'une roue en mode nouveau : efforts de contact, moment d'auto-alignement et raideurs de carcasse publiées. <c>RollingCoefficient</c> : Crr pondéré des surfaces revêtues (sans unité), appliqué par le solveur en moment sur la roue. <c>LaneShare0..2</c> : part de la puissance de glissement de chaque bande thermique (0 à 1, somme 1, ou 0 si l'empreinte n'est pas en bandes ou si rien ne glisse).</summary>
internal readonly record struct TangentResult(float ForceX, float ForceY, float AligningMoment, float TwistMoment, float PneumaticTrail,
    float Saturation, float LimitX, float LimitY, float LongitudinalCarcass, float LateralCarcass, float RollingCoefficient = 0f,
    float LaneShare0 = 0f, float LaneShare1 = 0f, float LaneShare2 = 0f);

/// <summary>Une surface du contact, déjà évaluée par le solveur : poids, profil, échelle de grip (charge, aquaplanage) et chaussée.</summary>
internal struct TireSurfaceContact
{
    public float Weight;
    public SurfacePhysicsProfile Profile;
    public float GripScale;
    public bool Paved;
}

/// <summary>Entrées d'une roue pour <see cref="DiscreteBrushModel.Step"/> : surfaces évaluées et grandeurs du début du pas.</summary>
internal readonly ref struct TireTangentInput(ReadOnlySpan<TireSurfaceContact> surfaces, float normalLoad, float longitudinalSpeed,
    float lateralSpeed, float treadSpeed, float slipVelocity, float inwardCamber, float thermalGrip, float lift, float twistDelta, float dt,
    float wheelRadius, float tireRateNPerMeter, bool hasSteering, float pressureRatio = 0f, float widthMeters = 0f, float patchYawRate = 0f,
    ReadOnlySpan<float> laneTemperaturesC = default, TireModelSettings tire = default, ReadOnlySpan<float> bandGround = default,
    ReadOnlySpan<float> bandSurfaces = default, float directionSpeed = float.NaN, TireFlatSpotState? flatSpots = null, float flatSpinFrom = 0f,
    float flatSpinTo = 0f, float flatMeanDeficit = 0f, float meanTemperatureC = 0f)
{
    public readonly ReadOnlySpan<TireSurfaceContact> Surfaces = surfaces;
    public readonly float NormalLoad = normalLoad, LongitudinalSpeed = longitudinalSpeed, LateralSpeed = lateralSpeed, TreadSpeed = treadSpeed,
        SlipVelocity = slipVelocity, InwardCamber = inwardCamber, ThermalGrip = thermalGrip, Lift = lift, TwistDelta = twistDelta, Dt = dt,
        WheelRadius = wheelRadius, TireRateNPerMeter = tireRateNPerMeter;
    public readonly bool HasSteering = hasSteering;
    /// <summary>Vitesse dont le signe donne le sens de défilement des éléments (m/s) : la bande de roulement, ou la jante quand la ceinture tourne (NaN = la bande). Un enroulement de quelques µrad/s qui change de signe ne doit pas inverser la brosse.</summary>
    public readonly float DirectionSpeed = float.IsNaN(directionSpeed) ? treadSpeed : directionSpeed;
    /// <summary>Pression relative <c>dp = (p - p0) / p0</c>.</summary>
    public readonly float PressureRatio = pressureRatio;
    /// <summary>Largeur du pneu (m) : étendue des bandes ; 0 = 0,30 m.</summary>
    public readonly float WidthMeters = widthMeters;
    /// <summary>Vitesse de rotation de l'empreinte autour de sa normale (rad/s, lacet de la caisse projeté sur la normale du sol, + vers la gauche).</summary>
    public readonly float PatchYawRate = patchYawRate;
    /// <summary>Température de surface de contact de chaque bande thermique (°C), trois valeurs du côté +Y au côté -Y ; vide = inconnue.</summary>
    public readonly ReadOnlySpan<float> LaneTemperaturesC = laneTemperaturesC;
    /// <summary>Réglages du pneu de l'essieu (fenêtre de température, pertes à froid et à chaud) pour l'adhérence locale.</summary>
    public readonly TireModelSettings Tire = tire;
    /// <summary>Part de l'appui vertical de chaque bande (hauteur de sol par bande, somme 1, bande 0 du côté +Y) ; vide = appui réparti par le carrossage et la pression seuls.</summary>
    public readonly ReadOnlySpan<float> BandGround = bandGround;
    /// <summary>Poids de chaque surface sous chaque bande (une ligne de <c>Surfaces.Length</c> poids par bande, somme 1) ; vide = surfaces de l'empreinte communes à toutes les bandes.</summary>
    public readonly ReadOnlySpan<float> BandSurfaces = bandSurfaces;
    /// <summary>Plats de la voiture (null = aucun) : la brosse y lit, sous l'empreinte, le profil de rayon et la surchauffe de la gomme amincie ; rien n'est lu sous 0,02 mm de profondeur.</summary>
    public readonly TireFlatSpotState? FlatSpots = flatSpots;
    /// <summary>Angle matière balayé pendant le pas, de <c>FlatSpinFrom</c> à <c>FlatSpinTo</c> (rad) : l'empreinte y est lue en moyenne sur l'arc.</summary>
    public readonly float FlatSpinFrom = flatSpinFrom, FlatSpinTo = flatSpinTo;
    /// <summary>Déficit de rayon moyen sous l'empreinte (m), déjà retiré de l'écrasement par le solveur ; la brosse n'en répartit que l'écart local.</summary>
    public readonly float FlatMeanDeficit = flatMeanDeficit;
    /// <summary>Température moyenne du pneu (°C) : référence de la surchauffe d'un plat quand l'adhérence n'est pas locale par élément.</summary>
    public readonly float MeanTemperatureC = meanTemperatureC;
}
