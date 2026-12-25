using System.Buffers;
using System.Diagnostics;
using System.Text.Json;
using RacingGame.AI.Limit;

namespace RacingGame.Harness;

/// <summary>Une voiture d'une activité : son nom (nul : son numéro) et ses tours, départ compris.</summary>
public sealed record AiLimitLiveCar(string? Name, int Laps);

/// <summary>
/// Ce que le calcul d'un couple fait à l'instant : <c>direct.json</c>, réécrit au plus quatre fois par seconde et lu par la fenêtre de <c>tools/ai_learning</c>. Lecture seule de
/// la simulation, aucun effet sur le résultat ; une écriture refusée est sautée. Les parts d'avancement sont indicatives : la durée d'une étape dépend du circuit et de la voiture.
/// </summary>
public sealed class AiLimitLive(string directory)
{
    public const string FileName = "direct.json";
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(250);

    private struct Car
    {
        public AiLimitLiveCar Entry;
        public bool Started;
        public LimitLiveSample Last;
    }

    private readonly Lock _gate = new();
    private readonly Stopwatch _since = new();
    private readonly double _started = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;
    private Car[] _cars = [];
    private string _activity = "";
    private int _step, _generation, _generations;
    private double _from, _to, _fraction, _startFraction = -1;

    /// <summary>Nouvelle activité, de la part <paramref name="from"/> à la part <paramref name="to"/> du couple ; <paramref name="generations"/> vaut 0 pour des relais.</summary>
    public void Begin(string activity, int step, double from, double to, IReadOnlyList<AiLimitLiveCar> cars, int generation = 0, int generations = 0)
    {
        lock (_gate)
        {
            (_activity, _step, _from, _to, _generation, _generations) = (activity, step, from, to, generation, generations);
            _cars = [.. cars.Select(c => new Car { Entry = c })];
            Advance();
            if (_startFraction < 0) _startFraction = _fraction;
            Write();
        }
    }

    /// <summary>Une génération commence : toutes ses voitures attendent leur tour.</summary>
    public void Generation(int generation)
    {
        lock (_gate)
        {
            _generation = generation;
            for (int i = 0; i < _cars.Length; i++) _cars[i] = new Car { Entry = _cars[i].Entry };
            Advance();
            Write();
        }
    }

    /// <summary>Appelée depuis les fils du calcul.</summary>
    public void Sample(LimitLiveSample sample)
    {
        lock (_gate)
        {
            if (sample.Car < 0 || sample.Car >= _cars.Length) return;
            ref Car car = ref _cars[sample.Car];
            // La fin d'un essai ne dit pas où : la voiture reste à son dernier point.
            car.Last = sample.State == LimitLiveState.Running ? sample : sample with { Lap = car.Last.Lap, At = car.Last.At };
            car.Started = true;
            if (sample.State == LimitLiveState.Running && _since.IsRunning && _since.Elapsed < Period) return;
            Advance();
            Write();
        }
    }

    /// <summary>Le couple est fini ou interrompu.</summary>
    public void End(bool finished)
    {
        lock (_gate)
        {
            _cars = [];
            if (finished) _fraction = 1;
            Write();
        }
    }

    private void Advance()
    {
        double cars = 0;
        foreach (Car car in _cars) cars += !car.Started ? 0 : car.Last.State != LimitLiveState.Running ? 1 : Math.Min(1d, (double)car.Last.Lap / car.Entry.Laps);
        double done = _cars.Length == 0 ? 0 : cars / _cars.Length;
        if (_generations > 0) done = Math.Min(1, (_generation + done) / _generations);
        // Une seconde tentative refait une étape : l'avancement ne recule pas.
        _fraction = Math.Max(_fraction, _from + (_to - _from) * done);
    }

    private void Write()
    {
        _since.Restart();
        ArrayBufferWriter<byte> buffer = new();
        using (Utf8JsonWriter w = new(buffer))
        {
            w.WriteStartObject();
            w.WriteString("activity", _generations > 0 ? $"{_activity}, génération {Math.Min(_generation + 1, _generations)} sur {_generations}" : _activity);
            w.WriteNumber("step", _step);
            w.WriteNumber("generation", _generation);
            w.WriteNumber("generations", _generations);
            w.WriteNumber("fraction", Math.Round(_fraction, 4));
            w.WriteNumber("startFraction", Math.Round(Math.Max(0, _startFraction), 4));
            w.WriteNumber("startedUnix", _started);
            w.WriteStartArray("cars");
            foreach (Car car in _cars)
            {
                w.WriteStartObject();
                if (car.Entry.Name is { } name) w.WriteString("name", name);
                w.WriteNumber("laps", car.Entry.Laps);
                w.WriteString("state", !car.Started ? "attend" : car.Last.State switch { LimitLiveState.Running => "roule", LimitLiveState.Lost => "perdue", _ => "fini" });
                if (car.Started)
                {
                    w.WriteNumber("lap", car.Last.Lap);
                    w.WriteNumber("x", (int)Math.Round(car.Last.At.X * 100));
                    w.WriteNumber("y", (int)Math.Round(car.Last.At.Y * 100));
                    w.WriteNumber("v", (int)Math.Round(car.Last.At.Speed * 100));
                    if (double.IsFinite(car.Last.Score) && car.Last.State == LimitLiveState.Done) w.WriteNumber("score", Math.Round(car.Last.Score, 3));
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        FileReplacer.TryWriteInPlace(Path.Combine(directory, FileName), buffer.WrittenSpan);
    }
}
