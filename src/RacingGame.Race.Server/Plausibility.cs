using System.Numerics;
using RacingGame.Race.Protocol;

namespace RacingGame.Race.Server;

/// <summary>Règles de vraisemblance enfreintes par un état reçu (contrat-participants.md, section 5).</summary>
[Flags]
public enum PlausibilityViolation : byte
{
    None = 0,
    Speed = 1,
    Gain = 2,
    Teleport = 4,
    EmitStep = 8,
    Impulse = 16,
}

/// <summary>Suite donnée par le serveur à une violation.</summary>
public enum PlausibilitySanction : byte
{
    None = 0,
    Warning = 1,
    Exclusion = 2,
}

/// <summary>
/// Contrôles de vraisemblance du serveur sur les états reçus d'un humain (contrat-participants.md, section 5) : vitesse, gain de vitesse, téléportation,
/// fenêtres d'excuse (connexion, contact), avertissement puis exclusion. Tout est alloué à la construction ; aucune allocation dans le pas.
/// </summary>
public sealed class Plausibility
{
    public const float MaxSpeedMps = 120f, MaxGainMps2 = 30f, TeleportMeters = 2f, TeleportAccelMps2 = 30f, MaxDeltaSeconds = .5f;
    public const double ContactExcuseSeconds = .5, JoinExcuseSeconds = 1, WindowSeconds = 10;
    public const int WarningViolations = 3, ExclusionViolations = 10;
    private const int Max = ParticipantId.MaxParticipants, Kinds = 5;

    private readonly int _hz;
    private readonly Vector3[] _position = new Vector3[Max], _velocity = new Vector3[Max];
    private readonly long[] _emit = new long[Max], _excusedUntil = new long[Max], _firstWarning = new long[Max], _excludedAt = new long[Max];
    private readonly bool[] _has = new bool[Max];
    private readonly int[] _total = new int[Max], _warnings = new int[Max], _recentCount = new int[Max];
    private readonly int[] _byKind = new int[Max * Kinds];
    private readonly long[] _contactRelayed = new long[Max];
    private readonly bool[] _hasContact = new bool[Max];
    private readonly long[] _recent = new long[Max * 2];

    public Plausibility(int hz)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(hz, 0);
        _hz = hz;
        Reset();
    }

    /// <summary>Oublie tout : états, excuses, compteurs.</summary>
    public void Reset()
    {
        Array.Clear(_position);
        Array.Clear(_velocity);
        Array.Clear(_emit);
        Array.Clear(_has);
        Array.Clear(_excusedUntil);
        Array.Clear(_contactRelayed);
        Array.Clear(_hasContact);
        Array.Clear(_total);
        Array.Clear(_warnings);
        Array.Clear(_recentCount);
        Array.Clear(_byKind);
        Array.Clear(_recent);
        Array.Fill(_firstWarning, -1L);
        Array.Fill(_excludedAt, -1L);
    }

    /// <summary>Violations du participant depuis le dernier <see cref="Reset"/> : une par état fautif.</summary>
    public int Violations(int participant) => _total[participant];

    /// <summary>Violations d'une règle (<paramref name="kind"/> : <see cref="PlausibilityViolation.Speed"/>, <see cref="PlausibilityViolation.Gain"/> ou <see cref="PlausibilityViolation.Teleport"/>).</summary>
    public int Violations(int participant, PlausibilityViolation kind) => _byKind[participant * Kinds + KindIndex(kind)];

    /// <summary>Avertissements donnés au participant.</summary>
    public int Warnings(int participant) => _warnings[participant];

    /// <summary>Pas du serveur du premier avertissement, -1 sans.</summary>
    public long FirstWarningStep(int participant) => _firstWarning[participant];

    /// <summary>Pas du serveur de l'exclusion, -1 sans.</summary>
    public long ExcludedStep(int participant) => _excludedAt[participant];

    /// <summary>Le participant se (re)connecte au pas <paramref name="now"/> : plus d'état précédent, aucun contrôle pendant 1 s.</summary>
    public void Restart(int participant, long now)
    {
        _has[participant] = false;
        Excuse(participant, now + (long)(JoinExcuseSeconds * _hz));
    }

    /// <summary>Aucun contrôle du participant jusqu'au pas <paramref name="untilStep"/> exclu (contact : 0,5 s).</summary>
    public void Excuse(int participant, long untilStep)
    {
        if (untilStep > _excusedUntil[participant]) _excusedUntil[participant] = untilStep;
    }

    /// <summary>Fin de la fenêtre d'excuse après un contact commencé au pas <paramref name="now"/>.</summary>
    public long ContactExcuseEnd(long now) => now + (long)(ContactExcuseSeconds * _hz);

    /// <summary>
    /// Contrôle l'état émis au pas <paramref name="emitStep"/> du client, reçu au pas <paramref name="now"/> du serveur. <paramref name="violation"/> : les règles
    /// enfreintes par cet état (une violation au plus par état) ; la suite : avertissement au troisième état fautif en 10 s, exclusion au dixième.
    /// </summary>
    public PlausibilitySanction Check(int participant, long emitStep, Vector3 position, Vector3 velocity, long now, out PlausibilityViolation violation)
    {
        violation = PlausibilityViolation.None;
        bool has = _has[participant];
        double dt = has ? (emitStep - _emit[participant]) / (double)_hz : 0;
        if (has && dt <= 0) return PlausibilitySanction.None;
        Vector3 previousPosition = _position[participant], previousVelocity = _velocity[participant];
        _position[participant] = position;
        _velocity[participant] = velocity;
        _emit[participant] = emitStep;
        _has[participant] = true;
        if (now < _excusedUntil[participant]) return PlausibilitySanction.None;
        if (has && dt > MaxDeltaSeconds) has = false;

        double speed = Length(velocity);
        if (speed > MaxSpeedMps) violation |= PlausibilityViolation.Speed;
        if (has)
        {
            if ((speed - Length(previousVelocity)) / dt > MaxGainMps2) violation |= PlausibilityViolation.Gain;
            double dx = position.X - (previousPosition.X + (double)previousVelocity.X * dt);
            double dy = position.Y - (previousPosition.Y + (double)previousVelocity.Y * dt);
            double dz = position.Z - (previousPosition.Z + (double)previousVelocity.Z * dt);
            if (Math.Sqrt(dx * dx + dy * dy + dz * dz) > TeleportMeters + TeleportAccelMps2 * dt * dt) violation |= PlausibilityViolation.Teleport;
        }
        if (violation == PlausibilityViolation.None) return PlausibilitySanction.None;

        return Penalise(participant, violation, now);
    }

    /// <summary>
    /// Compte une violation hors d'un état contrôlé : <see cref="PlausibilityViolation.EmitStep"/> (pas d'émission hors bornes) ou
    /// <see cref="PlausibilityViolation.Impulse"/> (impulsion hors bornes). Même suite que <see cref="Check"/> : avertissement puis exclusion.
    /// </summary>
    public PlausibilitySanction Reject(int participant, PlausibilityViolation kind, long now) => Penalise(participant, kind, now);

    /// <summary>
    /// Un contact visant le participant vient d'être relayé (ou appliqué) par le serveur au pas <paramref name="now"/> : il est excusé 0,5 s.
    /// Sans appel, aucune excuse de contact n'existe pour lui.
    /// </summary>
    public void ContactRelayed(int participant, long now)
    {
        _contactRelayed[participant] = now;
        _hasContact[participant] = true;
        Excuse(participant, ContactExcuseEnd(now));
    }

    /// <summary>Un contact visant le participant a été relayé dans les 0,5 s précédant <paramref name="now"/>.</summary>
    public bool HasRelayedContact(int participant, long now) => _hasContact[participant] && now - _contactRelayed[participant] <= (long)(ContactExcuseSeconds * _hz);

    /// <summary>Bornes de l'<c>EmitStep</c> reçu au pas <paramref name="now"/> du serveur : [now − 2·Hz ; now + <paramref name="latencySteps"/> + Hz/10].</summary>
    public bool EmitStepInBounds(long emitStep, long now, int latencySteps) => emitStep >= now - 2L * _hz && emitStep <= now + latencySteps + _hz / 10;

    /// <summary>L'état émis au pas <paramref name="emitStep"/> n'est pas postérieur au précédent du participant : à ignorer, sans violation.</summary>
    public bool IsStale(int participant, long emitStep) => _has[participant] && emitStep <= _emit[participant];

    private PlausibilitySanction Penalise(int participant, PlausibilityViolation violation, long now)
    {
        int b = participant * Kinds;
        if ((violation & PlausibilityViolation.Speed) != 0) _byKind[b]++;
        if ((violation & PlausibilityViolation.Gain) != 0) _byKind[b + 1]++;
        if ((violation & PlausibilityViolation.Teleport) != 0) _byKind[b + 2]++;
        if ((violation & PlausibilityViolation.EmitStep) != 0) _byKind[b + 3]++;
        if ((violation & PlausibilityViolation.Impulse) != 0) _byKind[b + 4]++;
        int total = ++_total[participant];
        if (total >= ExclusionViolations)
        {
            if (_excludedAt[participant] < 0) _excludedAt[participant] = now;
            return PlausibilitySanction.Exclusion;
        }
        int r = participant * 2, n = _recentCount[participant];
        long window = (long)(WindowSeconds * _hz);
        if (n < WarningViolations - 1) { _recent[r + n] = now; _recentCount[participant] = n + 1; return PlausibilitySanction.None; }
        if (now - _recent[r] <= window)
        {
            _recentCount[participant] = 0;
            _warnings[participant]++;
            if (_firstWarning[participant] < 0) _firstWarning[participant] = now;
            return PlausibilitySanction.Warning;
        }
        _recent[r] = _recent[r + 1];
        _recent[r + 1] = now;
        return PlausibilitySanction.None;
    }

    private static double Length(Vector3 v) => Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y + (double)v.Z * v.Z);

    private static int KindIndex(PlausibilityViolation kind) => kind switch
    {
        PlausibilityViolation.Speed => 0,
        PlausibilityViolation.Gain => 1,
        PlausibilityViolation.Teleport => 2,
        PlausibilityViolation.EmitStep => 3,
        PlausibilityViolation.Impulse => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
