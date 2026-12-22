using System.Diagnostics;
using System.Globalization;
using RacingGame.AI.Limit;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Contracts;
using RacingGame.Race.Server;
using RacingGame.Session;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--ai-envelopes</c> (plan 143, prompt 02) : mesure l'enveloppe de chaque véhicule et de chaque gomme, l'écrit dans
/// <c>content/vehicles/&lt;véhicule&gt;/ai/&lt;gomme&gt;.envelope.json</c> et la relit. <c>--mass-range</c> mesure aussi à 97 % et 101 % de la masse et
/// donne l'écart sur la limite latérale et le freinage.
/// </summary>
internal static class AiEnvelopesTool
{
    public const string Flag = "--ai-envelopes";
    public const string Usage = "         RacingGame.DevTools --ai-envelopes [--content <dossier content>] [--vehicle <id>] [--threads N] [--mass-range] [--no-write]";

    public static int Run(string[] args)
    {
        string? content = Option(args, "--content") ?? FindContent();
        if (content is null || !Directory.Exists(Path.Combine(content, "vehicles"))) { Console.Error.WriteLine($"Dossier content introuvable.\n{Usage}"); return 2; }
        string? only = Option(args, "--vehicle");
        int threads = int.TryParse(Option(args, "--threads"), CultureInfo.InvariantCulture, out int n) && n > 0 ? n : 0;
        bool massRange = args.Contains("--mass-range"), write = !args.Contains("--no-write");
        string vehicles = Path.Combine(content, "vehicles");
        string[] ids = Directory.GetDirectories(vehicles).Select(Path.GetFileName).OfType<string>()
            .Where(id => File.Exists(Path.Combine(vehicles, id, "vehicle.json")) && (only is null || id == only)).Order(StringComparer.Ordinal).ToArray();
        if (ids.Length == 0) { Console.Error.WriteLine("Aucun véhicule à traiter."); return 2; }

        Stopwatch total = Stopwatch.StartNew();
        int written = 0, failed = 0;
        foreach (string id in ids)
        {
            string vehicleJson = Path.Combine(vehicles, id, "vehicle.json");
            try
            {
                VehiclePackageDefinition package = VehicleConfigLoader.LoadPackage(vehicleJson);
                VehicleConfiguration configuration = package.Physics;
                string physicsHash = LimitFingerprint.Physics(vehicleJson);
                string signature = PhysicsModelSignature.Build([new PhysicsModelCar(id, PhysicsModelConfiguration.RevisionOf(configuration))]);
                foreach (TireCompoundOption option in configuration.TireCompoundOptions)
                {
                    VehicleSpecs specs = configuration.ToVehicleSpecs(null, null, option.Name);
                    Stopwatch watch = Stopwatch.StartNew();
                    LimitEnvelopeData data = LimitEnvelopeProbe.Measure(specs, maxThreads: threads).Data;
                    double seconds = watch.Elapsed.TotalSeconds;
                    LimitEnvelopeRecord record = new()
                    {
                        ProbeRevision = LimitRevisions.Current.Probe, VehicleId = id, Compound = option.Name, MassKg = specs.MassKg,
                        PhysicsHash = physicsHash, ModelSignature = signature, Data = data,
                    };
                    string path = LimitEnvelopeFile.PathFor(vehicles, id, option.Name);
                    string status = "non écrit";
                    if (write)
                    {
                        LimitEnvelopeFile.Save(path, record);
                        LimitEnvelopeRecord back = LimitEnvelopeFile.Load(path);
                        bool same = LimitFingerprint.Envelope(back.Data) == LimitFingerprint.Envelope(data) && back.IsUsableFor(physicsHash, signature, option.Name, specs.MassKg);
                        status = same ? "écrit, relu" : "ÉCHEC DE RELECTURE";
                        if (same) written++; else failed++;
                    }
                    Console.WriteLine(Format($"{id} {option.Name} masse {specs.MassKg:F1} kg vmax {data.MaxSpeedMps * 3.6f:F0} km/h empreinte {LimitFingerprint.Envelope(data)[..12]} {status} {seconds:F1} s ({(threads > 0 ? threads + " fils" : "tous les coeurs")})"));
                    if (massRange && option.Name == configuration.DefaultTireCompound) MassRange(configuration, option.Name, specs, data, threads, float.TryParse(Option(args, "--low"), CultureInfo.InvariantCulture, out float l) ? l : .97f);
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException)
            { Console.WriteLine($"{id} échec ({ex.Message})"); failed++; }
        }
        Console.WriteLine(Format($"Total : {written} enveloppe(s) écrite(s), {failed} échec(s), en {total.Elapsed.TotalSeconds:F0} s"));
        return failed == 0 ? 0 : 1;
    }

    /// <summary>Mesure à 97 % et 101 % de la masse, par le carburant, et donne l'écart relatif médian et maximal.</summary>
    private static void MassRange(VehicleConfiguration configuration, string compound, VehicleSpecs reference, LimitEnvelopeData referenceData, int threads, float low97)
    {
        if (configuration.FuelCapacityKg <= 0f) { Console.WriteLine("  plage de masse : pas de carburant, non mesurable"); return; }
        float baseFuel = reference.FuelLoadKg, baseDriver = reference.DriverMassKg;
        // Le carburant d'abord (au moins 3 kg : un réservoir vide coupe le moteur), le reste par la masse du pilote.
        VehicleSpecs At(float share)
        {
            float delta = (share - 1f) * reference.MassKg, fuel = Math.Clamp(baseFuel + delta, 3f, configuration.FuelCapacityKg), rest = delta - (fuel - baseFuel);
            return configuration.ToVehicleSpecs(fuel, Math.Clamp(baseDriver + rest, VehicleConfiguration.MinimumDriverMassKg, VehicleConfiguration.MaximumDriverMassKg), compound);
        }
        VehicleSpecs low = At(low97), high = At(1.01f);
        foreach (VehicleSpecs car in new[] { low, high })
        {
            LimitEnvelopeData measured = LimitEnvelopeProbe.Measure(car, maxThreads: threads).Data;
            foreach ((string name, float[] promised, float[] real) in new[] { ("LateralMps2", referenceData.LateralMps2, measured.LateralMps2), ("BrakeMps2", referenceData.BrakeMps2, measured.BrakeMps2) })
            {
                // Écart signé de l'enveloppe livrée (100 %) à la voiture : positif = l'enveloppe promet plus. Valeurs au-dessus de 1 m/s2 seulement.
                double[] signed = [.. promised.Zip(real).Where(p => MathF.Abs(p.First) > 1f && MathF.Abs(p.Second) > 1f).Select(p => (double)(p.First - p.Second) / Math.Abs(p.Second)).Order()];
                double[] absolute = [.. signed.Select(Math.Abs).Order()];
                Console.WriteLine(Format($"  voiture à {car.MassKg / reference.MassKg:P1} ({car.MassKg:F0} kg) {name} : |écart| médian {absolute[absolute.Length / 2]:P2} ; signé médian {signed[signed.Length / 2]:P2}, surestimation p90 {signed[(int)(signed.Length * .9)]:P2}, max {signed[^1]:P2} ({signed.Length} valeurs)"));
            }
        }
    }

    private static string Format(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);

    private static string? Option(string[] args, string name)
    {
        int at = Array.IndexOf(args, name);
        return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
    }

    private static string? FindContent()
    {
        foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            for (DirectoryInfo? dir = new(start); dir is not null; dir = dir.Parent)
            {
                string candidate = Path.Combine(dir.FullName, "content");
                if (Directory.Exists(Path.Combine(candidate, "vehicles"))) return candidate;
            }
        return null;
    }
}
