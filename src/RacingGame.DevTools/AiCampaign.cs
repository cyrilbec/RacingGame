using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using RacingGame.Harness;

namespace RacingGame.DevTools;

/// <summary>
/// Avancement d'un calcul des IA, écrit dans <c>campagne.json</c> du dossier de travail pour la fenêtre de <c>tools/ai_learning</c> : étape en cours, état de chaque couple circuit et
/// voiture, programme qui calcule. Le calcul s'arrête proprement quand un fichier <c>arret</c> apparaît dans ce dossier. Un seul calcul à la fois par dossier (<c>campagne.lock</c>).
/// </summary>
internal sealed class AiCampaign : IDisposable
{
    public const string FileName = "campagne.json", StopFile = "arret", LockFile = "campagne.lock";
    private readonly string _path, _stopPath;
    private readonly FileStream _lock;
    private readonly JsonObject _state;
    private readonly JsonArray _couples;
    private readonly CancellationTokenSource _stop = new();
    private readonly Timer _timer;
    private readonly Lock _gate = new();
    private bool _disposed;

    public CancellationToken Stop => _stop.Token;

    /// <summary>Ouvre l'avancement d'un dossier ; nul si un autre calcul y travaille. Les états des couples du calcul précédent sont gardés.</summary>
    public static AiCampaign? Open(string work, int threads)
    {
        Directory.CreateDirectory(work);
        try { return new AiCampaign(work, threads, new FileStream(Path.Combine(work, LockFile), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private AiCampaign(string work, int threads, FileStream held)
    {
        (_path, _stopPath, _lock) = (Path.Combine(work, FileName), Path.Combine(work, StopFile), held);
        File.Delete(_stopPath);
        _couples = Previous(_path);
        using Process process = Process.GetCurrentProcess();
        _state = new JsonObject
        {
            ["schema"] = 1, ["pid"] = process.Id, ["processStarted"] = new DateTimeOffset(process.StartTime).ToUnixTimeMilliseconds() / 1000d,
            ["started"] = Now(), ["phase"] = "status", ["phaseStarted"] = Now(), ["threads"] = threads, ["stopping"] = false, ["couples"] = _couples,
        };
        Write();
        _timer = new Timer(_ => Watch(), null, 1000, 1000);
    }

    private static double Now() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000d;

    /// <summary>Couples du calcul précédent ; un couple qu'il n'a pas fini reste à refaire.</summary>
    private static JsonArray Previous(string path)
    {
        try
        {
            if (!File.Exists(path) || JsonNode.Parse(File.ReadAllBytes(path)) is not JsonObject { } old || old["couples"] is not JsonArray couples) return [];
            foreach (JsonObject couple in couples.OfType<JsonObject>())
            {
                couple["asked"] = false;
                foreach (string work in new[] { "lines", "limit" }) if (couple[work]?.GetValue<string>() is "waiting" or "running") couple[work] = "stale";
            }
            return (JsonArray)couples.DeepClone();
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException or UnauthorizedAccessException) { return []; }
    }

    private void Watch()
    {
        lock (_gate)
        {
            if (_disposed || _stop.IsCancellationRequested || !File.Exists(_stopPath)) return;
            _state["stopping"] = true;
            Write();
        }
        Console.WriteLine("Arrêt demandé.");
        try { _stop.Cancel(); } catch (ObjectDisposedException) { }
    }

    /// <summary>Étape : <c>status</c>, <c>lines</c>, <c>envelopes</c>, <c>limit</c> ou <c>observe</c>.</summary>
    public void Phase(string phase)
    {
        lock (_gate) { _state["phase"] = phase; _state["phaseStarted"] = Now(); Write(); }
    }

    /// <summary>Change ce qui est donné d'un couple. États : current, fallback, stale, missing, waiting, running, done, skipped, failed, impossible.</summary>
    public void Set((string Stage, string Vehicle) pair, string? lines = null, string? limit = null, string? detail = null, double? lap = null, double? kilometers = null, bool? asked = null)
    {
        lock (_gate)
        {
            JsonObject? couple = _couples.OfType<JsonObject>().FirstOrDefault(c => c["stage"]!.GetValue<string>() == pair.Stage && c["vehicle"]!.GetValue<string>() == pair.Vehicle);
            if (couple is null) _couples.Add(couple = new JsonObject { ["stage"] = pair.Stage, ["vehicle"] = pair.Vehicle, ["asked"] = false });
            if (lines is not null) couple["lines"] = lines;
            if (limit is not null) { couple["limit"] = limit; couple["detail"] = detail; }
            if (lap is not null) couple["lap"] = lap;
            if (kilometers is not null) couple["km"] = Math.Round(kilometers.Value, 3);
            if (asked is not null) couple["asked"] = asked;
            Write();
        }
    }

    private void Write()
    {
        _state["updated"] = Now();
        FileReplacer.TryWriteInPlace(_path, JsonSerializer.SerializeToUtf8Bytes(_state));
    }

    /// <summary>Fin du calcul. Après un simple relevé de l'état, l'étape reste <c>status</c>.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            if (_state["phase"]!.GetValue<string>() != "status") _state["phase"] = _stop.IsCancellationRequested ? "stopped" : "done";
            Write();
            File.Delete(_stopPath);
        }
        _timer.Dispose();
        _lock.Dispose();
        _stop.Dispose();
    }
}
