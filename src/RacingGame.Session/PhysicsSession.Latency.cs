namespace RacingGame.Session;

// Horloge des horodatages et latence logicielle du volant.
public sealed partial class PhysicsSession
{
    /// <summary>Horloge des horodatages de couple (Stopwatch en jeu) ; la boucle temps réel y met la sienne, un contrôle une horloge virtuelle.</summary>
    internal TimeProvider Clock
    {
        get => _clock;
        set
        {
            _clock = value;
            Latency.Frequency = value.TimestampFrequency;
        }
    }
    private TimeProvider _clock = TimeProvider.System;

    /// <summary>Latence logicielle du volant (lecture du périphérique, pas physique, couple envoyé, image construite) ; voir <see cref="InputLatencyTracker"/>.</summary>
    public InputLatencyTracker Latency { get; } = new();
}
