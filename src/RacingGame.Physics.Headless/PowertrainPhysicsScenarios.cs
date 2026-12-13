using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 112, prompt 01 : cas numériques des contrats moteur, hybride et freins (docs/plans/112-groupe-motopropulseur/contrat-*.md),
/// écrits avant le code. Chaque contrôle vérifie d'abord ses valeurs de référence contre la formule du contrat (indépendante du code),
/// puis atteint par réflexion le code visé, qui n'existe pas encore : membre absent = « API absente : … (prompt N) ».
/// Noms attendus (arguments convertis par <see cref="Api.Call"/>, doubles acceptés) dans RacingGame.Physics :
/// <c>EngineFriction.FrictionTorque(a, c, d, strokeMm, displacementLiters, rpm)</c> et <c>.PumpingTorque(pmepBar, displacementLiters, rpm)</c>
/// et <c>.NetTorque(load, te, tf, tp, p, pRef)</c> et <c>.CutTorque(tf, tp)</c> ; <c>TurboWastegate.TargetPressure(pRef, deltaP, active, curve, rpm, boostLoad)</c>
/// et <c>.StepFraction(dt, tau)</c> ; <c>PushToPassState(total, maxActivation, cooldown)</c> avec <c>Reset()</c>, <c>Update(pressed, dt)</c>,
/// <c>RemainingSeconds</c>, <c>Active</c>, <c>CooldownSeconds</c> ; <c>HybridMotor.Step(tMaxNm, deployKw, regenKw, capacityJ, etaDeploy, etaRegen, rpm,
/// load, regen, deploy, energyJ, dt)</c> rendant (TorqueNm, DeltaEnergyJ) ; <c>BrakeThermal.DiscDerivative(...)</c>, <c>.FrictionTorque(tMaxNm, curve,
/// nominalFriction, tempC, pedal)</c> et <c>.StepTemperature(tempC, ambientC, heatWatts, speedMps, dt, massKg, specificHeat, areaM2, h0, k, emissivity, heatFraction, maxTempC)</c>.
/// Propriétés attendues de VehicleSpecs : <c>EngineFriction</c>, <c>Wastegate</c>, <c>PushToPass</c>, <c>Hybrid</c>, <c>BrakeThermal</c>.
/// </summary>
internal static class PowertrainPhysicsScenarios
{
    private const double Sigma = 5.670e-8;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Near(double actual, double expected, double tolerance, string what) =>
        Require(Math.Abs(actual - expected) <= tolerance, $"{what} : {actual:G9} au lieu de {expected:G9} (± {tolerance:G3})");

    private static class Api
    {
        private static readonly Assembly Physics = typeof(AeroWake).Assembly;
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic;

        public static Type Type(string name, string prompt) =>
            Physics.GetType("RacingGame.Physics." + name) ?? throw new InvalidOperationException($"API absente : {name} ({prompt})");

        private static object?[] Convert(MethodBase method, object?[] args, string prompt)
        {
            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length != args.Length)
                throw new InvalidOperationException($"API absente : {method.DeclaringType!.Name}.{method.Name} à {args.Length} argument(s) ({prompt})");
            return [.. args.Select((a, i) => a is IConvertible && parameters[i].ParameterType.IsPrimitive
                ? System.Convert.ChangeType(a, parameters[i].ParameterType, System.Globalization.CultureInfo.InvariantCulture) : a)];
        }

        public static object Call(string type, string method, string prompt, params object?[] args)
        {
            Type t = Type(type, prompt);
            MethodInfo m = t.GetMethod(method, Any | BindingFlags.Static) ?? throw new InvalidOperationException($"API absente : {type}.{method} ({prompt})");
            return m.Invoke(null, Convert(m, args, prompt))!;
        }

        public static double Number(string type, string method, string prompt, params object?[] args) =>
            System.Convert.ToDouble(Call(type, method, prompt, args), System.Globalization.CultureInfo.InvariantCulture);

        public static (double A, double B) Pair(string type, string method, string prompt, params object?[] args)
        {
            ITuple tuple = (ITuple)Call(type, method, prompt, args);
            return (System.Convert.ToDouble(tuple[0]), System.Convert.ToDouble(tuple[1]));
        }

        public static object Create(string type, string prompt, params object?[] args)
        {
            Type t = Type(type, prompt);
            ConstructorInfo c = t.GetConstructors(Any | BindingFlags.Instance).FirstOrDefault(x => x.GetParameters().Length == args.Length)
                ?? throw new InvalidOperationException($"API absente : {type}({args.Length} arguments) ({prompt})");
            return c.Invoke(Convert(c, args, prompt));
        }

        public static object? Invoke(object target, string method, string prompt, params object?[] args)
        {
            MethodInfo m = target.GetType().GetMethod(method, Any | BindingFlags.Instance) ?? throw new InvalidOperationException($"API absente : {target.GetType().Name}.{method} ({prompt})");
            return m.Invoke(target, Convert(m, args, prompt));
        }

        public static object Get(object target, string property, string prompt) =>
            (target.GetType().GetProperty(property, Any | BindingFlags.Instance) ?? throw new InvalidOperationException($"API absente : {target.GetType().Name}.{property} ({prompt})")).GetValue(target)!;

        public static PropertyInfo SpecsProperty(string name, string prompt) =>
            typeof(VehicleSpecs).GetProperty(name, Any | BindingFlags.Instance) ?? throw new InvalidOperationException($"API absente : VehicleSpecs.{name} ({prompt})");
    }

    // ---- Véhicules de test : manifeste de la Porsche fusionné avec testdata/vehicules/<id>.patch.json ----------------------------------

    private static VehicleSpecs LoadPatched(string packagesDirectory, string id, string prompt)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "src", "RacingGame.Physics.Headless", "testdata", "vehicules"));
        if (!Directory.Exists(root)) root = Path.Combine(Directory.GetCurrentDirectory(), "src", "RacingGame.Physics.Headless", "testdata", "vehicules");
        JsonNode manifest = JsonNode.Parse(File.ReadAllBytes(Path.Combine(packagesDirectory, TestVehicleContent.BaseVehicle, "vehicle.json")))!;
        JsonObject patch = JsonNode.Parse(File.ReadAllBytes(Path.Combine(root, id + ".patch.json")))!.AsObject();
        patch.Remove("_commentaire");
        Merge(manifest.AsObject(), patch);
        string file = Path.Combine(Path.GetTempPath(), $"{id}.{Environment.ProcessId}.json");
        File.WriteAllBytes(file, JsonSerializer.SerializeToUtf8Bytes(manifest));
        try { return VehicleConfigLoader.LoadPackage(file).Physics.ToVehicleSpecs(); }
        catch (Exception e) when (e is not InvalidOperationException { Message: ['A', 'P', 'I', ..] })
        {
            throw new InvalidOperationException($"API absente : bloc de {id} non reconnu par le manifeste ({prompt}) : {e.Message}");
        }
        finally { File.Delete(file); }
    }

    private static void Merge(JsonObject target, JsonObject patch)
    {
        foreach ((string key, JsonNode? value) in patch.ToArray())
        {
            patch.Remove(key);
            if (value is JsonObject child && target[key] is JsonObject existing) Merge(existing, child);
            else target[key] = value;
        }
    }

    private static void BlockLoads(string packagesDirectory, string id, string property, string prompt = "prompt 03")
    {
        VehicleSpecs specs = LoadPatched(packagesDirectory, id, prompt);
        Require(Api.SpecsProperty(property, prompt).GetValue(specs) is not null, $"{id} : VehicleSpecs.{property} nul alors que le bloc est présent");
        VehicleSpecs plain = PlainSpecs(packagesDirectory);
        Require(Api.SpecsProperty(property, prompt).GetValue(plain) is null, $"VehicleSpecs.{property} doit rester nul sans le bloc");
    }

    /// <summary>Voiture de base sans les blocs du plan 112 : le manifeste historique (celui livré est calibré avec eux).</summary>
    private static VehicleSpecs PlainSpecs(string packagesDirectory) => VehicleConfigLoader.LoadPackage(
        SolverFingerprintScenarios.HistoricalManifest(Path.Combine(packagesDirectory, TestVehicleContent.BaseVehicle))).Physics.ToVehicleSpecs();

    /// <summary>Cas sans bloc (M3 historique, H6, B3) : propriété nulle et empreintes de <c>fingerprints/solver.json</c> inchangées.</summary>
    private static void NoBlockBitwise(string packagesDirectory, string property)
    {
        string folder = Path.Combine(packagesDirectory, TestVehicleContent.BaseVehicle);
        VehicleSpecs specs = PlainSpecs(packagesDirectory);
        Require(Api.SpecsProperty(property, "prompt 03").GetValue(specs) is null, $"VehicleSpecs.{property} doit être nul sans bloc");
        SolverFingerprintScenarios.Verify(folder, update: false);
    }

    // ---- Références analytiques des contrats -------------------------------------------------------------------------------------------

    private static double Fmep(double a, double c, double d, double strokeMm, double rpm)
    {
        double cm = 2 * strokeMm / 1000 * rpm / 60;
        return a + c * cm + d * cm * cm;
    }

    private static double Torque(double bar, double liters) => bar * 1e5 * liters / 1000 / (4 * Math.PI);

    // ---- Moteur : frottements et pompage -----------------------------------------------------------------------------------------------

    public static void FrictionM1()
    {
        double[] rpm = [2000, 9000], cm = [5.4333, 24.45], fmep = [1.30709, 2.93986], tf = [43.624, 98.117];
        for (int i = 0; i < 2; i++)
        {
            Near(2 * .0815 * rpm[i] / 60, cm[i], 1e-3, "M1 c_m de référence");
            Near(Fmep(1, .05, .0012, 81.5, rpm[i]), fmep[i], 1e-4, "M1 FMEP de référence");
            Near(Torque(fmep[i], 4.194), tf[i], .01, "M1 T_f de référence");
            Near(Api.Number("EngineFriction", "FrictionTorque", "prompt 04", 1.0, .05, .0012, 81.5, 4.194, rpm[i]), tf[i], .01, $"M1 T_f à {rpm[i]} tr/min");
        }
    }

    public static void FrictionM2()
    {
        Near(Torque(.8, 4.194), 26.700, .01, "M2 T_p de référence");
        Near(Api.Number("EngineFriction", "PumpingTorque", "prompt 04", .8, 4.194, 9000), 26.700, .01, "M2 T_p");
    }

    public static void FrictionM3(string packagesDirectory)
    {
        double te = 420, tf = Torque(Fmep(1, .05, .0012, 81.5, 6000), 4.194);
        Near(1 * (te + tf) * 1 - tf, te, 1e-3, "M3 T = T_e de référence");
        Near(Api.Number("EngineFriction", "NetTorque", "prompt 04", 1.0, te, tf, 26.7, 1.0, 1.0), te, 1e-3, "M3 charge 1, p = p_ref");
        NoBlockBitwise(packagesDirectory, "EngineFriction");
    }

    public static void FrictionM4()
    {
        double tf = Torque(Fmep(1, .05, .0012, 81.5, 9000), 4.194), tp = Torque(.8, 4.194);
        Near(-(tf + tp), -124.817, .01, "M4 de référence");
        Near(Api.Number("EngineFriction", "CutTorque", "prompt 04", tf, tp), -124.817, .01, "M4 combustion coupée");
    }

    public static void FrictionManifest(string packagesDirectory) => BlockLoads(packagesDirectory, "test_moteur_friction", "EngineFriction");

    // ---- Moteur : wastegate ------------------------------------------------------------------------------------------------------------

    private static double Target(double pRef, double dp, bool active, double available, double boostLoad) =>
        1 + (Math.Min(pRef + dp * (active ? 1 : 0), available) - 1) * boostLoad;

    public static void WastegateT1()
    {
        double[][] curve = [[4000, 1.2], [9000, 1.6]];
        (double rpm, bool active, double expected)[] cases = [(4000, false, 1.2), (9000, false, 1.5), (4000, true, 1.2), (9000, true, 1.6)];
        foreach ((double rpm, bool active, double expected) in cases)
        {
            double available = rpm == 4000 ? 1.2 : 1.6;
            Near(Target(1.5, .15, active, available, 1), expected, 1e-9, $"T1 de référence à {rpm}");
            Near(Api.Number("TurboWastegate", "TargetPressure", "prompt 05", 1.5, .15, active, curve, rpm, 1.0), expected, 1e-6, $"T1 cible à {rpm} tr/min, actif {active}");
        }
    }

    public static void WastegateT2()
    {
        Near(1 - Math.Exp(-.0005 / .3), .0016653, 1e-7, "T2 de référence");
        Near(Api.Number("TurboWastegate", "StepFraction", "prompt 05", .0005, .3), .0016653, 1e-7, "T2 fraction d'un pas");
    }

    public static void WastegateManifest(string packagesDirectory) => BlockLoads(packagesDirectory, "test_moteur_turbo_p2p", "Wastegate");

    // ---- Moteur : push-to-pass ---------------------------------------------------------------------------------------------------------

    private static object Pass(double total, double maxActivation, double cooldown)
    {
        object state = Api.Create("PushToPassState", "prompt 05", total, maxActivation, cooldown);
        Api.Invoke(state, "Reset", "prompt 05");
        return state;
    }

    private static void Press(object state, bool pressed, double dt) => Api.Invoke(state, "Update", "prompt 05", pressed, dt);
    private static bool IsActive(object state) => (bool)Api.Get(state, "Active", "prompt 05");

    public static void PushToPassP1()
    {
        object state = Pass(200, 0, 0);
        const double dt = .0005;
        Press(state, true, dt);
        for (int i = 1; i < 20000; i++) Press(state, false, dt);
        Near(System.Convert.ToDouble(Api.Get(state, "RemainingSeconds", "prompt 05")), 190, 1e-6, "P1 quota restant après 10 s actives");
    }

    public static void PushToPassP2()
    {
        object state = Pass(.5, 0, 0);
        Press(state, true, 0);
        Require(IsActive(state), "P2 : activation refusée alors que le quota est plein");
        Press(state, false, .25);
        Press(state, false, .25);
        Require(!IsActive(state) && System.Convert.ToDouble(Api.Get(state, "RemainingSeconds", "prompt 05")) == 0, "P2 : désactivation automatique à R = 0 attendue, R = 0 exactement");
        Press(state, true, 0);
        Require(!IsActive(state), "P2 : activation acceptée avec R = 0");
    }

    public static void PushToPassP3()
    {
        object state = Pass(200, 0, 1);
        Press(state, true, 0);
        Press(state, true, 0);
        Require(!IsActive(state), "P3 : le second front doit désactiver");
        Near(System.Convert.ToDouble(Api.Get(state, "CooldownSeconds", "prompt 05")), 1, 1e-12, "P3 délai armé à la désactivation");
        Press(state, false, .25);
        Press(state, false, .25);
        Press(state, true, 0);
        Require(!IsActive(state), "P3 : réactivation acceptée à 0,5 s");
        Press(state, false, .25);
        Press(state, false, .25);
        Press(state, true, 0);
        Require(IsActive(state), "P3 : réactivation refusée à 1,0 s");
    }

    public static void PushToPassManifest(string packagesDirectory) => BlockLoads(packagesDirectory, "test_moteur_turbo_p2p", "PushToPass");

    // ---- Hybride -----------------------------------------------------------------------------------------------------------------------

    private static (double T, double DE) HybridRef(double rpm, double load, double regen, bool deploy, double energy, double capacity, double dt)
    {
        double omega = rpm * 2 * Math.PI / 60, tMax = 100;
        double torque, delta;
        if (deploy && energy > 0)
        {
            torque = Math.Min(tMax, 1000 * 45 / Math.Max(omega, 1)) * load;
            delta = -torque * omega * dt / .9;
        }
        else
        {
            torque = -Math.Min(tMax, 1000 * 45 / Math.Max(omega, 1)) * regen;
            delta = .85 * Math.Abs(torque) * omega * dt;
        }
        double target = energy + delta;
        if (target < 0 || target > capacity)
        {
            double bound = target < 0 ? 0 : capacity, scale = delta == 0 ? 0 : (bound - energy) / delta;
            torque *= scale;
            delta *= scale;
        }
        return (torque, delta);
    }

    private static (double T, double DE) Hybrid(double rpm, double load, double regen, bool deploy, double energy, double dt = .0005) =>
        Api.Pair("HybridMotor", "Step", "prompt 06", 100.0, 45.0, 45.0, 100000.0, .9, .85, rpm, load, regen, deploy, energy, dt);

    public static void HybridH1()
    {
        Near(11000 * 2 * Math.PI / 60, 1151.917, 1e-3, "H1 ω de référence");
        (double t, double de) = HybridRef(11000, 1, 0, true, 50000, 100000, .0005);
        Near(t, 39.0653, 1e-3, "H1 T_mgu de référence");
        Near(de, -25.000, 1e-3, "H1 ΔE de référence");
        (double tm, double dm) = Hybrid(11000, 1, 0, true, 50000);
        Near(tm, 39.0653, 1e-3, "H1 T_mgu");
        Near(dm, -25.000, 1e-3, "H1 ΔE");
    }

    public static void HybridH2()
    {
        (double t, double de) = HybridRef(6000, 0, 1, false, 50000, 100000, .0005);
        Near(t, -71.6197, 1e-3, "H2 T_mgu de référence");
        Near(de, 19.125, 1e-3, "H2 ΔE de référence");
        (double tm, double dm) = Hybrid(6000, 0, 1, false, 50000);
        Near(tm, -71.6197, 1e-3, "H2 T_mgu");
        Near(dm, 19.125, 1e-3, "H2 ΔE");
    }

    public static void HybridH3()
    {
        (double t, double de) = HybridRef(11000, 1, 0, true, 10, 100000, .0005);
        Near(t, 15.6261, 1e-3, "H3 T_mgu de référence");
        Near(de, -10, 1e-9, "H3 ΔE de référence");
        (double tm, double dm) = Hybrid(11000, 1, 0, true, 10);
        Near(tm, 15.6261, 1e-3, "H3 T_mgu");
        Require(10 + dm == 0, $"H3 : E doit valoir 0 exactement ({10 + dm:G9})");
    }

    public static void HybridH4()
    {
        (double tm, double dm) = Hybrid(6000, 0, 1, false, 100000);
        Require(tm == 0 && dm == 0, $"H4 : couple {tm:G9} N·m, ΔE {dm:G9} J à batterie pleine");
    }

    public static void HybridH5()
    {
        const double dt = .0005, capacity = 100000;
        double energy = 50000, deployed = 0, recovered = 0, e0 = energy, expected = e0, lossDeploy = 0, lossRegen = 0;
        for (int i = 0; i < 40000; i++)
        {
            bool deploy = i < 20000;
            double rpm = 9000, omega = rpm * 2 * Math.PI / 60;
            (double t, double de) = Hybrid(rpm, 1, deploy ? 0 : 1, deploy, energy, dt);
            double mechanical = Math.Abs(t) * omega * dt;
            if (deploy) { deployed += mechanical; lossDeploy += -de - mechanical; }
            else { recovered += mechanical; lossRegen += mechanical + 0 - de; }
            energy += de;
            Require(energy >= -1e-9 && energy <= capacity + 1e-9, "H5 : E hors [0, E_max]");
        }
        expected = e0 - deployed - lossDeploy + recovered - lossRegen;
        Near(energy, expected, 1e-6 * Math.Max(1, Math.Abs(expected)), "H5 bilan d'énergie (déploiement puis récupération, 20 s)");
        Require(deployed > 0 && recovered > 0, "H5 : le cycle doit déployer puis récupérer");
    }

    public static void HybridH6(string packagesDirectory) => NoBlockBitwise(packagesDirectory, "Hybrid");

    public static void HybridManifest(string packagesDirectory) => BlockLoads(packagesDirectory, "test_hybride", "Hybrid");

    // ---- Freins : friction et thermique ------------------------------------------------------------------------------------------------

    private static double Derivative(double mass, double c, double area, double h0, double k, double eps, double speed, double temp, double ambient, double heat, double fraction)
    {
        double h = h0 + k * Math.Pow(speed, .8);
        double radiation = eps * Sigma * area * (Math.Pow(temp + 273.15, 4) - Math.Pow(ambient + 273.15, 4));
        return (heat * fraction - h * area * (temp - ambient) - radiation) / (mass * c);
    }

    public static void BrakeB1()
    {
        double h = 10 + 8 * Math.Pow(50, .8), convection = h * .25 * 480, radiation = .6 * Sigma * .25 * (Math.Pow(773.15, 4) - Math.Pow(293.15, 4));
        double derivative = Derivative(7, 460, .25, 10, 8, .6, 50, 500, 20, 200000, .9);
        Near(h, 192.922, 1e-3, "B1 h de référence");
        Near(convection, 23150.64, 1e-1, "B1 convection de référence");
        Near(radiation, 2976.18, 1e-1, "B1 rayonnement de référence");
        Near(derivative, 47.7867, 1e-3, "B1 dT/dt de référence");
        Near(Api.Number("BrakeThermal", "DiscDerivative", "prompt 07", 7.0, 460.0, .25, 10.0, 8.0, .6, 50.0, 500.0, 20.0, 200000.0, .9), 47.7867, 1e-3, "B1 dT/dt");
    }

    public static void BrakeB2()
    {
        double[][] curve = [[100, .30], [400, .45], [650, .45], [900, .25]];
        double[] temps = [50, 250, 500, 775, 1000], expected = [2000, 2500, 3000, 2333.333, 1666.667];
        for (int i = 0; i < temps.Length; i++)
        {
            double mu = temps[i] <= 100 ? .30 : temps[i] >= 900 ? .25 : 0;
            if (mu == 0)
            {
                int j = 0;
                while (curve[j + 1][0] < temps[i]) j++;
                mu = curve[j][1] + (curve[j + 1][1] - curve[j][1]) * (temps[i] - curve[j][0]) / (curve[j + 1][0] - curve[j][0]);
            }
            Near(3000 * mu / .45, expected[i], 1e-2, $"B2 de référence à {temps[i]} °C");
            Near(Api.Number("BrakeThermal", "FrictionTorque", "prompt 07", 3000.0, curve, .45, temps[i], 1.0), expected[i], 1e-2, $"B2 couple à {temps[i]} °C");
        }
    }

    public static void BrakeB3(string packagesDirectory) => NoBlockBitwise(packagesDirectory, "BrakeThermal");

    public static void BrakeB4()
    {
        const double dt = .01;
        double Cool(double speed, bool production)
        {
            double temp = 500;
            for (int i = 0; i < 3000; i++)
            {
                if (production)
                    temp = Api.Number("BrakeThermal", "StepTemperature", "prompt 07", temp, 20.0, 0.0, speed, dt, 7.0, 460.0, .25, 10.0, 8.0, .6, .9, 1200.0);
                else
                    temp = Math.Max(20, temp + Derivative(7, 460, .25, 10, 8, .6, speed, temp, 20, 0, .9) * dt);
                Require(temp >= 20 - 1e-9, $"B4 : T_d {temp:G9} sous T_a");
            }
            return temp;
        }
        Require(Cool(50, false) < Cool(0, false), "B4 de référence : le refroidissement à 50 m/s doit être plus rapide");
        Require(Cool(50, true) < Cool(0, true), "B4 : le refroidissement à 50 m/s doit être plus rapide qu'à l'arrêt");
    }

    public static void BrakeManifest(string packagesDirectory) => BlockLoads(packagesDirectory, "test_freins_thermique", "BrakeThermal");
}
