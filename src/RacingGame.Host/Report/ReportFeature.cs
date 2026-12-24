using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using RacingGame.Audio;
using RacingGame.Host.Features;

namespace RacingGame.Host.Report;

/// <summary>Essai capturé pour un signalement : <see cref="Save"/> l'écrit (tâche de fond), <see cref="Release"/> rend les blocs de l'enregistreur.</summary>
internal sealed record ReportReplay(Action<string> Save, Action Release);

/// <summary>
/// Bouton « signaler » (docs/replay.md, « Signalements en jeu ») : marque le pas à l'appui, enregistre la voix tant que le bouton est tenu,
/// puis écrit le dossier en tâche de fond. Thread du moteur, hormis l'écriture. Ne publie rien dans l'image ; au repos, n'alloue rien.
/// </summary>
internal sealed class ReportFeature : IHostFeature, IDisposable
{
    public const double MinimumVoiceSeconds = .4;
    private const double ListeningNoticeSeconds = 1d;
    private const string ReplayName = "essai.rgreplay", VoiceName = "voix.wav", CaptureName = "capture.png", DocumentName = "retour.json";
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(10), VoiceTimeout = TimeSpan.FromSeconds(5);

    private sealed class Pending(ReportDocument document, long attempt, int serial, bool startedPaused)
    {
        public ReportDocument Document { get; set; } = document;
        public long Attempt => attempt;
        public int Serial => serial;
        public bool StartedPaused => startedPaused;
        public long LastStep { get; set; } = document.MarkStep;
        public double HeldSeconds { get; set; }
        public double NoticeIn { get; set; }
        public VoiceRecorderState Announced { get; set; }
        public ReportReplay? Replay { get; set; }
        public Task<short[]?>? Voice { get; set; }
        public double CaptureWait { get; set; }
    }

    private readonly IVoiceRecorder? _voice;
    private readonly double _captureSeconds;
    private readonly Action<string>? _log;
    private readonly ConcurrentQueue<string> _notices = new();
    private Pending? _listening, _closing;
    private Task _write = Task.CompletedTask;
    private int _serial, _count;

    public ReportFeature(string root, IVoiceRecorder? voice, double captureSeconds, Action<string>? log)
    {
        Root = root;
        _voice = voice;
        _captureSeconds = captureSeconds;
        _log = log;
    }

    public string Name => "report";
    public void Publish(in FrameContext context, ref FrameView view) { }

    /// <summary>Dossier « retours ».</summary>
    public string Root { get; }
    /// <summary>État du bouton à l'image précédente : un signalement commence sur un front montant.</summary>
    public bool WasHeld { get; set; }
    public bool Listening => _listening is not null;
    public long Attempt => _listening?.Attempt ?? -1;
    public long MarkStep => _listening?.Document.MarkStep ?? 0;
    public long LastStep => _listening?.LastStep ?? 0;
    public bool StartedPaused => _listening?.StartedPaused ?? false;
    public bool HasReplay => _listening?.Replay is not null;
    /// <summary>Écriture en cours ou dernière écriture (contrôles et arrêt).</summary>
    public Task PendingWrite => _write;

    /// <summary>Fichier que le client remplit à la demande de capture <paramref name="serial"/>.</summary>
    public static string CapturePath(string root, int serial) => Path.Combine(root, $".capture-{serial.ToString(CultureInfo.InvariantCulture)}.png");

    /// <summary>Appui : rend le numéro de la capture à demander au client.</summary>
    public int Begin(ReportDocument document, long attempt, bool paused)
    {
        Flush();
        int serial = ++_serial;
        TryDelete(CapturePath(Root, serial));
        _voice?.Start();
        _listening = new Pending(document, attempt, serial, paused);
        return serial;
    }

    /// <summary>Dernier pas publié de l'essai marqué : le replay ira jusque-là.</summary>
    public void Observe(long attempt, long step)
    {
        if (_listening is { } pending && pending.Attempt == attempt && pending.Replay is null) pending.LastStep = step;
    }

    /// <summary>L'essai marqué s'est terminé bouton tenu (reset, arrêt) : son replay est déjà pris, la voix continue.</summary>
    public void AttemptEnded(long steps, ReportReplay replay)
    {
        if (_listening is not { Replay: null } pending)
        {
            replay.Release();
            return;
        }
        pending.Replay = replay;
        pending.LastStep = steps;
    }

    /// <summary>Une image, bouton tenu : rend l'avis à afficher, ou null.</summary>
    public string? Elapse(double delta)
    {
        if (_listening is not { } pending) return null;
        pending.HeldSeconds += delta;
        pending.NoticeIn -= delta;
        VoiceRecorderState state = _voice?.State ?? VoiceRecorderState.Unavailable;
        if (state is VoiceRecorderState.Starting or VoiceRecorderState.Idle || state == pending.Announced && pending.NoticeIn > 0d) return null;
        pending.Announced = state;
        pending.NoticeIn = ListeningNoticeSeconds;
        return state == VoiceRecorderState.Recording ? "Signalement : écoute" : "Signalement : écoute (sans micro)";
    }

    /// <summary>Relâchement (ou pause, ou arrêt) ; <paramref name="replay"/> est ignoré si celui de l'essai est déjà pris.</summary>
    public void Release(ReportReplay? replay)
    {
        if (_listening is not { } pending)
        {
            replay?.Release();
            return;
        }
        _listening = null;
        if (pending.Replay is null) pending.Replay = replay;
        else replay?.Release();
        // Appui court : le micro est arrêté, la voix n'est pas gardée.
        Task<short[]?>? voice = _voice?.Stop();
        pending.Voice = pending.HeldSeconds < MinimumVoiceSeconds ? null : voice;
        pending.Document = pending.Document with { ReleaseStep = pending.LastStep };
        _closing = pending;
    }

    /// <summary>Une image : lance l'écriture quand la capture est là (ou n'arrive pas), puis rend l'avis de fin, ou null.</summary>
    public string? Service(double delta)
    {
        if (_closing is { } pending)
        {
            pending.CaptureWait += delta;
            if (pending.CaptureWait >= _captureSeconds || File.Exists(CapturePath(Root, pending.Serial))) Flush();
        }
        return _notices.TryDequeue(out string? notice) ? notice : null;
    }

    /// <summary>Lance l'écriture du signalement relâché, sans attendre davantage sa capture.</summary>
    public void Flush()
    {
        if (_closing is not { } pending) return;
        _closing = null;
        int number = ++_count;
        _write = _write.ContinueWith(_ => Write(pending, number), TaskScheduler.Default);
    }

    public void Dispose()
    {
        Release(null);
        Flush();
        try
        {
            if (!_write.Wait(WriteTimeout)) _log?.Invoke("Signalement : écriture interrompue à l'arrêt.");
        }
        catch (AggregateException exception) { _log?.Invoke($"Signalement non écrit : {exception.GetBaseException().Message}"); }
        _voice?.Dispose();
    }

    // Tâche de fond : voix, replay, capture, puis retour.json en dernier (sa présence dit que le dossier est complet).
    private void Write(Pending pending, int number)
    {
        try
        {
            ReportDocument document = pending.Document;
            string folder = CreateFolder(document);
            if (ReadVoice(pending.Voice) is { Length: > 0 } samples)
            {
                int kept = Math.Min(samples.Length, VoiceAudio.MaxSeconds * VoiceAudio.SampleRate);
                File.WriteAllBytes(Path.Combine(folder, VoiceName), VoiceAudio.Wav(samples.AsSpan(0, kept)));
                document = document with { Audio = VoiceName };
            }
            if (pending.Replay is { } replay)
            {
                try
                {
                    replay.Save(Path.Combine(folder, ReplayName));
                    document = document with { Replay = ReplayName };
                }
                catch (Exception exception) { _log?.Invoke($"Signalement sans replay : {exception.GetBaseException().Message}"); }
            }
            string capture = CapturePath(Root, pending.Serial);
            if (File.Exists(capture))
            {
                File.Move(capture, Path.Combine(folder, CaptureName));
                document = document with { Capture = CaptureName };
            }
            string target = Path.Combine(folder, DocumentName), partial = target + ".tmp";
            File.WriteAllBytes(partial, JsonSerializer.SerializeToUtf8Bytes(document, ReportJsonContext.Default.ReportDocument));
            File.Move(partial, target);
            _notices.Enqueue($"Retour n° {number.ToString(CultureInfo.InvariantCulture)} enregistré");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _log?.Invoke($"Signalement non écrit : {exception.Message}");
            _notices.Enqueue("Retour non enregistré (voir le journal)");
        }
        finally { pending.Replay?.Release(); }
    }

    private short[]? ReadVoice(Task<short[]?>? voice)
    {
        if (voice is null) return null;
        try
        {
            return voice.Wait(VoiceTimeout) ? voice.Result : null;
        }
        catch (AggregateException exception)
        {
            _log?.Invoke($"Signalement sans voix : {exception.GetBaseException().Message}");
            return null;
        }
    }

    private string CreateFolder(ReportDocument document)
    {
        string stem = string.Create(CultureInfo.InvariantCulture, $"{document.CreatedAt:yyyyMMdd-HHmmss}_{document.VehicleId}_{document.StageId}");
        string folder = Path.Combine(Root, stem);
        for (int suffix = 2; Directory.Exists(folder); suffix++) folder = Path.Combine(Root, string.Create(CultureInfo.InvariantCulture, $"{stem}-{suffix}"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private void TryDelete(string path)
    {
        try { File.Delete(path); }
        catch (DirectoryNotFoundException) { }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { _log?.Invoke($"Capture précédente non effacée : {exception.Message}"); }
    }
}
