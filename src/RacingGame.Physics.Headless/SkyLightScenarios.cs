using RacingGame.Frontend.Sky;

namespace RacingGame.Physics.Headless;

// Contrôle « ciel : éclairage » : cas de référence de contrat-eclairage-ciel.md (altitude 0, beta = 0,08).
internal static class SkyLightScenarios
{
    public static void Verify()
    {
        // contrat-eclairage-ciel : RefEv.
        Require(Math.Abs(SkyLightModel.ReferenceEv(0) - 15.020) < 0.01, "éclairage : RefEv à l'altitude 0");

        SkyLight reference = SkyLightModel.Reference;
        SkyLight at48 = SkyLightModel.Compute(48, 0);
        Require(reference == at48, "éclairage : Reference = Compute(48, 0) exactement");
        Require(at48.SunDisc == 1f && at48.SunTransmittanceRel == new System.Numerics.Vector3(1f) && at48.SkyIlluminanceRel == 1f && at48.ExposureOffsetEv == 0f,
            "éclairage : 48°, (1, (1,1,1), 1, 0)");

        SkyLight five = SkyLightModel.Compute(5, 0);
        Require(five.SunDisc == 1f, "éclairage : 5°, disque 1");
        Rel(five.SunTransmittanceRel.X, 0.2120f, 0.02f, "5°, transmittance 680 nm");
        Rel(five.SunTransmittanceRel.Y, 0.0880f, 0.02f, "5°, transmittance 550 nm");
        Rel(five.SunTransmittanceRel.Z, 0.01414f, 0.02f, "5°, transmittance 440 nm");
        Rel(five.SkyIlluminanceRel, 0.2353f, 0.01f, "5°, ciel diffus");
        Require(Math.Abs(five.ExposureOffsetEv - -2.904) < 0.05, $"éclairage : 5°, offset {five.ExposureOffsetEv:F3}");

        SkyLight zenith = SkyLightModel.Compute(90, 0);
        Require(zenith.SunDisc == 1f, "éclairage : 90°, disque 1");
        Rel(zenith.SunTransmittanceRel.X, 1.06f, 0.02f, "90°, transmittance 680 nm");
        Rel(zenith.SunTransmittanceRel.Y, 1.10f, 0.02f, "90°, transmittance 550 nm");
        Rel(zenith.SunTransmittanceRel.Z, 1.18f, 0.02f, "90°, transmittance 440 nm");
        Rel(zenith.SkyIlluminanceRel, 1.1765f, 0.01f, "90°, ciel diffus");
        Require(zenith.ExposureOffsetEv <= 0f && zenith.ExposureOffsetEv >= -0.01f, $"éclairage : 90°, offset borné {zenith.ExposureOffsetEv:F4}");

        SkyLight night = SkyLightModel.Compute(-20, 0);
        Require(night.SunDisc == 0f && night.SkyIlluminanceRel < 1e-6f, "éclairage : -20°, disque nul, ciel < 1e-6");
        double floor = SkyLightModel.EvFloor - SkyLightModel.ReferenceEv(0);
        Require(Math.Abs(night.ExposureOffsetEv - floor) < 0.05 && Math.Abs(floor - -10.02) < 0.05, $"éclairage : -20°, offset {night.ExposureOffsetEv:F3} (plancher {floor:F3})");

        SkyLight horizon = SkyLightModel.Compute(0, 0);
        Require(Math.Abs(horizon.SunDisc - 0.5f) < 1e-4f, $"éclairage : 0°, disque {horizon.SunDisc}");
        Rel(horizon.SkyIlluminanceRel, 0.02941f, 0.01f, "0°, ciel diffus");
    }

    private static void Rel(float actual, float expected, float tolerance, string what) =>
        Require(Math.Abs(actual - expected) <= tolerance * expected, $"éclairage : {what}, {actual} au lieu de {expected} (± {tolerance:P0})");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
