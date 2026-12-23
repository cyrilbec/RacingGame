using System.Globalization;
using System.Text;
using RacingGame.Harness;

namespace RacingGame.DevTools;

/// <summary>
/// <c>--ai-race-report</c> (plans 142 et 144) : lance un scénario de course entre IA (C1 à C5, R1 à R8 de <see cref="IaCourseScenarios"/>) ou une course choisie, et affiche un tableau court.
/// Rien ne tourne sans <c>--scenario</c> ni <c>--race</c> : sans argument, l'outil affiche son aide (une course de 5 tours dure longtemps).
/// </summary>
internal static class AiRaceReportTool
{
    public const string Flag = "--ai-race-report";
    public const string Usage =
        "         RacingGame.DevTools --ai-race-report --scenario <C1..C5|R1..R8> [--trace] [--out <fichier.md>] [--content <dossier content>]\n" +
        "         RacingGame.DevTools --ai-race-report --race [--stage <id>] [--vehicle <id>] [--ai N] [--laps N] [--seed N] [--no-perception] [--trace] [--out <fichier.md>]";

    public static int Run(string[] args)
    {
        string? scenario = Option(args, "--scenario");
        bool race = args.Contains("--race");
        if (scenario is null && !race)
        {
            Console.WriteLine("--ai-race-report : course entre IA (aucune course ne part sans --scenario ou --race).");
            Console.WriteLine(Usage);
            Console.WriteLine($"Scénarios : {string.Join(", ", IaCourseScenarios.ScenarioIds)}. Une course de 5 tours (C1) dure plusieurs minutes ; C2 (premier virage) et C4 sont courts.");
            Console.WriteLine("Défauts de --race : sebring, porsche_992_gt3_cup, 16 IA, 1 tour, graine 1, avec perception.");
            return 0;
        }
        string? content = Option(args, "--content") ?? FindContent();
        if (content is null || !Directory.Exists(Path.Combine(content, "vehicles")) || !Directory.Exists(Path.Combine(content, "stages")))
        { Console.Error.WriteLine($"Dossier content introuvable.\n{Usage}"); return 2; }
        if (scenario is not null && !IaCourseScenarios.ScenarioIds.Contains(scenario, StringComparer.OrdinalIgnoreCase))
        { Console.Error.WriteLine($"Scénario inconnu : {scenario}.\n{Usage}"); return 2; }

        IaCourseScenarios scenarios = new(content);
        IaCourseScenarios.Outcome outcome;
        try
        {
            outcome = scenario is not null ? scenarios.RunScenario(scenario) : scenarios.CourseSeizeIa(
                laps: Int(args, "--laps", 1), seed: (ulong)Int(args, "--seed", 1), avoidance: !args.Contains("--no-perception"), aiCount: Int(args, "--ai", 16),
                stageId: Option(args, "--stage") ?? IaCourseScenarios.DefaultStageId, vehicleId: Option(args, "--vehicle") ?? IaCourseScenarios.DefaultVehicleId);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException or ArgumentException or NotImplementedException)
        { Console.Error.WriteLine($"Scénario impossible : {ex.GetType().Name} : {ex.Message}"); return 1; }

        StringBuilder text = new();
        text.AppendLine($"# {outcome.Id} {outcome.Name}").AppendLine();
        text.AppendLine("| Mesure | Valeur |").AppendLine("|---|---|");
        foreach ((string key, double value) in outcome.Values) text.AppendLine($"| {key} | {value.ToString("0.###", CultureInfo.InvariantCulture)} |");
        text.AppendLine();
        foreach (string line in outcome.Lines) text.AppendLine("- " + line);
        // Les cinq secondes avant chaque contact et chaque perte.
        if (args.Contains("--trace"))
            foreach (IaCourseScenarios.CourseResult run in outcome.Runs)
                foreach (IaCourseScenarios.CourseEvent e in run.Events)
                {
                    text.AppendLine().AppendLine(CultureInfo.InvariantCulture, $"## graine {run.Spec.Seed}, {e.Seconds - run.GreenSeconds:0.00} s : {(e.Other is null ? "perte" : "contact")}").AppendLine();
                    foreach (string before in e.Before) text.AppendLine("    " + before);
                }
        text.AppendLine().AppendLine(outcome.Violations.Count == 0 ? "Invariants : aucun écart." : "Invariants violés : " + string.Join(" ; ", outcome.Violations));
        foreach (string warning in scenarios.Warnings) text.AppendLine("Avertissement : " + warning);
        Console.Write(text);
        if (Option(args, "--out") is { } path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path, text.ToString());
        }
        return outcome.Violations.Count == 0 ? 0 : 1;
    }

    private static int Int(string[] args, string name, int fallback) => int.TryParse(Option(args, name), CultureInfo.InvariantCulture, out int value) && value >= 0 ? value : fallback;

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
                if (Directory.Exists(Path.Combine(candidate, "vehicles")) && Directory.Exists(Path.Combine(candidate, "stages"))) return candidate;
            }
        return null;
    }
}
