using System.Globalization;
using RacingGame.Session;
using RacingGame.Session.Replay;

namespace RacingGame.Host;

/// <summary>
/// Pilote du mode rejeu, hors moteur : pause et reprise, vitesse de lecture, redémarrage, détection de la fin. Seule la boucle
/// temps réel est ralentie ou accélérée (<see cref="RealtimePhysicsLoop.TimeScale"/>), jamais le pas du solveur.
/// Transcription de <c>ReplayController</c> (client) sans l'interface.
/// </summary>
internal sealed class ReplayDirector
{
    /// <summary>Vitesses de lecture proposées, de la plus lente à la plus rapide.</summary>
    public static readonly double[] Speeds = [.25, .5, 1, 2, 4];
    private const int NormalSpeed = 2;

    private readonly RealtimePhysicsLoop _loop;
    private readonly ReplayFile _file;
    private readonly bool _awaitsConfirmation;
    private readonly Action _queueReset;
    private readonly Func<bool> _isEditing;
    private readonly Action<string> _notice;
    private int _speedIndex = NormalSpeed;
    private bool _userPaused;
    private bool _ended;
    private bool _firstStepHandled;
    private bool _awaitingStart;
    private long _attempt;
    private PublishedStep _latest;
    private bool _hasLatest;

    public ReplayDirector(RealtimePhysicsLoop loop, ReplayFile file, bool awaitsConfirmation, Action queueReset,
        Func<bool> isEditing, Action<string> notice)
    {
        _loop = loop;
        _file = file;
        _awaitsConfirmation = awaitsConfirmation;
        _queueReset = queueReset;
        _isEditing = isEditing;
        _notice = notice;
        _attempt = loop.RequestedAttempt;
    }

    /// <summary>Vitesse de lecture courante (1 = temps réel).</summary>
    public double TimeScale => _loop.TimeScale;
    public bool IsPaused => _userPaused || _ended;
    public int StepCount => _file.StepCount;

    public ReplayStatus Status => new(_userPaused, _ended, _loop.TimeScale, _hasLatest ? _latest.SimulationTimeSeconds : 0d,
        _file.DurationSeconds, _file.StepCount, _hasLatest ? _latest.Tick : 0L, _hasLatest ? _latest.Stage.Progress : 0f, _awaitingStart);

    /// <summary>Appelé à chaque image avec la dernière publication (ou rien) : suit l'essai, détecte la fin, applique la pause voulue.</summary>
    public void Present(PublishedStep? newest, long requestedAttempt)
    {
        if (requestedAttempt != _attempt)
        {
            // Un redémarrage : on repart du pas 1, en lecture.
            _attempt = requestedAttempt;
            _ended = false;
            _userPaused = false;
            _hasLatest = false;
            _awaitingStart = false;
            _firstStepHandled = true;
        }
        if (newest is { } step)
        {
            _latest = step;
            _hasLatest = true;
            if (!_firstStepHandled)
            {
                // Premier pas publié : un rejeu à avertissement attend l'accord de l'utilisateur avant de rouler.
                _firstStepHandled = true;
                if (_awaitsConfirmation) _userPaused = _awaitingStart = true;
            }
            if (!_ended && step.Tick >= StepCount)
            {
                _ended = true;
                _notice("Replay terminé");
            }
        }

        bool wanted = IsPaused;
        // Pendant l'écran des commandes, c'est lui qui suspend et reprend la boucle ; la pause voulue est réappliquée ensuite.
        if (!_isEditing() && _loop.IsPaused != wanted) _loop.SetPaused(wanted);
    }

    public void TogglePause()
    {
        if (_ended) { Restart(); return; }
        _userPaused = !_userPaused;
        _awaitingStart = false;
        _notice(_userPaused ? "Pause" : "Lecture");
    }

    public void SetSpeed(int index)
    {
        index = Math.Clamp(index, 0, Speeds.Length - 1);
        _speedIndex = index;
        _loop.TimeScale = Speeds[index];
        _notice(string.Create(CultureInfo.InvariantCulture, $"Vitesse ×{Speeds[index]:0.##}"));
    }

    public void SpeedUp() => SetSpeed(_speedIndex + 1);
    public void SpeedDown() => SetSpeed(_speedIndex - 1);

    /// <summary>Remet le rejeu au pas 1 (même essai que la touche « Recommencer »).</summary>
    public void Restart() => _queueReset();
}
