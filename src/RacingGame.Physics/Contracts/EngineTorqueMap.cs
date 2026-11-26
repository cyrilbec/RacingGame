namespace RacingGame.Physics.Contracts;

public static class EngineTorqueMap
{
    public static float Sample(ReadOnlySpan<EngineTorquePoint> curve, float rpm)
    {
        if (rpm <= curve[0].EngineRpm) return curve[0].TorqueNm;
        for (int i = 1; i < curve.Length; i++)
        {
            if (rpm > curve[i].EngineRpm) continue;
            EngineTorquePoint a = curve[i - 1], b = curve[i];
            return float.Lerp(a.TorqueNm, b.TorqueNm, (rpm - a.EngineRpm) / (b.EngineRpm - a.EngineRpm));
        }
        return curve[^1].TorqueNm;
    }
}
