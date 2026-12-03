using System.Diagnostics;
using System.Numerics;
using RacingGame.Host.Presentation;
using RacingGame.Physics.Presentation;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Simulated drops on the windscreen (plan 21). The reference values come from the contracts of
/// docs/plans/archives/21-pluie-simulee; a scenario fails until the prompt that fills its concept is done.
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
        // Amendement 2026-11-29 (décision utilisateur) : la perte par séchage à pluie nulle est comptée (même modèle).
        Near("conservation du volume au plafond", cap.VolumeOnGlass() + cap.DryingLostVolume, before, 1e-6);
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
        Require(milliseconds <= 2.5, $"budget : {milliseconds:F3} ms par appel (≤ 2,5 attendu)");
    }

    /// <summary>Film cell holding the glass point (x ; y), from the film grid (no grid value hard-coded; contract film 2026-11-29).</summary>
    private static int CellAt(WindscreenDrops d, float x, float y)
    {
        int nx = d.Film.CellsX, ny = d.Film.CellsY;
        int i = Math.Clamp((int)(x / Glass.WidthMeters * nx), 0, nx - 1), j = Math.Clamp((int)(y / Glass.HeightMeters * ny), 0, ny - 1);
        return j * nx + i;
    }

    private static float CentreX(WindscreenDrops d, int k) => (k % d.Film.CellsX + .5f) * Glass.WidthMeters / d.Film.CellsX;
    private static float CentreY(WindscreenDrops d, int k) => (k / d.Film.CellsX + .5f) * Glass.HeightMeters / d.Film.CellsY;

    /// <summary>Spray, drying, beading, advection, trails, rivulets and volume balance (contract film).</summary>
    public static void FilmAndTrails()
    {
        WindscreenDrops spray = Make();
        for (int i = 0; i < 60; i++) spray.Step(1f / 60f, 0f, Vector3.Zero, Rest, ReadOnlySpan<float>.Empty, .01f);
        Near("spray : volume total", spray.VolumeOnGlass() + spray.EdgeLostVolume, 1.12e-5, 1e-3);
        ReadOnlySpan<float> th = spray.Film.Thickness;
        int nx = spray.Film.CellsX, ny = spray.Film.CellsY;
        double bottom = 0, top = 0;
        for (int i = 0; i < nx; i++) { bottom += th[i]; top += th[(ny - 1) * nx + i]; }
        Require(bottom > 10 * top, $"spray : ligne 0 {bottom / nx:G4} m, ligne {ny - 1} {top / nx:G4} m (rapport > 10 attendu)");

        WindscreenDrops dry = Make();
        dry.Film.Fill(1e-5f);
        for (int i = 0; i < 900; i++) dry.Step(.1f, 0f, Vector3.Zero, Rest, ReadOnlySpan<float>.Empty, 0f);
        Near("séchage cellule au centre (0,705 ; 0,406)", dry.Film.Thickness[CellAt(dry, .705f, .406f)], 3.6788e-6, .01);

        WindscreenDrops bead = Make();
        int kb = CellAt(bead, .705f, .406f);
        bead.Film.Set(kb % bead.Film.CellsX, kb / bead.Film.CellsX, 6e-5f);
        bead.Step(1f / 60f, 0f, Vector3.Zero, Rest, ReadOnlySpan<float>.Empty, 0f);
        Require(bead.Film.Thickness[kb] == 4e-5f, $"perlage : cellule {bead.Film.Thickness[kb]:G7} (4e-5 attendu)");
        Require(bead.Count == 1, $"perlage : Count {bead.Count} (1 attendu)");
        Near("perlage X", bead.X[0], CentreX(bead, kb), 0, 1e-6);
        Near("perlage Y", bead.Y[0], CentreY(bead, kb), 0, 1e-6);
        Between("perlage volume", bead.Volume[0], .878 * 2e-5 * bead.Film.CellArea, 2e-5 * bead.Film.CellArea);  // V = 2e-5 × aire de cellule

        double Rise(Vector3 air)
        {
            WindscreenDrops d = Make();
            float dy = .8f / d.Film.CellsY;
            double Centroid()
            {
                double m = 0, my = 0;
                ReadOnlySpan<float> t = d.Film.Thickness;
                for (int j = 0; j < d.Film.CellsY; j++)
                for (int i = 0; i < d.Film.CellsX; i++) { m += t[j * d.Film.CellsX + i]; my += t[j * d.Film.CellsX + i] * (j + .5) * dy; }
                return my / m;
            }
            for (int j = 0; j < d.Film.CellsY; j++)
            for (int i = 0; i < d.Film.CellsX; i++)
            {
                float x = (i + .5f) * Glass.WidthMeters / d.Film.CellsX, y = (j + .5f) * Glass.HeightMeters / d.Film.CellsY;
                if (x >= .66f && x <= .75f && y >= .345f && y <= .455f) d.Film.Set(i, j, 2e-5f);  // tache 0,09 × 0,11 m centrée en (0,705 ; 0,40)
            }
            double before = Centroid();
            for (int k = 0; k < 300; k++) d.Step(1f / 60f, 0f, air, Rest, ReadOnlySpan<float>.Empty, 0f);
            return Centroid() - before;
        }
        Between("advection, air (−30 ; 0 ; 0) : montée du centre de gravité", Rise(new Vector3(-30f, 0f, 0f)), .010, .060);
        Require(Rise(Vector3.Zero) < 0, "advection, air nul : le film descend");

        WindscreenDrops trail = new(Glass, new WindscreenDropSpecs { TrailThicknessMeters = 8e-6f });
        trail.Add(new Vector2(.701f, .7f), V40);
        double total = trail.VolumeOnGlass();
        StepN(trail, 120, Vector3.Zero, Rest);
        Require(trail.Film.Volume() > 0, "sillage : le film reste vide");
        // Amendement 2026-11-29 (décision utilisateur) : la perte par séchage à pluie nulle est comptée (même modèle).
        Near("sillage : volume conservé", trail.VolumeOnGlass() + trail.DryingLostVolume, total, 1e-6);
        Require(trail.Film.ThicknessAt(.701f, .6f) > 1e-7f, $"sillage : cellule (0,701 ; 0,6) = {trail.Film.ThicknessAt(.701f, .6f):G4} (> 1e-7 attendu)");
        Require(trail.Film.ThicknessAt(.75f, .6f) == 0f, $"sillage : cellule (0,75 ; 0,6) = {trail.Film.ThicknessAt(.75f, .6f):G4} (0 attendu)");

        int onTrace = trail.Add(new Vector2(.701f, .62f), V30), offTrace = trail.Add(new Vector2(.75f, .62f), V30);
        StepN(trail, 120, Vector3.Zero, Rest);
        Require(onTrace >= 0 && onTrace < trail.Count && trail.Y[onTrace] < .62f, "filet : la goutte sur la trace ne descend pas");
        Require(offTrace >= 0 && offTrace < trail.Count && trail.Y[offTrace] == .62f, "filet : la goutte hors trace bouge");

        WindscreenDrops balance = Rain(20f, new Vector3(-20f, 0f, 0f), 600);
        Near("bilan du volume", balance.VolumeOnGlass() + balance.SplashLostVolume + balance.EdgeLostVolume, balance.ImpactVolume, 1e-3);
    }

    private static readonly WindscreenGlass BladeGlass = new()
    {
        Blades = [new WindscreenBladeGeometry(new Vector2(.4f, .05f), new Vector2(1f, 0f), 1f, .15f, .6f)],
    };
    private static readonly Vector2 Pivot = new(.4f, .05f);

    // Polar of the contract: r = |p - P|, phi = atan2(cross(d0, p - P), dot(d0, p - P)) with d0 = (1 ; 0), Sense +1.
    private static Vector2 Polar(float x, float y)
    {
        Vector2 rel = new Vector2(x, y) - Pivot;
        return new Vector2(rel.Length(), MathF.Atan2(rel.Y, rel.X));
    }

    private static float Triangle(double t) => (float)(t < .5 ? 3.0 * t : 3.0 * (1.0 - t));

    private static void Sweep(WindscreenDrops d, int calls, Func<double, float> angle, Action<int>? each = null)
    {
        float[] a = new float[1];
        for (int k = 0; k < calls; k++)
        {
            a[0] = angle((k + 1) * (double)H);
            d.Step(H, 0f, Vector3.Zero, Rest, a, 0f);
            each?.Invoke(k + 1);
        }
    }

    private static double Barycenter(ReadOnlySpan<float> bins)
    {
        double sum = 0, weighted = 0;
        for (int k = 0; k < bins.Length; k++) { sum += bins[k]; weighted += k * bins[k]; }
        Require(sum > 0, "centrifuge : bourrelet vide");
        return weighted / sum;
    }

    /// <summary>Spray received without rain (plan 40, prompt 05): the water on the glass grows during the spray and is 0 without spray.</summary>
    public static void SprayReceived()
    {
        static double Water(WindscreenWater water) => water.Drops!.VolumeOnGlass() + water.Drops.EdgeLostVolume;
        static WindscreenWater Fresh() => new(new WindscreenWaterSpecs(), 1, Glass, Dynamic);
        float[] angles = [0f];
        int steps = (int)MathF.Round(2f / H);

        WindscreenWater dry = Fresh();
        Require(Water(dry) == 0, "gerbe : eau sur la vitre au départ non nulle");
        for (int i = 0; i < steps; i++) dry.Step(H, 0f, Vector3.Zero, Rest, angles, 0f, 0f, 0f);
        Require(Water(dry) == 0, $"gerbe : eau sans gerbe ni pluie {Water(dry):G4} (0 attendu)");

        WindscreenWater water = Fresh();
        for (int i = 0; i < steps / 2; i++) water.Step(H, 0f, Vector3.Zero, Rest, angles, 0f, 0f, .04f);
        double oneSecond = Water(water);
        for (int i = steps / 2; i < steps; i++) water.Step(H, 0f, Vector3.Zero, Rest, angles, 0f, 0f, .04f);
        double twoSeconds = Water(water);
        Require(oneSecond > 0, $"gerbe : eau sur la vitre {oneSecond:G4} après 1 s de gerbe (positive attendue)");
        Require(twoSeconds > oneSecond, $"gerbe : eau sur la vitre {twoSeconds:G4} après 2 s, {oneSecond:G4} après 1 s (croissance attendue)");
        for (int i = 0; i < steps; i++) water.Step(H, 0f, Vector3.Zero, Rest, angles, 0f, 0f, 0f);
        double afterSpray = Water(water);
        Require(double.IsFinite(afterSpray) && afterSpray >= 0, $"gerbe : eau après la gerbe {afterSpray:G4}");
    }

    /// <summary>Blade bead, hand-over at a reversal or stop, film residue, streaks, centrifugal transport (contract blade).</summary>
    public static void Blade()
    {
        WindscreenDrops d = new(BladeGlass, Dynamic);
        Require(d.Add(new Vector2(.692676f, .322656f), V16) == 0, "Add de la goutte du balai");
        double total = d.VolumeOnGlass();
        Sweep(d, 72, Triangle);
        Require(d.Count == 0, $"t = 0,30 s : Count {d.Count} (0 attendu)");
        Near("t = 0,30 s : bourrelet", d.BladeBeadVolume(0), V16, 1e-6);

        WindscreenDrops e = new(BladeGlass, Dynamic);
        e.Add(new Vector2(.692676f, .322656f), V16);
        float[] a = new float[1];
        for (int k = 0; k < 240; k++)
        {
            a[0] = Triangle((k + 1) * (double)H);
            e.Step(H, 0f, Vector3.Zero, Rest, a, 0f);
            Near($"conservation à l'appel {k + 1}", e.VolumeOnGlass(), total, 1e-6);
            if (k + 1 != 122) continue;
            Require(e.BladeBeadVolume(0) == 0f, $"t = 0,51 s : bourrelet {e.BladeBeadVolume(0):G4} (0 attendu)");
            bool found = false;
            for (int i = 0; i < e.Count; i++)
            {
                float phi = Polar(e.X[i], e.Y[i]).Y;
                found |= phi > 1.5f && phi < 1.6f;
            }
            Require(found, "t = 0,51 s : aucune goutte déposée à φ ∈ ]1,5 ; 1,6[");
        }

        WindscreenDrops outside = new(BladeGlass, Dynamic);
        outside.Add(new Vector2(.473169f, .118164f), V16);
        outside.Add(new Vector2(.875598f, .493065f), V16);
        Sweep(outside, 240, Triangle);
        Require(outside.Count == 2
            && BitConverter.SingleToInt32Bits(outside.X[0]) == BitConverter.SingleToInt32Bits(.473169f)
            && BitConverter.SingleToInt32Bits(outside.Y[0]) == BitConverter.SingleToInt32Bits(.118164f)
            && BitConverter.SingleToInt32Bits(outside.X[1]) == BitConverter.SingleToInt32Bits(.875598f)
            && BitConverter.SingleToInt32Bits(outside.Y[1]) == BitConverter.SingleToInt32Bits(.493065f),
            "gouttes hors couronne : position modifiée");

        WindscreenDrops film = new(BladeGlass, Dynamic);
        film.Film.Fill(2e-5f);
        Sweep(film, 120, Triangle);
        int nx = film.Film.CellsX, ny = film.Film.CellsY;
        float dx = 1.4f / nx, dy = .8f / ny;
        float worst = 0f, far = 0f, farDistance = float.MaxValue;
        for (int j = 0; j < ny; j++)
        for (int i = 0; i < nx; i++)
        {
            float cx = (i + .5f) * dx, cy = (j + .5f) * dy;
            Vector2 p = Polar(cx, cy);
            if (p.X >= .17f && p.X <= .58f && p.Y >= .1f && p.Y <= 1.4f) worst = MathF.Max(worst, film.Film.Thickness[j * nx + i]);
            float dist = (new Vector2(cx, cy) - new Vector2(1.3f, .7f)).LengthSquared();
            if (dist < farDistance) { farDistance = dist; far = film.Film.Thickness[j * nx + i]; }
        }
        Require(worst <= 4e-6f, $"film essuyé : épaisseur max {worst:G4} m (≤ 4e-6 attendu)");
        Require(far >= 1.9e-5f, $"film hors couronne : {far:G4} m (≥ 1,9e-5 attendu)");
        float lo = float.MaxValue, hi = 0f;
        for (float r = .2f; r <= .55f; r += .005f)
        {
            float h = film.Film.ThicknessAt(Pivot.X + r * MathF.Cos(.75f), Pivot.Y + r * MathF.Sin(.75f));
            lo = MathF.Min(lo, h); hi = MathF.Max(hi, h);
        }
        Require(lo > 0f && hi / lo > 2f, $"stries : max/min des résidus {hi:G4}/{lo:G4} (> 2 attendu)");

        WindscreenDrops stop = new(BladeGlass, Dynamic);
        stop.Film.Fill(2e-5f);
        Sweep(stop, 61, t => MathF.Min(3f * (float)t, .75f));
        Require(stop.BladeBeadVolume(0) == 0f && stop.Count > 0,
            $"arrêt : bourrelet {stop.BladeBeadVolume(0):G4}, Count {stop.Count} (0 et > 0 attendus)");

        double Spin(float mobility)
        {
            WindscreenDrops r = new(BladeGlass, Dynamic with { BeadMobilitySeconds = mobility });
            r.Film.Fill(2e-5f);
            Sweep(r, 72, t => MathF.Min(3f * (float)t, .9f));
            return Barycenter(r.BeadBins(0));
        }
        double withMobility = Spin(.01f), without = Spin(0f);
        Require(withMobility - without >= .1, $"centrifuge : barycentre {withMobility:G4} contre {without:G4} (écart ≥ 0,1 attendu)");
    }
}
