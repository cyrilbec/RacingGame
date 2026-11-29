using System.Numerics;

namespace RacingGame.Physics.Presentation;

/// <summary>Forces on each drop and semi-implicit integration (contract forces). Vibrations are zero until prompt 07.</summary>
public sealed partial class WindscreenDrops
{
    /// <summary>Furmidge adhesion with hysteresis, apparent gravity, dynamic friction, viscous damping and pinning (prompt 04).</summary>
    private void StepForces(float h, in Vector3 air)
    {
        // Air at the glass height (t(v) = (−v.Y, −v.X cosθ + v.Z sinθ)), then the local airflow per drop.
        float atX = -air.Y, atY = -air.X * _cosTheta + air.Z * _sinTheta;
        float bl = _specs.BoundaryLayerFactor;
        float frontal = WindscreenDropPhysics.FrontalAreaFactor(_specs.ContactAngleRad);
        for (int i = 0; i < _count; i++)
        {
            float a = _radius[i];
            float m = WindscreenDropPhysics.WaterDensity * _volume[i];
            if (!(m > 0f)) continue;

            float wet = WindscreenDropPhysics.WetFactor(_film.ThicknessAt(_x[i], _y[i]));
            float fs = WindscreenDropPhysics.AdhesionForceN(a, _specs.AdvancingAngleRad, _specs.RecedingAngleRad, wet);
            float fsEff = MathF.Max(0f, fs - m * _vibration);
            float fd = _specs.DynamicAdhesionRatio * fs;

            Vector2 flow = _airflow.Sample(_x[i], _y[i]);
            Vector2 u = bl * new Vector2(atX + flow.X * atY, flow.Y * atY);
            Vector2 drag = WindscreenDropPhysics.DragForceN(a, u, _specs.DragCoefficient, frontal);
            float gx = m * _apparentGravity.X, gy = m * _apparentGravity.Y;
            float holdX = gx + drag.X, holdY = gy + drag.Y;
            float holdMag = MathF.Sqrt(holdX * holdX + holdY * holdY);
            if (_pinned[i])
            {
                if (holdMag <= fsEff) continue;
                _pinned[i] = false;
            }

            float vx = _vx[i], vy = _vy[i];
            Vector2 dragRel = WindscreenDropPhysics.DragForceN(a, u - new Vector2(vx, vy), _specs.DragCoefficient, frontal);
            float fdrX = gx + dragRel.X, fdrY = gy + dragRel.Y;
            float fdrMag = MathF.Sqrt(fdrX * fdrX + fdrY * fdrY);
            float speed = MathF.Sqrt(vx * vx + vy * vy);
            float dirX = 0f, dirY = 0f;
            if (speed > 1e-6f) { dirX = vx / speed; dirY = vy / speed; }
            else if (fdrMag > 0f) { dirX = fdrX / fdrMag; dirY = fdrY / fdrMag; }

            float fx = fdrX - fd * dirX, fy = fdrY - fd * dirY;
            float c = _specs.ViscousCoefficient * WindscreenDropPhysics.WaterViscosity * a;
            float denom = 1f + h * c / m;
            vx = (vx + h * fx / m) / denom;
            vy = (vy + h * fy / m) / denom;
            _x[i] += h * vx;
            _y[i] += h * vy;

            speed = MathF.Sqrt(vx * vx + vy * vy);
            if (speed < 1e-3f && holdMag <= fsEff)
            {
                _pinned[i] = true;
                vx = 0f; vy = 0f;
            }
            _vx[i] = vx; _vy[i] = vy;
        }
    }
}
