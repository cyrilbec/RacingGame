using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Rain impacts on the glass: Marshall-Palmer classes, deterministic count, splash and deposit (contract impacts).</summary>
public sealed partial class WindscreenDrops
{
    private const int RainClasses = 16;
    private const float ClassWidthMm = .28125f;
    private const float WetFilmThicknessMeters = 5e-6f;

    // Per-class tables, allocated once with the instance.
    private readonly float[] _classShare = new float[RainClasses];
    private readonly float[] _classVolume = new float[RainClasses];
    private readonly float[] _classFall = new float[RainClasses];
    private readonly float[] _classFlux = new float[RainClasses];
    private readonly float[] _classSpeed = new float[RainClasses];

    /// <summary>Rain impacts and splash: flux by class, deterministic impact count, deposit or splash per impact.</summary>
    private void StepImpacts(float h, float rain, in Vector3 air)
    {
        if (!(rain >= .01f)) return;

        float lambda = 4.1f * MathF.Pow(rain, -0.21f);
        double norm = 0;
        for (int k = 0; k < RainClasses; k++)
        {
            float d = .5f + (k + .5f) * ClassWidthMm;
            float share = MathF.Exp(-lambda * d) * ClassWidthMm;
            float volume = MathF.PI * MathF.Pow(d * 1e-3f, 3f) / 6f;
            float fall = WindscreenDropPhysics.TerminalVelocityMps(d);
            _classShare[k] = share;
            _classVolume[k] = volume;
            _classFall[k] = fall;
            norm += share * volume * fall;
        }
        if (!(norm > 0)) return;
        float c = (rain / 3.6e6f) / (float)norm;

        double totalFlux = 0;
        for (int k = 0; k < RainClasses; k++)
        {
            float relZ = air.Z - _classFall[k];
            float speed = -(air.X * _sinTheta + relZ * _cosTheta);
            _classSpeed[k] = speed;
            float flux = speed > 0f ? c * _classShare[k] * speed : 0f;
            _classFlux[k] = flux;
            totalFlux += flux;
        }

        _impactAccumulator += (double)_width * _height * h * totalFlux;
        long count = (long)Math.Floor(_impactAccumulator);
        _impactAccumulator -= count;
        for (long i = 0; i < count; i++) ImpactOnce(totalFlux);
    }

    private void ImpactOnce(double totalFlux)
    {
        // Class: first index whose cumulative flux exceeds the draw.
        double target = Next01() * totalFlux;
        double cumulative = 0;
        int k = -1;
        for (int j = 0; j < RainClasses; j++)
        {
            if (_classFlux[j] <= 0f) continue;
            k = j;
            cumulative += _classFlux[j];
            if (cumulative > target) break;
        }
        if (k < 0) return;

        float diameterMm = .5f + (k + .5f) * ClassWidthMm + (Next01() - .5f) * ClassWidthMm;
        float x = Next01() * _width;
        float y = Next01() * _height;
        float diameter = diameterMm * 1e-3f;
        float volume = MathF.PI * diameter * diameter * diameter / 6f;

        ImpactCount++;
        ImpactVolume += volume;

        bool wet = _film.ThicknessAt(x, y) >= WetFilmThicknessMeters;
        float speed = _classSpeed[k];
        float weber = WindscreenDropPhysics.WeberNumber(speed, diameter);
        float weberCritical = WindscreenDropPhysics.SplashWeberThreshold(diameter, wet ? _specs.SplashWetA : _specs.SplashDryA);
        float deposit = weber > weberCritical ? _specs.SplashDepositFraction * volume : volume;
        SplashLostVolume += volume - deposit;

        if (_count < _x.Length) Add(new Vector2(x, y), deposit);
        else _film.AddVolume(x, y, deposit);
    }
}
