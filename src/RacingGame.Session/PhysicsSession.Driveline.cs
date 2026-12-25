using RacingGame.Physics.Contracts;

namespace RacingGame.Session;

// Moteur, transmission et contacts du joueur, pas par pas : le son en découle, sur le thread audio.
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

    private ContactQueue? _contactSamples;

    /// <summary>Starts feeding <see cref="ContactSamples"/> at every physics step. Call before the loop runs; a solver that does not publish its contacts feeds nothing.</summary>
    public void ConfigureContactSamples()
    {
        if (solver is IContactSource) _contactSamples ??= new ContactQueue(Rate.FrequencyHz);
    }

    /// <summary>Tyres and body contacts of the player's car, one sample per physics step; null until <see cref="ConfigureContactSamples"/>.</summary>
    public ContactQueue? ContactSamples => _contactSamples;

    private void PublishContactSamples()
    {
        if (_contactSamples is not { } queue || solver is not IContactSource source) return;
        source.TakeContacts(out ContactSample sample);
        sample.Attempt = Attempt;
        queue.TryWrite(in sample);
    }

    private void PublishDriveline()
    {
        if (_driveline is not { } queue || solver is not IDrivelineSource source) return;
        source.ReadDriveline(out DrivelineSample sample);
        sample.Attempt = Attempt;
        queue.TryWrite(in sample);
    }
}
