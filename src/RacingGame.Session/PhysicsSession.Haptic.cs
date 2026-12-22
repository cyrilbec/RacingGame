namespace RacingGame.Session;

// Canal tactile : seconde file des forces de suspension filtrées, copie de celle de la vibration de caisse.
public sealed partial class PhysicsSession
{
    private CabinVibrationQueue? _hapticVibration;

    /// <summary>
    /// Second consumer of the filtered suspension forces, for the haptic channel (seat shakers on another audio device): the same sample is
    /// copied into <see cref="HapticVibration"/> after <see cref="CabinVibration"/>, so the two synthesizers read independent queues. Needs
    /// <see cref="ConfigureCabinVibration"/>. Call before the loop runs; a session never configured writes nothing here.
    /// </summary>
    public void ConfigureHapticVibration() => _hapticVibration ??= new CabinVibrationQueue(CabinVibrationQueue.CapacityFor(Rate.FrequencyHz), Rate.FrequencyHz);

    /// <summary>Filtered suspension forces for the haptic channel; null until <see cref="ConfigureHapticVibration"/>.</summary>
    public CabinVibrationQueue? HapticVibration => _hapticVibration;

    private static float Pedal01(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
}
