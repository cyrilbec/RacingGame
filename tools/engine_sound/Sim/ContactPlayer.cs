using System.Numerics;
using RacingGame.Audio;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace EngineSound.Sim;

/// <summary>
/// Sons de contact calculés, et vibration des roues dans l'habitacle, comme dans le jeu : les voix suivent la voiture que l'on conduit ou, le temps d'un essai, une seconde voiture lancée par le
/// solveur contre un mur, en dérive… L'interface règle et demande un essai ; <see cref="Load"/>, <see cref="Follow"/>,
/// <see cref="BeginBlock"/> et <see cref="Next"/> sont au thread audio.
/// </summary>
public sealed class ContactPlayer
{
    private static readonly double FadeAlpha = 1 - Math.Exp(-1 / (.004 * AudioOut.Rate));
    /// <summary>Silence après un changement de voiture, le temps que la file se vide.</summary>
    private const int Pause = AudioOut.Rate / 40;

    private sealed record Shown(ContactSample[] Steps, CabinVibrationSample[] Shakes, AudioSurroundings[] Walls, IImpactMaterialLookup Materials);

    private readonly ContactQueue _queue = new(GameCar.Hz);
    private readonly CabinVibrationQueue _shakes = new(rateHz: GameCar.Hz);
    private ContactVoice? _voice;
    private CabinVibrationSynth? _cabin;
    private CabinVibrationFilter? _filter;
    private GameVehicle? _vehicle;
    private Shown? _trial, _next;
    private bool _switching;
    private int _at, _pause, _asked;
    private long _attempt;
    private double _gain = 1;

    /// <summary>Vitesse des essais, de 0 à 1, et volume des contacts.</summary>
    public double Strength = .5, Volume = 1;
    /// <summary>Niveau de la vibration des roues dans l'habitacle ; 1 : celui du jeu.</summary>
    public double Shake = 1;
    /// <summary>Vrai pendant un contrôle scripté : l'essai se calcule sur place, pour tomber au même instant à chaque fois.</summary>
    public bool Waits { get; set; }

    /// <param name="cabin">Vibration de l'habitacle ; nulle pour une voiture sans <c>audio.cabinVibration</c>.</param>
    public void Load(GameVehicle vehicle, ContactVoice voice, CabinVibrationSynth? cabin)
    {
        (_vehicle, _voice, _trial, _next, _switching) = (vehicle, voice, null, null, false);
        _attempt++;
        voice.Attach(_queue);
        (_cabin, _filter) = (cabin, cabin is null ? null : new CabinVibrationFilter(GameCar.Hz, cabin.Spec.HighPassHz));
        cabin?.Attach(_shakes);
        cabin?.Reset(_attempt);
    }

    /// <summary>Niveau du roulement des pneus, réglé sans remonter la voix.</summary>
    public void SetRoll(float level)
    {
        if (_voice is { } voice) voice.RollLevel = level;
    }

    /// <summary>Calcule un essai hors du thread audio, puis le joue ; <paramref name="post"/> remet l'action au thread audio.</summary>
    public void Play(int trial, Action<Action> post)
    {
        if ((uint)trial >= ContactBench.Names.Count || Volatile.Read(ref _vehicle) is not { } vehicle) return;
        int asked = Interlocked.Increment(ref _asked);
        double strength = Strength;
        Task work = Task.Run(() =>
        {
            Shown shown = new(ContactBench.Run(vehicle, trial, strength, out AudioSurroundings[] walls, out CabinVibrationSample[] shakes), shakes, walls, ContactBench.Materials(trial));
            // Touche déjà relâchée, ou autre essai demandé entre-temps.
            post(() => { if (asked == Volatile.Read(ref _asked) && vehicle == _vehicle) (_next, _switching) = (shown, true); });
        });
        if (Waits) work.Wait();
    }

    public void Stop(Action<Action> post)
    {
        Interlocked.Increment(ref _asked);
        post(() => { if (_trial is not null || _next is not null) (_next, _switching) = (null, true); });
    }

    /// <summary>Un pas de la voiture conduite, que l'essai en cours remplace.</summary>
    public void Follow(in ContactSample live, in PhysicsTelemetry wheels)
    {
        ContactSample step = live;
        CabinVibrationSample shake = _filter?.Process(_attempt, 0, in wheels) ?? default;
        if (_trial is { } trial)
        {
            int at = Math.Min(_at, trial.Steps.Length - 1);
            (step, shake) = (trial.Steps[at], trial.Shakes[at] with { Attempt = _attempt });
            // Assez tôt pour s'éteindre en douceur avant le dernier pas.
            if (++_at > trial.Steps.Length - 40 && !_switching) (_next, _switching) = (null, true);
        }
        step.Attempt = _attempt;
        _queue.TryWrite(in step);
        if (_cabin is not null) _shakes.TryWrite(in shake);
    }

    /// <summary>Vitesse de la voiture de l'essai (m/s) ; nulle sans essai.</summary>
    public double? TrialMps => _trial is { } trial ? trial.Steps[Math.Min(_at, trial.Steps.Length - 1)].SpeedMps : null;

    public void BeginBlock(int frames, Listening listening)
    {
        if (_voice is not { } voice) return;
        if (_switching && _gain < .003)
        {
            (_trial, _next, _switching, _at, _pause) = (_next, null, false, 0, Pause);
            _attempt++;
            _cabin?.Reset(_attempt);
            voice.SetMaterials(_trial?.Materials);
            if (_trial is { } begun) listening.Approach(begun.Steps[0].SpeedMps);
        }
        listening.Place(voice, _trial is { } trial ? trial.Walls[Math.Min(_at, trial.Walls.Length - 1)] : default);
        voice.BeginBlock(frames);
        if (_cabin is not { } cabin || _vehicle is not { } vehicle) return;
        listening.Place(cabin, vehicle);
        cabin.BeginBlock(frames);
    }

    public (float Left, float Right) Next()
    {
        if (_voice is not { } voice) return default;
        voice.NextSample(out float left, out float right);
        if (_cabin is { } cabin)
        {
            cabin.NextSample(out float shakeLeft, out float shakeRight);
            (left, right) = (left + (float)Shake * shakeLeft, right + (float)Shake * shakeRight);
        }
        if (_pause > 0) _pause--;
        _gain += ((!_switching && _pause == 0 ? 1 : 0) - _gain) * FadeAlpha;
        float gain = (float)(_gain * Volume);
        return (left * gain, right * gain);
    }
}
