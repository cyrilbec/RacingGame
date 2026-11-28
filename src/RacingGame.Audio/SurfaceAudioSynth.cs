using System.Threading;

namespace RacingGame.Audio;

/// <summary>Continuous soil and underbody sound on the existing Core DSP bus.</summary>
public sealed class SurfaceAudioSynth(int sampleRate)
{
    private float _grass, _gravel, _sand, _scrape;
    private float _low, _slow;
    private uint _random = 0x31415926;

    public void SetVehicle(in AudioVehicleState vehicle)
    {
        float grass = 0f, gravel = 0f, sand = 0f;
        Accumulate(vehicle.FrontLeft, ref grass, ref gravel, ref sand);
        Accumulate(vehicle.FrontRight, ref grass, ref gravel, ref sand);
        Accumulate(vehicle.RearLeft, ref grass, ref gravel, ref sand);
        Accumulate(vehicle.RearRight, ref grass, ref gravel, ref sand);
        float speed = Unit(vehicle.VelocityMps.Length() / 25f);
        Volatile.Write(ref _grass, grass * speed * .25f);
        Volatile.Write(ref _gravel, gravel * speed * .25f);
        Volatile.Write(ref _sand, sand * speed * .25f);
        Volatile.Write(ref _scrape, vehicle.ChassisSoilContact ? speed : 0f);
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
        return .10f * Volatile.Read(ref _grass) * _low + .13f * Volatile.Read(ref _gravel) * (noise - _low) +
            .10f * Volatile.Read(ref _sand) * (_low - _slow) + .12f * Volatile.Read(ref _scrape) * (noise - _slow);
    }
}
