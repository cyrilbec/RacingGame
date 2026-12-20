using RacingGame.Physics.Contracts;
using RacingGame.Race.Protocol;
using RacingGame.Session.Race;

namespace RacingGame.Session;

/// <summary>
/// Arrivée en cours de course (plan 139, contrat-participants.md, section 3) : tant que l'instantané de la piste du serveur n'est pas entièrement reçu, la voiture est
/// tenue à l'arrêt (frein serré) et ne poste aucun état. À son premier état posté elle n'a plus de contact pendant <see cref="GhostSeconds"/> secondes :
/// aucune paire avec elle n'est résolue, ni chez elle ni chez les autres (le serveur annonce la fin de cette fenêtre par <see cref="RaceEventKind.Ghosted"/>).
/// </summary>
public sealed partial class PhysicsSession
{
    /// <summary>Durée sans contact d'une voiture arrivée en cours de course.</summary>
    public const int GhostSeconds = 5;

    private bool _awaitTrack;
    private long _ghostUntil = long.MinValue;

    /// <summary>Vrai tant que le dernier morceau de l'instantané de la piste n'est pas arrivé (après <see cref="AwaitTrackSnapshot"/>) ; vrai sans arrivée tardive.</summary>
    public bool TrackSynced => !_awaitTrack || _effects is { SnapshotComplete: true };

    /// <summary>
    /// Cette session arrive en cours de course : elle attend l'instantané de la piste du serveur. À appeler après <see cref="ConfigureRace"/> et avant la
    /// première remise à zéro.
    /// </summary>
    public void AwaitTrackSnapshot()
    {
        if (_connection is null || _effects is null) throw new InvalidOperationException("La session n'est pas reliée à une course.");
        _awaitTrack = true;
        _ghostUntil = long.MinValue;
        _effects.ResetSnapshot();
    }

    /// <summary>Vrai pendant que la voiture du joueur attend l'instantané de la piste : retenue et aucun état posté.</summary>
    private bool HoldingForTrack => _awaitTrack && !TrackSynced;

    private static DriverInputs HoldCommand => new() { Brake = 1f };

    // The window of the car starts with its first state posted; the server's event, which carries the end in its steps, replaces it.
    private void StartGhostWindow(long step)
    {
        if (_awaitTrack && _ghostUntil == long.MinValue) _ghostUntil = step + (long)GhostSeconds * Rate.FrequencyHz;
    }

    private bool LocalGhosted(long step) => _awaitTrack && step < Math.Max(_ghostUntil, _remote?.LocalGhostUntil ?? long.MinValue);
}
