using System.Numerics;
using RacingGame.Host;

// Client factice : ne connaît que l'espace de noms RacingGame.Host. Il construit son modèle de la voiture depuis
// SessionInfo, applique chaque FrameView et HostBuffers sans allocation et lit les événements. Le scénario « frontière : client factice »
// vérifie que ce fichier ne contient aucun jeton interdit du contrat de frontière. Espace de noms global : le nom du projet de scénarios
// contiendrait lui-même un jeton interdit.
public sealed class ProbeClient
{
    private readonly float _wheelRadius;
    private readonly float[] _zoneBounds;
    private readonly Vector3[] _wheelRest = new Vector3[4];
    private readonly int _eventBudget = HostBufferLimits.EventCapacity;

    // Résultats lus par le scénario.
    public int Frames, Resets, Notices, Actions, SkidPointsSeen, RubberBytes, WaterBytes;
    public float MaxSpeedMps, MaxRain01, MaxCrush, MaxWeight, MaxWheelSpinRad, MaxGear, MaxLateral;
    public long LastTick;
    public uint LastAttempt;
    public double Checksum;
    // Adversaires : véhicules de SessionInfo, nombre et mouvement lus dans FrameView.Opponents.
    public int OpponentInfoCount, OpponentCount;
    public float MaxOpponentSpinRad, MaxOpponentSteerRad, MaxOpponentSuspensionMeters;
    public Vector3 LastOpponentPosition;

    // Véhicule : dimensions, zones de dégâts et pose de départ lues dans SessionInfo, jamais dans le solveur.
    public ProbeClient(SessionInfo info)
    {
        _wheelRadius = info.Vehicle.Dynamics.WheelRadiusMeters;
        OpponentInfoCount = info.Opponents.Count;
        _zoneBounds = info.Vehicle.DamageZones.ToArray();
        float half = info.Vehicle.Dynamics.FrontTrackMeters * .5f;
        float front = info.Vehicle.Dynamics.FrontAxleOffsetMeters, rear = info.Vehicle.Dynamics.RearAxleOffsetMeters;
        _wheelRest[0] = new Vector3(front, half, _wheelRadius); _wheelRest[1] = new Vector3(front, -half, _wheelRadius);
        _wheelRest[2] = new Vector3(rear, half, _wheelRadius); _wheelRest[3] = new Vector3(rear, -half, _wheelRadius);
    }

    // Image : corps, roues, dynamique, pneus, tableau de bord, spéciale, dégâts, essuie-glaces, caméra, météo, rejeu, commandes, sol.
    public void Apply(in FrameView view, IHostBuffers buffers, IHostEvents events)
    {
        Frames++;
        if (view.AttemptId != LastAttempt && Frames > 1) Resets++;
        LastAttempt = view.AttemptId; LastTick = view.Tick;
        Checksum += view.Body.Position.X + view.Body.Rotation.W + view.SimulatedSeconds;
        for (int i = 0; i < 4; i++)
        {
            WheelView wheel = view.Wheels[i];
            MaxWheelSpinRad = MathF.Max(MaxWheelSpinRad, MathF.Abs(wheel.AngularSpeedRadPerSec));
            Checksum += wheel.Hub.Position.Z + wheel.SteerRadians + wheel.SuspensionMeters + wheel.CamberRad + _wheelRest[i].X;
        }
        MaxSpeedMps = MathF.Max(MaxSpeedMps, view.Dynamics.SpeedMps);
        MaxGear = MathF.Max(MaxGear, view.Dynamics.Gear);
        MaxLateral = MathF.Max(MaxLateral, MathF.Abs(view.Dynamics.Motion.SpecificForce.Y));
        Checksum += view.Dynamics.EngineRpm + view.Dynamics.CenterOfMassFromAxleMidpoint.X + view.Dynamics.Hub.OrientationIso.W + view.Dynamics.Hub.Wheels[0].WheelCenter.X;
        Checksum += view.Tyres.TemperatureC.X + view.Tyres.PressureBar.Y + view.Tyres.Cells[0].X + view.Tyres.Shapes[0].Radial + view.Tyres.Emissions[0].RubberSmokeKg;
        Checksum += view.Dashboard.Values[0] + view.Dashboard.AvailableMask + view.Stage.ElapsedSeconds + view.Stage.Progress01 + view.Stage.State;
        for (int z = 0; z < 10; z++)
        {
            MaxCrush = MathF.Max(MaxCrush, view.Damage.CrushMeters[z] / MathF.Max(_zoneBounds[z], 1e-4f));
            MaxWeight = MathF.Max(MaxWeight, view.Damage.ZoneWeight01[z]);
        }
        Checksum += view.Damage.EngineDamage01 + view.Wipers.BladeCount + view.Wipers.YawRad.X + view.Camera.Pose.Position.Y + view.Camera.FovDegrees + view.Camera.ViewIndex;
        MaxRain01 = MathF.Max(MaxRain01, view.Weather.Rain01);
        Checksum += view.Weather.Look.SunFactor + view.Weather.RainRateMmPerHour + view.Weather.HudIntensityPercent + view.Weather.HudTrend + view.Weather.HudWaterLevel + view.Weather.CloudCover01 + view.Weather.AirTemperatureC;
        Checksum += view.Replay.Active + view.Replay.TimeScale + view.Inputs.Throttle01 + view.Inputs.SteeringWheelRadians + view.Ground.SkidPointCount;

        // Adversaires : pose de la caisse et des roues.
        OpponentCount = view.OpponentCount;
        for (int i = 0; i < view.OpponentCount; i++)
        {
            OpponentView opponent = view.Opponents[i];
            LastOpponentPosition = opponent.Body.Position;
            Checksum += opponent.Body.Position.X + opponent.Body.Rotation.W;
            for (int w = 0; w < 4; w++)
            {
                OpponentWheel wheel = opponent.Wheels[w];
                MaxOpponentSpinRad = MathF.Max(MaxOpponentSpinRad, MathF.Abs(wheel.SpinRad));
                MaxOpponentSteerRad = MathF.Max(MaxOpponentSteerRad, MathF.Abs(wheel.SteerRad));
                MaxOpponentSuspensionMeters = MathF.Max(MaxOpponentSuspensionMeters, MathF.Abs(wheel.SuspensionMeters));
                Checksum += wheel.SpinRad + wheel.SteerRad + wheel.SuspensionMeters;
            }
        }

        // Fantôme : même pose qu'un adversaire, lue seulement s'il est visible.
        if (view.GhostVisible != 0)
        {
            OpponentView ghost = view.Ghost;
            Checksum += ghost.Body.Position.X + ghost.Body.Rotation.W;
            for (int w = 0; w < 4; w++) Checksum += ghost.Wheels[w].SpinRad + ghost.Wheels[w].SteerRad + ghost.Wheels[w].SuspensionMeters;
        }

        // Tampons variables, valables jusqu'au Tick suivant.
        SkidPointsSeen += buffers.SkidPoints.Length;
        RubberBytes = buffers.RubberTexture.Length;
        WaterBytes = buffers.WaterTexture.Length;
        if (buffers.WaterTexture.Length > 0) Checksum += buffers.WaterTexture[0];

        // Événements.
        for (int n = 0; n < _eventBudget && events.TryDequeueEvent(out HostEvent e); n++)
        {
            if (e.Kind == (int)HostEventKind.Notice) Notices++;
            else if (e.Kind == (int)HostEventKind.Action) Actions++;
        }
    }

    // Réglages : lus une fois (allocation permise hors image).
    public static float ReadSettings(IHostRenderSettings settings)
    {
        float sum = (int)settings.RenderQuality + (int)settings.DisplayMode + System.Numerics.BitOperations.PopCount((uint)settings.RenderEffects);
        for (HostRenderSetting s = HostRenderSetting.ResolutionScale; s <= HostRenderSetting.ParticleSoftFade; s++) sum += settings.RenderSetting(s);
        return sum;
    }
}
