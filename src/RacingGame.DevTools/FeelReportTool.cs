using System.Text;
using RacingGame.Harness;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--feel-report [--vehicle id] [--only préfixe[,préfixe]] [--serial] [--json fichier] [--compare précédent.json] [--strict] [--vehicles dossier]</c> : mesure
/// en headless le ressenti des voitures (<see cref="FeelReport"/>) et le compare à des bandes cibles. Tableau Markdown sur la sortie standard, JSON facultatif.
/// Code de retour 0 même hors bande ; avec <c>--strict</c>, 1 s'il reste une mesure hors bande, non atteinte ou non mesurée. <c>--only</c> ne mesure que les lignes dont
/// l'identifiant commence par un préfixe ; les voitures se mesurent en parallèle (simulateurs indépendants), sauf <c>--serial</c>. Le coût du pas (<c>STEP_US</c>) se mesure
/// ensuite, une voiture après l'autre, sans autre charge, sur une ligne « ~ » (jamais dans le JSON ni la comparaison) ; il n'est mesuré que si <c>--only</c> est absent ou le cite.
/// </summary>
internal static class FeelReportTool
{
    public const string Flag = "--feel-report";
    public const string Usage = "         RacingGame.DevTools --feel-report [--vehicle id] [--only préfixe[,préfixe]] [--serial] [--json fichier.json] [--compare précédent.json] [--strict] [--vehicles dossier]";

    public static int Run(string[] args)
    {
        string? vehicle = null, json = null, compare = null, packages = null;
        bool strict = false, serial = false;
        List<string> only = [];
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case Flag: break;
                case "--strict": strict = true; break;
                case "--serial": serial = true; break;
                case "--only" when i + 1 < args.Length: only.AddRange(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)); break;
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

        string[] ids = vehicle is null ? [.. known] : [vehicle];
        IReadOnlyCollection<string>? filter = only.Count > 0 ? only : null;
        if (filter is not null && !FeelReport.Catalog.Any(item => FeelReport.Matches(filter, item.Id)) && !FeelReport.Matches(filter, "STEP_US"))
        {
            Console.Error.WriteLine($"Aucune mesure ne commence par « {string.Join(", ", filter)} ».");
            return 2;
        }
        Console.Error.WriteLine($"Mesure du ressenti : {string.Join(", ", ids)} ({FeelReport.Hz} Hz{(serial || ids.Length == 1 ? "" : ", voitures en parallèle")}{(filter is null ? "" : ", seulement " + string.Join(", ", filter))})...");
        FeelReport.VehicleResult[] measured = new FeelReport.VehicleResult[ids.Length];
        try
        {
            if (serial || ids.Length == 1)
                for (int i = 0; i < ids.Length; i++) measured[i] = FeelReport.Measure(ids[i], packages, filter);
            else
                Parallel.For(0, ids.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(ids.Length, Environment.ProcessorCount) }, i => measured[i] = FeelReport.Measure(ids[i], packages, filter));
        }
        catch (AggregateException ex)
        {
            Console.Error.WriteLine($"Mesure interrompue : {ex.GetBaseException().Message}");
            return 2;
        }
        // Coût du pas : seul sur la machine, une voiture après l'autre.
        List<FeelReport.VehicleResult> vehicles = [];
        for (int i = 0; i < ids.Length; i++)
        {
            bool stepCost = FeelReport.Matches(filter, "STEP_US");
            vehicles.Add(stepCost ? measured[i] with { MachineLines = [FeelReport.MeasureStepCost(ids[i], packages)] } : measured[i]);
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
