using System.Runtime.InteropServices;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Hosting;

namespace RacingGame.Host;

/// <summary>Outils de diagnostic de l'hôte, sans moteur ni périphérique (plan 38, contrat-entete.md).</summary>
public static class HostDiagnostics
{
    private const ulong FnvBasis = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    /// <summary>
    /// Empreinte du solveur : compose une session sans adversaire ni audio, la fait avancer de <paramref name="steps"/> pas sous un pilote
    /// scripté et hache (FNV-1a 64 bits) à chaque pas la position et l'orientation de la caisse publiées.
    /// </summary>
    public static ulong SolverHash(HostContent content, string vehicleId, string stageId, int steps)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(steps);
        using GameHost host = GameHost.Create(new HostOptions
        {
            Content = content,
            VehicleId = vehicleId,
            StageId = stageId,
            DriverOverride = new ScriptedDriver(steps),
        });
        host.Compose();
        ComposedSession composed = host.ComposedSession;
        PhysicsSession session = composed.Session;
        VehicleSpawn spawn = composed.Spawn;
        session.Reset(in spawn);

        ulong hash = FnvBasis;
        for (int i = 0; i < steps; i++)
        {
            VehicleState state = session.Advance().Vehicle.State;
            System.Numerics.Vector3 position = state.PositionMeters;
            System.Numerics.Quaternion orientation = state.Orientation;
            hash = Hash(hash, MemoryMarshal.AsBytes(new ReadOnlySpan<System.Numerics.Vector3>(in position)));
            hash = Hash(hash, MemoryMarshal.AsBytes(new ReadOnlySpan<System.Numerics.Quaternion>(in orientation)));
        }
        return hash;
    }

    private static ulong Hash(ulong hash, ReadOnlySpan<byte> bytes)
    {
        foreach (byte b in bytes)
        {
            hash ^= b;
            hash *= FnvPrime;
        }
        return hash;
    }

    private sealed class ScriptedDriver(int steps) : IDriverCommandSource
    {
        public bool ReadsSharedTrackState => false;

        public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
        {
            double t = step.StepNumber * (double)step.DeltaSeconds;
            return new DriverInputs
            {
                Throttle = step.StepNumber < steps / 2 ? 0.6f : 0.3f,
                Brake = 0f,
                SteeringWheelAngleRad = (float)(0.05 * Math.Sin(2 * Math.PI * t / 4.0)),
                RequestedGear = t < 3.0 ? 1 : 2,
            };
        }
    }
}
