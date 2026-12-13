using RacingGame.Host.Features;
using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Host;

/// <summary>
/// Écrit <see cref="FrameView.SprayCars"/>, <see cref="FrameView.SprayPuffs"/> et <see cref="FrameView.WindscreenSprayKgPerM2PerS"/> :
/// fait tourner <see cref="SprayPlume"/> sur les débits d'eau publiés par le solveur du joueur et des adversaires.
/// Tableaux préalloués, aucune allocation par image.
/// </summary>
internal sealed class SprayPublisher : IHostFeature, IResettableFeature
{
    public string Name => "spray";

    /// <summary>Hauteur et recul (m) du point de pare-brise du joueur, depuis l'essieu avant.</summary>
    private const float WindscreenBackMeters = 0.9f, WindscreenHeightMeters = 0.9f;
    /// <summary>Distance au joueur au-delà de laquelle les bouffées ne sont pas publiées (m).</summary>
    private const float PuffRangeMeters = 200f;

    private readonly SprayPlume _plume = new(new SprayPlumeSettings());
    private readonly SprayCarInput[] _inputs = new SprayCarInput[SprayPlume.MaxCars];
    private readonly Vector3[] _rearEmitters = new Vector3[SprayPlume.MaxCars];
    private readonly int[] _order = new int[SprayPlume.MaxCars];
    private readonly float[] _distance = new float[SprayPlume.MaxCars];
    private Vector3 _windscreen;

    /// <summary>Émetteurs arrière et point de pare-brise, dans le repère de <c>PositionMeters</c> ; voiture 0 = joueur, i + 1 = adversaire i.</summary>
    public SprayPublisher(VehicleSpecs player, IReadOnlyList<VehicleSpecs> opponents)
    {
        _rearEmitters[0] = RearEmitter(player);
        for (int i = 0; i < opponents.Count && i + 1 < SprayPlume.MaxCars; i++) _rearEmitters[i + 1] = RearEmitter(opponents[i]);
        _windscreen = new Vector3(player.FrontAxleOffsetMeters - WindscreenBackMeters, 0f, WindscreenHeightMeters);
    }

    // RearAxleOffsetMeters est négatif (essieu derrière le centre d'essieux) : l'émetteur est derrière la roue arrière, au sol.
    private static Vector3 RearEmitter(VehicleSpecs specs) =>
        new(specs.RearAxleOffsetMeters - specs.WheelRadiusMeters, 0f, specs.WheelRadiusMeters);

    /// <summary>Vide les bouffées (changement d'essai).</summary>
    public void Reset() => _plume.Reset();

    public void Publish(in FrameContext context, ref FrameView view)
    {
        PublishedStep previous = context.Previous, latest = context.Latest;
        VehicleState player = context.Player.State;
        Fill(in previous, in latest, in player, context.Blend, context.AdvancedSeconds, context.Coordinates, ref view);
    }

    public void Fill(in PublishedStep previous, in PublishedStep latest, in VehicleState playerState, float blend, float deltaSeconds,
        EngineCoordinates coordinates, ref FrameView view)
    {
        int opponents = Math.Min((int)latest.OpponentCount, SprayPlume.MaxCars - 1);
        int cars = opponents + 1;
        PhysicsTelemetry? telemetry = latest.Telemetry;
        Vector4 spray = Vector4.Zero, depth = Vector4.Zero;
        if (telemetry is { } t)
        {
            spray = new Vector4(t.FrontLeft.Emission.WaterSprayKgPerS, t.FrontRight.Emission.WaterSprayKgPerS,
                t.RearLeft.Emission.WaterSprayKgPerS, t.RearRight.Emission.WaterSprayKgPerS);
            depth = new Vector4(t.FrontLeft.WaterDepthMeters, t.FrontRight.WaterDepthMeters, t.RearLeft.WaterDepthMeters, t.RearRight.WaterDepthMeters);
        }
        _inputs[0] = new SprayCarInput(playerState.PositionMeters, playerState.Orientation, playerState.LinearVelocityMps,
            _rearEmitters[0], spray, depth);
        for (int i = 0; i < opponents; i++)
        {
            OpponentState to = latest.Opponents[i];
            OpponentState from = previous.OpponentCount > i ? previous.Opponents[i] : to;
            _inputs[i + 1] = new SprayCarInput(Vector3.Lerp(from.PositionMeters, to.PositionMeters, blend),
                Quaternion.Slerp(from.Orientation, to.Orientation, blend), to.LinearVelocityMps, _rearEmitters[i + 1],
                to.WaterSprayKgPerS, to.WaterDepthMeters);
        }
        _plume.Step(MathF.Max(deltaSeconds, 0f), _inputs.AsSpan(0, cars));

        for (int c = 0; c < SprayPlume.MaxCars; c++)
        {
            ref SprayCarView car = ref view.SprayCars[c];
            if (c >= cars) { car = default; continue; }
            for (int w = 0; w < 4; w++)
            {
                SprayRates rates = _plume.Rates(c, w);
                car.Wheels[w] = new SprayWheelView { BowKgPerS = rates.BowKgPerS, JetKgPerS = rates.JetKgPerS };
            }
            car.Velocity = coordinates.Direction(_inputs[c].VelocityMps);
        }

        Vector3 origin = playerState.PositionMeters;
        for (int c = 0; c < cars; c++)
        {
            _distance[c] = Vector3.Distance(_inputs[c].PositionMeters, origin);
            int j = c;
            while (j > 0 && _distance[_order[j - 1]] > _distance[c]) { _order[j] = _order[j - 1]; j--; }
            _order[j] = c;
        }
        int count = 0;
        for (int k = 0; k < cars && count < FrameView.MaxSprayPuffs; k++)
        {
            int c = _order[k];
            if (_distance[c] > PuffRangeMeters) break;
            int n = _plume.PuffCount(c);
            for (int p = 0; p < n && count < FrameView.MaxSprayPuffs; p++)
            {
                SprayPuff puff = _plume.Puff(c, p);
                view.SprayPuffs[count++] = new SprayPuffView
                {
                    Position = coordinates.Position(puff.CenterMeters), RadiusMeters = puff.RadiusMeters,
                    OpticalDepth = puff.OpticalDepth, Car = c,
                };
            }
        }
        view.SprayPuffCount = count;

        Vector3 screen = playerState.PositionMeters + Vector3.Transform(_windscreen, playerState.Orientation);
        view.WindscreenSprayKgPerM2PerS = _plume.WindscreenIntake(screen, playerState.LinearVelocityMps, 0);
    }
}
