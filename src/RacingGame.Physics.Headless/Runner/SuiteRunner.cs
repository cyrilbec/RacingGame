using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Lanceur de la suite. Chaque contrôle tourne dans son propre processus : son verdict ne dépend ni de l'ordre, ni du filtre,
/// ni de la répartition, ni de l'état laissé par un autre contrôle. Plusieurs processus à la fois (RG_JOBS, défaut : un par
/// processeur logique), les plus longs d'abord d'après la passe précédente (simple ordre de lancement, jamais un résultat
/// réutilisé). Chaque passe écrit verdict et empreinte de chaque contrôle (RG_RESULTS) ; tools/compare-headless.ps1 les compare.
/// Horloge murale permise ici seulement pour afficher les durées et ordonner les lancements : elle ne décide d'aucun verdict
/// (le délai de garde n'arrête qu'un contrôle bloqué).
/// </summary>
internal static class SuiteRunner
{
    public const string RunCheckFlag = "--run-check";
    private const string ConcurrentGcVariable = "DOTNET_gcConcurrent";
    private const string ResultMarker = "@@RG\t";
    private const string HintsFile = "headless-durations.tsv";
    // Variables propres au lanceur : un processus de contrôle exécute exactement le contrôle nommé.
    private static readonly string[] LauncherVariables = ["RG_ONLY", "RG_SKIP", "RG_LIST", "RG_JOBS", "RG_ORDER", "RG_RESULTS", "RG_GUARD_SECONDS"];
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    // Séparateurs de nombres (décimales, milliers) retirés de l'empreinte : elle ne dépend pas de la culture d'affichage.
    private static readonly Regex NumberSeparators = new(@"(?<=\d)[.,\u00A0\u202F](?=\d)", RegexOptions.CultureInvariant);
    // Place du signe % (\u00AB 12 % \u00BB, \u00AB 12% \u00BB, \u00AB %12 \u00BB selon la culture) ramen\u00E9e \u00E0 \u00AB 12% \u00BB, apr\u00E8s le retrait des s\u00E9parateurs.
    private static readonly Regex LeadingPercent = new(@"(?<!\d[ \u00A0\u202F]?)%(\d+)", RegexOptions.CultureInvariant);
    private static readonly Regex SpacedPercent = new(@"(?<=\d)[ \u00A0\u202F]%", RegexOptions.CultureInvariant);

    /// <param name="InProcess">Tout dans ce processus, sans isolement (trace FFB : un seul fichier CSV partagé).</param>
    internal sealed record Request(IReadOnlyList<Check> Checks, bool Bench, string[] WorkerArguments, bool TunedMode, string Title,
        bool InProcess = false);

    private sealed record Outcome(Check Check, int Index, string Verdict, string? Message, double CheckSeconds, double ProcessSeconds,
        string Fingerprint, IReadOnlyList<string> Output);

    /// <summary>Processus de contrôle : exécute le contrôle, écrit sa sortie puis une ligne de verdict lue par le lanceur.</summary>
    public static int RunWorker(Check check, bool tunedMode)
    {
        if (check.Kind == CheckKind.Bench && RelaunchWithGameGc() is { } relaunched) return relaunched;
        long start = Stopwatch.GetTimestamp();
        (string verdict, string? message) = Execute(check, tunedMode);
        double seconds = Stopwatch.GetElapsedTime(start).TotalSeconds;
        Console.Out.Flush();
        Console.Error.Flush();
        Console.WriteLine(ResultMarker + verdict + "\t" + seconds.ToString("R", Invariant) + "\t" + Escape(message));
        Console.Out.Flush();
        return 0;
    }

    private static (string Verdict, string? Message) Execute(Check check, bool tunedMode)
    {
        if (check.Kind == CheckKind.Tuned)
            return TunedCheck.Decide(check.Body, tunedMode, out string? message) switch
            {
                TunedCheck.Outcome.Pass => ("PASS", null),
                TunedCheck.Outcome.Gap => ("ECART", message),
                _ => ("FAIL", message),
            };
        try
        {
            check.Body();
            return ("PASS", null);
        }
        catch (BenchThresholdException exception) when (check.Kind == CheckKind.Bench) { return ("AVERT", exception.Message); }
        catch (Exception exception) { return ("FAIL", exception.Message); }
    }

    public static int Run(Request request)
    {
        string[] only = CheckFilter.Parse(Environment.GetEnvironmentVariable("RG_ONLY"));
        string[] skip = CheckFilter.Parse(Environment.GetEnvironmentVariable("RG_SKIP"));
        List<(Check Check, int Index)> selected = request.Checks
            .Select((check, index) => (check, index))
            .Where(item => (item.check.Kind == CheckKind.Bench) == request.Bench && CheckFilter.Matches(item.check.Name, only))
            .ToList();
        if (Environment.GetEnvironmentVariable("RG_LIST") == "1")
        {
            foreach ((Check check, _) in selected) Console.WriteLine($"LIST  {check.Name}");
            return 0;
        }
        // Banc demandé dans ce processus (RG_JOBS=0) : la GC ne se change plus ici, la passe entière est relancée.
        if (request.Bench && (request.InProcess || Environment.GetEnvironmentVariable("RG_JOBS") == "0") && RelaunchWithGameGc() is { } relaunched)
            return relaunched;
        foreach ((Check check, _) in selected.Where(item => CheckFilter.Excluded(item.Check.Name, skip)))
            Console.WriteLine($"SKIP  {check.Name} (RG_SKIP)");
        selected.RemoveAll(item => CheckFilter.Excluded(item.Check.Name, skip));
        if (CheckFilter.NoMatchMessage(only, selected.Count) is { } noMatch)
        {
            Console.WriteLine($"FAIL  {noMatch}");
            return 1;
        }

        int jobs = request.InProcess ? 0 : Jobs(request.Bench);
        (List<(Check Check, int Index)> queue, string order) = Order(selected);
        string culture = CultureInfo.CurrentCulture.Name.Length == 0 ? "invariante" : CultureInfo.CurrentCulture.Name;
        Console.WriteLine($"== {request.Title} : {queue.Count} contrôle(s), {(jobs == 0 ? "dans ce processus" : $"{jobs} processus à la fois")}, ordre {order}, culture {culture} ==");

        long start = Stopwatch.GetTimestamp();
        List<Outcome> outcomes = jobs == 0 ? RunHere(queue, request.TunedMode) : RunProcesses(queue, request, jobs);
        double wall = Stopwatch.GetElapsedTime(start).TotalSeconds;

        int failures = outcomes.Count(o => o.Verdict == "FAIL"), gaps = outcomes.Count(o => o.Verdict == "ECART");
        string results = WriteResults(outcomes, request, jobs, order, culture);
        if (jobs > 0) WriteHints(outcomes);
        Console.WriteLine($"DUREE  [{wall.ToString("F1", Invariant)} s] {request.Title} : {outcomes.Count} contrôle(s), cumul {outcomes.Sum(o => o.ProcessSeconds).ToString("F0", Invariant)} s");
        Console.WriteLine($"Résultats : {results}");
        foreach (Outcome failed in outcomes.Where(o => o.Verdict == "FAIL").OrderBy(o => o.Index))
            Console.WriteLine($"FAIL  {failed.Check.Name}: {failed.Message}");
        if (request.TunedMode) Console.WriteLine($"ECARTS : {gaps}");
        List<Outcome> warnings = outcomes.Where(o => o.Verdict == "AVERT").OrderBy(o => o.Index).ToList();
        foreach (Outcome warning in warnings)
            Console.WriteLine($"AVERT  {warning.Check.Name} : {warning.Message}");
        if (warnings.Count > 0)
            Console.WriteLine($"AVERT  banc : {warnings.Count} avertissement(s) hors seuil, sans échec ; à confirmer sur machine au repos.");
        if (failures > 0) Console.WriteLine($"{failures} contrôle(s) en échec.");
        else if (warnings.Count > 0) Console.WriteLine("Banc terminé sans échec.");
        else Console.WriteLine(request.Bench ? "Tous les contrôles du banc ont réussi." : "Tous les contrôles headless ont réussi.");
        return failures == 0 ? 0 : 1;
    }

    // Réglages mesurés au prompt 06 du plan 56 (16 processeurs logiques) : à 16 processus, 425 contrôles en 162,3 et 161,5 s
    // (cumul 2 468 et 2 543 s) ; après scission des contrôles longs, à 8 processus sous charge extérieure, 431 contrôles en 223 s
    // (cumul 1 783 s). RG_JOBS à la moitié et aux trois quarts non comparés au repos : défaut inchangé.
    // DOTNET_TieredCompilation=0 non posé : sur quatre contrôles de simulation lancés un par un, sous charge extérieure,
    // durée murale +12 % (49,0 à 54,7 s) et temps processeur +6 % (55,4 à 58,7 s) ; aucune mesure d'allocation ne variait.
    // RG_JOBS : nombre de processus simultanés ; 0 exécute tout dans ce processus (débogage, sans isolement ni empreinte de sortie).
    // Le banc mesure le temps réel : un contrôle à la fois, quoi qu'on demande.
    private static int Jobs(bool bench)
    {
        string? value = Environment.GetEnvironmentVariable("RG_JOBS");
        int jobs = int.TryParse(value, NumberStyles.Integer, Invariant, out int parsed) && parsed >= 0 ? parsed : Environment.ProcessorCount;
        if (bench && jobs > 1)
        {
            Console.WriteLine("Banc : un contrôle à la fois (RG_JOBS ignoré au-delà de 1).");
            jobs = 1;
        }
        return jobs;
    }

    // RG_ORDER : vide = les plus longs d'abord (durées de la passe précédente, inconnus en tête) ; declaration ; reverse ;
    // shuffle ou shuffle:<graine> (graine affichée). L'ordre ne change que l'ordre de lancement, jamais un verdict.
    private static (List<(Check, int)> Queue, string Description) Order(List<(Check Check, int Index)> selected)
    {
        string value = Environment.GetEnvironmentVariable("RG_ORDER") ?? "";
        if (value == "declaration") return (selected, "de déclaration");
        if (value == "reverse") return (selected.AsEnumerable().Reverse().ToList(), "inversé");
        if (value.StartsWith("shuffle", StringComparison.Ordinal))
        {
            int seed = value.Length > 8 && int.TryParse(value.AsSpan(8), NumberStyles.Integer, Invariant, out int parsed)
                ? parsed : Random.Shared.Next(1, int.MaxValue);
            List<(Check, int)> shuffled = [.. selected];
            new Random(seed).Shuffle(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(shuffled));
            return (shuffled, $"mélangé (graine {seed}, RG_ORDER=shuffle:{seed})");
        }
        Dictionary<string, double> hints = ReadHints();
        return (selected.OrderByDescending(item => hints.TryGetValue(item.Check.Name, out double seconds) ? seconds : double.MaxValue)
            .ThenBy(item => item.Index).ToList(), hints.Count > 0 ? "les plus longs d'abord" : "de déclaration (aucune durée connue)");
    }

    private static List<Outcome> RunHere(List<(Check Check, int Index)> queue, bool tunedMode)
    {
        List<Outcome> outcomes = [];
        foreach ((Check check, int index) in queue)
        {
            long start = Stopwatch.GetTimestamp();
            (string verdict, string? message) = Execute(check, tunedMode);
            double seconds = Stopwatch.GetElapsedTime(start).TotalSeconds;
            Outcome outcome = new(check, index, verdict, message, seconds, seconds, Fingerprint(verdict, message, []), []);
            Print(outcome);
            outcomes.Add(outcome);
        }
        return outcomes;
    }

    private static List<Outcome> RunProcesses(List<(Check Check, int Index)> queue, Request request, int jobs)
    {
        (string host, List<string> prefix) = HostCommand();
        double guard = double.TryParse(Environment.GetEnvironmentVariable("RG_GUARD_SECONDS"), NumberStyles.Float, Invariant, out double g) && g > 0 ? g : 1800;
        List<Outcome> outcomes = [];
        object gate = new();
        int next = 0;
        void Worker()
        {
            while (true)
            {
                (Check Check, int Index) item;
                lock (gate)
                {
                    if (next == queue.Count) return;
                    item = queue[next++];
                }
                Outcome outcome = RunProcess(host, [.. prefix, .. request.WorkerArguments, RunCheckFlag, item.Check.Name], item, guard);
                lock (gate)
                {
                    Print(outcome);
                    outcomes.Add(outcome);
                }
            }
        }
        Thread[] threads = Enumerable.Range(0, Math.Min(jobs, Math.Max(1, queue.Count)))
            .Select(i => new Thread(Worker) { IsBackground = true, Name = $"lanceur {i}" }).ToArray();
        foreach (Thread thread in threads) thread.Start();
        foreach (Thread thread in threads) thread.Join();
        return outcomes;
    }

    /// <summary>Commande qui relance ce programme : exécutable et premiers arguments.</summary>
    private static (string Host, List<string> Prefix) HostCommand()
    {
        string host = Environment.ProcessPath ?? throw new InvalidOperationException("chemin du processus inconnu");
        return (host, Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase)
            ? [typeof(SuiteRunner).Assembly.Location] : []);
    }

    // Le projet désactive la GC concurrente pour que les mesures d'allocation soient exactes ; le banc mesure le temps réel avec
    // la GC du jeu. Le runtime ne lit la variable qu'au démarrage : un banc lancé sans elle se relance dans un processus enfant
    // (mêmes arguments, mêmes sorties) et rend son code ; null quand ce processus l'a déjà. Pour déboguer le banc sans cette
    // relance, poser DOTNET_gcConcurrent=1 avant de le lancer.
    private static int? RelaunchWithGameGc()
    {
        if (Environment.GetEnvironmentVariable(ConcurrentGcVariable) == "1") return null;
        (string host, List<string> prefix) = HostCommand();
        ProcessStartInfo start = new(host) { UseShellExecute = false };
        foreach (string argument in prefix.Concat(Environment.GetCommandLineArgs().Skip(1))) start.ArgumentList.Add(argument);
        start.Environment[ConcurrentGcVariable] = "1";
        Console.Out.Flush();
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("banc non relancé");
        process.WaitForExit();
        return process.ExitCode;
    }

    private static Outcome RunProcess(string host, List<string> arguments, (Check Check, int Index) item, double guardSeconds)
    {
        ProcessStartInfo start = new(host)
        {
            RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        foreach (string variable in LauncherVariables) start.Environment.Remove(variable);
        if (item.Check.Kind == CheckKind.Bench) start.Environment[ConcurrentGcVariable] = "1"; // voir RelaunchWithGameGc
        long launched = Stopwatch.GetTimestamp();
        using Process process = Process.Start(start) ?? throw new InvalidOperationException("processus de contrôle non lancé");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        string? guardMessage = null;
        if (!process.WaitForExit(TimeSpan.FromSeconds(guardSeconds)))
        {
            guardMessage = $"délai de garde de {guardSeconds.ToString("F0", Invariant)} s dépassé : processus arrêté (RG_GUARD_SECONDS)";
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
        }
        process.WaitForExit();
        double processSeconds = Stopwatch.GetElapsedTime(launched).TotalSeconds;
        List<string> lines = [.. SplitLines(output.Result), .. SplitLines(error.Result)];
        int marker = lines.FindLastIndex(line => line.StartsWith(ResultMarker, StringComparison.Ordinal));
        string verdict = "FAIL";
        string? message = guardMessage ?? $"processus du contrôle arrêté sans verdict (code {process.ExitCode})";
        double checkSeconds = processSeconds;
        if (marker >= 0 && guardMessage is null)
        {
            string[] fields = lines[marker][ResultMarker.Length..].Split('\t', 3);
            verdict = fields[0];
            checkSeconds = double.Parse(fields[1], NumberStyles.Float, Invariant);
            message = Unescape(fields[2]);
            lines.RemoveAt(marker);
        }
        while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
        return new Outcome(item.Check, item.Index, verdict, message, checkSeconds, processSeconds, Fingerprint(verdict, message, lines), lines);
    }

    private static void Print(Outcome outcome)
    {
        foreach (string line in outcome.Output) Console.WriteLine(line);
        string suffix = outcome.Message is null ? "" : ": " + outcome.Message;
        Console.WriteLine($"{outcome.Verdict.PadRight(5)} [{outcome.CheckSeconds.ToString("F1", Invariant)} s] {outcome.Check.Name}{suffix}");
    }

    /// <summary>
    /// Empreinte d'un contrôle : verdict, message et sortie (valeurs mesurées affichées), hors lignes « ~ » (informations
    /// propres à la machine), séparateurs de nombres et place du signe %. Deux passes au même commit doivent donner la même.
    /// </summary>
    internal static string Fingerprint(string verdict, string? message, IEnumerable<string> output)
    {
        StringBuilder text = new();
        text.Append(verdict).Append('\n').Append(Normalize(message ?? "")).Append('\n');
        foreach (string line in output)
        {
            string trimmed = line.TrimEnd();
            if (trimmed.TrimStart().StartsWith('~')) continue;
            text.Append(Normalize(trimmed)).Append('\n');
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }

    private static string Normalize(string text) =>
        SpacedPercent.Replace(LeadingPercent.Replace(NumberSeparators.Replace(text.Replace('\u2212', '-'), ""), "$1%"), "%");

    private static string WriteResults(List<Outcome> outcomes, Request request, int jobs, string order, string culture)
    {
        string? path = Environment.GetEnvironmentVariable("RG_RESULTS");
        if (string.IsNullOrWhiteSpace(path))
            path = Path.Combine(AppContext.BaseDirectory, "headless-runs", request.Bench ? "last-bench.tsv" : "last.tsv");
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        List<string> lines =
        [
            $"# {request.Title} ; {outcomes.Count} contrôle(s) ; processus simultanés {jobs} ; ordre {order} ; culture {culture} ; processeurs {Environment.ProcessorCount}",
            "# verdict\tempreinte\tsecondes\tlibellé",
        ];
        lines.AddRange(outcomes.OrderBy(o => o.Check.Name, StringComparer.Ordinal)
            .Select(o => $"{o.Verdict}\t{o.Fingerprint}\t{o.CheckSeconds.ToString("F3", Invariant)}\t{o.Check.Name}"));
        File.WriteAllLines(path, lines, new UTF8Encoding(false));
        return path;
    }

    private static string HintsPath() => Path.Combine(AppContext.BaseDirectory, HintsFile);

    private static Dictionary<string, double> ReadHints()
    {
        Dictionary<string, double> hints = new(StringComparer.Ordinal);
        if (!File.Exists(HintsPath())) return hints;
        foreach (string line in File.ReadLines(HintsPath(), Encoding.UTF8))
        {
            string[] fields = line.Split('\t', 2);
            if (fields.Length == 2 && double.TryParse(fields[0], NumberStyles.Float, Invariant, out double seconds)) hints[fields[1]] = seconds;
        }
        return hints;
    }

    private static void WriteHints(List<Outcome> outcomes)
    {
        Dictionary<string, double> hints = ReadHints();
        foreach (Outcome outcome in outcomes) hints[outcome.Check.Name] = outcome.ProcessSeconds;
        File.WriteAllLines(HintsPath(), hints.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Value.ToString("F2", Invariant)}\t{pair.Key}"), new UTF8Encoding(false));
    }

    private static IEnumerable<string> SplitLines(string text) =>
        text.Length == 0 ? [] : text.Replace("\r\n", "\n").TrimEnd('\n').Split('\n');

    private static string Escape(string? message) =>
        message is null ? "-" : "+" + message.Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n").Replace("\t", "\\t");

    private static string? Unescape(string field)
    {
        if (field == "-") return null;
        StringBuilder text = new();
        for (int i = 1; i < field.Length; i++)
        {
            if (field[i] != '\\' || i + 1 == field.Length) { text.Append(field[i]); continue; }
            char next = field[++i];
            text.Append(next switch { 'n' => '\n', 't' => '\t', _ => next });
        }
        return text.ToString();
    }
}
