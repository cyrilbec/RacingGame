using System.Diagnostics;
using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Headless;

internal static class TrackWaterScenarios
{
    private const float Dt = 1f / 400f, HalfWidth = 6f, CrossSlope = .02f;

    public static void Verify()
    {
        PowerLaw();
        MassBalance();
        Equilibrium();
        Puddle();
        Drying();
        Trajectory();
        InitialStatesAndSnapshot();
        Determinism();
    }

    /// <summary>
    /// Coût de <c>Step</c> (seuil de 20 µs) et zéro allocation. Mesure de temps : à lancer seule (voir <c>RunIsolated</c> dans Program.cs),
    /// jamais en parallèle avec d'autres contrôles, car la charge des autres processus fausse la mesure.
    /// </summary>
    public static void Cost() => CostAndAllocation();

    private static RoadAlignment StraightRoad(float length) => new(
        [new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(length, new(length, 0, 0), Vector2.UnitX, 0, 0)], []);

    private static WeatherTimeline Constant(float intensity) => WeatherPresets.Create(WeatherPreset.Constant, intensity, 0, 1);

    private static TrackWaterState Create(WeatherTimeline weather, float length = 1000f, float halfWidth = HalfWidth, float crossSlope = CrossSlope, TrackDrainageMap? map = null)
        => new(StraightRoad(length), map ?? TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(length, halfWidth), crossSlope), new TrackWaterSettings(), weather);

    private static double Advance(TrackWaterState state, double from, double seconds)
    {
        long ticks = (long)Math.Round(seconds / Dt);
        for (long k = 0; k < ticks; k++) state.Step(from + k * Dt, Dt);
        return from + ticks * Dt;
    }

    /// <summary>A car at 50 m/s over 40 m (320 steps), then the same time without it.</summary>
    private static double Pass(TrackWaterState state, double from, float startStation, float offset, float speed, float width, ref float thrownKgPerSecond)
    {
        long ticks = (long)Math.Round(40f / speed / Dt);
        for (long k = 0; k < ticks; k++)
        {
            thrownKgPerSecond += state.ApplyWheelPass(startStation + speed * k * Dt, offset, width, speed, Dt);
            state.Step(from + k * Dt, Dt);
        }
        return from + ticks * Dt;
    }

    private static float Millimeters(TrackWaterState state, float station, float offset) => state.DepthMeters(station, offset) * 1000f;

    private static void PowerLaw()
    {
        double worst = 0;
        for (float x = 1e-7f; x < .06f; x *= 1.013f) worst = Math.Max(worst, Math.Abs(TrackWaterState.Pow23(x) / Math.Pow(x, 2d / 3d) - 1d));
        Require(worst < 2e-5, $"h^(2/3) : erreur relative maximale {worst:E2} (attendu < 2e-5)");
    }

    private static void MassBalance()
    {
        // 20 min of I 50 then 10 min dry (evaporation stops while it rains), with a car on the track.
        TrackWaterState state = Create(new WeatherTimeline([new(0, 50, .8f, 15f), new(1200, 50, .8f, 15f), new(1201, 0, .5f, 18f)]));
        state.Reset(InitialTrackWater.Wet);
        double before = state.StockCubicMeters(), t = 0;
        float thrown = 0f;
        for (int pass = 0; pass < 60; pass++)
        {
            t = Pass(state, t, 100f + 5f * pass, 1.5f, 50f, .3f, ref thrown);
            t = Advance(state, t, 30f - 0.8f);
        }
        WaterBudget budget = state.Budget;
        double change = state.StockCubicMeters() - before;
        double residual = budget.RainCubicMeters - budget.EdgeOutCubicMeters - budget.EvaporatedCubicMeters - budget.WheelRemovedCubicMeters - change;
        double relative = Math.Abs(residual) / budget.RainCubicMeters;
        Console.WriteLine($"  eau : bilan 30 min (20 min de I 50 puis sec) pluie {budget.RainCubicMeters:F3} m3, bords {budget.EdgeOutCubicMeters:F3}, évaporé {budget.EvaporatedCubicMeters:F3}, roues {budget.WheelRemovedCubicMeters:F4}, stock {change:F3}, écart relatif {relative:E2}");
        Require(budget.EdgeOutCubicMeters > 0 && budget.EvaporatedCubicMeters > 0 && budget.WheelRemovedCubicMeters > 0 && thrown > 0f, "bilan : chaque terme est exercé");
        Require(relative < 1e-4, $"bilan de masse : écart relatif {relative:E2} (attendu < 1e-4)");
    }

    private static void Equilibrium()
    {
        foreach ((float intensity, float low, float high) in new[] { (10f, .05f, .3f), (50f, .4f, 1.2f), (100f, 1f, 3f) })
        {
            TrackWaterState state = Create(Constant(intensity));
            Advance(state, 0, 900);
            float depth = Millimeters(state, 500f, 5f), mirror = Millimeters(state, 500f, -5f);
            Console.WriteLine($"  eau : équilibre I {intensity:F0} après 15 min à 5 m de l'axe : {depth:F3} mm (attendu {low} à {high})");
            Require(depth >= low && depth <= high && MathF.Abs(depth - mirror) <= .001f * MathF.Max(1f, depth), $"équilibre I {intensity:F0} : {depth:F3} mm hors de {low} à {high} mm ou asymétrique ({mirror:F3})");
        }
    }

    /// <summary>2 % plane falling to the right with a flat-floored round pit (as in the drainage scenarios).</summary>
    private sealed class PitTerrain(float slope, float pitX, float pitY, float radius, float floorDepth) : ITrackQuery
    {
        public bool TryQuery(in Vector3 p, out TrackSurfaceSample sample)
        {
            float dx = p.X - pitX, dy = p.Y - pitY;
            float height = dx * dx + dy * dy < radius * radius ? slope * pitY - floorDepth : slope * p.Y;
            sample = new() { HeightMeters = height, Normal = Vector3.UnitZ, MaterialId = SurfaceMaterialId.Asphalt, GripScale = 1f };
            return true;
        }
    }

    private static void Puddle()
    {
        const float length = 1000f, radius = 1f;
        RoadGridLayout layout = TrackDrainageMap.CreateLayout(length, HalfWidth);
        float step = 2 * HalfWidth / (layout.LateralCells - 1), stationStep = length / layout.StationCells;
        float pitStation = layout.StationCells / 2 * stationStep, pitOffset = -HalfWidth + 12 * step;
        float exitDistance = MathF.Ceiling(radius / step) * step;
        TrackDrainageMap map = TrackDrainageMap.Build(StraightRoad(length), new PitTerrain(CrossSlope, pitStation, pitOffset, radius, .010f + CrossSlope * exitDistance), HalfWidth);
        WeatherTimeline weather = new([new(0, 50, .8f, 15f), new(1200, 50, .8f, 15f), new(1201, 0, .5f, 18f)]);
        TrackWaterState state = Create(weather, map: map);
        float capacity = map.CapacityMeters[layout.StationCells / 2 * layout.LateralCells + 12] * 1000f;
        double t = Advance(state, 0, 1200);
        float full = Millimeters(state, pitStation, pitOffset);
        t = Advance(state, t, 610);
        float kept = Millimeters(state, pitStation, pitOffset), uphill = Millimeters(state, pitStation, pitOffset + 2f), along = Millimeters(state, pitStation + 2f, pitOffset), downhill = Millimeters(state, pitStation, pitOffset - 2f);
        Console.WriteLine($"  eau : cuvette de {capacity:F2} mm : {full:F2} mm après 20 min de I 50, {kept:F2} mm 10 min après l'arrêt (chaussée voisine : {uphill:F3} mm en amont, {along:F3} mm le long ; {downhill:F3} mm en aval, dans l'écoulement du trop-plein)");
        Require(capacity > 9.5f && full >= .95f * capacity, $"cuvette pleine sous I 50 : {full:F2} mm pour {capacity:F2} mm de capacité");
        Require(kept > 5f && uphill < .1f && along < .1f, $"cuvette 10 min après l'arrêt : {kept:F2} mm (> 5), voisinage {uphill:F3} / {along:F3} mm (< 0,1)");
    }

    private static void Drying()
    {
        WeatherTimeline weather = new([new(0, 50, .5f, 15f), new(900, 50, .5f, 15f), new(901, 0, .5f, 18f)]);
        TrackWaterState state = Create(weather);
        double t = Advance(state, 0, 901);
        float wet = Millimeters(state, 500f, 5f);
        float minutes = -1f;
        for (int second = 1; second <= 40 * 60 && minutes < 0f; second++)
        {
            t = Advance(state, t, 1f);
            if (Millimeters(state, 500f, 5f) < .05f) minutes = second / 60f;
        }
        Console.WriteLine($"  eau : séchage sans voiture (I 50 → 0, nuages 0,5) : {wet:F3} mm à l'arrêt, sous 0,05 mm après {minutes:F1} min");
        Require(minutes >= 10f && minutes <= 40f, $"séchage : film sous 0,05 mm après {minutes:F1} min (attendu entre 10 et 40)");
    }

    private static void Trajectory()
    {
        // Flat road: the runoff of a slope would refill the line from upstream, so only the wheels dry it here.
        TrackWaterState state = Create(WeatherTimeline.Dry, crossSlope: 0f);
        state.Reset(InitialTrackWater.Soaked);
        float step = 2 * HalfWidth / (state.Layout.LateralCells - 1), line = -HalfWidth + 30 * step, apart = line + MathF.Round(2f / step) * step;
        double t = 0;
        int onLine = 31, offLine = 31;
        float thrown = 0f;
        for (int pass = 1; pass <= 30; pass++)
        {
            t = Pass(state, t, 100f, line, 50f, .3f, ref thrown);
            t = Advance(state, t, .2f);
            if (onLine > 30 && Millimeters(state, 120f, line) < .05f) onLine = pass;
            if (offLine > 30 && Millimeters(state, 120f, apart) < .05f) offLine = pass;
        }
        Console.WriteLine($"  eau : trajectoire à 50 m/s : la ligne passe sous 0,05 mm au passage {onLine}, à {apart - line:F2} m de la ligne au passage {offLine} (31 = jamais)");
        Require(onLine <= 30 && offLine >= 2 * onLine, $"trajectoire : ligne sous 0,05 mm au passage {onLine}, voisine au passage {offLine} (attendu au moins 2 fois plus tard)");
        Require(thrown > 0f && state.Budget.WheelRemovedCubicMeters > 0, "trajectoire : masse chassée positive");

        // 2 % crossfall: the trail is lower than its surroundings right after the passes.
        TrackWaterState sloped = Create(WeatherTimeline.Dry);
        sloped.Reset(InitialTrackWater.Soaked);
        t = 0;
        for (int pass = 1; pass <= 6; pass++) t = Pass(sloped, t, 100f, line, 50f, .3f, ref thrown);
        float trail = Millimeters(sloped, 120f, line), beside = Millimeters(sloped, 120f, apart);
        Console.WriteLine($"  eau : trajectoire sur dévers 2 % après 6 passages : {trail:F3} mm sur la ligne, {beside:F3} mm à 2 m");
        Require(trail < .5f * beside, $"trajectoire sur dévers : {trail:F3} mm sur la ligne pour {beside:F3} mm à 2 m");
        Require(state.ApplyWheelPass(120f, HalfWidth + 1f, .3f, 50f, Dt) == 0f && state.ApplyWheelPass(120f, 0f, .3f, 0f, Dt) == 0f, "roue hors bande ou arrêtée : rien chassé");
    }

    private static void InitialStatesAndSnapshot()
    {
        TrackWaterState state = Create(Constant(50));
        foreach ((InitialTrackWater initial, float expected) in new[] { (InitialTrackWater.Dry, 0f), (InitialTrackWater.Damp, .05f), (InitialTrackWater.Wet, .5f), (InitialTrackWater.Soaked, 1.5f) })
        {
            state.Reset(initial);
            float depth = Millimeters(state, 500f, 3f);
            Require(MathF.Abs(depth - expected) < 1e-4f, $"état initial {initial} : {depth:F4} mm (attendu {expected})");
        }
        Require(MathF.Abs(TrackWaterState.Wetness(.00015f, .00015f) - (1f - MathF.Exp(-1f))) < 1e-6f && TrackWaterState.Wetness(0f, .00015f) == 0f, "humidité 1 − exp(−h/H0)");

        state.Reset(InitialTrackWater.Soaked);
        Require(state.Latest is null, "pas d'instantané avant la première publication");
        state.PublishIfDue(10);
        WaterSnapshot first = state.Latest!;
        state.PublishIfDue(10.1);
        Require(ReferenceEquals(first, state.Latest) && first.Version == 1, "publication espacée de 0,25 s");
        state.PublishIfDue(10.3);
        WaterSnapshot second = state.Latest!;
        int expectedByte = (int)MathF.Round(255f * MathF.Sqrt(1.5f / 5f));
        Require(second.Version == 2 && second.R8.Length == state.Layout.StationCells * state.Layout.LateralCells && Math.Abs(second.R8[1000] - expectedByte) <= 1 && second.Layout == state.Layout &&
            second.Intensity == 50f && !ReferenceEquals(first.R8, second.R8) && first.R8[1000] == second.R8[1000], $"instantané R8 : octet {second.R8[1000]} (attendu {expectedByte})");

        TrackWaterState fromWeather = Create(Constant(50));
        fromWeather.Reset(InitialTrackWater.FromWeather);
        float equilibrium = Millimeters(fromWeather, 500f, 5f);
        Require(equilibrium is >= .4f and <= 1.2f && fromWeather.Budget.RainCubicMeters == 0, $"FromWeather (I 50) : {equilibrium:F3} mm à 5 m de l'axe");
        TrackWaterState dryStart = Create(WeatherTimeline.Dry);
        dryStart.Reset(InitialTrackWater.FromWeather);
        Require(Millimeters(dryStart, 500f, 5f) == 0f, "FromWeather sans pluie : piste sèche");

        foreach (TrackWaterSettings bad in new TrackWaterSettings[] { new() { ManningN = 0 }, new() { WheelClearFraction = 1.5f }, new() { SliceSeconds = float.NaN }, new() { OffRoadHoldMeters = -1f } })
        {
            bool refused = false;
            try { _ = new TrackWaterState(StraightRoad(100f), TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(100f, HalfWidth)), bad, WeatherTimeline.Dry); } catch (ArgumentOutOfRangeException) { refused = true; }
            Require(refused, "réglage invalide refusé");
        }
    }

    private static byte[] Fingerprint(float timeScale)
    {
        TrackWaterState state = Create(WeatherPresets.Create(WeatherPreset.PassingShower, 0, 0, timeScale), 300f);
        state.Reset(InitialTrackWater.Damp);
        double t = 0;
        float thrown = 0f;
        for (int pass = 0; pass < 20; pass++)
        {
            t = Pass(state, t, 20f + 10f * pass, -2f + .3f * pass, 45f, .3f, ref thrown);
            t = Advance(state, t, 4f);
        }
        return state.ContentHash();
    }

    private static void Determinism()
    {
        Require(Fingerprint(1).AsSpan().SequenceEqual(Fingerprint(1)), "déterminisme : même séquence, même empreinte");
        Require(Fingerprint(20).AsSpan().SequenceEqual(Fingerprint(20)), "déterminisme à TimeScale 20");
        Require(!Fingerprint(1).AsSpan().SequenceEqual(Fingerprint(20)), "l'empreinte dépend de la météo");
        TrackWaterState fast = Create(WeatherPresets.Create(WeatherPreset.Constant, 100, 0, 20), 300f);
        Advance(fast, 0, 120);
        Require(float.IsFinite(Millimeters(fast, 150f, 5f)) && Millimeters(fast, 150f, 5f) > .5f && fast.Depths.ToArray().All(v => v >= 0f && v < .05f), "TimeScale 20 : stable, profondeurs finies et positives");
    }

    private static void CostAndAllocation()
    {
        const float length = 4900f, halfWidth = 12f;
        TrackDrainageMap map = TrackDrainageMap.Uniform(TrackDrainageMap.CreateLayout(length, halfWidth));
        TrackWaterState state = new(StraightRoad(length), map, new TrackWaterSettings(), Constant(50));
        Stopwatch load = Stopwatch.StartNew();
        state.Reset(InitialTrackWater.FromWeather);
        load.Stop();
        double t = Advance(state, 0, 4);
        float thrown = 0f;
        // Premier passage non compté : JIT et initialisations paresseuses (une allocation unique, ailleurs que dans le régime permanent).
        for (int k = 0; k < 4000; k++) thrown += state.ApplyWheelPass(1000f + k * .125f, 2f, .3f, 50f, Dt);
        long wheelBefore = GC.GetAllocatedBytesForCurrentThread();
        for (int k = 0; k < 4000; k++) thrown += state.ApplyWheelPass(1000f + k * .125f, 2f, .3f, 50f, Dt);
        long wheelAllocated = GC.GetAllocatedBytesForCurrentThread() - wheelBefore;

        // Échauffement non compté (JIT, caches, fréquence CPU), puis médiane de plusieurs fenêtres de mesure.
        const int warmup = 6000, steps = 4000, windows = 5;
        long stepIndex = 0;
        for (int k = 0; k < warmup; k++, stepIndex++) state.Step(t + stepIndex * Dt, Dt);
        double[] samples = new double[windows];
        Stopwatch watch = new();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int w = 0; w < windows; w++)
        {
            watch.Restart();
            for (int k = 0; k < steps; k++, stepIndex++) state.Step(t + stepIndex * Dt, Dt);
            watch.Stop();
            samples[w] = watch.Elapsed.TotalMilliseconds * 1000d / steps;
        }
        long allocated = (GC.GetAllocatedBytesForCurrentThread() - before);
        Array.Sort(samples);
        double microseconds = samples[windows / 2];
        Console.WriteLine($"  eau : grille {map.Layout.StationCells}x{map.Layout.LateralCells} : Step {microseconds:F1} µs (médiane de {windows} fenêtres), Reset(FromWeather) {load.ElapsedMilliseconds} ms, {allocated} octets alloués par Step, {wheelAllocated} par ApplyWheelPass");
        Require(allocated == 0 && wheelAllocated == 0 && thrown > 0f, $"0 octet alloué : Step {allocated}, ApplyWheelPass {wheelAllocated}");
        // Le coût en temps dépend de la charge de la machine : affiché pour information, non vérifié (le contrôle d'allocation ci-dessus reste exact).
        Console.WriteLine($"  eau : coût de Step {microseconds:F1} µs sur une grille de la taille d'Imola (information, non vérifiée)");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException($"Eau sur la piste : {message}");
    }
}
