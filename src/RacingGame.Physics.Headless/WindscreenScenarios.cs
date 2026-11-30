using System.Numerics;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Presentation;

namespace RacingGame.Physics.Headless;

/// <summary>Water on the windscreen (rain, wiping, blow-off) and rubber friction on wet glass.</summary>
internal static class WindscreenScenarios
{
    private const float Dt = 1f / 400f;
    private static readonly Vector3 Level = new(0f, 8.7f, 0f);
    private static readonly float[] Dry = [0f], Wet = [1f];

    private static WiperSpecs TwoBlades() => new() { Blades = [new WiperBladeSpecs(), new WiperBladeSpecs { PhaseRad = 0f }] };

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static float Peak(ReadOnlySpan<float> values)
    {
        float peak = 0f;
        foreach (float v in values) peak = MathF.Max(peak, v);
        return peak;
    }

    private static float Mean(ReadOnlySpan<float> values)
    {
        float sum = 0f;
        foreach (float v in values) sum += v;
        return sum / values.Length;
    }

    /// <summary>Runs wipers and water together for <paramref name="seconds"/>; returns the mean coverage of the swept zone over the last second.</summary>
    private static float Run(WiperSystem wipers, WindscreenWater water, WiperMode mode, float rain, Vector3 air, float seconds, float[] angles)
    {
        float sum = 0f;
        int samples = 0, steps = (int)(seconds / Dt);
        float sweep = wipers.Specs.Blades[0].SweepAngleRad;
        for (int i = 0; i < steps; i++)
        {
            wipers.Step(Dt, mode, false, air, Level);
            for (int b = 0; b < angles.Length; b++) angles[b] = wipers.Blade(b).DriveAngleRad;
            water.Step(Dt, rain, air, angles, 0f, sweep, 0f);
            if (i >= steps - (int)(1f / Dt) && i % 40 == 0)
            {
                for (int b = 0; b < angles.Length; b++) sum += Mean(water.Coverage(b));
                samples += angles.Length;
            }
        }
        return sum / MathF.Max(samples, 1);
    }

    public static void Verify()
    {
        float[] angles = new float[2];

        // No rain: nothing, and it stays that way.
        WiperSystem w0 = new(TwoBlades());
        WindscreenWater none = new(new WindscreenWaterSpecs(), 2);
        float peak = 0f;
        for (int i = 0; i < 400 * 30; i++)
        {
            w0.Step(Dt, WiperMode.High, false, new Vector3(-20f, 0f, 0f), Level);
            angles[0] = w0.Blade(0).DriveAngleRad; angles[1] = w0.Blade(1).DriveAngleRad;
            none.Step(Dt, 0f, new Vector3(-20f, 0f, 0f), angles, 0f, 1.2f, 0f);
            peak = MathF.Max(peak, MathF.Max(MathF.Max(Peak(none.Coverage(0)), Peak(none.Coverage(1))), none.UnsweptCoverage));
        }
        Require(peak == 0f && none.WetnessUnderBlade(0) == 0f, $"sans pluie la couverture doit rester nulle ({peak})");

        // 20 mm/h, wipers stopped: the whole glass is wet after 60 s; wipers on high: the swept zone stays clear.
        WiperSystem stopped = new(TwoBlades()), fast = new(TwoBlades());
        WindscreenWater still = new(new WindscreenWaterSpecs(), 2), wiped = new(new WindscreenWaterSpecs(), 2);
        float stoppedMean = Run(stopped, still, WiperMode.Off, 20f, Vector3.Zero, 60f, angles);
        float fastMean = Run(fast, wiped, WiperMode.High, 20f, Vector3.Zero, 60f, angles);
        Require(still.UnsweptCoverage > .8f, $"hors zone balayée à l'arrêt : {still.UnsweptCoverage:F2} (> 0,8 attendu)");
        Require(stoppedMean > .8f, $"balais arrêtés : couverture {stoppedMean:F2} (> 0,8 attendu)");
        Require(fastMean < .3f, $"balais en vitesse rapide : couverture {fastMean:F2} (< 0,3 attendu)");

        // Blow-off: above the threshold the drops go up and the unswept glass dries; below, they run down.
        WindscreenWater slow = new(new WindscreenWaterSpecs(), 1), blown = new(new WindscreenWaterSpecs(), 1);
        float[] one = [0f];
        for (int i = 0; i < 400 * 40; i++)
        {
            slow.Step(Dt, 20f, new Vector3(-10f, 0f, 0f), one, 0f, 1.2f, 0f);
            blown.Step(Dt, 20f, i < 400 * 20 ? new Vector3(-10f, 0f, 0f) : new Vector3(-45f, 0f, 0f), one, 0f, 1.2f, 0f);
            if (i == 400 * 20 - 1) Require(slow.FlowDirectionGlass.Y < 0f && blown.FlowDirectionGlass.Y < 0f, "sous la vitesse de décrochage les gouttes descendent");
        }
        Require(blown.FlowDirectionGlass.Y > 0f && blown.UnsweptCoverage < slow.UnsweptCoverage - .1f,
            $"au-delà de 25 m/s les gouttes montent et la vitre se vide : {blown.UnsweptCoverage:F2} contre {slow.UnsweptCoverage:F2}");

        // A blade that crosses a sector between two steps wipes it, even without sitting on it.
        WindscreenWater jump = new(new WindscreenWaterSpecs(), 1);
        float[] angle = [0f];
        for (int i = 0; i < 400 * 30; i++) jump.Step(Dt, 20f, Vector3.Zero, angle, 0f, 1f, 0f);
        float before = Mean(jump.Coverage(0));
        angle[0] = .9f;
        jump.Step(Dt, 20f, Vector3.Zero, angle, 0f, 1f, 0f);
        Require(before > .3f && jump.Coverage(0)[0] < .1f && jump.Coverage(0)[20] < .1f && jump.Coverage(0)[31] > .3f,
            $"un saut de 0 à 0,9 rad doit essuyer les secteurs traversés ({jump.Coverage(0)[0]:F2}, {jump.Coverage(0)[20]:F2}, {jump.Coverage(0)[31]:F2})");

        // Friction on wet glass: the mean motor torque of a cycle falls by at least 30 %; wetness 0 changes nothing, bit for bit.
        float dryTorque = MeanTorque(null), wetTorque = MeanTorque(Wet), zeroTorque = MeanTorque(Dry);
        Require(wetTorque <= dryTorque * .7f, $"couple moyen vitre mouillée {wetTorque:F4} N·m contre {dryTorque:F4} sèche (-30 % attendu)");
        Require(BitConverter.SingleToInt32Bits(dryTorque) == BitConverter.SingleToInt32Bits(zeroTorque), "humidité 0 = couple identique au bit près");
        WiperSystem wetBlade = new(new WiperSpecs());
        float stick = 0f, stickDry = 0f;
        WiperSystem dryBlade = new(new WiperSpecs());
        for (int i = 0; i < 400 * 4; i++)
        {
            wetBlade.Step(Dt, WiperMode.Low, false, Vector3.Zero, Level, Wet);
            dryBlade.Step(Dt, WiperMode.Low, false, Vector3.Zero, Level);
            stick = MathF.Max(stick, wetBlade.Blade(0).StickSlip01);
            stickDry = MathF.Max(stickDry, dryBlade.Blade(0).StickSlip01);
        }
        Require(stick == 0f && stickDry > .5f, $"adhérence-glissement : {stick:F2} sur vitre mouillée, {stickDry:F2} sur vitre sèche");

        // Wiping a glass that dries: the wetness under the blade falls under 0.2 within twice the drying time.
        WindscreenWaterSpecs specs = new();
        WiperSystem drying = new(TwoBlades());
        WindscreenWater glass = new(specs, 2);
        Run(drying, glass, WiperMode.Off, 20f, Vector3.Zero, 60f, angles);
        float startWet = 0f, settled = -1f;
        float limit = specs.DryingSeconds * 2f;
        for (int i = 0; i < (int)(limit * 1.2f / Dt); i++)
        {
            drying.Step(Dt, WiperMode.Low, false, Vector3.Zero, Level);
            angles[0] = drying.Blade(0).DriveAngleRad; angles[1] = drying.Blade(1).DriveAngleRad;
            glass.Step(Dt, 0f, Vector3.Zero, angles, 0f, 1.2f, 0f);
            float t = i * Dt, wetness = MathF.Max(glass.WetnessUnderBlade(0), glass.WetnessUnderBlade(1));
            if (t is > 3f and < 6f) startWet = MathF.Max(startWet, wetness);
            if (wetness >= .2f) settled = -1f;
            else if (settled < 0f) settled = t;
        }
        Require(startWet > .3f, $"juste après l'essuyage la vitre doit rester mouillée ({startWet:F2})");
        Require(settled >= 0f && settled < limit, $"humidité sous le balai : sous 0,2 à {settled:F0} s (limite {limit:F0} s)");

        // No allocation per step.
        WindscreenWater alloc = new(specs, 2);
        for (int i = 0; i < 2000; i++) alloc.Step(Dt, 20f, new Vector3(-30f, 0f, 0f), angles, 0f, 1.2f, 0f);
        long used = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 20000; i++)
        {
            angles[0] = (i % 800) / 800f * 1.2f; angles[1] = angles[0];
            alloc.Step(Dt, 20f, new Vector3(-30f, 0f, 0f), angles, 0f, 1.2f, 0f);
            _ = alloc.WetnessUnderBlade(0);
            _ = alloc.Coverage(1);
        }
        for (int i = 0; i < 20000; i++)
        {
            angles[0] = (i % 800) / 800f * 1.2f; angles[1] = angles[0];
            alloc.Step(Dt, 20f, new Vector3(-50f, 0f, 0f), new Vector3(0f, 14.7f, 9.81f), angles, 0f, 1.2f, 0f);
        }
        Require(GC.GetAllocatedBytesForCurrentThread() - used == 0, "aucune allocation par pas");
    }

    /// <summary>Drops at rest, braking, turning, in side wind and in strong air; NaN inputs; reset.</summary>
    public static void VerifyDrops()
    {
        Vector3 gravity = new(0f, 0f, 9.81f);

        WindscreenWater rest = RunDrops(Vector3.Zero, gravity);
        Require(rest.DropVelocityGlass.Y < -.03f && rest.SmallDropVelocityGlass == Vector2.Zero,
            $"à l'arrêt les grosses gouttes descendent et les petites restent immobiles ({rest.DropVelocityGlass.Y:F3} m/s, petites {rest.SmallDropVelocityGlass})");

        WindscreenWater brake = RunDrops(Vector3.Zero, new Vector3(-9.81f, 0f, 9.81f));
        Require(brake.DropVelocityGlass.Y < 3f * rest.DropVelocityGlass.Y,
            $"freinage à 1 g : descente {brake.DropVelocityGlass.Y:F3} m/s contre {rest.DropVelocityGlass.Y:F3} à l'arrêt (plus de 3 fois attendu)");

        WindscreenWater turn = RunDrops(Vector3.Zero, new Vector3(0f, 14.7f, 9.81f));
        Require(turn.DropVelocityGlass.X > .1f, $"virage à gauche à 1,5 g : glissement {turn.DropVelocityGlass.X:F3} m/s (> 0,1 attendu)");

        WindscreenWater side = RunDrops(new Vector3(-40f, -10f, 0f), gravity);
        Require(side.DropVelocityGlass.X > .05f, $"vent latéral : glissement {side.DropVelocityGlass.X:F3} m/s (> 0,05 attendu)");

        WindscreenWater wind10 = RunDrops(new Vector3(-10f, 0f, 0f), gravity);
        WindscreenWater wind50 = RunDrops(new Vector3(-50f, 0f, 0f), gravity);
        Require(wind50.SmallDropVelocityGlass.Length() > .1f && Signed(wind50.DropOffsetGlass.Y) > Signed(wind10.DropOffsetGlass.Y),
            $"50 m/s : petites gouttes {wind50.SmallDropVelocityGlass.Length():F2} m/s (> 0,1 attendu), montée {Signed(wind50.DropOffsetGlass.Y):F2} m contre {Signed(wind10.DropOffsetGlass.Y):F2} m à 10 m/s");

        WindscreenWater nan = RunDrops(new Vector3(float.NaN, float.PositiveInfinity, 0f), new Vector3(float.NaN, float.NegativeInfinity, float.NaN));
        Require(Finite(nan), "entrées non finies : sorties non finies");

        WindscreenWater reset = RunDrops(new Vector3(-50f, 0f, 0f), gravity);
        reset.Reset();
        Require(reset.DropVelocityGlass == Vector2.Zero && reset.SmallDropVelocityGlass == Vector2.Zero
            && reset.DropOffsetGlass == Vector2.Zero && reset.SmallDropOffsetGlass == Vector2.Zero && reset.RenewPhase == 0f,
            "après Reset vitesses, déplacements et phase sont nuls");
    }

    /// <summary>Water pushed by one blade: load on the blade, edge left at the reversal, time since a wipe, refill by the flow.</summary>
    public static void VerifyBlades()
    {
        float[] angle = [0f];
        WindscreenWater water = new(new WindscreenWaterSpecs(), 1);
        for (int i = 0; i < 400 * 30; i++) water.Step(Dt, 20f, Vector3.Zero, angle, 0f, 1.2f, 0f);

        for (int i = 1; i <= 200; i++)
        {
            angle[0] = 1.2f * i / 200f;
            water.Step(Dt, 20f, Vector3.Zero, angle, 0f, 1.2f, 0f);
            if (i == 100) Require(water.BladeLoad(0) > .3f, $"mi-course aller : charge {water.BladeLoad(0):F2} (> 0,3 attendu)");
        }

        angle[0] = 1.2f * 199f / 200f;
        water.Step(Dt, 20f, Vector3.Zero, angle, 0f, 1.2f, 0f);
        Require(water.BladeLoad(0) < .05f, $"premier pas retour : charge {water.BladeLoad(0):F3} (< 0,05 attendu)");
        Require(water.EdgeWater(0, true) > .2f, $"premier pas retour : bord côté max {water.EdgeWater(0, true):F2} (> 0,2 attendu)");
        Require(water.BladeDirection(0) == -1f, $"premier pas retour : sens {water.BladeDirection(0)} (−1 attendu)");
        for (int i = 2; i <= 200; i++)
        {
            angle[0] = 1.2f * (200 - i) / 200f;
            water.Step(Dt, 20f, Vector3.Zero, angle, 0f, 1.2f, 0f);
        }

        float maxSince = 0f, minSince = float.MaxValue;
        foreach (float v in water.SinceWipe(0)) { maxSince = MathF.Max(maxSince, v); minSince = MathF.Min(minSince, v); }
        Require(maxSince < .6f, $"fin du retour : temps depuis le passage au plus {maxSince:F2} s (< 0,6 attendu)");
        for (int i = 0; i < 402; i++) water.Step(Dt, 20f, Vector3.Zero, angle, 0f, 1.2f, 0f);
        minSince = float.MaxValue;
        foreach (float v in water.SinceWipe(0)) minSince = MathF.Min(minSince, v);
        Require(minSince > 1f, $"1 s d'arrêt de plus : temps depuis le passage au moins {minSince:F2} s (> 1 attendu)");

        for (int i = 0; i < (int)(29f / Dt); i++) water.Step(Dt, 20f, Vector3.Zero, angle, 0f, 1.2f, 0f);
        Require(water.EdgeWater(0, true) < .05f && water.EdgeWater(0, false) < .05f,
            $"30 s sans balayage : bords {water.EdgeWater(0, true):F3} et {water.EdgeWater(0, false):F3} (< 0,05 attendu)");

        float rest = FillAfterSweep(new Vector3(0f, 0f, 9.81f)), brake = FillAfterSweep(new Vector3(-9.81f, 0f, 9.81f));
        Require(brake > rest, $"remplissage : couverture moyenne {brake:F3} au freinage contre {rest:F3} au repos (plus grande attendue)");

        // No allocation per step, the reads included.
        WindscreenWater alloc = new(new WindscreenWaterSpecs(), 2);
        float[] two = [0f, 0f];
        for (int i = 0; i < 2000; i++) alloc.Step(Dt, 20f, new Vector3(-30f, 0f, 0f), two, 0f, 1.2f, 0f);
        long used = GC.GetAllocatedBytesForCurrentThread();
        float sink = 0f;
        for (int i = 0; i < 20000; i++)
        {
            two[0] = (i % 800) / 800f * 1.2f; two[1] = two[0];
            alloc.Step(Dt, 20f, new Vector3(-30f, 0f, 0f), two, 0f, 1.2f, 0f);
            sink += alloc.BladeLoad(0) + alloc.BladeDirection(1) + alloc.EdgeWater(1, true) + alloc.SinceWipe(0)[0];
        }
        Require(GC.GetAllocatedBytesForCurrentThread() - used == 0 && float.IsFinite(sink), "aucune allocation par pas, lectures comprises");
    }

    /// <summary>Mean coverage of one blade two seconds after a single sweep 0 to 1.2 rad, under a specific force.</summary>
    private static float FillAfterSweep(Vector3 force)
    {
        WindscreenWater water = new(new WindscreenWaterSpecs(), 1);
        float[] angle = [0f];
        for (int i = 0; i < 400 * 30; i++) water.Step(Dt, 20f, Vector3.Zero, force, angle, 0f, 1.2f, 0f);
        for (int i = 1; i <= 200; i++)
        {
            angle[0] = 1.2f * i / 200f;
            water.Step(Dt, 20f, Vector3.Zero, force, angle, 0f, 1.2f, 0f);
        }
        for (int i = 0; i < 800; i++) water.Step(Dt, 20f, Vector3.Zero, force, angle, 0f, 1.2f, 0f);
        double sum = 0d;
        int n = 0;
        foreach (float v in water.Coverage(0)) { sum += v; n++; }
        return (float)(sum / n);
    }

    /// <summary>One blade fixed at 0, 20 mm/h, sweep 0 to 1.2 rad, 4 s, under a constant air velocity and specific force.</summary>
    private static WindscreenWater RunDrops(Vector3 air, Vector3 force)
    {
        WindscreenWater water = new(new WindscreenWaterSpecs(), 1);
        float[] angle = [0f];
        for (int i = 0; i < (int)(4f / Dt); i++) water.Step(Dt, 20f, air, force, angle, 0f, 1.2f, 0f);
        return water;
    }

    /// <summary>Offset of a drop with the 1000 m wrap undone, so that a displacement keeps its sign.</summary>
    private static float Signed(float wrapped) => wrapped > 500f ? wrapped - 1000f : wrapped;

    private static bool Finite(WindscreenWater water) =>
        IsFinite(water.DropVelocityGlass) && IsFinite(water.SmallDropVelocityGlass) && IsFinite(water.DropOffsetGlass)
        && IsFinite(water.SmallDropOffsetGlass) && IsFinite(water.FlowDirectionGlass) && float.IsFinite(water.RenewPhase);

    private static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

    private static float MeanTorque(float[]? wetness)
    {
        WiperSystem system = new(new WiperSpecs());
        double sum = 0d;
        int n = 0;
        for (int i = 0; i < 400 * 6; i++)
        {
            if (wetness is null) system.Step(Dt, WiperMode.Low, false, Vector3.Zero, Level);
            else system.Step(Dt, WiperMode.Low, false, Vector3.Zero, Level, wetness);
            if (i >= 400) { sum += system.LoadTorqueNm; n++; }
        }
        return (float)(sum / n);
    }
}
