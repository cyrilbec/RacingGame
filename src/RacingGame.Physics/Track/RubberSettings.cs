namespace RacingGame.Physics.Track;

public readonly record struct RubberSurfaceCoefficients(float DryGain, float WetLoss, float MarblesLoss, float DebrisLoss = 0f);

public sealed record RubberSettings
{
    public RubberSurfaceCoefficients Asphalt { get; init; } = new(.04f, .10f, .35f, .40f);
    public RubberSurfaceCoefficients Curb { get; init; } = new(.01f, .20f, .35f, .45f);
    public float DepositPerJoule { get; init; }
    public float MarblesPerJoule { get; init; }
    public float MarblesThresholdWatts { get; init; } = 15_000f;
    public float MarblesThrowMeters { get; init; } = 1.2f;
    public float MarblesSweepPerMeter { get; init; } = .05f;
    // Estimations initiales : transfert et balayage à calibrer ; projection désactivée par défaut.
    public float DebrisPerContamination { get; init; } = 1f;
    public float DebrisSplatRadiusMeters { get; init; } = .3f;
    public float DebrisThrowPerJoule { get; init; }
    public float DebrisSweepPerMeter { get; init; } = .08f;
    // Instantané lu seulement par l'affichage : chaque publication réécrit et renvoie une texture de toute la piste
    // (environ 3 ms d'image côté client sur Sebring), la gomme évolue bien plus lentement.
    public float PublishIntervalSeconds { get; init; } = 1f;
}
