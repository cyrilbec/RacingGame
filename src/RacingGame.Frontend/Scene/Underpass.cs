using System.Numerics;
using RacingGame.Frontend.Content;

namespace RacingGame.Frontend.Scene;

/// <summary>Passage couvert (Godot <c>WorldEnvironmentBuilder.Underpass</c>), positions et direction en repère ISO 8855, mètres.</summary>
public readonly record struct Underpass(float Station, Vector3 CenterMeters, Vector3 Forward, float LengthMeters, float WidthMeters,
    float CeilingMeters, float SkewMeters, float Ambient)
{
    public static Underpass[] Read(IContentStore store, string stageId) => throw new NotImplementedException();
}
