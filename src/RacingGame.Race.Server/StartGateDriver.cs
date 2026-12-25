using RacingGame.AI;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;
using RacingGame.Session.Race;

namespace RacingGame.Race.Server;

/// <summary>
/// Enveloppe le pilote d'une IA en course : commande de retenue (frein serré) tant que la barrière n'est pas levée et que le temps de réaction n'est pas écoulé, puis le pilote lui-même.
/// </summary>
/// <param name="reactionSeconds">Temps de réaction après l'extinction des feux (<c>contrat-course.md</c>, § 4). Nul (défaut) : le temps que le pilote porte lui-même
/// (<see cref="AiDriver.StartReactionSeconds"/>, posé par la grille d'IA avec <see cref="AiRoster.Avoidance"/>), donc nul pour tout autre pilote : le départ reste celui d'avant, au bit près.</param>
public sealed class StartGateDriver(IDriverCommandSource inner, RaceStartGate gate, float? reactionSeconds = null) : IDriverCommandSource
{
    /// <summary>Plage du temps de réaction d'un emplacement, en secondes (<c>contrat-course.md</c>, § 4) : le haut baisse de <see cref="LevelGainSeconds"/> du niveau 0 au niveau 100.</summary>
    public const float MinReactionSeconds = .18f, MaxReactionSeconds = .45f, LevelGainSeconds = .15f;

    /// <summary>Temps de réaction de l'emplacement <paramref name="slot"/> : tiré de la graine (flux 2), de 0,18 s au plus court à 0,45 s (0,30 s au niveau 100) ; même graine, même temps.</summary>
    public static float DrawReactionSeconds(ulong seed, int slot, int level)
    {
        float highest = MaxReactionSeconds - LevelGainSeconds * Math.Clamp(level, 0, 100) / 100f;
        return MinReactionSeconds + (highest - MinReactionSeconds) * AiRandom.For(seed, slot, 2).NextFloat01();
    }

    private readonly float _reaction = MathF.Max(0f, reactionSeconds ?? (inner as AiDriver)?.StartReactionSeconds ?? 0f);
    private float _waited;

    /// <summary>Temps de réaction appliqué après l'extinction des feux, en secondes.</summary>
    public float ReactionSeconds => _reaction;

    public bool UsesTarmacAssist => inner.UsesTarmacAssist;

    public bool ReadsSharedTrackState => inner.ReadsSharedTrackState;

    // Sans regarder la barrière : pendant la retenue le pilote n'est pas appelé, sa réponse reste donc au pire prudente.
    public bool ReadsSharedTrackStateAt(in DriverStep step) => inner.ReadsSharedTrackStateAt(in step);

    public float SteeringLockExcessRadians => inner.SteeringLockExcessRadians;

    public long SteeringReadTimestamp => inner.SteeringReadTimestamp;

    public void BindTrackState(TrackWaterState? water) => inner.BindTrackState(water);

    public bool UsesRaceView => inner.UsesRaceView;

    public void BindRaceView(RaceView? view, int participantId) => inner.BindRaceView(view, participantId);

    public void Reset()
    {
        _waited = 0f;
        inner.Reset();
    }

    public DriverInputs GetCommand(in DriverStep step, in DriverObservation observation)
    {
        if (!gate.Released)
        {
            _waited = 0f;
            return new DriverInputs { Brake = 1f };
        }
        // Les feux sont éteints : le pilote réagit après son temps, la retenue tient jusque-là.
        if (_waited < _reaction)
        {
            _waited += step.DeltaSeconds;
            return new DriverInputs { Brake = 1f };
        }
        return inner.GetCommand(in step, in observation);
    }
}
