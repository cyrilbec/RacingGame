using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

// Moteur et transmission du joueur, pas par pas : le son du moteur en découle, sur le thread audio.
public sealed partial class PhysicsSession
{
    private DrivelineQueue? _driveline;

    /// <summary>Starts feeding <see cref="Driveline"/> at every physics step. Call before the loop runs; a solver that does not publish its driveline feeds nothing.</summary>
    public void ConfigureDriveline()
    {
        if (solver is IDrivelineSource) _driveline ??= new DrivelineQueue(Rate.FrequencyHz);
    }

    /// <summary>Engine and driveline of the player's car, one sample per physics step; null until <see cref="ConfigureDriveline"/>.</summary>
    public DrivelineQueue? Driveline => _driveline;

    private void PublishDriveline()
    {
        if (_driveline is not { } queue || solver is not IDrivelineSource source) return;
        source.ReadDriveline(out DrivelineSample sample);
        sample.Attempt = Attempt;
        queue.TryWrite(in sample);
    }
}
