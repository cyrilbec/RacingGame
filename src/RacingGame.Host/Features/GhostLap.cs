using System.Numerics;
using RacingGame.Frontend;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Host.Features;

/// <summary>
/// Fantôme du meilleur tour (contre-la-montre) : enregistre la trace de chaque tour, garde la meilleure, l'écrit sur disque hors du thread
/// de simulation et calcule à chaque <c>Tick</c> la pose interpolée du fantôme. Présentation seule : ne touche ni la simulation ni la session.
/// Tampons préalloués ; aucune allocation par <c>Tick</c> (l'écriture du fichier copie la trace une fois par meilleur tour).
/// </summary>
internal sealed class GhostLap : IHostFeature, IResettableFeature
{
    public const int Capacity = 54000;
    public const float SampleInterval = 1f / 60f;

    public string Name => "ghost";

    private readonly string _path, _vehicleId, _stageId, _vehicleSha, _stageSha;
    private readonly Action<string>? _log;
    private GhostSample[] _current = new GhostSample[Capacity], _best = new GhostSample[Capacity];
    private int _currentCount, _bestCount, _index;
    private double _bestSeconds = double.MaxValue;
    private long _attempt = -1, _lastTick = -1;
    private bool _full, _finishHandled;
    private readonly float[] _spin = new float[4];
    private Task _write = Task.CompletedTask;
    private string? _writeError;

    public GhostLap(string userDataDirectory, string vehicleId, string stageId, string vehicleSha, string stageSha, Action<string>? log = null)
    {
        _vehicleId = vehicleId; _stageId = stageId; _vehicleSha = vehicleSha; _stageSha = stageSha; _log = log;
        _path = GhostFile.PathOf(userDataDirectory, vehicleId, stageId);
        Load();
    }

    /// <summary>Pose du fantôme (repère du moteur), valide si <see cref="Visible"/>.</summary>
    public OpponentView Pose;
    public bool Visible { get; private set; }
    public bool HasBest => _bestCount >= 2;
    public double BestSeconds => _bestSeconds;
    public int BestCount => _bestCount;
    public int CurrentCount => _currentCount;
    /// <summary>Dernière écriture lancée (pour les contrôles).</summary>
    internal Task PendingWrite => _write;
    internal string FilePath => _path;

    private void Load()
    {
        if (!File.Exists(_path)) return;
        if (GhostFile.TryRead(_path, _vehicleId, _stageId, _vehicleSha, _stageSha, Capacity, out GhostSample[] samples, out double seconds, out string? refusal))
        {
            samples.CopyTo(_best, 0);
            _bestCount = samples.Length;
            _bestSeconds = seconds;
        }
        else _log?.Invoke($"Fantôme ignoré ({Path.GetFileName(_path)}) : {refusal}");
    }

    /// <summary>Retient une trace comme meilleur tour (contrôles).</summary>
    internal void SetBest(ReadOnlySpan<GhostSample> samples, double seconds)
    {
        samples.CopyTo(_best);
        _bestCount = samples.Length;
        _bestSeconds = seconds;
        _index = 0;
    }

    internal ReadOnlySpan<GhostSample> Best => _best.AsSpan(0, _bestCount);

    /// <summary>Changement d'essai : vide la trace en cours et ramène la lecture au départ.</summary>
    public void Reset()
    {
        _currentCount = 0; _index = 0; _full = false; _finishHandled = false; _lastTick = -1;
        Array.Clear(_spin);
    }

    public void Publish(in FrameContext context, ref FrameView view)
    {
        PublishedStep previous = context.Previous, latest = context.Latest;
        Step(in previous, in latest, context.Blend, context.AdvancedSeconds, context.Coordinates);
        view.GhostVisible = Visible ? (byte)1 : (byte)0;
        if (Visible) view.Ghost = Pose;
    }

    internal void Step(in PublishedStep previous, in PublishedStep latest, float blend, float deltaSeconds, EngineCoordinates coordinates)
    {
        if (_writeError is { } error) { _writeError = null; _log?.Invoke(error); }
        if (latest.Attempt != _attempt) { Reset(); _attempt = latest.Attempt; }
        Record(in latest);
        Read(in previous, in latest, blend, deltaSeconds, coordinates);
    }

    private void Record(in PublishedStep latest)
    {
        if (latest.Tick == _lastTick) return;
        _lastTick = latest.Tick;
        StageStatus stage = latest.Stage;
        if (stage.IsFinished)
        {
            if (!_finishHandled) { _finishHandled = true; Finish(in latest); }
            return;
        }
        if (!stage.IsRunning || _full) return;
        float t = (float)stage.ElapsedSeconds;
        if (_currentCount > 0 && t < _current[_currentCount - 1].T + SampleInterval) return;
        if (_currentCount == Capacity) { _full = true; return; }
        Append(t, in latest);
    }

    private void Append(float t, in PublishedStep latest)
    {
        VehicleFrame frame = latest.Vehicle;
        OpponentState state = OpponentState.From(in frame);
        ref GhostSample s = ref _current[_currentCount++];
        s.T = t; s.Position = state.PositionMeters; s.Orientation = state.Orientation;
        s.WheelSteerRad = state.WheelSteerRad; s.SuspensionMeters = state.SuspensionMeters; s.WheelSpeedsRadPerSec = state.WheelSpeedsRadPerSec;
    }

    private void Finish(in PublishedStep latest)
    {
        StageStatus stage = latest.Stage;
        if (_full || _currentCount < 2 || stage.BestSeconds is not { } best || best != stage.ElapsedSeconds || stage.ElapsedSeconds >= _bestSeconds) return;
        if (_currentCount < Capacity && (float)stage.ElapsedSeconds > _current[_currentCount - 1].T) Append((float)stage.ElapsedSeconds, in latest);
        (_current, _best) = (_best, _current);
        (_currentCount, _bestCount) = (_bestCount, _currentCount);
        _bestSeconds = stage.ElapsedSeconds;
        _index = 0;
        StartWrite();
    }

    /// <summary>Copie la trace retenue puis l'écrit en tâche de fond, à la suite de l'écriture précédente.</summary>
    private void StartWrite()
    {
        GhostSample[] copy = _best.AsSpan(0, _bestCount).ToArray();
        double seconds = _bestSeconds;
        string path = _path, vehicleId = _vehicleId, stageId = _stageId, vehicleSha = _vehicleSha, stageSha = _stageSha;
        _write = _write.ContinueWith(_ =>
        {
            try { GhostFile.Write(path, vehicleId, stageId, vehicleSha, stageSha, seconds, copy); }
            catch (Exception exception) { Volatile.Write(ref _writeError, $"Fantôme non enregistré : {exception.GetBaseException().Message}"); }
        }, TaskScheduler.Default);
    }

    private void Read(in PublishedStep previous, in PublishedStep latest, float blend, float deltaSeconds, EngineCoordinates coordinates)
    {
        Visible = false;
        if (_bestCount < 2 || !latest.Stage.IsRunning || latest.Stage.IsFinished) return;
        double t = previous.Stage.ElapsedSeconds + blend * (latest.Stage.ElapsedSeconds - previous.Stage.ElapsedSeconds);
        if (t < 0d || t > _best[_bestCount - 1].T) return;
        if (t < _best[_index].T) _index = 0;
        while (_index + 2 < _bestCount && _best[_index + 1].T <= t) _index++;
        ref readonly GhostSample a = ref _best[_index];
        ref readonly GhostSample b = ref _best[_index + 1];
        float span = b.T - a.T;
        float u = span > 0f ? Math.Clamp((float)(t - a.T) / span, 0f, 1f) : 0f;
        Pose.Body.Position = coordinates.Position(Vector3.Lerp(a.Position, b.Position, u));
        Pose.Body.Rotation = coordinates.Rotation(Quaternion.Slerp(a.Orientation, b.Orientation, u));
        Vector4 speeds = Vector4.Lerp(a.WheelSpeedsRadPerSec, b.WheelSpeedsRadPerSec, u);
        Vector4 steer = Vector4.Lerp(a.WheelSteerRad, b.WheelSteerRad, u);
        Vector4 suspension = Vector4.Lerp(a.SuspensionMeters, b.SuspensionMeters, u);
        for (int w = 0; w < 4; w++)
        {
            ref float spin = ref _spin[w];
            spin = (spin + speeds[w] * deltaSeconds) % MathF.Tau;
            ref OpponentWheel wheel = ref Pose.Wheels[w];
            wheel.SpinRad = spin; wheel.SteerRad = steer[w]; wheel.SuspensionMeters = suspension[w];
        }
        Visible = true;
    }
}
