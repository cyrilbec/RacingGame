using System.Numerics;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;

namespace RacingGame.Session.Race;

/// <summary>Conversion sans perte entre <see cref="OpponentState"/> et <see cref="CarStateMessage"/> (vitesse angulaire, régime et rapport : valeurs neutres).</summary>
public static class RaceStateCodec
{
    public static CarStateMessage ToMessage(in OpponentState state, in MessageHeader header, ParticipantId car, CarControls controls = default, uint appliedContactSequence = 0) =>
        new(header, car,
            new VehicleState(state.PositionMeters, state.Orientation, state.LinearVelocityMps, Vector3.Zero, 0f, 0),
            controls,
            new CarAppearance(state.WheelSpeedsRadPerSec, state.WheelSteerRad, state.SuspensionMeters, state.WaterSprayKgPerS, state.WaterDepthMeters,
                state.OffRoadShare01, state.WetTarmac, state.BrakeLightOn, state.CrushMeters, state.BrokenWheelMask, state.SplitterDetached, state.WingDetached),
            appliedContactSequence);

    public static OpponentState ToOpponentState(in CarStateMessage message) => new(
        message.State.PositionMeters, message.State.Orientation, message.State.LinearVelocityMps,
        message.Appearance.WheelSpeedsRadPerSec, message.Appearance.WheelSteerRad, message.Appearance.SuspensionMeters)
    {
        WaterSprayKgPerS = message.Appearance.WaterSprayKgPerS,
        WaterDepthMeters = message.Appearance.WaterDepthMeters,
        OffRoadShare01 = message.Appearance.OffRoadShare01,
        WetTarmac = message.Appearance.WetTarmac,
        BrakeLightOn = message.Appearance.BrakeLightOn,
        CrushMeters = message.Appearance.CrushMeters,
        BrokenWheelMask = message.Appearance.BrokenWheelMask,
        SplitterDetached = message.Appearance.SplitterDetached,
        WingDetached = message.Appearance.WingDetached,
    };
}
