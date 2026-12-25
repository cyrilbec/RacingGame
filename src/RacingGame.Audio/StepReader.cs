using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>
/// Lit une file de la physique (un échantillon par pas) à la cadence audio, avec un court retard qui absorbe la gigue. L'horloge se
/// cale en variant la lecture de moins d'un demi pour cent ; file vide, elle s'arrête sur le dernier pas. <see cref="Attach"/> et
/// <see cref="Clear"/> viennent d'un autre thread, le reste du seul thread de rendu.
/// </summary>
internal sealed class StepReader<T>(int outputRate) where T : struct
{
    private const double MarginSeconds = .004, MostTrim = .005, SettleSeconds = .5, LateSeconds = .05;

    private StepQueue<T>? _queue, _reading;
    private double _step, _backlog = -1;
    private int _clear, _dry;

    /// <summary>Vrai dès qu'un pas est lu, jusqu'au prochain changement de file.</summary>
    public bool Started { get; private set; }
    /// <summary>Vrai si la physique alimente la file ; faux après un dixième de seconde sans pas.</summary>
    public bool Live => Started && _dry < outputRate / 10;
    /// <summary>Place de l'instant présent entre l'avant-dernier pas lu (0) et le dernier (1).</summary>
    public double At { get; private set; }
    public int StepsPerSecond => _reading?.RateHz ?? 0;

    public void Attach(StepQueue<T>? queue) => Volatile.Write(ref _queue, queue);

    public void Clear() => Volatile.Write(ref _clear, 1);

    /// <summary>À chaque bloc de <paramref name="frames"/> échantillons : cale la lecture sur l'écriture. Rend vrai si la lecture repart de zéro.</summary>
    public bool BeginBlock(int frames)
    {
        StepQueue<T>? queue = Volatile.Read(ref _queue);
        bool restarted = Interlocked.Exchange(ref _clear, 0) == 1 || !ReferenceEquals(queue, _reading);
        if (restarted) (_reading, Started, _backlog) = (queue, false, -1);
        if (queue is null) return restarted;
        double rate = queue.RateHz, wanted = rate * ((double)frames / outputRate + MarginSeconds), waiting = queue.Count;
        if (waiting > wanted + LateSeconds * rate)
        {
            queue.Trim((int)Math.Ceiling(wanted));
            (waiting, _backlog) = (wanted, wanted);
        }
        _backlog = _backlog < 0 ? waiting : _backlog + (waiting - _backlog) * Math.Min(1, frames / (.25 * outputRate));
        _step = rate / outputRate * (1 + Math.Clamp((_backlog - wanted) / (rate * SettleSeconds), -MostTrim, MostTrim));
        return restarted;
    }

    /// <summary>Avance d'un échantillon audio ; lire ensuite les pas échus par <see cref="TryTake"/>, jusqu'à ce qu'il rende faux.</summary>
    public void Tick() => At += _step;

    public bool TryTake(out T next)
    {
        next = default;
        if (_reading is not { } queue || (Started && At < 1)) return false;
        if (!queue.TryRead(out next))
        {
            At = Math.Min(At, 1);
            _dry++;
            return false;
        }
        (At, Started, _dry) = (Started ? At - 1 : 0, true, 0);
        return true;
    }
}
