namespace RacingGame.Physics;

/// <summary>Pure formulas of the three-node tyre thermal model (contract: docs/plans/98-pneus-thermique/contrat-thermique.md).</summary>
public static class TireThermalModel
{
    /// <summary>Patch length used when the vehicle gives none (m).</summary>
    private const float DefaultPatchLengthM = .15f;

    /// <summary>Hysteresis power dissipated in the carcass (W): <c>h · |v_roll| / L · (N²/(2k_z) + Fx²/(2k_x) + Fy²/(2k_y))</c>.
    /// A stiffness that is not positive or not finite is replaced by <paramref name="kz"/>.</summary>
    public static float HysteresisPowerW(float h, float rollSpeedMps, float patchLengthM, float loadN, float fxN, float fyN,
        float kz, float kx, float ky)
    {
        float length = patchLengthM > 0f && float.IsFinite(patchLengthM) ? patchLengthM : DefaultPatchLengthM;
        float radial = StiffnessOrDefault(kz, kz);
        float longitudinal = StiffnessOrDefault(kx, radial);
        float lateral = StiffnessOrDefault(ky, radial);
        float work = loadN * loadN / (2f * radial) + fxN * fxN / (2f * longitudinal) + fyN * fyN / (2f * lateral);
        return h * MathF.Abs(rollSpeedMps) / length * work;
    }

    private static float StiffnessOrDefault(float stiffness, float fallback) =>
        stiffness > 0f && float.IsFinite(stiffness) ? stiffness : fallback;
}
