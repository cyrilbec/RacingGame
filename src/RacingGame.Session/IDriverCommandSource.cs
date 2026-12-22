using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;

namespace RacingGame.Session;

/// <summary>Identifies the step about to run. Step numbers start at one after a reset.</summary>
public readonly record struct DriverStep(long StepNumber, float DeltaSeconds, long Attempt = 0);

/// <summary>Provides one complete command on the simulation thread before each step.</summary>
public interface IDriverCommandSource
{
    bool UsesTarmacAssist => false;

    /// <summary>True (cautious) when <see cref="GetCommand"/> reads the shared rubber or water state: the opponent step then stays serial.</summary>
    bool ReadsSharedTrackState => true;

    /// <summary>Hands the water of the track to the source when the world is configured (or when the source is added after that). Ignored by default.</summary>
    void BindTrackState(TrackWaterState? water) { }

    /// <summary>True when the source reads the cars around it: the server then builds a <see cref="Race.RaceView"/>.</summary>
    bool UsesRaceView => false;

    /// <summary>Hands the view of the race and the identifier of the car of this source in it. Ignored by default.</summary>
    void BindRaceView(Race.RaceView? view, int participantId) { }

    /// <summary>Clears decision state before the first step of a new attempt.</summary>
    void Reset() { }

    DriverInputs GetCommand(in DriverStep step, in DriverObservation observation);

    /// <summary>
    /// Rotation of the physical wheel beyond the vehicle lock during the last <see cref="GetCommand"/>, in
    /// steering-wheel radians with the sign of the steering angle. Drives the FFB soft lock; zero without one.
    /// </summary>
    float SteeringLockExcessRadians => 0f;
}
