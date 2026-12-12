using System.Numerics;
using System.Reflection;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Configuration;
using RacingGame.Session;
using RacingGame.Session.Hosting;
using RacingGame.Session.Replay;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Glisse avant de se retourner : sur sol plat, la voiture suit un cercle de 35 m à vitesse croissante (1,5 km/h par seconde)
/// jusqu'à quitter le cercle. Une voiture de course sature ses pneus bien avant son seuil de retournement (demi-voie sur hauteur
/// du centre de gravité) : l'inclinaison de la caisse reste celle du roulis de suspension, sous 12°.
/// Cas d'origine : IndyCar à 0,46 m de centre de gravité, retournée en appui à 92 km/h au virage 6 de Long Beach.
/// </summary>
internal static class RolloverScenarios
{
    private const float Dt = 1f / 400f;
    private const float Radius = 35f;
    private const float MaxTiltDeg = 12f;
    private static readonly FieldInfo Velocity = typeof(VehicleSimulator).GetField("_velocity", BindingFlags.NonPublic | BindingFlags.Instance)!;

    public static void SlidesBeforeRolling(string label, VehicleSpecs specs)
    {
        VehicleSimulator sim = new();
        sim.SetVehicleSpecs(in specs);
        sim.SetTrackQuery(new FlatTrack(SurfaceType.TarmacDry));
        sim.Reset(new VehicleSpawn(new Vector3(0f, 0f, specs.CenterOfMassHeightMeters), Quaternion.Identity, 0));
        for (int i = 0; i < 200; i++) sim.Step(Dt, new DriverInputs { Brake = 1 });
        float target = 60f / 3.6f;
        Velocity.SetValue(sim, Vector3.UnitX * target);
        Vector2 center = new(0f, Radius);
        float maxTilt = 0f, tiltSpeed = 0f, slideSpeed = 0f;
        VehicleState state = sim.Step(Dt, new DriverInputs { RequestedGear = 3 }).State;
        for (int tick = 0; tick < 90 * 400; tick++)
        {
            target += 1.5f / 3.6f * Dt;
            Vector2 xy = new(state.PositionMeters.X, state.PositionMeters.Y);
            Vector2 radial = xy - center;
            if (MathF.Abs(radial.Length() - Radius) > 4f) { slideSpeed = state.LinearVelocityMps.Length() * 3.6f; break; }
            Vector3 fwd3 = Vector3.Transform(Vector3.UnitX, state.Orientation);
            Vector2 forward = Vector2.Normalize(new Vector2(fwd3.X, fwd3.Y));
            float v = state.LinearVelocityMps.Length();
            float angle = MathF.Atan2(radial.Y, radial.X) + MathF.Max(8f, v * .5f) / Radius;
            Vector2 aim = center + Radius * new Vector2(MathF.Cos(angle), MathF.Sin(angle)) - xy;
            float alpha = MathF.Atan2(forward.X * aim.Y - forward.Y * aim.X, Vector2.Dot(forward, aim));
            float wheel = MathF.Atan(2f * specs.WheelbaseMeters * MathF.Sin(alpha) / aim.Length());
            float error = target - Vector2.Dot(new Vector2(state.LinearVelocityMps.X, state.LinearVelocityMps.Y), forward);
            int gear = v < 22f ? 3 : v < 30f ? 4 : 5;
            state = sim.Step(Dt, new DriverInputs
            {
                RequestedGear = gear, SteeringWheelAngleRad = wheel * specs.SteeringRatio,
                Throttle = Math.Clamp(.3f + error * .4f, 0f, 1f), Brake = Math.Clamp(-error * .3f, 0f, 1f)
            }).State;
            Vector3 up = Vector3.Transform(Vector3.UnitZ, state.Orientation);
            float tilt = MathF.Acos(Math.Clamp(up.Z, -1f, 1f)) * 180f / MathF.PI;
            if (tilt > maxTilt) { maxTilt = tilt; tiltSpeed = state.LinearVelocityMps.Length() * 3.6f; }
            if (tilt > 60f) break;
        }
        float rollover = MathF.Min(specs.FrontTrackMeters, specs.RearTrackMeters) * .5f / specs.CenterOfMassHeightMeters;
        Console.WriteLine($"  {label} : centre de gravité {specs.CenterOfMassHeightMeters:F3} m, seuil statique {rollover:F2} g ; " +
            $"inclinaison max {maxTilt:F1}° à {tiltSpeed:F0} km/h, sortie du cercle à {slideSpeed:F0} km/h");
        if (slideSpeed == 0f || maxTilt >= MaxTiltDeg)
            throw new InvalidOperationException($"{label} : inclinaison {maxTilt:F1}° à {tiltSpeed:F0} km/h sur le cercle de {Radius:F0} m " +
                $"({(slideSpeed == 0f ? "pas de glissade" : $"glissade à {slideSpeed:F0} km/h")}) : la voiture se renverse avant de glisser (< {MaxTiltDeg}° attendu).");
    }

    /// <summary>
    /// Replay du joueur (12 décembre 2026) : IndyCar retournée en appui au virage 6 de Long Beach à t = 35,5 s, centre de gravité
    /// alors à 0,46 m. Les commandes enregistrées sont rejouées sur le manifeste livré : la caisse ne doit jamais dépasser 12°.
    /// </summary>
    public static void PlayerReplay(string label, VehicleConfiguration configuration, StageSetup stage, string path)
    {
        ReplayFile file = ReplayFile.Load(path);
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        ComposedSession composed = SessionComposer.Compose(new(configuration, specs, stage, new SimulationRate(file.Header.PhysicsHz), Replay: file));
        VehicleSpawn spawn = composed.Spawn;
        composed.Session.Reset(in spawn);
        float maxTilt = 0f, at = 0f;
        for (int i = 0; i < file.StepCount; i++)
        {
            VehicleState state = composed.Session.Advance().Vehicle.State;
            Vector3 up = Vector3.Transform(Vector3.UnitZ, state.Orientation);
            float tilt = MathF.Acos(Math.Clamp(up.Z, -1f, 1f)) * 180f / MathF.PI;
            if (tilt > maxTilt) { maxTilt = tilt; at = i / (float)file.Header.PhysicsHz; }
        }
        Console.WriteLine($"  {label} : inclinaison max {maxTilt:F1}° à t = {at:F2} s sur {file.DurationSeconds:F1} s rejouées");
        if (maxTilt >= MaxTiltDeg)
            throw new InvalidOperationException($"{label} : inclinaison {maxTilt:F1}° à t = {at:F2} s : la voiture se renverse avec les commandes du joueur (< {MaxTiltDeg}° attendu).");
    }
}
