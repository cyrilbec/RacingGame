namespace RacingGame.Physics.Components.Drivetrain;

/// <summary>Friction and pumping torques of the engine (plan 112, contrat moteur): pure functions shared with the powertrain.</summary>
internal static class EngineFriction
{
    /// <summary>Torque of one bar of mean effective pressure on a four-stroke of this displacement (N·m/bar).</summary>
    public static float TorquePerBar(float displacementLiters) => 1e5f * displacementLiters * 1e-3f / (4f * MathF.PI);

    /// <summary>FMEP (bar) = a + c·cm + d·cm², cm the mean piston speed (m/s).</summary>
    public static float Fmep(float a, float c, float d, float strokeMm, float rpm)
    {
        float pistonSpeed = 2f * strokeMm * 1e-3f * rpm / 60f;
        return a + c * pistonSpeed + d * pistonSpeed * pistonSpeed;
    }

    public static float FrictionTorque(float a, float c, float d, float strokeMm, float displacementLiters, float rpm) =>
        Fmep(a, c, d, strokeMm, rpm) * TorquePerBar(displacementLiters);

    /// <summary>Pumping torque at closed throttle (N·m), independent of the speed; none on a stopped engine.</summary>
    public static float PumpingTorque(float pmepBar, float displacementLiters, float rpm) =>
        rpm > 0f ? pmepBar * TorquePerBar(displacementLiters) : 0f;

    /// <summary>T_i = (T_e + T_f)·boost.</summary>
    public static float IndicatedTorque(float te, float tf, float boost) => (te + tf) * boost;

    /// <summary>Losses (N·m): friction, plus the pumping left by the combustion load.</summary>
    public static float LossTorque(float tf, float tp, float combustionLoad) => tf + tp * (1f - combustionLoad);

    /// <summary>T = load·T_i − T_f − (1−load)·T_p.</summary>
    public static float NetTorque(float load, float te, float tf, float tp, float p, float pRef) =>
        load * IndicatedTorque(te, tf, p / pRef) - LossTorque(tf, tp, load);

    /// <summary>Net torque with the combustion cut: −(T_f + T_p).</summary>
    public static float CutTorque(float tf, float tp) => -LossTorque(tf, tp, 0f);
}
