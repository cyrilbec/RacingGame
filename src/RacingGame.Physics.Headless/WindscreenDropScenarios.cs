using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics.Presentation;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Simulated drops on the windscreen (plan 21). The reference values come from the contracts of
/// docs/plans/21-pluie-simulee; a scenario fails until the prompt that fills its concept is done.
/// </summary>
internal static class WindscreenDropScenarios
{
    private const float H = 1f / 240f;
    private const float G = 9.80665f;
    private const float Deg = MathF.PI / 180f;
    private static readonly Vector3 Rest = new(0f, 0f, G);
    private static readonly WindscreenGlass Glass = new();

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Near(string what, double read, double expected, double relative, double absolute = 0)
    {
        double tolerance = Math.Max(Math.Abs(expected) * relative, absolute);
        Require(Math.Abs(read - expected) <= tolerance && double.IsFinite(read),
            $"{what} : lu {read:G7}, attendu {expected:G7} ± {tolerance:G3}");
    }

    private static void Between(string what, double read, double low, double high)
        => Require(read >= low && read <= high, $"{what} : lu {read:G7}, attendu dans [{low:G7} ; {high:G7}]");

    private static WindscreenDropSpecs Dynamic => new() { TrailThicknessMeters = 0f };

    private static WindscreenDrops Make(WindscreenDropSpecs? specs = null) => new(Glass, specs ?? Dynamic);

    private static void StepN(WindscreenDrops drops, int calls, Vector3 air, Vector3 force)
    {
        for (int i = 0; i < calls; i++) drops.Step(H, 0f, air, force, ReadOnlySpan<float>.Empty, 0f);
    }

    private static WindscreenDrops One(float volume, float x, float y)
    {
        WindscreenDrops drops = Make();
        Require(drops.Add(new Vector2(x, y), volume) == 0, "Add d'une goutte sur un pool vide");
        return drops;
    }

    // Volumes of the contracts (m³).
    private const float V16 = 4.127401e-9f, V30 = 2.720699e-8f, V40 = 6.449064e-8f, V70 = 3.456296e-7f, V2MM = 4.188790e-9f;

    private static WindscreenDrops Rain(float rate, Vector3 air, int calls, WindscreenDropSpecs? specs = null)
    {
        WindscreenDrops drops = Make(specs);
        for (int i = 0; i < calls; i++) drops.Step(1f / 60f, rate, air, Rest, ReadOnlySpan<float>.Empty, 0f);
        return drops;
    }

    /// <summary>Marshall-Palmer flux, Weber and splash, deposit, pool full, determinism (contract impacts).</summary>
    public static void Impacts()
    {
        foreach ((float d, double v) in new[] { (0.5f, 2.019572), (1f, 3.997240), (2f, 6.547700), (5f, 9.137193) })
            Near($"vitesse terminale D = {d} mm", WindscreenDropPhysics.TerminalVelocityMps(d), v, 1e-4);
        Near("vitesse terminale D = 0,05 mm", WindscreenDropPhysics.TerminalVelocityMps(.05f), 0, 0, 1e-6);

        Near("CapFactor(60°)", WindscreenDropPhysics.CapFactor(MathF.PI / 3f), 1.007666, 1e-4);
        Near("rayon de contact D = 2 mm", WindscreenDropPhysics.ContactRadiusMeters(4.188790e-9f, MathF.PI / 3f), 1.607894e-3, 1e-4);
        Near("Weber(5,746147 m/s ; 2 mm)", WindscreenDropPhysics.WeberNumber(5.746147f, .002f), 917.17, 1e-4);
        Near("We_c(2 mm ; sec)", WindscreenDropPhysics.SplashWeberThreshold(.002f, 5264f), 620.60, 1e-4);
        Near("We_c(2 mm ; mouillé)", WindscreenDropPhysics.SplashWeberThreshold(.002f, 1320f), 155.62, 1e-4);
        Near("We_c(1 mm ; sec)", WindscreenDropPhysics.SplashWeberThreshold(.001f, 5264f), 703.07, 1e-4);
        Near("We_c(0,5 mm ; sec)", WindscreenDropPhysics.SplashWeberThreshold(.0005f, 5264f), 796.49, 1e-4);

        // Graine fixe de l'essai à l'arrêt (contrat impacts) : 0x9E3779B9 (défaut) donnait 2,580544e-6, hors tolérance.
        WindscreenDrops still = Rain(10f, Vector3.Zero, 60, Dynamic with { Seed = 0x2545F491u });
        Near("impacts à l'arrêt, 10 mm/h", still.ImpactCount, 2655, 0, 2);
        Near("volume impacté à l'arrêt", still.ImpactVolume, 2.7303e-6, .05);
        Between("fraction éclatée à l'arrêt", still.SplashLostVolume / still.ImpactVolume, .20, .35);

        WindscreenDrops fast = Rain(10f, new Vector3(-30f, 0f, 0f), 60);
        Near("impacts à 30 m/s, 10 mm/h", fast.ImpactCount, 14909, 0, 2);
        Near("volume impacté à 30 m/s", fast.ImpactVolume, 1.1015e-5, .05);
        Near("fraction éclatée à 30 m/s", fast.SplashLostVolume / fast.ImpactVolume, .5, 0, 1e-4);

        Require(Rain(0f, Vector3.Zero, 60).ImpactCount == 0, "I = 0 : aucun impact");
        Require(Rain(.005f, Vector3.Zero, 60).ImpactCount == 0, "I = 0,005 mm/h : aucun impact");

        WindscreenDrops a = Rain(10f, Vector3.Zero, 60), b = Rain(10f, Vector3.Zero, 60);
        Require(a.Count > 0 && a.Count == b.Count, $"déterminisme : {a.Count} et {b.Count} gouttes");
        for (int i = 0; i < a.Count; i++)
            Require(BitConverter.SingleToInt32Bits(a.X[i]) == BitConverter.SingleToInt32Bits(b.X[i])
                && BitConverter.SingleToInt32Bits(a.Y[i]) == BitConverter.SingleToInt32Bits(b.Y[i]),
                $"déterminisme : la goutte {i} diffère entre deux instances de même graine");

        WindscreenDrops full = Rain(50f, Vector3.Zero, 60, Dynamic with { Capacity = 64 });
        Require(full.Count >= 32, $"pool plein : {full.Count} gouttes (≥ 32 attendu)");
        Require(full.Film.Volume() > 0, "pool plein : le film reçoit le surplus");
        Near("conservation du volume, pool plein", full.VolumeOnGlass() + full.SplashLostVolume + full.EdgeLostVolume,
            full.ImpactVolume, 1e-3);
    }

    /// <summary>Furmidge adhesion, wet factor, pinning and sliding under gravity (contract forces).</summary>
    public static void AdhesionAndGravity()
    {
        Near("adhérence a = 1,6 mm", WindscreenDropPhysics.AdhesionForceN(1.6e-3f, 70f * Deg, 40f * Deg, 1f), 9.769520e-5, 1e-4);
        Near("adhérence, facteur 0,5", WindscreenDropPhysics.AdhesionForceN(1.6e-3f, 70f * Deg, 40f * Deg, .5f), 4.884760e-5, 1e-4);
        Near("WetFactor(0)", WindscreenDropPhysics.WetFactor(0f), 1, 1e-4);
        Near("WetFactor(5e-6)", WindscreenDropPhysics.WetFactor(5e-6f), .75, 1e-4);
        Near("WetFactor(2e-5)", WindscreenDropPhysics.WetFactor(2e-5f), .5, 1e-4);

        WindscreenDrops held = One(V30, .7f, .5f);
        StepN(held, 480, Vector3.Zero, Rest);
        Require(held.Count == 1 && held.X[0] == .7f && held.Y[0] == .5f && held.Pinned[0],
            $"a = 3 mm reste immobile et accrochée : position ({held.X[0]} ; {held.Y[0]}), accrochée {held.Pinned[0]}");

        WindscreenDrops slide = One(V40, .7f, .7f);
        StepN(slide, 120, Vector3.Zero, Rest);
        Near("a = 4 mm : VelocityY après 120 appels", slide.VelocityY[0], -.549762, .01);
        Near("a = 4 mm : VelocityX", slide.VelocityX[0], 0, 0, 1e-6);

        WindscreenDrops wet = One(V30, .7f, .5f);
        wet.Film.Fill(2e-5f);
        StepN(wet, 120, Vector3.Zero, Rest);
        Require(.5f - wet.Y[0] > .001f, $"vitre mouillée, a = 3 mm : descente {.5f - wet.Y[0]:G4} m en 120 appels (> 1 mm attendu)");
    }

    /// <summary>Frontal area, drag, airflow map, blow-off and stagnation (contract forces).</summary>
    public static void DragAndFlow()
    {
        Near("FrontalAreaFactor(60°)", WindscreenDropPhysics.FrontalAreaFactor(MathF.PI / 3f), .818913, 1e-4);
        Vector2 drag = WindscreenDropPhysics.DragForceN(1.6e-3f, new Vector2(0f, 9.648609f), 1f, .818913f);
        Near("traînée X", drag.X, 0, 0, 1e-9);
        Near("traînée Y", drag.Y, 1.171004e-4, 1e-4);

        const float W = 1.4f, Hh = .8f, P = .08f;
        Vector2 m = WindscreenDropPhysics.AirflowFactors(.7f, .4f, W, Hh, P);
        Near("m_x(0,7 ; 0,4)", m.X, 0, 0, 1e-6); Near("m_y(0,7 ; 0,4)", m.Y, 1.150351, 1e-4);
        m = WindscreenDropPhysics.AirflowFactors(1.4f, .8f, W, Hh, P);
        Near("m_x(1,4 ; 0,8)", m.X, .4, 1e-4); Near("m_y(1,4 ; 0,8)", m.Y, 1.293724, 1e-4);
        m = WindscreenDropPhysics.AirflowFactors(.7f, .0125f, W, Hh, P);
        Near("m_x(0,7 ; 0,0125)", m.X, 0, 0, 1e-6); Near("m_y(0,7 ; 0,0125)", m.Y, .0892899, 1e-4);
        Near("m_y(0,7 ; 0,08)", WindscreenDropPhysics.AirflowFactors(.7f, .08f, W, Hh, P).Y, .238391, 1e-4);

        WindscreenAirflow airflow = new(Glass);
        foreach ((int i, int j) in new[] { (0, 0), (10, 5), (32, 16), (50, 20), (64, 32) })
        {
            float x = i * W / 64f, y = j * Hh / 32f;
            Vector2 expected = WindscreenDropPhysics.AirflowFactors(x, y, W, Hh, P), sample = airflow.Sample(x, y);
            Near($"Sample nœud ({i} ; {j}) X", sample.X, expected.X, 0, 1e-5);
            Near($"Sample nœud ({i} ; {j}) Y", sample.Y, expected.Y, 0, 1e-5);
        }

        WindscreenDrops held = One(V16, .7f, .4f);
        StepN(held, 240, new Vector3(-17f, 0f, 0f), Rest);
        Require(held.X[0] == .7f && held.Y[0] == .4f && held.Pinned[0], "a = 1,6 mm, air 17 m/s : reste accrochée");
        WindscreenDrops blown = One(V16, .7f, .4f);
        StepN(blown, 24, new Vector3(-21f, 0f, 0f), Rest);
        Require(blown.VelocityY[0] > 0f, $"air 21 m/s : VelocityY {blown.VelocityY[0]:G4} (> 0 attendu, seuil 19,115 m/s)");

        Vector3 gale = new(-30f, 0f, 0f);
        WindscreenDrops right = One(V16, 1.2f, .6f); StepN(right, 24, gale, Rest);
        Require(right.VelocityX[0] > 0f, $"x = 1,2 m : VelocityX {right.VelocityX[0]:G4} (> 0 attendu, évasement)");
        WindscreenDrops left = One(V16, .2f, .6f); StepN(left, 24, gale, Rest);
        Require(left.VelocityX[0] < 0f, $"x = 0,2 m : VelocityX {left.VelocityX[0]:G4} (< 0 attendu, évasement)");
        WindscreenDrops low = One(V16, .7f, .0125f); StepN(low, 24, gale, Rest);
        Require(low.Pinned[0] && low.VelocityX[0] == 0f && low.VelocityY[0] == 0f, "y = 0,0125 m : immobile (stagnation)");
    }

    /// <summary>Braking, acceleration, turn, capped load and vibrations (contract forces).</summary>
    public static void InertiaAndVibrations()
    {
        WindscreenDrops brake = One(V30, .7f, .4f);
        StepN(brake, 12, Vector3.Zero, new Vector3(-G, 0f, G));
        Require(brake.VelocityY[0] < 0f, $"freinage 1 g : VelocityY {brake.VelocityY[0]:G4} (< 0 attendu, g_t = (0 ; −13,3077))");

        WindscreenDrops accel = One(V30, .7f, .4f);
        StepN(accel, 12, Vector3.Zero, new Vector3(14.709975f, 0f, G));
        Require(accel.VelocityY[0] > 0f, $"accélération 1,5 g : VelocityY {accel.VelocityY[0]:G4} (> 0 attendu, g_t = (0 ; 8,207659))");

        WindscreenDrops turn = One(V30, .7f, .4f);
        StepN(turn, 12, Vector3.Zero, new Vector3(0f, 14.709975f, G));
        Require(turn.VelocityX[0] > 0f, $"virage à gauche 1,5 g : VelocityX {turn.VelocityX[0]:G4} (> 0 attendu, vers l'extérieur)");

        WindscreenDrops capped = One(V30, .7f, .4f);
        StepN(capped, 12, Vector3.Zero, new Vector3(-200f, 0f, 9.81f));
        Require(float.IsFinite(capped.X[0]) && float.IsFinite(capped.Y[0]) && float.IsFinite(capped.VelocityY[0])
            && capped.VelocityY[0] < 0f, $"charge plafonnée : VelocityY {capped.VelocityY[0]:G4} (fini et < 0 attendu)");

        WindscreenDrops shaken = One(V30, .7f, .4f);
        for (int k = 0; k < 240; k++)
            shaken.Step(H, 0f, Vector3.Zero, new Vector3(0f, 0f, G + 2.5f * MathF.Sin(2f * MathF.PI * 20f * k * H)), ReadOnlySpan<float>.Empty, 0f);
        Between("vibration normale après 240 appels", shaken.VibrationMps2, 1.5, 2.3);
        for (int k = 240; k < 480; k++)
            shaken.Step(H, 0f, Vector3.Zero, new Vector3(0f, 0f, G + 2.5f * MathF.Sin(2f * MathF.PI * 20f * k * H)), ReadOnlySpan<float>.Empty, 0f);
        float shift = MathF.Abs(shaken.Y[0] - .4f);
        Require(shift > .005f, $"vibrations : |ΔY| = {shift:G4} m après 480 appels (> 5 mm attendu)");

        WindscreenDrops steady = One(V30, .7f, .4f);
        StepN(steady, 480, Vector3.Zero, Rest);
        Require(steady.Y[0] == .4f && steady.VibrationMps2 == 0f,
            $"force constante : ΔY = {steady.Y[0] - .4f:G4} m, vibration {steady.VibrationMps2:G4} (0 attendu)");
    }

    /// <summary>Merging by overlap, mass-weighted, chain passes, cap (contract coalescence).</summary>
    public static void Coalescence()
    {
        WindscreenDrops pair = Make();
        pair.Add(new Vector2(.700f, .4f), V2MM); pair.Add(new Vector2(.702f, .4f), V2MM);
        StepN(pair, 1, Vector3.Zero, Rest);
        Require(pair.Count == 1, $"deux gouttes de 2 mm qui se touchent : Count {pair.Count} (1 attendu)");
        Near("volume fusionné", pair.Volume[0], 8.377580e-9, 1e-4);
        Near("rayon fusionné", pair.ContactRadius[0], 2.025819e-3, 1e-4);
        Near("X fusionné", pair.X[0], .701, 0, 1e-6);
        Near("Y fusionné", pair.Y[0], .4, 0, 1e-6);

        WindscreenDrops big = Make();
        big.Add(new Vector2(.698f, .4f), V30); big.Add(new Vector2(.702f, .4f), V30);
        StepN(big, 1, Vector3.Zero, Rest);
        Require(big.Count == 1, $"deux gouttes de 3 mm à 4 mm : Count {big.Count} (1 attendu)");
        Near("rayon de la grosse goutte", big.ContactRadius[0], 3.779763e-3, 1e-4);
        StepN(big, 120, Vector3.Zero, Rest);
        Require(big.VelocityY[0] < 0f, $"la grosse goutte glisse : VelocityY {big.VelocityY[0]:G4} (< 0 attendu)");

        WindscreenDrops chain = Make();
        chain.Add(new Vector2(.698f, .4f), V2MM); chain.Add(new Vector2(.700f, .4f), V2MM); chain.Add(new Vector2(.702f, .4f), V2MM);
        StepN(chain, 1, Vector3.Zero, Rest);
        Require(chain.Count == 1, $"trois gouttes en chaîne : Count {chain.Count} (1 attendu, deuxième passe)");
        Near("volume de la chaîne", chain.Volume[0], 1.256637e-8, 1e-4);

        WindscreenDrops spread = Make();
        spread.Add(new Vector2(.697f, .4f), V2MM); spread.Add(new Vector2(.700f, .4f), V2MM); spread.Add(new Vector2(.703f, .4f), V2MM);
        StepN(spread, 1, Vector3.Zero, Rest);
        Require(spread.Count == 2, $"trois gouttes espacées de 3 mm : Count {spread.Count} (2 attendu)");

        WindscreenDrops far = Make();
        far.Add(new Vector2(.695f, .4f), V16); far.Add(new Vector2(.705f, .4f), V16);
        StepN(far, 1, Vector3.Zero, Rest);
        Require(far.Count == 2, $"gouttes éloignées de 10 mm : Count {far.Count} (2 attendu)");

        WindscreenDrops cap = Make();
        cap.Add(new Vector2(.6975f, .4f), V70); cap.Add(new Vector2(.7025f, .4f), V70);
        double before = cap.VolumeOnGlass();
        StepN(cap, 1, Vector3.Zero, Rest);
        Require(cap.Count == 1, $"plafond : Count {cap.Count} (1 attendu)");
        Near("rayon plafonné", cap.ContactRadius[0], 8e-3, 0, 1e-7);
        Require(cap.Film.Volume() > 0, "plafond : l'excédent va au film");
        Near("conservation du volume au plafond", cap.VolumeOnGlass(), before, 1e-6);
    }

    /// <summary>4 096 drops under rain, wind, vibrations and a blade: no allocation, at most 1,5 ms per call.</summary>
    public static void Budget()
    {
        WindscreenGlass glass = new()
        {
            Blades = [new WindscreenBladeGeometry(new Vector2(.4f, .05f), new Vector2(1f, 0f), 1f, .15f, .6f)],
        };
        WindscreenDrops drops = new(glass, new WindscreenDropSpecs());
        for (int j = 0; j < 64; j++)
        for (int i = 0; i < 64; i++)
            Require(drops.Add(new Vector2((i + .5f) * glass.WidthMeters / 64f, (j + .5f) * glass.HeightMeters / 64f), 5.236e-10f) >= 0,
                $"Add de la goutte ({i} ; {j}) : pool plein");

        const float Dt = 1f / 60f;
        float[] angle = new float[1];
        double t = 0;
        void Call()
        {
            double p = t % 1.0;
            angle[0] = (float)(p < .5 ? 3.0 * p : 3.0 * (1.0 - p));
            Vector3 force = new(0f, 0f, G + 2.5f * (float)Math.Sin(2.0 * Math.PI * 20.0 * t));
            drops.Step(Dt, 50f, new Vector3(-30f, 0f, 0f), force, angle, 0f);
            t += Dt;
        }

        for (int i = 0; i < 60; i++) Call();
        double sink = 0;
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < 600; i++)
        {
            Call();
            sink += drops.X[0] + drops.Film.Thickness[0] + drops.VolumeOnGlass();
        }
        double milliseconds = Stopwatch.GetElapsedTime(start).TotalMilliseconds / 600.0;
        long bytes = GC.GetAllocatedBytesForCurrentThread() - allocated;

        Console.WriteLine($"INFO  pare-brise simulé : {drops.Count} gouttes, {milliseconds:F3} ms par appel de Step (somme {sink:G3})");
        Require(bytes == 0, $"budget : {bytes} octets alloués sur 600 appels (0 attendu)");
        Require(milliseconds <= 1.5, $"budget : {milliseconds:F3} ms par appel (≤ 1,5 attendu)");
    }
}
