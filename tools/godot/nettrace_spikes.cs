#:package Microsoft.Diagnostics.Tracing.TraceEvent@3.1.*
// Pics du code managé sur le fil principal de Godot, à partir d'une trace dotnet-trace (perf-ablation.ps1 -Trace) : n'affiche que des
// résultats. Usage : dotnet run tools/godot/nettrace_spikes.cs -- <fichier.nettrace> [seuil ms, 10]
// Le fil principal est celui dont les échantillons passent le plus par RacingGameRoot._Process. Ses échantillons managés forment une
// rafale par image (les _Process et _Draw), séparée de la suivante par le rendu natif ; une pause du ramasse-miettes ne coupe pas une
// rafale. Lignes : GC (collectes par génération, pauses, fil déclencheur), RAFALE (durées), PIC (les pires, avec GC chevauchant et
// fonctions RacingGame dominantes), PART (fonctions plus fréquentes dans les pics que dans les rafales ordinaires).
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Etlx;
using Microsoft.Diagnostics.Tracing.Parsers.Clr;

string path = args[0];
double spikeMs = args.Length > 1 ? double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 10.0;
string etlx = TraceLog.CreateFromEventPipeDataFile(path);
using TraceLog log = new(etlx);

var samples = new List<(double At, int Thread, string[] Frames)>();
var gcs = new List<(double Start, double End, int Gen, string Reason, int Thread)>();
var pauses = new List<(double Start, double End)>();
var allocations = new List<(int Thread, string Type, long Bytes, string Site)>();
var exceptions = new List<(int Thread, string Type, string Message, string Site)>();
var openGc = new Dictionary<int, (double Start, int Gen, string Reason, int Thread)>();
double suspendStart = double.NaN;
foreach (TraceEvent e in log.Events)
{
    switch (e)
    {
        case GCStartTraceData start:
            openGc[start.Count] = (start.TimeStampRelativeMSec, start.Depth, start.Reason.ToString(), start.ThreadID);
            continue;
        case GCEndTraceData end when openGc.Remove(end.Count, out var begun):
            gcs.Add((begun.Start, end.TimeStampRelativeMSec, begun.Gen, begun.Reason, begun.Thread));
            continue;
        // Le profileur d'échantillons suspend aussi le moteur : seules comptent les suspensions pour une collecte.
        case GCSuspendEETraceData suspend when suspend.Reason is GCSuspendEEReason.SuspendForGC or GCSuspendEEReason.SuspendForGCPrep:
            suspendStart = e.TimeStampRelativeMSec;
            continue;
        case GCNoUserDataTraceData when e.EventName.Contains("RestartEEStop") && !double.IsNaN(suspendStart):
            pauses.Add((suspendStart, e.TimeStampRelativeMSec));
            suspendStart = double.NaN;
            continue;
    }
    if (e is ExceptionTraceData thrown)
    {
        string site = "(hors du jeu)";
        for (TraceCallStack? stack = e.CallStack(); stack is not null; stack = stack.Caller)
            if (stack.CodeAddress.FullMethodName is { } name && name.StartsWith("RacingGame", StringComparison.Ordinal)) { site = name; break; }
        exceptions.Add((thrown.ThreadID, thrown.ExceptionType, thrown.ExceptionMessage, site));
        continue;
    }
    // Allocations échantillonnées (gc-verbose : un événement tous les 100 Ko environ), rattachées à la plus profonde fonction du jeu.
    if (e is GCAllocationTickTraceData tick)
    {
        string site = "(hors du jeu)";
        for (TraceCallStack? stack = e.CallStack(); stack is not null; stack = stack.Caller)
            if (stack.CodeAddress.FullMethodName is { } name && name.StartsWith("RacingGame", StringComparison.Ordinal)) { site = name; break; }
        allocations.Add((tick.ThreadID, tick.TypeName, tick.AllocationAmount64, site));
        continue;
    }
    if (e.ProviderName != "Microsoft-DotNETCore-SampleProfiler" || !e.EventName.Contains("Sample")) continue;
    var frames = new List<string>();
    for (TraceCallStack? stack = e.CallStack(); stack is not null; stack = stack.Caller)
        frames.Add(stack.CodeAddress.FullMethodName is { Length: > 0 } name ? name : stack.CodeAddress.ModuleName + "!?");
    if (frames.Count > 0) samples.Add((e.TimeStampRelativeMSec, e.ThreadID, [.. frames]));
}

int main = samples.Where(s => s.Frames.Any(f => f.Contains("RacingGameRoot._Process"))).GroupBy(s => s.Thread)
    .OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault(-1);
if (main < 0) { Console.WriteLine("Aucun fil n'exécute RacingGameRoot._Process."); return 1; }
var own = samples.Where(s => s.Thread == main).OrderBy(s => s.At).ToList();
var gaps = own.Zip(own.Skip(1), (a, b) => b.At - a.At).Order().ToList();
double period = gaps.Count > 0 ? gaps[gaps.Count / 2] : 1.0;
double span = own.Count > 1 ? own[^1].At - own[0].At : 0.0;
Console.WriteLine($"TRACE fil principal {main} : {own.Count} échantillons sur {span / 1000:0.0} s, période médiane {period:0.00} ms ; {pauses.Count} pauses GC");

foreach (var byGen in gcs.GroupBy(g => g.Gen).OrderBy(g => g.Key))
    Console.WriteLine($"GC    génération {byGen.Key} : {byGen.Count()} collectes, durée moyenne {byGen.Average(g => g.End - g.Start):0.00} ms, max {byGen.Max(g => g.End - g.Start):0.00} ; " +
        $"déclenchées par le fil principal {byGen.Count(g => g.Thread == main)} ; raisons {string.Join(", ", byGen.GroupBy(g => g.Reason).Select(r => $"{r.Key} {r.Count()}"))}");
if (pauses.Count > 0)
    Console.WriteLine($"GC    pauses : moyenne {pauses.Average(p => p.End - p.Start):0.00} ms, max {pauses.Max(p => p.End - p.Start):0.00}, total {pauses.Sum(p => p.End - p.Start):0} ms");
var triggers = gcs.GroupBy(g => g.Thread).OrderByDescending(g => g.Count()).Take(4).Select(g => $"{g.Key}{(g.Key == main ? " (principal)" : "")} {g.Count()}");
Console.WriteLine("GC    fils déclencheurs : " + string.Join(", ", triggers));

if (allocations.Count > 0)
{
    double seconds = Math.Max(1.0, span / 1000.0);
    Console.WriteLine($"ALLOC {allocations.Sum(a => a.Bytes) / seconds / 1048576.0:0.0} Mo/s échantillonnés, dont fil principal {allocations.Where(a => a.Thread == main).Sum(a => a.Bytes) / seconds / 1048576.0:0.0} Mo/s ; par fil : " +
        string.Join(", ", allocations.GroupBy(a => a.Thread).OrderByDescending(g => g.Sum(a => a.Bytes)).Take(4).Select(g => $"{g.Key} {g.Sum(a => a.Bytes) / seconds / 1048576.0:0.0}")));
    foreach (var site in allocations.GroupBy(a => (a.Site, a.Type)).OrderByDescending(g => g.Sum(a => a.Bytes)).Take(15))
        Console.WriteLine($"ALLOC {site.Sum(a => a.Bytes) / seconds / 1024.0,8:0} Ko/s  {site.Key.Type,-28}  {(site.Key.Site.Length > 120 ? site.Key.Site[..120] : site.Key.Site)}");
}

foreach (var group in exceptions.GroupBy(x => (x.Type, x.Site, x.Thread == main)).OrderByDescending(g => g.Count()).Take(8))
    Console.WriteLine($"EXCEP {group.Count(),4} × {group.Key.Type} ({(group.Key.Item3 ? "fil principal" : "autre fil")}) « {(group.First().Message.Length > 80 ? group.First().Message[..80] : group.First().Message)} »  {(group.Key.Site.Length > 110 ? group.Key.Site[..110] : group.Key.Site)}");

// Rafales : un écart de plus de 3 périodes coupe, sauf si une pause GC tombe dans l'écart.
var bursts = new List<(double Start, double End, List<string[]> Stacks)>();
foreach (var sample in own)
{
    bool bridged = bursts.Count > 0 && (sample.At - bursts[^1].End <= 3 * period
        || pauses.Any(p => p.Start < sample.At && p.End > bursts[^1].End - period));
    if (bridged)
    {
        var last = bursts[^1];
        last.Stacks.Add(sample.Frames);
        bursts[^1] = (last.Start, sample.At, last.Stacks);
    }
    else bursts.Add((sample.At, sample.At, [sample.Frames]));
}
var durations = bursts.Select(b => b.End - b.Start + period).Order().ToList();
Console.WriteLine($"RAFALE {bursts.Count} rafales : médiane {durations[durations.Count / 2]:0.00} ms, p99 {durations[(int)(durations.Count * 0.99)]:0.00}, max {durations[^1]:0.00}");
var spikes = bursts.Where(b => b.End - b.Start + period >= spikeMs).ToList();
var normal = bursts.Where(b => b.End - b.Start + period < spikeMs).ToList();
Console.WriteLine($"RAFALE pics (>= {spikeMs:0} ms) : {spikes.Count}, dont {spikes.Count(b => pauses.Any(p => p.Start < b.End && p.End > b.Start))} avec une pause GC");

static IEnumerable<string> Ours(string[] frames) => frames.Where(f => f.StartsWith("RacingGame", StringComparison.Ordinal)).Distinct();
static string Short(string name) => name.Length > 140 ? name[..140] : name;
foreach (var burst in spikes.OrderByDescending(b => b.End - b.Start).Take(12))
{
    var gc = pauses.Where(p => p.Start < burst.End && p.End > burst.Start).Sum(p => p.End - p.Start);
    // Fonction la plus profonde du jeu présente dans au moins 40 % des échantillons de la rafale.
    var counts = burst.Stacks.SelectMany(Ours).GroupBy(f => f).ToDictionary(g => g.Key, g => g.Count());
    var deepest = burst.Stacks.SelectMany(s => s.Where(f => counts.TryGetValue(f, out int c) && c >= 0.4 * burst.Stacks.Count).Take(1))
        .GroupBy(f => f).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault("(aucune)");
    Console.WriteLine($"PIC   {burst.Start / 1000:0.000} s  {burst.End - burst.Start + period,6:0.00} ms  {burst.Stacks.Count,3} éch.  GC {gc,5:0.00} ms  {Short(deepest)}");
}

// Parts : fonctions du jeu, part des échantillons dans les pics contre part dans les rafales ordinaires.
Dictionary<string, double> Share(List<(double Start, double End, List<string[]> Stacks)> set)
{
    int total = set.Sum(b => b.Stacks.Count);
    return set.SelectMany(b => b.Stacks).SelectMany(Ours).GroupBy(f => f).ToDictionary(g => g.Key, g => 100.0 * g.Count() / Math.Max(1, total));
}
var inSpikes = Share(spikes);
var inNormal = Share(normal);
Console.WriteLine($"PART  pics {spikes.Sum(b => b.Stacks.Count)} éch. / ordinaires {normal.Sum(b => b.Stacks.Count)} éch. : % des échantillons, puis écart");
foreach (var (name, share) in inSpikes.OrderByDescending(p => p.Value - inNormal.GetValueOrDefault(p.Key)).Take(25))
    Console.WriteLine($"PART  {share,5:0.0} % / {inNormal.GetValueOrDefault(name),5:0.0} %  {share - inNormal.GetValueOrDefault(name),+6:0.0}  {Short(name)}");
return 0;
