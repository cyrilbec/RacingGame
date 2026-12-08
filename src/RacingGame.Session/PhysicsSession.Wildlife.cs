namespace RacingGame.Session;

public sealed partial class PhysicsSession
{
    /// <summary>Prélèvement des voitures pour les oiseaux ; null tant que <see cref="ConfigureWildlifeTraffic"/> n'est pas appelé.</summary>
    public WildlifeTrafficQueue? WildlifeTraffic { get; private set; }

    /// <summary>Alloue la file (plan 64) ; sans cet appel, aucune mémoire n'est prise.</summary>
    public void ConfigureWildlifeTraffic() => WildlifeTraffic ??= new();

    /// <summary>Samples per second of the wildlife traffic queue.</summary>
    public const int WildlifeSampleHz = 20;

    /// <summary>Un échantillon au tick 0 puis tous les <c>FrequencyHz / 20</c> ticks ; sans <see cref="ConfigureWildlifeTraffic"/>, un test de nullité.</summary>
    private void SampleWildlifeTraffic()
    {
        if (WildlifeTraffic is not { } queue) return;
        if (_tick % Math.Max(1, Rate.FrequencyHz / WildlifeSampleHz) != 0) return;
        WildlifeTrafficSample sample = default;
        sample.Attempt = Attempt;
        sample.Tick = _tick;
        sample.TimeSeconds = _tick / (double)Rate.FrequencyHz;
        sample.CarCount = (byte)(1 + _opponentCount);
        sample.Cars[0] = new WildlifeCar(_playerStep.State.PositionMeters, _playerStep.State.LinearVelocityMps);
        for (int i = 0; i < _opponentCount; i++)
            sample.Cars[1 + i] = new WildlifeCar(_opponentResults[i].State.PositionMeters, _opponentResults[i].State.LinearVelocityMps);
        queue.TryEnqueue(in sample);
    }
}
