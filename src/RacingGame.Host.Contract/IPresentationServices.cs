using System.Numerics;
using RacingGame.Host.Presentation;

namespace RacingGame.Host;

/// <summary>
/// Conversions de repère sans état, appelées au chargement ou une fois par image.
/// </summary>
public interface IPresentationServices
{
    /// <summary>Conversion ISO 8855 vers le repère du moteur Godot (positions et rotations).</summary>
    /// <summary>Direction ISO 8855 exprimée dans le repère du moteur donné (sans échelle).</summary>
    Vector3 ToEngineDirection(HostEngine engine, Vector3 iso);
    Vector3 ToGodotPosition(Vector3 iso);
    Vector3 ToIsoPosition(Vector3 godot);
    Quaternion ToGodotRotation(Quaternion iso);
}
