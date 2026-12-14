namespace RacingGame.Physics.Components.Tires;

/// <summary>Fonctions pures du grip du pneu : lissage d'unité, usage du cercle de friction et écrêtage.</summary>
internal static class TireGripMath
{
    internal static float SmoothUnit(float value)
    {
        float unit = Math.Clamp(value, 0f, 1f);
        return unit * unit * (3f - 2f * unit);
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
