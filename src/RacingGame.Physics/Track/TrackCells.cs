namespace RacingGame.Physics.Track;

/// <summary>Raw copy of the persistent fields of one cell of the rubber grid.</summary>
public readonly record struct RubberCell(float Rubber, float Marbles, float Debris);

/// <summary>Raw copy of the persistent fields of one cell of the water grid.</summary>
public readonly record struct WaterCell(float DepthMeters);
