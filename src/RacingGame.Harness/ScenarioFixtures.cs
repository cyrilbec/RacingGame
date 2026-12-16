using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Harness;

/// <summary>Données de scénario partagées entre l'ancienne suite et les projets de tests (plan 126).</summary>
public static class ScenarioFixtures
{
    // Sommets d'un pneu aux dimensions données (repère de la roue), dans les axes pour que l'hôte les mesure au bit près.
    public static Vector3[] TirePoints(float outer, float rim, float half)
    {
        List<Vector3> points = [];
        foreach (float axial in (float[])[-half, half])
            foreach (float radius in (float[])[outer, rim])
                points.AddRange([new(axial, radius, 0f), new(axial, 0f, radius), new(axial, -radius, 0f), new(axial, 0f, -radius)]);
        return [.. points];
    }
}

/// <summary>Commandes fixes : première, gaz 0,25, volant 0,03 rad.</summary>
public class FixedDriverCommands : IDriverCommandSource
{
    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
        new() { RequestedGear = 1, Throttle = .25f, SteeringWheelAngleRad = .03f };
}
