using RacingGame.Physics;
using RacingGame.Physics.Contracts;

/// <summary>Flat-spot profile of a tyre: formation, uniform-wear rejection, rate independence, lookup and validation.</summary>
internal static class TireFlatSpotScenarios
{
    private const float HalfPatchRad = .29f;
    private const float PatchAreaM2 = .02f;
    private const float TwoPi = 2f * MathF.PI;

    private static TireModelSettings Settings(float rate = 3f, float max = 3f) =>
        TireModelSettings.Generic with { FlatSpotDepthMmPerMJ = rate, FlatSpotMaxDepthMm = max };

    public static void State()
    {
        TireModelSettings settings = Settings();

        // Locked wheel: centred flat spot at the formula depth, then capped at the maximum.
        var state = new TireFlatSpotState();
        state.Deposit(0, 1f, 1f, HalfPatchRad, 200_000f, settings, PatchAreaM2);
        float expected = 200_000f * 3f * 1e-9f;
        float depth = state.DepthMeters(0);
        Require(MathF.Abs(depth - expected) <= expected * .01f, $"profondeur du plat {depth:E3} m, attendu {expected:E3} m à 1 %");
        float atFlat = state.MeanDeficitMeters(0, 1f, 1f, 0f);
        float opposite = state.MeanDeficitMeters(0, 1f + MathF.PI, 1f + MathF.PI, 0f);
        Require(atFlat > 0f && opposite < 0f && atFlat > depth * .8f, "le déficit doit être maximal face au plat et négatif à l’opposé");
        Require(state.DepthMeters(1) == 0f && state.MeanDeficitMeters(1, 1f, 1f, HalfPatchRad) == 0f, "les autres roues doivent rester sans plat");
        state.Deposit(0, 1f, 1f, HalfPatchRad, 50_000_000f, settings, PatchAreaM2);
        Require(MathF.Abs(state.DepthMeters(0) - 3e-3f) < 1e-7f, "le plat doit être borné à FlatSpotMaxDepthMm");
        state.Reset();
        Require(state.DepthMeters(0) == 0f, "Reset doit effacer le plat");

        // A deposit spanning a full lap creates no flat spot.
        state.Deposit(0, 0f, TwoPi, HalfPatchRad, 200_000f, settings, PatchAreaM2);
        Require(state.DepthMeters(0) < 1e-9f, "un dépôt sur un tour complet ne doit pas créer de plat");

        // Same energy deposited by rolling steps at 400 Hz and 4 000 Hz: no beat pattern.
        const int deposits = 1000;
        float totalEnergy = 200_000f;
        float lockedDepth = totalEnergy * 3f * 1e-9f;
        foreach (float step in new[] { .36f, .036f })
        {
            state.Reset();
            float angle = 0f;
            for (int i = 0; i < deposits; i++)
            {
                state.Deposit(0, -(angle + step), -angle, HalfPatchRad, totalEnergy / deposits, settings, PatchAreaM2);
                angle += step;
            }
            Require(state.DepthMeters(0) < lockedDepth * .02f,
                $"pas {step} rad : le roulement ne doit pas creuser de motif ({state.DepthMeters(0):E3} m pour {lockedDepth:E3} m bloqué)");
        }

        // Mean deficit: zero over a lap, continuous across 0 and 2π.
        state.Reset();
        state.Deposit(0, .05f, .05f, HalfPatchRad, 200_000f, settings, PatchAreaM2);
        Require(MathF.Abs(state.MeanDeficitMeters(0, 0f, TwoPi - 2f * HalfPatchRad, HalfPatchRad)) < 1e-9f, "la moyenne sur un tour doit être nulle");
        float previous = state.MeanDeficitMeters(0, -.3f, -.3f, HalfPatchRad);
        float maxJump = 0f, peak = float.MinValue, peakAngle = 0f;
        for (float a = -.3f; a < TwoPi + .3f; a += .002f)
        {
            float value = state.MeanDeficitMeters(0, a, a, HalfPatchRad);
            maxJump = MathF.Max(maxJump, MathF.Abs(value - previous));
            previous = value;
            if (value > peak) { peak = value; peakAngle = a; }
        }
        float peakWrapped = (peakAngle % TwoPi + TwoPi) % TwoPi;
        Require(MathF.Abs(peakWrapped - .05f) < .15f, $"le déficit doit être maximal face au plat ({peakWrapped:F3} rad)");
        Require(maxJump < state.DepthMeters(0) * .1f, $"saut de déficit {maxJump:E3} m trop grand (passage par 0 ou 2π)");
        Require(MathF.Abs(state.MeanDeficitMeters(0, .05f, .05f, HalfPatchRad) - state.MeanDeficitMeters(0, .05f + TwoPi, .05f + TwoPi, HalfPatchRad)) < 1e-9f,
            "le déficit doit être périodique");

        // Zero rate: nothing is created.
        var none = new TireFlatSpotState();
        none.Deposit(0, 0f, 0f, HalfPatchRad, 1e9f, TireModelSettings.Generic, PatchAreaM2);
        Require(none.DepthMeters(0) == 0f && none.MeanDeficitMeters(0, 0f, 0f, HalfPatchRad) == 0f, "un taux nul ne doit rien créer");

        // No allocation.
        state.Reset();
        long before = GC.GetAllocatedBytesForCurrentThread();
        float sink = 0f;
        for (int i = 0; i < 10_000; i++)
        {
            state.Deposit(i & 3, i * .01f, i * .01f + .02f, HalfPatchRad, 100f, settings, PatchAreaM2);
            sink += state.MeanDeficitMeters(i & 3, i * .01f, i * .01f + .02f, HalfPatchRad) + state.DepthMeters(i & 3);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0 && float.IsFinite(sink), $"le plat ne doit pas allouer ({allocated} octets)");

        // Validation.
        Require(!Settings(60f, 3f).IsValid, "un taux de 60 doit être refusé");
        Require(!Settings(3f, 0f).IsValid, "un taux de 3 avec un maximum à 0 doit être refusé");
        Require(!Settings(3f, 9f).IsValid, "un maximum de 9 doit être refusé");
        Require(!Settings(0f, 3f).IsValid, "un maximum sans taux doit être refusé");
        Require(Settings(3f, 3f).IsValid && TireModelSettings.Generic.IsValid, "les valeurs de départ et l’absence de plat doivent être valides");
        Console.WriteLine($"  plat: profondeur {depth * 1000f:F4} mm, roulement {state.DepthMeters(0) * 1000f:F5} mm");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
