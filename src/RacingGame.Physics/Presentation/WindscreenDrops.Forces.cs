using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Forces on each drop and semi-implicit integration (contract forces). Drag and blade-driven inputs are zero until prompts 06 and 07.</summary>
public sealed partial class WindscreenDrops
{
    /// <summary>Furmidge adhesion with hysteresis, apparent gravity, dynamic friction, viscous damping and pinning (prompt 04).</summary>
    private void StepForces(float h, in Vector3 air)
    {
        for (int i = 0; i < _count; i++)
        {
            float a = _radius[i];
            float m = WindscreenDropPhysics.WaterDensity * _volume[i];
            if (!(m > 0f)) continue;

            float wet = WindscreenDropPhysics.WetFactor(_film.ThicknessAt(_x[i], _y[i]));
            float fs = WindscreenDropPhysics.AdhesionForceN(a, _specs.AdvancingAngleRad, _specs.RecedingAngleRad, wet);
            float fsEff = MathF.Max(0f, fs - m * _vibration);
            float fd = _specs.DynamicAdhesionRatio * fs;

            float gx = m * _apparentGravity.X, gy = m * _apparentGravity.Y;
            float gMag = MathF.Sqrt(gx * gx + gy * gy);
            if (_pinned[i])
            {
                if (gMag <= fsEff) continue;
                _pinned[i] = false;
            }

            float vx = _vx[i], vy = _vy[i];
            float speed = MathF.Sqrt(vx * vx + vy * vy);
            float dirX = 0f, dirY = 0f;
            if (speed > 1e-6f) { dirX = vx / speed; dirY = vy / speed; }
            else if (gMag > 0f) { dirX = gx / gMag; dirY = gy / gMag; }

            float fx = gx - fd * dirX, fy = gy - fd * dirY;
            float c = _specs.ViscousCoefficient * WindscreenDropPhysics.WaterViscosity * a;
            float denom = 1f + h * c / m;
            vx = (vx + h * fx / m) / denom;
            vy = (vy + h * fy / m) / denom;
            _x[i] += h * vx;
            _y[i] += h * vy;

            speed = MathF.Sqrt(vx * vx + vy * vy);
            if (speed < 1e-3f && gMag <= fsEff)
            {
                _pinned[i] = true;
                vx = 0f; vy = 0f;
            }
            _vx[i] = vx; _vy[i] = vy;
        }
    }
}
