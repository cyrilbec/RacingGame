using RacingGame.Race.Server;
using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;
using RacingGame.Session;
using RacingGame.Physics.Components.Aero;

namespace RacingGame.Harness;

/// <summary>
/// Plan 110, prompt 01 : cas numériques des contrats sillage, vol et vent (docs/plans/110-aero-sillage/contrat-*.md), écrits avant le code.
/// Le code visé n'existe pas encore : il est atteint par réflexion (<see cref="Api"/>), un membre absent fait échouer le contrôle avec
/// « API absente : … (prompt N) ». Chaque contrôle commence par vérifier ses valeurs de référence contre la formule du contrat.
/// Noms attendus (à créer par les prompts 02, 03 et 05) : <c>RacingGame.Physics.AeroWakeField.Deficit(Vector3 point, Vector3 leaderPosition,
/// Vector3 leaderAirVelocity, float areaM2, float dragAreaM2, AeroWakeSettings)</c> et <c>.Combine(float maxDeficit, float a, float b)</c>,
/// <c>AeroWakeSettings</c> (propriétés du contrat), <c>AeroWake(5 floats)</c>, <c>VehicleStepResult.DragAreaM2</c>, <c>PhysicsSession.ComputeWakes</c>,
/// <c>AeroElementSpec.WakeSensitivity</c>, <c>AeroBodySpec.PlanformAreaM2</c> et <c>CrossflowDragCoefficient</c>, <c>WindModel.EvaluateAt</c>.
/// </summary>
public static class AeroWakeScenarios
{
    private const float Dt = 1f / 400f;
    private const float Gravity = 9.80665f;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static class Api
    {
        private static readonly Assembly Physics = typeof(AeroWake).Assembly;

        public static Type Type(string name, string prompt) =>
            Physics.GetType(name) ?? throw new InvalidOperationException($"API absente : {name} ({prompt})");

        public static MethodInfo Method(Type type, string name, string prompt, bool inst = false) =>
            type.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | (inst ? BindingFlags.Instance : BindingFlags.Static))
            ?? throw new InvalidOperationException($"API absente : {type.Name}.{name} ({prompt})");

        public static PropertyInfo Property(Type type, string name, string prompt) =>
            type.GetProperty(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"API absente : {type.Name}.{name} ({prompt})");

        public static AeroWake Wake(float front, float center, float rear, string prompt = "prompt 03")
        {
            ConstructorInfo ctor = typeof(AeroWake).GetConstructor([typeof(float), typeof(float), typeof(float), typeof(float), typeof(float)])
                ?? throw new InvalidOperationException($"API absente : AeroWake(float, float, float, float, float) ({prompt})");
            return (AeroWake)ctor.Invoke([1f, 1f, front, center, rear]);
        }

        /// <summary>AeroWakeSettings aux défauts du contrat, avec les champs de <paramref name="overrides"/> remplacés.</summary>
        public static object Settings(params (string Name, float Value)[] overrides)
        {
            object settings = Activator.CreateInstance(Type("RacingGame.Physics.Components.Aero.AeroWakeSettings", "prompt 02"))!;
            foreach ((string name, float value) in overrides)
                Property(settings.GetType(), name, "prompt 02").SetValue(settings, value);
            return settings;
        }

        public static float Deficit(Vector3 point, Vector3 leader, Vector3 airVelocity, float area, float dragArea, object settings)
        {
            MethodInfo method = Method(Type("RacingGame.Physics.Components.Aero.AeroWakeField", "prompt 02"), "Deficit", "prompt 02");
            return (float)method.Invoke(null, [point, leader, airVelocity, area, dragArea, settings])!;
        }
    }

    // ---- Références analytiques du contrat (formules, indépendantes du code visé) ------------------------------------------------------

    private static float Smooth(float x, float edge)
    {
        float t = Math.Clamp(x / edge, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static (float Sigma, float Deficit) Reference(float x, float r, float area = 2f, float dragArea = .8f)
    {
        float root = MathF.Sqrt(area);
        float sigma = .5f * root * MathF.Cbrt(1f + x / (4f * root));
        float d = Smooth(x, 2f) * dragArea / (4f * MathF.PI * sigma * sigma) * MathF.Exp(-r * r / (2f * sigma * sigma));
        return (sigma, d);
    }

    private static void Near(float actual, float expected, float epsilon, string label) =>
        Require(MathF.Abs(actual - expected) <= epsilon, $"{label} : {actual:G6} au lieu de {expected:G6} (ε {epsilon:G3})");

    // ---- 1. champ de sillage ----------------------------------------------------------------------------------------------------------

    /// <summary>Tableau du contrat, combinaison quadratique, bornes x ≤ 0 et x &gt; 150 m. Échec attendu : AeroWakeField absent (prompt 02).</summary>
    public static void Field()
    {
        (float X, float R, float Sigma, float D)[] table =
            [(10, 0, .99280f, .06459f), (20, 0, 1.17049f, .04647f), (20, 1, 1.17049f, .03226f), (40, 0, 1.41837f, .03164f), (100, 0, 1.87610f, .01809f)];
        foreach (var row in table)
        {
            var (sigma, d) = Reference(row.X, row.R);
            Near(sigma, row.Sigma, 1e-4f, $"référence σ(x = {row.X})");
            Near(d, row.D, 1e-4f, $"référence d(x = {row.X}, r = {row.R})");
        }
        float combined = MathF.Sqrt(.04647f * .04647f + .02974f * .02974f);
        Near(combined, .05517f, 1e-4f, "référence de la combinaison");

        object settings = Api.Settings(("WidthFactor", .5f), ("VirtualOriginFactor", 4f), ("OnsetMeters", 2f), ("RangeMeters", 150f),
            ("MaxDeficit", .9f), ("MinSpeedMps", 5f));
        Vector3 leader = new(100f, 3f, .3f), air = new(40f, 0f, 0f);
        foreach (var row in table)
            Near(Api.Deficit(leader + new Vector3(-row.X, row.R, 0f), leader, air, 2f, .8f, settings), row.D, 1e-4f, $"sillage x = {row.X}, r = {row.R}");

        float near = Api.Deficit(leader + new Vector3(-20f, 0f, 0f), leader, air, 2f, .8f, settings);
        float far = Api.Deficit(leader + new Vector3(-40f, .5f, 0f), leader, air, 2f, .8f, settings);
        MethodInfo combine = Api.Method(Api.Type("RacingGame.Physics.Components.Aero.AeroWakeField", "prompt 02"), "Combine", "prompt 02");
        Near((float)combine.Invoke(null, [.9f, near, far])!, .05517f, 1e-4f, "deux meneurs (x = 20 et x = 40, r = 0,5)");
        Near((float)combine.Invoke(null, [.9f, 2f, 0f])!, .9f, 1e-6f, "plafond MaxDeficit");

        foreach (float x in new[] { 0f, -1f, -50f, 150.01f, 400f })
            Require(Api.Deficit(leader + new Vector3(-x, 0f, 0f), leader, air, 2f, .8f, settings) == 0f, $"x = {x} m : le déficit doit être exactement 0");
        Require(Api.Deficit(leader + new Vector3(-20f, 0f, 0f), leader, new(4.9f, 0, 0), 2f, .8f, settings) == 0f, "sous MinSpeedMps : pas de sillage");
    }

    // ---- 2. facteur d'élément et partage avant/arrière --------------------------------------------------------------------------------

    /// <summary>d = 0,04647 et s_e = 4 : appui × 0,74022. Échec attendu : AeroWake à cinq champs et wakeSensitivity absents (prompt 03).</summary>
    public static void Sensitivity(VehicleSpecs specs)
    {
        const float d = .04647f;
        Near((1f - d) * (1f - d) * MathF.Max(0f, 1f - 4f * d), .74022f, 1e-4f, "référence du facteur d'appui");
        SetSensitivity(specs, 4f);
        VehicleSimulator car = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        float clean = Downforce(car, specs, AeroWake.CleanAir);
        float wake = Downforce(car, specs, Api.Wake(d, d, d));
        Near(wake / clean, .74022f, 2e-3f, "facteur d'appui mesuré (s_e = 4, d = 0,04647 partout)");
    }

    /// <summary>Un déficit à l'avant seul : l'appui avant chute, l'arrière suit moins. Échec attendu : AeroWake à cinq champs absent (prompt 03).</summary>
    public static void FrontRearShare(VehicleSpecs specs)
    {
        Near((1f - .1f) * (1f - .1f) * (1f - 4f * .1f), .486f, 1e-4f, "référence appui avant d = 0,1, s = 4");
        SetSensitivity(specs, 4f);
        VehicleSimulator car = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        (float cleanFront, float cleanRear) = Axles(car, specs, AeroWake.CleanAir);
        (float front, float rear) = Axles(car, specs, Api.Wake(.1f, 0f, 0f));
        Require(front / cleanFront < .9f * rear / cleanRear && rear / cleanRear > .5f,
            $"l'appui avant ({front / cleanFront:F3}) doit perdre nettement plus que l'arrière ({rear / cleanRear:F3})");
        (float revFront, float revRear) = Axles(car, specs, Api.Wake(0f, 0f, .1f));
        Require(revRear / cleanRear < .9f * revFront / cleanFront, "un déficit à l'arrière seul doit frapper l'appui arrière");
    }

    private static void SetSensitivity(VehicleSpecs specs, float value)
    {
        AerodynamicsSpec aero = specs.Aerodynamics ?? throw new InvalidOperationException("la voiture de référence n'a pas de bloc aerodynamics");
        bool any = false;
        foreach (AeroElementSpec element in aero.Elements)
        {
            Api.Property(typeof(AeroElementSpec), "WakeSensitivity", "prompt 03").SetValue(element, value);
            any = true;
        }
        if (aero.AeroMap is { } map)
        {
            Api.Property(typeof(AeroMapSpec), "WakeSensitivityFront", "prompt 03").SetValue(map, value);
            Api.Property(typeof(AeroMapSpec), "WakeSensitivityRear", "prompt 03").SetValue(map, value);
            any = true;
        }
        Require(any, "ni élément ni carte aéro à régler");
    }

    private static (float Front, float Rear) Axles(VehicleSimulator car, VehicleSpecs specs, AeroWake wake)
    {
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new Vector3(200f / 3.6f, 0, 0));
        car.Step(Dt, default, wake);
        AeroTelemetry aero = car.ReadTelemetry().Aero!.Value;
        return (aero.FrontDownforceNewtons, aero.RearDownforceNewtons);
    }

    private static float Downforce(VehicleSimulator car, VehicleSpecs specs, AeroWake wake)
    {
        (float front, float rear) = Axles(car, specs, wake);
        return front + rear;
    }

    // ---- 3. air libre -----------------------------------------------------------------------------------------------------------------

    /// <summary>Déficits nuls : 400 pas identiques au bit à l'appel sans sillage. Échec attendu : AeroWake à cinq champs absent (prompt 03).</summary>
    public static void CleanAirBitwise(VehicleSpecs specs)
    {
        AeroWake zero = Api.Wake(0f, 0f, 0f);
        VehicleSimulator a = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        VehicleSimulator b = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        VehicleSpawn spawn = AeroScenarios.Spawn(specs);
        AeroScenarios.Seed(a, specs, spawn, new Vector3(50f, 0, 0));
        AeroScenarios.Seed(b, specs, spawn, new Vector3(50f, 0, 0));
        for (int i = 0; i < 400; i++)
        {
            VehicleFrame left = a.Step(Dt, new DriverInputs { Throttle = .5f }, AeroWake.CleanAir);
            VehicleFrame right = b.Step(Dt, new DriverInputs { Throttle = .5f }, zero);
            Require(left.State == right.State && left.ForceFeedback == right.ForceFeedback, $"air libre : état différent au pas {i}");
        }
        Require(a.ReadTelemetry().TotalForceNewtons == b.ReadTelemetry().TotalForceNewtons, "air libre : forces totales différentes");
    }

    // ---- 4. grille de deux voitures, série contre parallèle ---------------------------------------------------------------------------

    private static (PhysicsSession Session, long Ticks) Follow(VehicleSpecs specs, int cars, int workers, int hz)
    {
        DriverInputs command = new() { RequestedGear = 1, Throttle = 1f };
        PhysicsSession session = new(AdversairesScenarios.Solver(specs, opponent: false), new AdversairesScenarios.ConstantDriver(command), rate: new SimulationRate(hz));
        for (int i = 1; i < cars; i++)
            LocalRaceComposer.AddOpponent(session, AdversairesScenarios.Solver(specs, opponent: true), new AdversairesScenarios.ConstantDriver(command),
                AdversairesScenarios.Pose(specs, -15f * i, 0f));
        session.ConfigureOpponentWorkers(workers);
        session.Reset(AdversairesScenarios.Pose(specs, 0f, 0f));
        return (session, 0);
    }

    /// <summary>Deux voitures, la seconde dans le sillage : publications identiques en série et en parallèle.
    /// Échec attendu : PhysicsSession.ComputeWakes et VehicleStepResult.DragAreaM2 absents (prompt 04).</summary>
    public static void TwoCarGrid(VehicleSpecs specs)
    {
        RequireSessionApi();
        List<string> serial = Publications(specs, 0), parallel = Publications(specs, 4);
        Require(serial.Count == parallel.Count, $"{serial.Count} lots en série, {parallel.Count} en parallèle");
        for (int i = 0; i < serial.Count; i++)
            Require(serial[i] == parallel[i], $"sillage : publication différente au lot {i} entre série et parallèle");
    }

    private static List<string> Publications(VehicleSpecs specs, int workers)
    {
        const int hz = 1000;
        (PhysicsSession session, _) = Follow(specs, 2, workers, hz);
        List<string> result = [];
        long tick = 0;
        while (tick < 4L * hz)
        {
            PublishedStep step = session.AdvanceBatch(out _);
            tick = step.Tick;
            result.Add(PasLegerScenarios.Hash(in step) + Convert.ToHexString(SHA256.HashData(PasLegerScenarios.OpponentBytes(in step))));
        }
        return result;
    }

    /// <summary>32 voitures en file, 0 octet par lot. Échec attendu : PhysicsSession.ComputeWakes absent (prompt 04).
    /// Le compte couvre tous les threads (les ouvriers compris), donc aussi le thread de paliers du JIT, qui compile encore en arrière-plan
    /// les méthodes de la mise en place pendant les premiers milliers de lots et alloue lui-même (24 octets en compilant Enum.ToString,
    /// boîte statique d'un CerHashtable du runtime). Une fenêtre où le JIT a compilé est reprise ; une fenêtre sans compilation doit rester
    /// à 0 octet, et le contrôle échoue si le JIT n'est pas calme après <c>windows</c> fenêtres.</summary>
    public static void NoAllocation32(VehicleSpecs specs)
    {
        RequireSessionApi();
        (PhysicsSession session, _) = Follow(specs, 32, 4, 1000);
        for (int i = 0; i < 400; i++) session.AdvanceBatch(out _);
        const int windows = 10;
        long bytes = 0;
        for (int window = 0; window < windows; window++)
        {
            long compiled = System.Runtime.JitInfo.GetCompiledMethodCount(currentThread: false);
            long before = GC.GetTotalAllocatedBytes(precise: true);
            for (int i = 0; i < 1000; i++) session.AdvanceBatch(out _);
            bytes = GC.GetTotalAllocatedBytes(precise: true) - before;
            if (bytes == 0) return;
            // Une compilation commencée dans la fenêtre et finie juste après compte pour elle : quelques lots de plus avant de relire.
            for (int i = 0; i < 50; i++) session.AdvanceBatch(out _);
            Require(System.Runtime.JitInfo.GetCompiledMethodCount(currentThread: false) != compiled,
                $"{bytes} octet(s) alloués sur 1 000 lots sans compilation du JIT (32 voitures en sillage)");
        }
        Require(false, $"{bytes} octet(s) alloués sur 1 000 lots, JIT encore actif après {windows} fenêtres (32 voitures en sillage)");
    }

    private static void RequireSessionApi()
    {
        Api.Method(typeof(PhysicsSession), "ComputeWakes", "prompt 04", inst: true);
        Api.Property(typeof(VehicleStepResult), "DragAreaM2", "prompt 03");
    }

    // ---- 5. écoulement transversal ----------------------------------------------------------------------------------------------------

    /// <summary>w = 10 m/s : 563,5 N, symétrie 0°/180°, vitesse limite 47,573 m/s. Échec attendu : PlanformAreaM2 absent (prompt 05).</summary>
    public static void Crossflow(VehicleSpecs specs)
    {
        Near(.5f * 1.225f * 1.15f * 8f * 100f, 563.5f, 1e-3f, "référence de l'effort transversal");
        Near(MathF.Sqrt(2f * 1300f * Gravity / (1.225f * 1.15f * 8f)), 47.573f, .05f, "référence de la vitesse limite");
        VehicleSpecs flier = FlierSpecs(specs, mass: 1300f);

        VehicleSimulator car = new(new SimulationSetup(flier, new FlatTrack(SurfaceType.TarmacDry)));
        float upright = CrossForce(car, flier, Quaternion.Identity);
        float inverted = CrossForce(car, flier, Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI));
        Near(upright, 563.5f, .5f, "effort à plat, w = 10 m/s");
        Near(inverted, upright, .5f, "symétrie 0° / 180° (même module)");

        car.Reset(new VehicleSpawn(new Vector3(0, 0, 3000f), Quaternion.Identity, 0));
        float speed = 0f;
        // 30 s (12 000 pas) : à 6 000 pas (15 s), la vitesse n'est qu'à 99,6 % de la limite (tanh), hors tolérance même pour un modèle exact.
        for (int i = 0; i < 12000; i++)
        {
            AeroScenarios.Spin(car) = Vector3.Zero; // orientation fixée : le modèle n'impose aucun couple stabilisant
            car.Step(Dt, default);
            AeroScenarios.Orientation(car) = Quaternion.Identity; // la rotation d'un pas (butées décentrées des roues) est aussi remise à zéro : sinon la caisse bascule
            speed = -AeroScenarios.Velocity(car).Z;
        }
        Near(speed, 47.573f, .05f, "vitesse limite de chute à plat, orientation fixée (1 300 kg)");
    }

    private static VehicleSpecs FlierSpecs(VehicleSpecs source, float mass)
    {
        AeroBodySpec body = new() { AreaM2 = 1f, DragCoefficient = 0f, LiftCoefficient = 0f, PositionMeters = [0f, 0f, 0f] };
        Api.Property(typeof(AeroBodySpec), "PlanformAreaM2", "prompt 05").SetValue(body, 8f);
        Api.Property(typeof(AeroBodySpec), "CrossflowDragCoefficient", "prompt 05").SetValue(body, 1.15f);
        Api.Property(typeof(AeroBodySpec), "PlanformCentroidMeters", "prompt 05").SetValue(body, new float[] { 0f, 0f, 0f });
        VehicleSpecs flier = source;
        flier.MassKg = mass;
        flier.Aerodynamics = new AerodynamicsSpec { Body = body, Elements = [], ActiveAero = [] };
        return flier;
    }

    private static float CrossForce(VehicleSimulator car, VehicleSpecs specs, Quaternion orientation)
    {
        car.Reset(new VehicleSpawn(new Vector3(0, 0, 3000f), orientation, 0));
        AeroScenarios.Velocity(car) = new Vector3(0, 0, -10f);
        car.Step(Dt, default);
        return car.ReadTelemetry().Aero!.Value.ForceNewtons.Length();
    }

    // ---- 6. vent advecté --------------------------------------------------------------------------------------------------------------

    /// <summary>À l'origine exactement Evaluate(t) ; à 50 m en aval par 10 m/s, Evaluate(t − 5) ; calme inchangé. Échec attendu : WindModel.EvaluateAt absent (prompt 06).</summary>
    public static void Advection()
    {
        WeatherTimeline timeline = new([new WeatherKey(0, 60f, .2f, 15f)]);
        WindModel strong = new(timeline, new(WindMode.Strong, 0f, 11u, true));
        MethodInfo at = Api.Method(typeof(WindModel), "EvaluateAt", "prompt 06", inst: true);
        WindSample Evaluate(WindModel model, double t, Vector3 p) => (WindSample)at.Invoke(model, [t, p])!;

        foreach (double t in new[] { 0d, 7.3, 20d, 61.9 })
        {
            Require(Evaluate(strong, t, Vector3.Zero) == strong.Evaluate(t), $"origine, t = {t} : doit valoir exactement Evaluate(t)");
            Require(Evaluate(strong, t, new Vector3(50f, 0f, 0f)) == strong.Evaluate(t - 5d), $"50 m en aval, t = {t} : doit valoir Evaluate(t − 5)");
            Require(Evaluate(strong, t, new Vector3(0f, 80f, 3f)) == strong.Evaluate(t), $"transversal au vent, t = {t} : pas de décalage");
        }
        WindModel calm = new(timeline, new(WindMode.Calm, 0f, 11u, true));
        Require(Evaluate(calm, 20d, new Vector3(50f, 0f, 0f)) == calm.Evaluate(20d), "calme : identique à Evaluate(t)");
    }

    // ---- 7. roue libre A1 -------------------------------------------------------------------------------------------------------------

    /// <summary>Véhicule de test à S·Cx connu (2 m² × 0,4 = 0,8 m²) : la différence de décélération avec S·Cx nul vaut ½ρ·S·Cx·V²/m_eff,
    /// et le solveur publie DragAreaM2 = 0,8. Échec attendu : VehicleStepResult.DragAreaM2 absent (prompt 03).</summary>
    public static void Coastdown(VehicleSpecs specs)
    {
        Property(out PropertyInfo drag);
        const float speed = 50f, scx = .8f;
        float without = Decel(specs, 0f, speed), with = Decel(specs, scx, speed);
        float expected = .5f * 1.225f * scx * speed * speed / specs.MassKg;
        Near(with - without, expected, .06f * expected, "écart de décélération dû à S·Cx (m/s²)");

        VehicleSimulator car = new(new SimulationSetup(TestCar(specs, scx), new FlatTrack(SurfaceType.TarmacDry)));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new Vector3(speed, 0, 0));
        VehicleStepResult result = ((IVehicleStepSource)car).Advance(Dt, default);
        Near((float)drag.GetValue(result)!, scx, .005f, "DragAreaM2 publié (F_traînée / q)");

        static void Property(out PropertyInfo property) => property = Api.Property(typeof(VehicleStepResult), "DragAreaM2", "prompt 03");
    }

    public static VehicleSpecs TestCar(VehicleSpecs source, float scx)
    {
        VehicleSpecs car = source;
        car.Aerodynamics = new AerodynamicsSpec
        {
            Body = new AeroBodySpec { AreaM2 = 2f, DragCoefficient = scx / 2f, LiftCoefficient = 0f, PositionMeters = [0f, 0f, .5f] },
            Elements = [], ActiveAero = []
        };
        car.AerodynamicDragKgPerMeter = null;
        return car;
    }

    private static float Decel(VehicleSpecs source, float scx, float speed)
    {
        VehicleSpecs specs = TestCar(source, scx);
        VehicleSimulator car = new(new SimulationSetup(specs, new FlatTrack(SurfaceType.TarmacDry)));
        AeroScenarios.Seed(car, specs, AeroScenarios.Spawn(specs), new Vector3(speed, 0, 0));
        for (int i = 0; i < 100; i++) car.Step(Dt, default);
        return (speed - AeroScenarios.Velocity(car).X) / (100 * Dt);
    }
}
