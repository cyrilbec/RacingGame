using System.Globalization;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Components.Brakes;
using RacingGame.Physics.Components.Drivetrain;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Plan 112, prompt 09 : bancs virtuels du groupe motopropulseur (essais G1 à G6, H, B1 à B3, D1 de
/// <c>docs/plans/112-groupe-motopropulseur/contrat-calibrage-gmp.md</c>). Chaque banc isole son sous-système (moteur seul, transmission
/// à couple imposé, roue freinée seule, intégration thermique du disque), est déterministe, imprime la grandeur identifiée face à sa cible
/// et n'asserte rien d'une voiture complète : seule une mesure non finie échoue. Cibles issues du manifeste du véhicule
/// (<c>SPECIFICATIONS.md</c> et <c>sources.md</c> pour leur source). Lancement : <c>RG_ONLY=calibrage groupe motopropulseur</c>.
/// </summary>
internal static class PowertrainBench
{
    private static readonly CultureInfo C = CultureInfo.InvariantCulture;
    private const float RpmToRad = 2f * MathF.PI / 60f;

    internal static void Register(Action<string, Action> run, Func<string, VehicleConfiguration> load, IEnumerable<string> vehicles)
    {
        foreach (string id in vehicles)
            run($"calibrage groupe motopropulseur : {id} : bancs G1-G6, H, B1-B3, D1 (sortie résumée, mesures finies)", () => Report(id, load(id)));
    }

    /// <summary>Exécute tous les bancs d'une voiture, imprime une ligne par essai et échoue sur une mesure non finie.</summary>
    internal static void Report(string vehicle, VehicleConfiguration configuration)
    {
        VehicleSpecs specs = configuration.ToVehicleSpecs();
        List<string> lines = [];
        List<double> values = [];
        void Line(string id, string text, params double[] measured)
        {
            lines.Add(string.Create(C, $"  {id,-3} {text}"));
            values.AddRange(measured);
        }

        EngineBench(specs, Line);
        TransmissionBench(specs, Line);
        HybridBench(specs, Line);
        BrakeBench(specs, Line);
        Line("D1", "couple au volant à l'arrêt : sans modèle d'assistance dans le solveur (E7 du plan 107), pas de mesure");

        Console.WriteLine($"[groupe motopropulseur] {vehicle}");
        foreach (string line in lines) Console.WriteLine(line);
        if (values.Any(v => !double.IsFinite(v))) throw new InvalidOperationException($"{vehicle} : mesure non finie dans les bancs du groupe motopropulseur");
    }

    private delegate void Emit(string id, string text, params double[] measured);

    private static void EngineBench(VehicleSpecs specs, Emit line)
    {
        EngineTorquePoint[] curve = specs.EngineTorqueCurveNm ?? [];
        // G1 : pleine charge stabilisée, couple et puissance de la courbe (régime fixé, sans transitoire).
        (double power, double powerRpm, double torque, double torqueRpm) = (0, 0, 0, 0);
        for (float rpm = specs.EngineIdleRpm; rpm <= specs.EngineRedlineRpm; rpm += 100f)
        {
            double t = PowertrainModel.EvaluateTorque(in specs, rpm), p = t * rpm * RpmToRad / 1000d;
            if (p > power) (power, powerRpm) = (p, rpm);
            if (t > torque) (torque, torqueRpm) = (t, rpm);
        }
        double target = specs.Turbo.MaximumPowerKw;
        line("G1", $"pleine charge : couple max {torque:F0} N·m à {torqueRpm:F0} tr/min, puissance max {power:F0} kW à {powerRpm:F0} tr/min, " +
            (target > 0 ? $"cible plafond {target:F0} kW (écart {power - target:+0.0;-0.0} kW)" : "sans plafond de puissance déclaré") + $", {curve.Length} points", torque, power);

        // G2 : combustion coupée, trois régimes, T_f et T_p du bloc friction (formules du contrat moteur).
        if (specs.EngineFriction is { } f)
        {
            float low = specs.EngineIdleRpm, high = specs.EngineRedlineRpm, mid = .5f * (low + high);
            string parts = "";
            List<double> measured = [];
            foreach (float rpm in new[] { low, mid, high })
            {
                float perBar = 1e5f * f.DisplacementLiters * 1e-3f / (4f * MathF.PI);
                float cm = 2f * f.StrokeMm * 1e-3f * rpm / 60f;
                float fmep = f.FmepConstantBar + f.FmepPerPistonSpeedBar * cm + f.FmepPerPistonSpeedSquaredBar * cm * cm;
                double tf = fmep * perBar, tp = f.PmepClosedThrottleBar * perBar, te = PowertrainModel.EvaluateTorque(in specs, rpm);
                parts += $" | {rpm:F0} tr/min : T_f {tf:F1}, T_p {tp:F1} N·m, T_f/T_e {tf / Math.Max(1d, te):P0}";
                measured.AddRange([tf, tp]);
            }
            line("G2", "frottements et pompage" + parts + " (cible : T_f/T_e entre 5 et 35 % selon Heywood, ch. 13)", [.. measured]);
        }
        else line("G2", "frottements : bloc engine.friction absent, modèle historique (frein moteur " +
            $"{(specs.EngineDynamics ?? new EngineDynamicsSpecs()).EngineBrakeNmAtIdle:F0}-{(specs.EngineDynamics ?? new EngineDynamicsSpecs()).EngineBrakeNmAtRedline:F0} N·m)");

        // G3 : montée en régime au point mort, I·dω/dt = T_e - T_f (couple net moyen entre ralenti et rupteur).
        double inertia = (specs.EngineDynamics ?? new EngineDynamicsSpecs()).InertiaKgM2, mean = 0;
        int n = 0;
        for (float rpm = specs.EngineIdleRpm; rpm <= specs.EngineRedlineRpm; rpm += 100f, n++) mean += PowertrainModel.EvaluateTorque(in specs, rpm);
        mean /= Math.Max(1, n);
        double seconds = inertia * (specs.EngineRedlineRpm - specs.EngineIdleRpm) * RpmToRad / Math.Max(1d, mean);
        line("G3", $"montée en régime au point mort : I {inertia:F2} kg·m², couple moyen {mean:F0} N·m, ralenti à rupteur en {seconds:F2} s (cible : 0,15-1,5 s, estimation par architecture)", inertia, seconds);

        // G4 : turbo, pression cible par régime (échelon de gaz) et push-to-pass.
        if (specs.Wastegate is { } gate)
        {
            double[][] bounds = [.. gate.AvailableBoostCurve.Select(p => new double[] { p.EngineRpm, p.AbsoluteBar })];
            double dp = specs.PushToPass?.BoostIncreaseBar ?? 0;
            string parts = "";
            List<double> measured = [];
            foreach (float rpm in new[] { specs.EngineIdleRpm, .5f * (specs.EngineIdleRpm + specs.EngineRedlineRpm), specs.EngineRedlineRpm })
            {
                double p = TurboWastegate.TargetPressure(gate.AbsoluteBar, 0, false, bounds, rpm, 1), pp = TurboWastegate.TargetPressure(gate.AbsoluteBar, dp, true, bounds, rpm, 1);
                parts += $" | {rpm:F0} tr/min : {p:F2} bar, push-to-pass {pp:F2} bar";
                measured.AddRange([p, pp]);
            }
            line("G4", $"suralimentation pleine charge, p_ref {gate.AbsoluteBar:F2} bar, Δp {dp:F2} bar" + parts + " (cible : p_ref du règlement)", [.. measured]);
        }
        else line("G4", $"suralimentation : bloc wastegate absent (pression max historique {specs.Turbo.MaximumBoostAbsoluteBar:F2} bar)");
    }

    private static void TransmissionBench(VehicleSpecs specs, Emit line)
    {
        float[] gears = specs.ForwardGearRatios ?? [];
        float radius = specs.WheelRadiusMeters;
        // G5 : vitesse au rupteur par rapport (règlement, fiche d'homologation).
        string speeds = string.Join(", ", gears.Select((g, i) => string.Create(C, $"{i + 1}:{specs.EngineRedlineRpm * RpmToRad * radius / (g * specs.FinalDriveRatio) * 3.6f:F0}")));
        double top = gears.Length > 0 ? specs.EngineRedlineRpm * RpmToRad * radius / (gears[^1] * specs.FinalDriveRatio) * 3.6 : 0;
        line("G5", $"vitesse au rupteur (km/h) par rapport : {speeds} (cible : Vmax de A2 ≥ rapport le plus long, ici {top:F0} km/h)", top);

        // G6 : couple d'entrée imposé, effort aux roues ; rendement du manifeste (0,88 par défaut du modèle).
        double eta = specs.DrivetrainEfficiency ?? .88f, input = 500d;
        double wheel = gears.Length > 0 ? input * gears[0] * specs.FinalDriveRatio * eta : 0;
        line("G6", $"transmission à couple imposé : rendement {eta:F3} (cible : 0,88-0,95 selon la boîte), 500 N·m en 1re -> {wheel:F0} N·m aux roues, {(radius > 0 ? wheel / radius : 0):F0} N de poussée, pertes {input * gears.FirstOrDefault() * specs.FinalDriveRatio * (1 - eta):F0} N·m", eta, wheel);
    }

    private static void HybridBench(VehicleSpecs specs, Emit line)
    {
        if (specs.Hybrid is not { } h)
        {
            line("H", "hybride : bloc absent (voiture thermique pure)");
            return;
        }
        // H1-H5 : déploiement pleine puissance jusqu'à vidange, puis récupération au maximum, intégrés à 100 Hz.
        double energy = h.InitialChargeFraction * h.StorageCapacityKj * 1e3, capacity = h.StorageCapacityKj * 1e3, dt = .01;
        double rpm = .5 * (specs.EngineIdleRpm + specs.EngineRedlineRpm), omega = rpm * RpmToRad;
        double torque = Math.Min(h.MotorMaxTorqueNm, h.MotorMaxPowerKw * 1000 / omega), deployKw = torque * omega / 1000;
        double t = 0;
        while (energy > 0 && t < 600) { energy -= deployKw * 1000 / h.DeployEfficiency * dt; t += dt; }
        double deploySeconds = t;
        double regenKw = Math.Min(h.RegenMaxPowerKw, deployKw), regenSeconds = regenKw > 0 ? capacity / (regenKw * 1000 * h.RegenEfficiency) : 0;
        line("H", $"énergie à {rpm:F0} tr/min : {torque:F0} N·m / {deployKw:F0} kW, vidange de {capacity / 1000:F0} kJ en {deploySeconds:F1} s, recharge pleine en {regenSeconds:F1} s " +
            $"à {regenKw:F0} kW (η {h.DeployEfficiency:F2}/{h.RegenEfficiency:F2}, part au frein {h.BrakeRegenFraction:P0}) (cible : gain publié en déploiement)", torque, deployKw, deploySeconds, regenSeconds);
    }

    private static void BrakeBench(VehicleSpecs specs, Emit line)
    {
        // B1 : roue freinée seule, couple maximal à froid et décélération limite si le pneu tenait.
        float front = specs.EffectiveFrontBrakeTorqueNm, rear = specs.EffectiveRearBrakeTorqueNm, radius = specs.WheelRadiusMeters;
        double force = radius > 0 ? 2 * (front + rear) / radius : 0, g = force / Math.Max(1f, specs.MassKg) / 9.80665;
        line("B1", $"frein froid : {front:F0} N·m par roue avant, {rear:F0} arrière, effort de freinage {force:F0} N soit {g:F2} g sur {specs.MassKg:F0} kg " +
            "(cible : 2·μ·p·A·r_eff du catalogue, distance de freinage publiée en contrôle)", front, rear, g);

        if (specs.BrakeThermal is not { } thermal)
        {
            line("B2", "friction en température : bloc brakes.thermal absent (μ constant, chemin historique)");
            line("B3", "refroidissement : bloc brakes.thermal absent");
            return;
        }
        BrakeDiscThermalSpecs d = thermal.Front;
        // B2 : μ(T)/μ_nom sur la grille de la courbe.
        string mu = string.Join(", ", d.FrictionCurve.Select(p => string.Create(C, $"{p.TemperatureC:F0}°C:{BrakeThermal.FrictionFactor(d.FrictionCurve, d.NominalFriction, p.TemperatureC):F2}")));
        line("B2", $"μ/μ_nom (μ_nom {d.NominalFriction:F2}) : {mu} (cible : fabricant de plaquettes)", d.NominalFriction);

        // B3 : refroidissement à vitesse constante depuis 600 °C, puis équilibre sous 2 kW, à 40 m/s et 20 °C ambiants.
        double temp = Math.Min(600, d.MaxTemperatureC), step = .01, to300 = double.NaN, equilibrium = 20;
        for (int i = 0; i < 6000; i++)
        {
            temp = BrakeThermal.StepTemperature(temp, 20, 0, 40, step, d.DiscMassKg, d.SpecificHeatJPerKgK, d.CoolingAreaM2, d.ConvectionBaseWPerM2K, d.ConvectionSpeedCoefficient, d.Emissivity, d.HeatToDiscFraction, d.MaxTemperatureC);
            if (double.IsNaN(to300) && temp <= 300) to300 = (i + 1) * step;
        }
        for (int i = 0; i < 60000; i++)
            equilibrium = BrakeThermal.StepTemperature(equilibrium, 20, 2000, 40, step, d.DiscMassKg, d.SpecificHeatJPerKgK, d.CoolingAreaM2, d.ConvectionBaseWPerM2K, d.ConvectionSpeedCoefficient, d.Emissivity, d.HeatToDiscFraction, d.MaxTemperatureC);
        line("B3", $"refroidissement à 40 m/s : 600 -> 300 °C en {(double.IsNaN(to300) ? "plus de 60" : to300.ToString("F1", C))} s, {temp:F0} °C après 60 s, équilibre sous 2 kW {equilibrium:F0} °C " +
            "(cible : température relevée sur un relais, estimation)", temp, equilibrium);
    }
}
