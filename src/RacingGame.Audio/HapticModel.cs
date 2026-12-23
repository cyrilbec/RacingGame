using RacingGame.Session;

namespace RacingGame.Audio;

/// <summary>
/// Niveaux du canal tactile (vibreurs d'assise), de 0 à 1 : une valeur par roue (débattement de la suspension), le moteur, le blocage ou
/// le patinage, les chocs et la crête de l'ensemble. Ce sont les mêmes que ceux publiés dans la télémétrie sortante : sans périphérique
/// tactile, un logiciel externe peut produire lui-même les vibrations à partir d'eux.
/// </summary>
public readonly record struct HapticLevels(float WheelFrontLeft, float WheelFrontRight, float WheelRearLeft, float WheelRearRight,
    float Engine, float Slip, float Impact, float Peak)
{
    public const int Count = 8;

    public float Get(int channel) => channel switch
    {
        0 => WheelFrontLeft, 1 => WheelFrontRight, 2 => WheelRearLeft, 3 => WheelRearRight, 4 => Engine, 5 => Slip, 6 => Impact, _ => Peak
    };
}

/// <summary>Sortie tactile : un périphérique audio distinct du son du jeu, qui rend le signal des vibreurs d'assise.</summary>
public interface IHapticOutput : IDisposable
{
    /// <summary>Le périphérique est ouvert et le signal part.</summary>
    bool IsAvailable { get; }
    /// <summary>Connecte la file des forces de suspension à la cadence physique (null la déconnecte).</summary>
    void Attach(CabinVibrationQueue? queue);
    /// <summary>Niveaux de l'image et fréquence du grondement du moteur (Hz) ; appelé à chaque image sur le thread principal.</summary>
    void SetLevels(in HapticLevels levels, float engineHz);
    void SetPaused(bool paused);
    void Reset(long attempt);
    void Update();
}

/// <summary>
/// Calcule les niveaux du canal tactile à partir de l'état publié (<see cref="AudioVehicleState"/>), comme le fait <c>AudioRuntime</c>
/// pour le son. Code pur, sans allocation après construction ; <see cref="Update"/> sur le thread principal, <see cref="Levels"/> lisible de
/// n'importe quel thread.
/// </summary>
public sealed class HapticModel
{
    /// <summary>Débattement (m/s) du niveau plein d'une roue : le même que le paramètre Studio de la caisse.</summary>
    public const float WheelFullSpeedMps = .5f;
    public const float ImpactDecaySeconds = .15f;
    /// <summary>Plage de la fréquence du grondement du moteur (Hz) : la bande utile d'un vibreur d'assise.</summary>
    public const float EngineMinHz = 25f, EngineMaxHz = 90f;

    private readonly float _pulsesPerRevolution, _idleRpm;
    private readonly int[] _published = new int[HapticLevels.Count];
    private readonly float[] _wheel = new float[4];
    private float _engine, _slip, _impact;

    public HapticModel(AudioProfile? profile = null)
    {
        profile ??= new AudioProfile();
        _pulsesPerRevolution = float.IsFinite(profile.HapticEnginePulsesPerRevolution) ? Math.Clamp(profile.HapticEnginePulsesPerRevolution, .5f, 12f) : 2f;
        _idleRpm = profile.IdleRpm;
    }

    /// <summary>Derniers niveaux (lecture sans verrou ; les huit valeurs peuvent venir de deux images voisines).</summary>
    public HapticLevels Levels => new(Read(0), Read(1), Read(2), Read(3), Read(4), Read(5), Read(6), Read(7));

    /// <summary>Fréquence du grondement du moteur (Hz) du dernier <see cref="Update"/>, repliée dans [<see cref="EngineMinHz"/>, <see cref="EngineMaxHz"/>].</summary>
    public float EngineHz { get; private set; } = EngineMinHz;

    public void Reset()
    {
        Array.Clear(_wheel);
        _engine = _slip = _impact = 0f;
        for (int i = 0; i < _published.Length; i++) Volatile.Write(ref _published[i], 0);
    }

    /// <summary>Choc ou passage de rapport, de 0 à 1 : décroît en <see cref="ImpactDecaySeconds"/>.</summary>
    public void Impact(float strength01)
    {
        if (float.IsFinite(strength01)) _impact = Math.Max(_impact, Math.Clamp(strength01, 0f, 1f));
    }

    public void Update(in AudioVehicleState v, float deltaSeconds)
    {
        float dt = float.IsFinite(deltaSeconds) ? Math.Clamp(deltaSeconds, 0f, .25f) : 0f;
        float attack = 1f - MathF.Exp(-dt / .015f), release = 1f - MathF.Exp(-dt / .08f);
        Wheel(0, v.FrontLeft, attack, release);
        Wheel(1, v.FrontRight, attack, release);
        Wheel(2, v.RearLeft, attack, release);
        Wheel(3, v.RearRight, attack, release);

        float engine = 0f;
        if (v.TelemetryAvailable && (v.EngineRunningAvailable ? v.EngineRunning : v.Rpm > 1f))
        {
            float redline = Math.Max(v.RedlineRpm, _idleRpm + 1f);
            float fraction = Math.Clamp((Finite(v.Rpm) - _idleRpm) / (redline - _idleRpm), 0f, 1f);
            engine = (.2f + .8f * fraction) * (.5f + .5f * Unit(v.EngineLoad01));
            if (v.LimiterActive) engine = Math.Min(1f, engine + .2f);
        }
        _engine += (engine - _engine) * (engine > _engine ? attack : release);

        float slip = Math.Max(Math.Max(Slip(v.FrontLeft), Slip(v.FrontRight)), Math.Max(Slip(v.RearLeft), Slip(v.RearRight)));
        _slip += (slip - _slip) * (slip > _slip ? attack : release);
        _impact *= MathF.Exp(-dt / ImpactDecaySeconds);
        if (_impact < 1e-3f) _impact = 0f;

        float hz = Math.Max(1f, Finite(v.Rpm)) / 60f * _pulsesPerRevolution;
        while (hz > EngineMaxHz) hz *= .5f;
        EngineHz = Math.Max(EngineMinHz, hz);
        float peak = Math.Max(Math.Max(Math.Max(_wheel[0], _wheel[1]), Math.Max(_wheel[2], _wheel[3])), Math.Max(Math.Max(_engine, _slip), _impact));
        Publish(0, _wheel[0]); Publish(1, _wheel[1]); Publish(2, _wheel[2]); Publish(3, _wheel[3]);
        Publish(4, _engine); Publish(5, _slip); Publish(6, _impact); Publish(7, peak);
    }

    private void Wheel(int index, in AudioWheelState w, float attack, float release)
    {
        float target = w.Available && w.HasContact ? Math.Clamp(MathF.Abs(Finite(w.SuspensionSpeedMps)) / WheelFullSpeedMps, 0f, 1f) : 0f;
        _wheel[index] += (target - _wheel[index]) * (target > _wheel[index] ? attack : release);
    }

    /// <summary>Blocage ou patinage d'une roue : saturation du pneu au-delà du pic et glissement de la bande, pondérés par la charge.</summary>
    private static float Slip(in AudioWheelState w)
    {
        if (!w.Available || !w.HasContact || w.NormalLoadNewtons < 150f) return 0f;
        return Ramp(w.Saturation, .9f, 1.4f) * Ramp(w.SlideSpeedMps, 1f, 6f) * Math.Clamp(w.NormalLoadNewtons / 3000f, 0f, 1f);
    }

    private void Publish(int channel, float value) => Volatile.Write(ref _published[channel], BitConverter.SingleToInt32Bits(Unit(value)));
    private float Read(int channel) => BitConverter.Int32BitsToSingle(Volatile.Read(ref _published[channel]));
    private static float Ramp(float value, float from, float to) => float.IsFinite(value) ? Math.Clamp((value - from) / Math.Max(1e-3f, to - from), 0f, 1f) : 0f;
    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;
    private static float Finite(float value) => float.IsFinite(value) ? value : 0f;
}
