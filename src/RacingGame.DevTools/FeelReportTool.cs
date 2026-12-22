using System.Text;
using RacingGame.Harness;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--feel-report [--vehicle id] [--json fichier] [--compare précédent.json] [--strict] [--vehicles dossier]</c> : mesure en headless le ressenti
/// des voitures (<see cref="FeelReport"/>) et le compare à des bandes cibles. Tableau Markdown sur la sortie standard, JSON facultatif.
/// Code de retour 0 même hors bande ; avec <c>--strict</c>, 1 s'il reste une mesure hors bande ou non mesurée.
/// </summary>
internal static class FeelReportTool
{
    public const string Flag = "--feel-report";
    public const string Usage = "         RacingGame.DevTools --feel-report [--vehicle id] [--json fichier.json] [--compare précédent.json] [--strict] [--vehicles dossier]";

    public static int Run(string[] args)
    {
        string? vehicle = null, json = null, compare = null, packages = null;
        bool strict = false;
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case Flag: break;
                case "--strict": strict = true; break;
                case "--vehicle" when vehicle is null && i + 1 < args.Length: vehicle = args[++i]; break;
                case "--json" when json is null && i + 1 < args.Length: json = args[++i]; break;
                case "--compare" when compare is null && i + 1 < args.Length: compare = args[++i]; break;
                case "--vehicles" when packages is null && i + 1 < args.Length: packages = args[++i]; break;
                default:
                    Console.Error.WriteLine($"Argument inattendu « {args[i]} ».\n{Usage}");
                    return 2;
            }
        }
        packages ??= DevToolsOptions.DefaultPackagesDirectory();
        if (!Directory.Exists(packages))
        {
            Console.Error.WriteLine($"Dossier des manifestes introuvable : {packages}. Indiquez-le avec --vehicles.");
            return 2;
        }
        IReadOnlyList<string> known = CalibrationTargets.VehiclesWithTargets();
        if (vehicle is not null && !known.Contains(vehicle, StringComparer.Ordinal))
        {
            Console.Error.WriteLine($"Véhicule inconnu : « {vehicle} » (attendu : {string.Join(", ", known)}).");
            return 2;
        }
        FeelReport.Result? before = null;
        if (compare is not null)
        {
            if (!File.Exists(compare))
            {
                Console.Error.WriteLine($"Relevé à comparer introuvable : {compare}.");
                return 2;
            }
            before = FeelReport.FromJson(File.ReadAllText(compare));
        }

        List<FeelReport.VehicleResult> vehicles = [];
        foreach (string id in vehicle is null ? known : [vehicle])
        {
            Console.Error.WriteLine($"Mesure du ressenti : {id} ({FeelReport.Hz} Hz)...");
            vehicles.Add(FeelReport.Measure(id, packages));
        }
        FeelReport.Result result = new(vehicles);
        Console.WriteLine(before is { } previous ? FeelReport.MarkdownCompare(previous, result) : FeelReport.Markdown(result));
        if (json is not null)
        {
            if (Path.GetDirectoryName(Path.GetFullPath(json)) is { Length: > 0 } directory) Directory.CreateDirectory(directory);
            File.WriteAllText(json, FeelReport.ToJson(result), new UTF8Encoding(false));
            Console.Error.WriteLine($"Relevé écrit : {json}");
        }
        Console.Error.WriteLine($"Lignes hors bande ou non mesurées : {result.Failing}.");
        return strict && result.Failing > 0 ? 1 : 0;
    }
}
