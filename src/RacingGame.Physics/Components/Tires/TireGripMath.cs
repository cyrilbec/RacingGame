using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Components.Tires;

/// <summary>Fonctions pures du grip du pneu : lissage d'unité, usage du cercle de friction et écrêtage.</summary>
internal static class TireGripMath
{
    internal static float SmoothUnit(float value)
    {
        float unit = Math.Clamp(value, 0f, 1f);
        return unit * unit * (3f - 2f * unit);
    }

    /// <summary>Multiplicateur d'adhérence de la température de la gomme (fenêtre optimale, perte à froid et à chaud) ; <c>VehicleSimulator.TireTemperatureGrip</c> le lit tel quel.</summary>
    internal static float TemperatureGrip(float temperatureC, TireModelSettings settings)
    {
        if (temperatureC < settings.OptimalMinC)
        {
            float warmth = Math.Clamp((temperatureC - 20f) / MathF.Max(1f, settings.OptimalMinC - 20f), 0f, 1f);
            // Exponent above 1: the gain eases in at the window edge (zero slope at u = 1); absent, the historical linear rise.
            if (settings.ColdGripCurveExponent > 1f)
                return 1f - (1f - settings.ColdGripFloor) * MathF.Pow(1f - warmth, settings.ColdGripCurveExponent);
            return float.Lerp(settings.ColdGripFloor, 1f, warmth);
        }
        if (temperatureC <= settings.OptimalMaxC) return 1f;
        return float.Lerp(1f, 1f - settings.HotGripLoss,
            Math.Clamp((temperatureC - settings.OptimalMaxC) / 55f, 0f, 1f));
    }

    internal static float GripUsage(float x, float y, float limitX, float limitY, float minLimit)
    {
        float ratioX = x / MathF.Max(limitX, minLimit);
        float ratioY = y / MathF.Max(limitY, minLimit);
        return MathF.Sqrt(ratioX * ratioX + ratioY * ratioY);
    }

    internal static void ClampGrip(ref float x, ref float y, float limitX, float limitY, float minLimit = 1f)
    {
        float usage = GripUsage(x, y, limitX, limitY, minLimit);
        if (usage <= 1f) return;
        x /= usage;
        y /= usage;
    }
}
