namespace RacingGame.Physics.Track;

public readonly record struct RubberSurfaceCoefficients(float DryGain, float WetLoss, float MarblesLoss);

public sealed record RubberSettings
{
    public RubberSurfaceCoefficients Asphalt { get; init; } = new(.04f, .10f, .35f);
    public RubberSurfaceCoefficients Curb { get; init; } = new(.01f, .20f, .35f);
    public float DepositPerJoule { get; init; }
    public float MarblesPerJoule { get; init; }
    public float MarblesThresholdWatts { get; init; } = 15_000f;
    public float MarblesThrowMeters { get; init; } = 1.2f;
    public float MarblesSweepPerMeter { get; init; } = .05f;
    public float PublishIntervalSeconds { get; init; } = .25f;
}
