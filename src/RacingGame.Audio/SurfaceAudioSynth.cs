using System.Threading;

namespace RacingGame.Audio;

/// <summary>Continuous soil and underbody sound on the existing Core DSP bus.</summary>
public sealed class SurfaceAudioSynth(int sampleRate, SurfaceLoops? loops = null)
{
    private const float GrassLoopGain = .25f, GravelLoopGain = .7f, SandLoopGain = .25f;

    private float _grass, _gravel, _sand, _scrape, _speed;
    private float _grassGain, _gravelGain, _sandGain;
    private double _grassAt, _gravelAt, _sandAt;
    private float _low, _slow;
    private uint _random = 0x31415926;

    /// <summary>False when the synthesized car plays the loose ground itself; the underbody scrape stays.</summary>
    public bool SoilEnabled { get; set; } = true;

    public void SetVehicle(in AudioVehicleState vehicle)
    {
        float grass = 0f, gravel = 0f, sand = 0f;
        Accumulate(vehicle.FrontLeft, ref grass, ref gravel, ref sand);
        Accumulate(vehicle.FrontRight, ref grass, ref gravel, ref sand);
        Accumulate(vehicle.RearLeft, ref grass, ref gravel, ref sand);
        Accumulate(vehicle.RearRight, ref grass, ref gravel, ref sand);
        if (!SoilEnabled) grass = gravel = sand = 0f;
        float speed = Unit(vehicle.VelocityMps.Length() / 25f);
        Volatile.Write(ref _grass, grass * speed * .25f);
        Volatile.Write(ref _gravel, gravel * speed * .25f);
        Volatile.Write(ref _sand, sand * speed * .25f);
        Volatile.Write(ref _scrape, vehicle.ChassisSoilContact ? speed : 0f);
        Volatile.Write(ref _speed, speed);
    }

    private static void Accumulate(in AudioWheelState wheel, ref float grass, ref float gravel, ref float sand)
    {
        if (!wheel.Available || !wheel.HasContact) return;
        float load = Unit(wheel.NormalLoadNewtons / 3000f);
        grass += Unit(wheel.SurfaceWeights0To3.Z) * load;
        gravel += Unit(wheel.SurfaceWeights0To3.W) * load;
        sand += Unit(wheel.SurfaceWeights4To6.X) * load;
    }

    private static float Unit(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;

    public float NextSample()
    {
        _random ^= _random << 13; _random ^= _random >> 17; _random ^= _random << 5;
        float noise = (_random / (float)uint.MaxValue) * 2f - 1f;
        float rate = Math.Max(sampleRate, 8000);
        _low += Math.Clamp(1800f / rate, 0f, 1f) * (noise - _low);
        _slow += Math.Clamp(250f / rate, 0f, 1f) * (noise - _slow);
        float grass = loops?.Grass is { } g ? Loop(g, ref _grassAt, ref _grassGain, Volatile.Read(ref _grass) * GrassLoopGain)
            : .10f * Volatile.Read(ref _grass) * _low;
        float gravel = loops?.Gravel is { } v ? Loop(v, ref _gravelAt, ref _gravelGain, Volatile.Read(ref _gravel) * GravelLoopGain)
            : .13f * Volatile.Read(ref _gravel) * (noise - _low);
        float sand = loops?.Sand is { } s ? Loop(s, ref _sandAt, ref _sandGain, Volatile.Read(ref _sand) * SandLoopGain)
            : .10f * Volatile.Read(ref _sand) * (_low - _slow);
        return grass + gravel + sand + .12f * Volatile.Read(ref _scrape) * (noise - _slow);
    }

    /// <summary>Recorded loop, read faster with speed (0.8 to 1.2) and faded over 20 ms so a wheel leaving the soil does not click.</summary>
    private float Loop(SurfaceLoop loop, ref double at, ref float gain, float target)
    {
        float rate = Math.Max(sampleRate, 8000);
        gain += Math.Min(50f / rate, 1f) * (target - gain);
        if (target == 0f && gain < 1e-5f) { gain = 0f; return 0f; }
        float[] samples = loop.Samples;
        int i = (int)at;
        int next = i + 1 == samples.Length ? 0 : i + 1;
        float value = samples[i] + (samples[next] - samples[i]) * (float)(at - i);
        at += loop.SampleRateHz / rate * (.8 + .4 * Volatile.Read(ref _speed));
        if (at >= samples.Length) at %= samples.Length;
        return gain * value;
    }
}
