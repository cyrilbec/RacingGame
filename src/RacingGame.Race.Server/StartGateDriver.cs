using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>Enveloppe le pilote d'une IA en course : commande de retenue (frein serré) tant que la barrière n'est pas levée, puis le pilote lui-même.</summary>
public sealed class StartGateDriver(IDriverCommandSource inner, RaceStartGate gate) : IDriverCommandSource
{
    public bool UsesTarmacAssist => inner.UsesTarmacAssist;

    public bool ReadsSharedTrackState => inner.ReadsSharedTrackState;

    public float SteeringLockExcessRadians => inner.SteeringLockExcessRadians;

    public void BindTrackState(TrackWaterState? water) => inner.BindTrackState(water);

    public bool UsesRaceView => inner.UsesRaceView;

    public void BindRaceView(RaceView? view, int participantId) => inner.BindRaceView(view, participantId);

    public void Reset() => inner.Reset();

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation) =>
        gate.Released ? inner.GetCommand(in step, in observation) : new DriverInputs { Brake = 1f };
}
