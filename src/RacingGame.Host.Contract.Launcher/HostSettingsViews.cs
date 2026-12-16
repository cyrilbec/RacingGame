namespace RacingGame.Host;

/// <summary>Jumelle de <c>DamageMode</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostDamageMode : byte { Off, VisualOnly, Full }

/// <summary>Réglage « Oiseaux » (plan 64).</summary>
public enum HostBirdDensity { None, Few, Normal }

/// <summary>Jumelle de <c>wildlife-settings.json</c> : densité des oiseaux.</summary>
public sealed record WildlifeSettingsView(HostBirdDensity Birds);

/// <summary>Jumelle de <c>MirrorId</c> (mêmes noms, mêmes valeurs).</summary>
public enum HostMirror { Left, Right, Center }

/// <summary>Jumelle de <c>MirrorAdjustment</c> (degrés de glace).</summary>
public readonly record struct MirrorView(float YawDegrees, float PitchDegrees);

/// <summary>Jumelle de <c>SeatAdjustment</c> (décalage du siège).</summary>
public readonly record struct SeatView(float ForwardMeters, float UpMeters, float PitchDegrees);

/// <summary>Jumelle de <c>WeatherSettings</c> (<c>weather-settings.json</c>).</summary>
public sealed record WeatherSettingsView(int Preset, int Intensity, int Seed, int ScaleIndex, int InitialIndex, string Compound,
    int Wind = 0, int WindDirection = 45, bool WindCar = true, int Temperature = 20, bool ClimateProposal = true, int TireBlanketC = 0);

/// <summary>Jumelle de <c>SimulationSettings</c> (<c>simulation-settings.json</c>), pour l'importation des anciens réglages.</summary>
public sealed record SimulationSettingsView(int FrequencyHz, int ForceFeedbackHz, bool HighPriority, int? AffinityCore, int MaxCatchUpBatches, bool TracksidePhysics = true, bool TireBarriers = true);

/// <summary>Jumelle de <c>VehicleUserSettings</c> (sans <c>Unknown</c> ni <c>IsDefault</c>, internes au magasin).</summary>
public sealed record UserSettingsView
{
    public float InteriorFovDegrees { get; init; }
    /// <summary>FOV de la vue capot choisi par l'utilisateur ; null = celui du manifeste.</summary>
    public float? HoodFovDegrees { get; init; }
    public float ViewMotionPercent { get; init; }
    public SeatView Seat { get; init; }
    public int? AbsLevel { get; init; }
    public int? TcLevel { get; init; }
    public float? BrakeBiasOffsetPercent { get; init; }
    public int? ThrottleLevel { get; init; }
    public int? EngineMap { get; init; }
    /// <summary>Poids de la direction choisi pour ce véhicule (0 à 1) ; null = défaut du manifeste, puis valeur du profil.</summary>
    public float? SteeringWeight { get; init; }
    /// <summary>Livrée choisie pour ce véhicule (identifiant de <c>visual.liveries</c>) ; null = celle du manifeste.</summary>
    public string? LiveryId { get; init; }
    public MirrorView MirrorLeft { get; init; }
    public MirrorView MirrorRight { get; init; }
    public MirrorView MirrorCenter { get; init; }
    public bool? MirrorLeftCustom { get; init; }
    public bool? MirrorRightCustom { get; init; }
    public bool? MirrorCenterCustom { get; init; }
    public HostDamageMode DamageMode { get; init; }
}
